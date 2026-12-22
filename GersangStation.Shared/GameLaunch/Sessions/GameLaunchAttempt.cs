namespace GersangStation.Shared.GameLaunch;

public enum GameLaunchPhase { Preparing, Starting, Running, Failed, Canceled, Exited }

/// <summary>한 번의 실행 요청. 선택값과 취소 수명은 페이지/프리셋 변경과 무관합니다.</summary>
public class GameLaunchAttempt<TServer>
{
    private static long _nextId;
    private readonly object _gate = new();
    private readonly CancellationTokenSource _cancellation = new();
    private GameLaunchPhase _phase = GameLaunchPhase.Preparing;

    public GameLaunchAttempt(TServer server, int clientIndex, string accountId, string installPath)
    {
        Id = Interlocked.Increment(ref _nextId);
        Server = server;
        ClientIndex = clientIndex;
        AccountId = accountId.Trim();
        InstallPath = installPath;
        Token = _cancellation.Token;
    }

    public long Id { get; }
    public TServer Server { get; }
    public int ClientIndex { get; }
    public string AccountId { get; }
    public string InstallPath { get; }
    public CancellationToken Token { get; }
    public GameLaunchPhase Phase { get { lock (_gate) return _phase; } }
    public bool IsPending => Phase is GameLaunchPhase.Preparing or GameLaunchPhase.Starting;
    public string? Reason { get; private set; }
    public event EventHandler? Changed;

    internal bool MarkStarting() => Transition(GameLaunchPhase.Starting, null);
    internal bool MarkRunning() => Transition(GameLaunchPhase.Running, null);
    public bool Fail(string reason) => Transition(GameLaunchPhase.Failed, reason);
    public bool Cancel(string reason = "사용자 취소") => Transition(GameLaunchPhase.Canceled, reason);
    internal bool MarkExited() => Transition(GameLaunchPhase.Exited, "게임 종료");

    private bool Transition(GameLaunchPhase phase, string? reason)
    {
        lock (_gate)
        {
            bool permitted = phase switch
            {
                GameLaunchPhase.Starting => _phase == GameLaunchPhase.Preparing,
                GameLaunchPhase.Running => _phase == GameLaunchPhase.Starting,
                GameLaunchPhase.Exited => _phase == GameLaunchPhase.Running,
                _ => _phase is GameLaunchPhase.Preparing or GameLaunchPhase.Starting
            };
            if (!permitted) return false;
            _phase = phase;
            Reason = reason;
        }

        // 상태를 먼저 공개합니다. 취소 콜백의 정리가 끝나기 전에도 버튼은 기본 상태입니다.
        try { Changed?.Invoke(this, EventArgs.Empty); }
        finally
        {
            if (phase is GameLaunchPhase.Failed or GameLaunchPhase.Canceled or GameLaunchPhase.Exited)
            {
                try { _cancellation.Cancel(); }
                finally { _cancellation.Dispose(); }
            }
        }
        return true;
    }
}
