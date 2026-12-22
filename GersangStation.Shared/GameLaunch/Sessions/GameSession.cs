namespace GersangStation.Shared.GameLaunch;

public enum GameClientState
{
    Available,
    Starting,
    Running,
    RetryCooldown
}

public readonly record struct GameClientSlot<TServer>(TServer Server, int ClientIndex);

public sealed record GameClientActivitySnapshot<TServer>(
    TServer Server,
    int ClientIndex,
    string AccountId,
    string InstallPath,
    GameClientState State,
    DateTimeOffset StartedAt,
    int? LauncherProcessId,
    int? GameProcessId);

public sealed partial class GameSessionManager<TServer>
{
    public sealed class LaunchSession
    {
        internal LaunchSession(
            GameClientSlot<TServer> slot,
            string accountId,
            string installPath,
            CancellationTokenSource cancellation,
            GameLaunchAttempt<TServer>? attempt)
        {
            Slot = slot;
            AccountId = accountId;
            InstallPath = installPath;
            Cancellation = cancellation;
            Token = cancellation.Token;
            Attempt = attempt;
            State = GameClientState.Starting;
            StartedAt = DateTimeOffset.Now;
        }

        public GameClientSlot<TServer> Slot { get; }
        public string AccountId { get; internal set; }
        public string InstallPath { get; }
        internal CancellationTokenSource Cancellation { get; }
        public CancellationToken Token { get; }
        public GameLaunchAttempt<TServer>? Attempt { get; }
        public bool LauncherStarting { get; internal set; }
        public bool Detached { get; internal set; }
        public GameClientState State { get; internal set; }
        public DateTimeOffset StartedAt { get; internal set; }
        public int? LauncherProcessId { get; internal set; }
        public int? GameProcessId { get; internal set; }
    }
}
