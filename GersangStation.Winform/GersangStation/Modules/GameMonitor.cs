global using GameSession = GersangStation.Shared.GameLaunch.GameSessionManager<GersangStation.Form1.Server>.LaunchSession;
using GameClientActivitySnapshot = GersangStation.Shared.GameLaunch.GameClientActivitySnapshot<GersangStation.Form1.Server>;
using ClientSlot = GersangStation.Shared.GameLaunch.GameClientSlot<GersangStation.Form1.Server>;
using GersangStation.Shared.GameLaunch;
using GersangStation.Shared.GersangWebsite.Authentication;
using static GersangStation.Shared.GameLaunch.GameProcesses;
using Server = GersangStation.Form1.Server;

namespace GersangStation.Modules;

internal sealed class GameMonitor {
    private readonly GameSessionManager<Server> sessions = new();
    private Dictionary<string, ClientSlot?> paths = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationToken lifetime;
    private readonly Func<bool> tryRefreshButtons;
    private int? renderedVersion;
    private int generation;
    private bool discovering;

    internal GameMonitor(CancellationToken lifetime, Func<bool> tryRefreshButtons) {
        this.lifetime = lifetime;
        this.tryRefreshButtons = tryRefreshButtons;
    }

    // Session events can originate on the discovery worker. UI consumers must dispatch to the form.
    internal event Action? Changed {
        add => sessions.Changed += value;
        remove => sessions.Changed -= value;
    }

    internal event Action<GameClientActivitySnapshot>? StationClientStarted {
        add => sessions.StationClientStarted += value;
        remove => sessions.StationClientStarted -= value;
    }

    internal IReadOnlyList<GameClientActivitySnapshot> ActiveClients => sessions.ActiveClients;
    internal IReadOnlyList<GameClientActivitySnapshot> WindowClients => sessions.WindowClients;

    // Shared snapshots and window services use zero-based indices. Form buttons use numbers 1–3.
    internal GameClientActivitySnapshot? GetRunningClient(int clientIndex) => sessions.GetRunningClient(clientIndex);
    internal bool IsRunning(int number) => GetRunningClient(number - 1) != null;
    internal GameLaunchFailure CheckLaunch(Server server, int number, string? id, HashSet<int> baseline) {
        var result = sessions.CheckLaunch(number - 1, LoginIdComparer.NormalizeForComparison(id), out var snapshot);
        if (result == GameLaunchFailure.SessionLimit)
            LaunchDiagnostics.LogLimit(result, "AfterPatch", server, number, baseline, snapshot);
        return result;
    }

    internal static string PathKey(Server server) => server switch {
        Server.Main => "client_path_", Server.Test => "client_path_test_", _ => "client_path_rnd_"
    };

    internal void LoadPaths() {
        var next = new Dictionary<string, ClientSlot?>(StringComparer.OrdinalIgnoreCase);
        foreach (Server server in Enum.GetValues<Server>())
            for (int i = 1; i <= MaxConcurrentGames; i++)
                RegisterPath(next, ConfigManager.GetConfig(PathKey(server) + i), new ClientSlot(server, i - 1));
        paths = next;
        Interlocked.Increment(ref generation);
    }

    internal async Task MonitorAsync() {
        using var timer = new PeriodicTimer(MonitorInterval);
        try {
            do {
                try { await RefreshAsync(); }
                catch (Exception ex) when (!lifetime.IsCancellationRequested) {
                    Logger.Warn(LogArea.GameMonitor, $"게임 실행 상태 갱신 실패 ({ex.GetType().Name})");
                }
            } while (await timer.WaitForNextTickAsync(lifetime));
        } catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        finally { sessions.Dispose(); }
    }

    internal void RefreshButtons() {
        // A skipped or failed render must be retried even if the sessions no longer change.
        int version = sessions.Version;
        renderedVersion = null;
        if (tryRefreshButtons()) renderedVersion = version;
    }

