using Core;
using Core.Models;
using GersangStation.Diagnostics;
using GersangStation.Shared.GameWindows.Switching;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using System;
using System.ComponentModel;
using System.Linq;
using WinRT.Interop;

namespace GersangStation.Services;

/// <summary>Connects the shared window switcher to the WinUI client list, settings and administrator policy.</summary>
public sealed class WindowSwitchService : IDisposable
{
    private readonly GameStarter _gameStarter;
    private readonly DispatcherQueue _dispatcher;
    private readonly GameWindowSwitchController _engine;
    private readonly DispatcherQueueTimer _timer;
    private bool _disposed;

    public WindowSwitchService(Window window, GameStarter gameStarter, bool enabled)
    {
        _gameStarter = gameStarter;
        _dispatcher = window.DispatcherQueue;
        _engine = new GameWindowSwitchController(WindowNative.GetWindowHandle(window),
            new Progress<WindowSwitchDiagnostic>(OnDiagnostic));
        _timer = _dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(20);
        _timer.Tick += OnTick;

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
        AppDataManager.WindowSwitchMethodChanged += OnMethodChanged;
    }

    internal bool IsCaptureForeground => !_disposed && _engine.IsHostForeground;

    public void SetEnabled(bool enabled)
    {
        _engine.SetEnabled(enabled && App.IsRunningAsAdministrator);
        UpdateTimer();
    }

    private void OnTick(DispatcherQueueTimer sender, object args)
    {
        try { _engine.Tick(); }
        catch (Exception ex)
        {
            _engine.SetEnabled(false);
            OnDiagnostic(new WindowSwitchDiagnostic("Update", ex));
        }
        UpdateTimer();
    }

    private void UpdateTimer()
    {
        if (_engine.NeedsTick && !_timer.IsRunning)
            _timer.Start();
        else if (!_engine.NeedsTick && _timer.IsRunning)
            _timer.Stop();
    }

    internal void SetCaptureActive(bool active)
    {
        if (_disposed)
            return;
        _engine.SetSuspended(active);
        UpdateTimer();
    }

    internal bool TryCheckHotkey(WindowSwitchHotkey hotkey, out int errorCode) =>
        _engine.TryCheckHotkey(hotkey, out errorCode);

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        AppDataManager.WindowSwitchPreferencesChanged -= OnPreferencesChanged;
        AppDataManager.WindowSwitchMethodChanged -= OnMethodChanged;
        _timer.Stop();
        _timer.Tick -= OnTick;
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

    private void RefreshClients()
    {
        _engine.SetClients(_gameStarter.ActiveClients
            .Where(snapshot => snapshot.State == GameClientState.Running && snapshot.GameProcessId.HasValue)
            .Select(snapshot => new WindowSwitchClient(snapshot.ClientIndex, snapshot.GameProcessId!.Value)));
        UpdateTimer();
    }

    private void ApplyPreferences(WindowSwitchSettings preferences)
    {
        _engine.Configure(AppDataManager.GetWindowSwitchMethod(preferences.Mode), preferences.GameForegroundOnly,
            preferences.GetBindings(), preferences.ExcludeMinimized, preferences.ExcludedClientsMask);
        RefreshClients();
    }

    private void OnPreferencesChanged(object? sender, WindowSwitchSettings preferences)
    {
        if (!_disposed)
            _ = SafeExecution.RunHandledAsync(() => ApplyPreferences(preferences), "WindowSwitchService.ApplyPreferences");
    }

    private void OnMethodChanged(object? sender, WindowSwitchMode mode)
    {
        if (!_disposed)
            _ = SafeExecution.RunHandledAsync(() =>
            {
                WindowSwitchSettings preferences = AppDataManager.WindowSwitchPreferences;
                if (preferences.Mode == mode)
                    ApplyPreferences(preferences);
            }, "WindowSwitchService.ApplyMethod");
    }

    private void OnDiagnostic(WindowSwitchDiagnostic diagnostic)
    {
        _dispatcher.TryEnqueue(() =>
        {
            if (_disposed)
                return;
            string context = "WindowSwitchService." + diagnostic.Operation;
            if (diagnostic.NotifyUser)
                _ = App.ExceptionHandler.ShowRecoverableAsync(diagnostic.Exception, context);
            else
                App.ExceptionHandler.RecordRecoverable(diagnostic.Exception, context);
        });
    }
}
