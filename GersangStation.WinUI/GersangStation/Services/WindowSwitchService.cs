using Core;
using Core.Models;
using GersangStation.Diagnostics;
using GersangStation.Shared.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using System;
using System.ComponentModel;
using System.Linq;
using WinRT.Interop;
using WindowSwitchEngine = GersangStation.Shared.Input.WindowSwitchService;

namespace GersangStation.Services;

/// <summary>Connects the shared window switcher to the WinUI client list, settings and administrator policy.</summary>
public sealed class WindowSwitchService : IDisposable
{
    private readonly GameStarter _gameStarter;
    private readonly DispatcherQueue _dispatcher;
    private readonly WindowSwitchEngine _engine;
    private bool _disposed;

    public WindowSwitchService(Window window, GameStarter gameStarter, bool enabled)
    {
        _gameStarter = gameStarter;
        _dispatcher = window.DispatcherQueue;
        _engine = new WindowSwitchEngine(WindowNative.GetWindowHandle(window),
            new Progress<WindowSwitchDiagnostic>(OnDiagnostic));

        try
        {
            ApplyPreferences(AppDataManager.WindowSwitchPreferences);
            SetEnabled(enabled);
        }
        catch (Exception ex)
        {
            OnDiagnostic(new WindowSwitchDiagnostic("LoadPreferences", ex));
        }

        _gameStarter.PropertyChanged += OnGameStarterPropertyChanged;
        AppDataManager.WindowSwitchPreferencesChanged += OnPreferencesChanged;
    }

    internal bool IsCaptureForeground => !_disposed && _engine.IsHostForeground;

    public void SetEnabled(bool enabled) => _engine.SetEnabled(enabled && App.IsRunningAsAdministrator);

    internal void SetCaptureActive(bool active)
    {
        if (!_disposed)
            _engine.SetSuspended(active);
    }

    internal bool TryCheckHotkey(WindowSwitchHotkey hotkey, out int errorCode) =>
        _engine.TryCheckHotkey(hotkey, out errorCode);

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        AppDataManager.WindowSwitchPreferencesChanged -= OnPreferencesChanged;
        _gameStarter.PropertyChanged -= OnGameStarterPropertyChanged;
        _engine.Dispose();
    }

    private void OnGameStarterPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GameStarter.ActiveClients))
        {
            _dispatcher.TryEnqueue(() =>
            {
                if (!_disposed)
                    _ = SafeExecution.RunHandledAsync(RefreshClients, "WindowSwitchService.RefreshClients");
            });
        }
    }

    private void RefreshClients() => _engine.SetClients(_gameStarter.ActiveClients
        .Where(snapshot => snapshot.State == GameClientState.Running && snapshot.GameProcessId.HasValue)
        .Select(snapshot => new WindowSwitchClient(snapshot.ClientIndex, snapshot.GameProcessId!.Value)));

    private void ApplyPreferences(WindowSwitchSettings preferences)
    {
        _engine.SetGameForegroundOnly(preferences.GameForegroundOnly);
        RefreshClients();
        _engine.SetBindings(preferences.GetBindings());
    }

    private void OnPreferencesChanged(object? sender, WindowSwitchSettings preferences)
    {
        if (!_disposed)
            _ = SafeExecution.RunHandledAsync(() => ApplyPreferences(preferences), "WindowSwitchService.ApplyPreferences");
    }

    private void OnDiagnostic(WindowSwitchDiagnostic diagnostic)
    {
        _dispatcher.TryEnqueue(() =>
        {
            if (!_disposed)
                _ = App.ExceptionHandler.ShowRecoverableAsync(diagnostic.Exception, "WindowSwitchService." + diagnostic.Operation);
        });
    }
}
