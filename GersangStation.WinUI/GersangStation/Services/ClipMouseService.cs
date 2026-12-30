using Core;
using GersangStation.Diagnostics;
using GersangStation.Shared.MouseConfinement;
using Microsoft.UI.Dispatching;
using System;
using System.ComponentModel;
using System.Diagnostics;

namespace GersangStation.Services;

/// <summary>Connects the shared cursor engine to WinUI permissions, settings and diagnostics.</summary>
public sealed class ClipMouseService : IDisposable
{
    private readonly MouseConfinementService _engine;
    private readonly GameStarter _gameStarter;
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private MouseConfinementSettings _settings;
    private bool _isDisposed;

    public ClipMouseService(GameStarter gameStarter, bool isEnabled)
    {
        _gameStarter = gameStarter;
        _settings = new(isEnabled, AppDataManager.MouseConfinementClients, AppDataManager.MouseConfinementOffsetPreferences);
        _engine = new MouseConfinementService(new Progress<MouseConfinementDiagnostic>(OnDiagnostic));
        _gameStarter.PropertyChanged += OnGameStarterPropertyChanged;
        AppDataManager.MouseConfinementClientsChanged += OnSelectedClientsChanged;
        AppDataManager.MouseConfinementOffsetsChanged += OnOffsetsChanged;
        RefreshTargets();
        SetEnabled(isEnabled);
    }

    /// <summary>Preserves the WinUI administrator-only activation policy.</summary>
    public void SetEnabled(bool isEnabled)
    {
        _settings = _settings with { IsEnabled = isEnabled };
        _engine.SetEnabled(_settings.IsEnabled && App.IsRunningAsAdministrator);
    }

    /// <summary>Suspends correction while the user browses game windows.</summary>
    public void SetExternalSuspended(bool isSuspended) => _engine.SetExternalSuspended(isSuspended);

    public void Dispose()
    {
        _isDisposed = true;
        _gameStarter.PropertyChanged -= OnGameStarterPropertyChanged;
        AppDataManager.MouseConfinementClientsChanged -= OnSelectedClientsChanged;
        AppDataManager.MouseConfinementOffsetsChanged -= OnOffsetsChanged;
        _engine.Dispose();
    }

    private void OnSelectedClientsChanged(object? sender, int clients)
    {
        _settings = _settings with { Clients = clients };
        RefreshTargets();
    }

    private void OnOffsetsChanged(object? sender, MouseConfinementOffsets offsets)
    {
        _settings = _settings with { Offsets = offsets };
        RefreshTargets();
    }

    private void OnGameStarterPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(GameStarter.WindowClients))
            return;

        if (_dispatcher.HasThreadAccess)
            RefreshTargets();
        else
            _dispatcher.TryEnqueue(RefreshTargets);
    }

    private void RefreshTargets()
    {
        if (_isDisposed)
            return;

        _engine.UpdateTargets(_settings, _gameStarter.WindowClients);
    }

    private void OnDiagnostic(MouseConfinementDiagnostic diagnostic)
    {
        Trace.TraceWarning("Mouse confinement: {0}: {1}", diagnostic.Operation, diagnostic.Exception);
        if (!diagnostic.MonitoringStopped)
            return;

        _dispatcher.TryEnqueue(() =>
        {
            if (_isDisposed || _engine.IsEnabled)
                return;
            SafeExecution.RunHandledAsync(() =>
            {
                AppDataManager.IsMouseConfinementEnabled = false;
                App.ExceptionHandler.ShowRecoverableAsync(diagnostic.Exception, "MouseConfinement." + diagnostic.Operation)
                    .FireAndForgetHandled("MouseConfinement.Diagnostic");
            }, "MouseConfinement.Stop").FireAndForgetHandled("MouseConfinement.Stop");
        });
    }
}
