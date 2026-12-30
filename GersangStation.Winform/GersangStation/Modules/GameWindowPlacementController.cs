using GersangStation.Shared.GameWindows;
using GersangStation.Shared.GameWindows.Placement;
using System.ComponentModel;
using Client = GersangStation.Shared.GameLaunch.GameClientActivitySnapshot<GersangStation.Form1.Server>;

namespace GersangStation.Modules;

internal sealed class GameWindowPlacementController : IDisposable {
    private readonly GameMonitor monitor;
    private readonly SynchronizationContext ui;
    private readonly CancellationTokenSource lifetime = new();
    internal GameWindowPlacementSettings Settings { get; private set; }

    internal GameWindowPlacementController(GameMonitor monitor) {
        this.monitor = monitor;
        ui = SynchronizationContext.Current ?? throw new InvalidOperationException("UI 스레드에서 초기화해야 합니다.");
        Settings = ConfigManager.GetGameWindowPlacementSettings();
        monitor.StationClientStarted += OnStationClientStarted;
    }

    internal void SaveSettings(GameWindowPlacementSettings value) {
        if (value == Settings) return;
        ConfigManager.SetGameWindowPlacementSettings(value);
        Settings = value;
    }

    internal WindowPosition SavePosition(int slot) {
        var window = FindGameWindow(monitor.GetRunningClient(slot)?.GameProcessId);
        var position = ReadPosition(window, "게임 창의 위치를 읽을 수 없습니다.");
        SaveSettings(Settings.WithPosition(slot, position));
        return position;
    }

    internal WindowPosition? MoveWindow(int slot, bool recover, nint stationWindow) {
        // Recovery resets the saved coordinates even if the client has already exited.
        if (recover) SaveSettings(Settings.WithPosition(slot, default));
        if (monitor.GetRunningClient(slot)?.GameProcessId is not int pid) return null;

        var window = FindGameWindow(pid);
        var position = recover ? ReadPosition(stationWindow, "앱 창의 위치를 읽을 수 없습니다.") : Settings.GetPosition(slot);
        if (!GameWindow.TryRequestMove(window, position.X, position.Y, out int error))
            throw new Win32Exception(error, "게임 창을 이동할 수 없습니다.");
        return position;
    }

    private static nint FindGameWindow(int? pid) =>
        pid is int id && GameWindow.TryGetTopLevelWindow(id, out nint window)
            ? window : throw new InvalidOperationException("게임 창을 찾을 수 없습니다. 해당 클라이언트 창을 화면에 표시해 주세요.");

    private static WindowPosition ReadPosition(nint window, string message) =>
        GameWindow.TryGetPosition(window, out var position, out int error)
            ? position : throw new Win32Exception(error, message);

    // Process attachment can run on a worker. Only station launches request automatic placement.
    private void OnStationClientStarted(Client client) {
        if (client.GameProcessId is not int pid || lifetime.IsCancellationRequested) return;
        try {
            ui.Post(state => {
                if (!lifetime.IsCancellationRequested)
                    _ = MoveOnLaunchAsync(client, pid, lifetime.Token);
            }, null);
        } catch (InvalidOperationException) when (lifetime.IsCancellationRequested) {
            // The form closed while the process was being attached.
        }
    }

    private async Task MoveOnLaunchAsync(Client client, int pid, CancellationToken token) {
        try {
            int? error = await GameWindowPlacement.MoveOnLaunchAsync(pid, client.ClientIndex,
                IsCurrentLaunch, () => Settings, token);
            if (error is int code) throw new Win32Exception(code);
        } catch (OperationCanceledException) when (token.IsCancellationRequested) {
        } catch (Exception ex) {
            Logger.Log($"GameWindowPlacement.MoveOnLaunch (slot {client.ClientIndex + 1}, PID {pid})", ex);
        }

        bool IsCurrentLaunch() {
            var current = monitor.GetRunningClient(client.ClientIndex);
            return current?.GameProcessId == pid && current.StartedAt == client.StartedAt;
        }
    }

    public void Dispose() {
        if (lifetime.IsCancellationRequested) return;
        monitor.StationClientStarted -= OnStationClientStarted;
        lifetime.Cancel();
        lifetime.Dispose();
    }
}
