using Core;
using GersangStation.Diagnostics;
using GersangStation.Shared.MouseConfinement;
using Microsoft.UI.Dispatching;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;

namespace GersangStation.Services;

/// <summary>Connects the shared cursor engine to WinUI permissions, settings and diagnostics.</summary>
public sealed class ClipMouseService : IDisposable
{
    private readonly MouseConfinementService _engine;
    private readonly GameStarter _gameStarter;
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private int _selectedClients;
    private bool _isDisposed;

    public ClipMouseService(GameStarter gameStarter, bool isEnabled)
    {
        _gameStarter = gameStarter;
        _selectedClients = AppDataManager.MouseConfinementClients;
        _engine = new MouseConfinementService(new Progress<MouseConfinementDiagnostic>(OnDiagnostic));
        _engine.SetOffsets(AppDataManager.MouseConfinementOffsetPreferences);
        _gameStarter.PropertyChanged += OnGameStarterPropertyChanged;
        AppDataManager.MouseConfinementClientsChanged += OnSelectedClientsChanged;
        AppDataManager.MouseConfinementOffsetsChanged += OnOffsetsChanged;
        RefreshAllowedProcesses();
        SetEnabled(isEnabled);
    }

    /// <summary>Preserves the WinUI administrator-only activation policy.</summary>
    public void SetEnabled(bool isEnabled)
        => _engine.SetEnabled(isEnabled && App.IsRunningAsAdministrator);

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
        _selectedClients = clients;
        RefreshAllowedProcesses();
    }

    private void OnOffsetsChanged(object? sender, MouseConfinementOffsets offsets)
        => _engine.SetOffsets(offsets);

    private void OnGameStarterPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(GameStarter.ActiveClients))
            return;

        if (_dispatcher.HasThreadAccess)
            RefreshAllowedProcesses();
        else
            _dispatcher.TryEnqueue(RefreshAllowedProcesses);
    }

    private void RefreshAllowedProcesses()
    {
        if (_isDisposed)
            return;

        _engine.SetAllowedProcesses(_gameStarter.ActiveClients
            .Where(client => client.State == GameClientState.Running && client.GameProcessId.HasValue &&
                (_selectedClients & (1 << client.ClientIndex)) != 0)
            .Select(client => client.GameProcessId!.Value));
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
