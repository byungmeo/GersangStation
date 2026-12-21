using Core;
using GersangStation.Diagnostics;
using GersangStation.Shared.GameWindows.Placement;
using Microsoft.UI.Dispatching;
using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace GersangStation.Services;

internal sealed class GameWindowPlacementService : IDisposable
{
    private readonly GameStarter _gameStarter;
    private readonly DispatcherQueue _dispatcher;
    private readonly CancellationTokenSource _lifetime = new();
    private bool _disposed;

    public GameWindowPlacementService(GameStarter gameStarter, DispatcherQueue dispatcher)
    {
        _gameStarter = gameStarter;
        _dispatcher = dispatcher;
        _gameStarter.StationClientStarted += OnStationClientStarted;
    }

    private void OnStationClientStarted(object? sender, GameClientActivitySnapshot client)
    {
        if (!App.IsRunningAsAdministrator)
            return;

        _dispatcher.TryEnqueue(() =>
        {
            if (!_disposed)
                _ = SafeExecution.RunHandledAsync(() => MoveOnLaunchAsync(client, _lifetime.Token),
                    "GameWindowPlacementService.MoveOnLaunch");
        });
    }

    private async Task MoveOnLaunchAsync(GameClientActivitySnapshot client, CancellationToken cancellationToken)
    {
        if (client.GameProcessId is not int pid)
            return;

        int? moveError = await GameWindowPlacement.MoveOnLaunchAsync(pid, client.ClientIndex,
            IsCurrentLaunch, () => AppDataManager.GameWindowPlacementPreferences, cancellationToken);
        if (moveError is int errorCode)
        {
            App.ExceptionHandler.RecordRecoverable(new Win32Exception(errorCode),
                $"GameWindowPlacementService.MoveOnLaunch (slot {client.ClientIndex + 1}, PID {pid})");
        }

        bool IsCurrentLaunch()
        {
            GameClientActivitySnapshot? current = _gameStarter.GetRunningClient(client.ClientIndex);
            return current?.GameProcessId == pid && current.StartedAt == client.StartedAt;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _gameStarter.StationClientStarted -= OnStationClientStarted;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }
}