    private async Task RefreshAsync() {
        var configured = paths;
        int version = generation;
        try {
            await Task.Run(async () => {
                sessions.RefreshSessions();
                await sessions.DiscoverExternalGamesAsync(() => Volatile.Read(ref generation),
                    requested => Task.FromResult<IReadOnlyDictionary<string, ClientSlot?>?>(
                        requested == version ? configured : null), lifetime);
            }, lifetime);
        } finally {
            if (!lifetime.IsCancellationRequested && renderedVersion != sessions.Version) RefreshButtons();
        }
    }

    internal GameSession Reserve(Server server, int number, string? account, string path) {
        var attempt = new GameLaunchAttempt<Server>(server, number - 1, LoginIdComparer.NormalizeForComparison(account), path);
        if (discovering || !sessions.TryBeginStart(server, attempt.ClientIndex, path, attempt.AccountId,
            attempt, awaitingAccount: account == null))
            throw new InvalidOperationException("이미 실행 중인 클라이언트 또는 계정입니다.");
        return sessions.GetSession(new(server, attempt.ClientIndex), attempt.AccountId)
            ?? throw new InvalidOperationException("게임 실행 예약이 만료되었습니다.");
    }

    internal bool BindAccount(GameSession session, string member) => sessions.BindAccount(session, LoginIdComparer.NormalizeForComparison(member));

    internal void Release(GameSession session, bool canceled) {
        if (canceled) session.Attempt!.Cancel();
        sessions.CancelStart(session.Slot.Server, session.Slot.ClientIndex, "실행 준비 종료", session.Attempt);
    }

    internal Task<(HashSet<int> Baseline, GameLaunchBlock Block)> InspectAsync(
        Server server, int number, string path, string stage, CancellationToken token) =>
        Task.Run(() => {
            var result = GameLaunchValidator.InspectProcesses(path);
            if (result.Block == GameLaunchBlock.ProcessLimit)
                LaunchDiagnostics.LogLimit(GameLaunchFailure.ProcessLimit, stage, server, number,
                    result.Baseline, sessions.CaptureSessions());
            return result;
        }, token);

    internal async Task<HashSet<int>> CheckPathAsync(GameSession session, string stage, CancellationToken token) {
        var result = await InspectAsync(session.Slot.Server, session.Slot.ClientIndex + 1, session.InstallPath, stage, token);
        token.ThrowIfCancellationRequested();
        if (result.Block == GameLaunchBlock.PathAlreadyRunning)
            throw new InvalidOperationException("해당 경로의 거상이 이미 실행 중입니다.");
        if (result.Block == GameLaunchBlock.ProcessLimit)
            throw new InvalidOperationException("거상은 최대 3개까지 실행할 수 있습니다.");
        return result.Baseline;
    }

    // A WebView script callback can outlive the game launch. Only process attachment proves success.
    internal async Task DiscoverAsync(GameSession session, DateTimeOffset started, HashSet<int> baseline,
        Task dispatch, CancellationToken attempt) {
        // Observe late script errors without retaining the form or modifying a subsequent request.
        _ = dispatch.ContinueWith(static task => { _ = task.Exception; }, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        if (!sessions.BeginHandoff(session, started)) throw new OperationCanceledException();
        discovering = true;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(lifetime, attempt);
        using var registration = attempt.Register(() => Release(session, true));
        try {
            while (true) {
                stop.Token.ThrowIfCancellationRequested();
                if (await Task.Run(() => sessions.TryAttachGameProcess(session, baseline), stop.Token)) {
                    Logger.Info(LogArea.GameLaunch, $"{session.Slot.ClientIndex + 1}클라 실행 확인 (PID={session.GameProcessId})");
                    return;
                }
                if (dispatch.IsCompleted) await dispatch;
                await Task.Delay(MonitorInterval, stop.Token);
            }
        } finally {
            // Stop looking on cancellation. A game appearing later is handled by ordinary external discovery.
            if (session.State == GameClientState.Starting)
                sessions.RemoveSession(session, "게임 실행 확인 종료");
            discovering = false;
            if (!lifetime.IsCancellationRequested) RefreshButtons();
        }
    }
}
