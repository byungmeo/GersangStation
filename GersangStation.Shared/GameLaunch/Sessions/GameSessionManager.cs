using System.Diagnostics;
using static GersangStation.Shared.GameLaunch.GameProcesses;

namespace GersangStation.Shared.GameLaunch;

public sealed partial class GameSessionManager<TServer> : IDisposable
{
    private readonly object _syncRoot = new();
    private readonly CancellationTokenSource _disposeCts = new();
    // 세션은 시작한 서버 정보를 유지해야 하므로 서버+클라번호로 저장하되,
    // 실행 버튼 잠금 정책은 clientIndex 기준으로 서버와 무관하게 적용합니다.
    private readonly Dictionary<GameClientSlot<TServer>, LaunchSession> _sessionsBySlot = [];
    // 취소 후에도 이미 호출한 외부 런처는 종료시키지 않습니다. 실제 개수/계정 집계만 유지합니다.
    private readonly List<LaunchSession> _detachedSessions = [];
    private readonly Dictionary<GameClientSlot<TServer>, DateTimeOffset> _retryCooldownUntilBySlot = [];
    private int _sessionsVersion;
    public int Version => Volatile.Read(ref _sessionsVersion);
    public event Action? Changed;
    public event Action<GameClientActivitySnapshot<TServer>>? StationClientStarted;

    private static bool SameAccount(string left, string? right) =>
        string.Equals(left, right?.Trim(), StringComparison.OrdinalIgnoreCase);

    public GameLaunchFailure CheckLaunch(int index, string? account)
    {
        lock (_syncRoot) return CheckLaunchUnsafe(index, account);
    }

    public readonly record struct SessionDiagnostic(TServer Server, int ClientIndex, GameClientState State,
        int? GameProcessId, bool Detached);

    public SessionDiagnostic[] CaptureSessions()
    {
        lock (_syncRoot)
            return AllSessionsUnsafe().Select(s => new SessionDiagnostic(s.Slot.Server, s.Slot.ClientIndex,
                s.State, s.GameProcessId, s.Detached)).ToArray();
    }

    // Capture the sessions that caused the rejection before the monitor can remove them.
    public GameLaunchFailure CheckLaunch(int index, string? account, out SessionDiagnostic[] limitSessions)
    {
        lock (_syncRoot)
        {
            var failure = CheckLaunchUnsafe(index, account);
            limitSessions = failure == GameLaunchFailure.SessionLimit ? CaptureSessions() : [];
            return failure;
        }
    }

    private GameLaunchFailure CheckLaunchUnsafe(int index, string? account, LaunchSession? replacing = null)
    {
        if (index < 0 || index >= MaxConcurrentGames ||
            GetSessionByClientIndexUnsafe(index, replacing?.Slot) != null)
            return GameLaunchFailure.SlotOccupied;
        if (AllSessionsUnsafe().Any(s => s != replacing && s.State == GameClientState.Starting))
            return GameLaunchFailure.LaunchInProgress;
        if (replacing == null && _sessionsBySlot.Count + _detachedSessions.Count >= MaxConcurrentGames)
            return GameLaunchFailure.SessionLimit;
        if (!string.IsNullOrWhiteSpace(account) && AllSessionsUnsafe().Any(s =>
            s != replacing && SameAccount(s.AccountId, account)))
            return GameLaunchFailure.AccountAlreadyRunning;
        return GameLaunchFailure.None;
    }

    public GameClientActivitySnapshot<TServer>? GetRunningClient(int clientIndex)
    {
        lock (_syncRoot)
            return GetSessionByClientIndexUnsafe(clientIndex) is { State: GameClientState.Running } session
                ? ToSnapshot(session) : null;
    }

    /// <summary>
    /// 실제 슬롯을 점유한 게임만 창 제어 대상으로 제공합니다. 취소 후 분리된 세션은 집계에만 포함합니다.
    /// </summary>
    public IReadOnlyList<GameClientActivitySnapshot<TServer>> WindowClients
    {
        get
        {
            lock (_syncRoot)
            {
                return _sessionsBySlot.Values
                    .Where(session => session.State == GameClientState.Running && session.GameProcessId.HasValue)
                    .OrderBy(session => session.Slot.ClientIndex)
                    .Select(ToSnapshot)
                    .ToArray();
            }
        }
    }

    public IReadOnlyList<GameClientActivitySnapshot<TServer>> ActiveClients
    {
        get
        {
            lock (_syncRoot)
            {
                return AllSessionsUnsafe()
                    .OrderBy(session => session.Slot.Server)
                    .ThenBy(session => session.Slot.ClientIndex)
                    .Select(ToSnapshot)
                    .ToArray();
            }
        }
    }

    public int ActiveClientCount
    {
        get
        {
            lock (_syncRoot)
            {
                return _sessionsBySlot.Count + _detachedSessions.Count;
            }
        }
    }

    public int RunningClientCount
    {
        get
        {
            lock (_syncRoot)
            {
                return AllSessionsUnsafe().Count(session => session.State == GameClientState.Running);
            }
        }
    }

    /// <summary>
    /// 서버와 무관하게 해당 계정이 이미 어떤 클라이언트에서 사용 중인지 확인합니다.
    /// </summary>
    public bool IsAccountActive(string? accountId)
    {
        if (string.IsNullOrWhiteSpace(accountId))
            return false;

        lock (_syncRoot)
        {
            return AllSessionsUnsafe().Any(session => SameAccount(session.AccountId, accountId));
        }
    }

    /// <summary>
    /// 특정 실행 버튼 번호의 상태를 계산합니다.
    /// 같은 번호의 버튼은 서버가 달라도 하나의 전역 슬롯처럼 잠금 상태를 공유합니다.
    /// </summary>
    public GameClientState GetClientState(TServer server, int clientIndex)
    {
        GameClientSlot<TServer> slot = new(server, clientIndex);

        lock (_syncRoot)
        {
            if (_sessionsBySlot.TryGetValue(slot, out LaunchSession? slotSession))
                return slotSession.State;

            LaunchSession? sharedButtonSession = GetSessionByClientIndexUnsafe(clientIndex, slot);
            if (sharedButtonSession is not null)
                return sharedButtonSession.State;

            if (_retryCooldownUntilBySlot.TryGetValue(slot, out DateTimeOffset retryCooldownUntil))
            {
                if (retryCooldownUntil > DateTimeOffset.Now)
                    return GameClientState.RetryCooldown;

                _retryCooldownUntilBySlot.Remove(slot);
            }

        }

        return GameClientState.Available;
    }

    /// <summary>
    /// 지정 슬롯의 재시도 제한 남은 시간을 반환합니다.
    /// </summary>
    public TimeSpan? GetRetryCooldownRemaining(TServer server, int clientIndex)
    {
        GameClientSlot<TServer> slot = new(server, clientIndex);

        lock (_syncRoot)
        {
            if (!_retryCooldownUntilBySlot.TryGetValue(slot, out DateTimeOffset retryCooldownUntil))
                return null;

            TimeSpan remaining = retryCooldownUntil - DateTimeOffset.Now;
            if (remaining > TimeSpan.Zero)
                return remaining;

            _retryCooldownUntilBySlot.Remove(slot);
        }

        NotifySessionsChanged();
        return null;
    }

    /// <summary>
    /// 인증 실패 등으로 잠시 재시도를 막아야 할 때 슬롯별 쿨다운을 시작합니다.
    /// </summary>
    public void StartRetryCooldown(TServer server, int clientIndex, TimeSpan duration, string reason)
    {
        if (clientIndex < 0 || clientIndex >= MaxConcurrentGames || duration <= TimeSpan.Zero)
            return;

        GameClientSlot<TServer> slot = new(server, clientIndex);
        DateTimeOffset cooldownUntil = DateTimeOffset.Now.Add(duration);

        lock (_syncRoot)
        {
            _retryCooldownUntilBySlot[slot] = cooldownUntil;
        }

        Debug.WriteLine(
            $"[GameSessionManager] 재시도 쿨다운 시작. server:{server}, clientIndex:{clientIndex}, until:{cooldownUntil:O}, reason:{reason}");
        NotifySessionsChanged();
    }

    /// <summary>
    /// 실제 실행 전 단계에서 버튼 번호를 선점해 즉시 "켜는 중" 상태로 전환합니다.
    /// 같은 번호의 버튼은 서버가 달라도 동시에 사용할 수 없습니다.
    /// </summary>
    public bool TryBeginStart(TServer server, int clientIndex, string clientInstallPath, string? accountId,
        GameLaunchAttempt<TServer>? attempt = null, bool awaitingAccount = false)
    {
        if (clientIndex < 0 || clientIndex >= MaxConcurrentGames)
            return false;

        string normalizedAccountId = accountId?.Trim() ?? string.Empty;
        if (normalizedAccountId.Length == 0 && (!awaitingAccount || attempt is null))
            return false;

        GameClientSlot<TServer> slot = new(server, clientIndex);
        LaunchSession? replacedSession = null;

        lock (_syncRoot)
        {
            if (_disposeCts.IsCancellationRequested) return false;
            if (attempt is not null && !attempt.IsPending) return false;
            if (_sessionsBySlot.TryGetValue(slot, out LaunchSession? existingSlotSession))
            {
                if (existingSlotSession.State == GameClientState.Running)
                    return false;

                if (existingSlotSession.State == GameClientState.Starting &&
                    ReferenceEquals(existingSlotSession.Attempt, attempt) &&
                    existingSlotSession.AccountId.Equals(normalizedAccountId, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(existingSlotSession.InstallPath, clientInstallPath, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                // 새로운 시도는 기존 준비 세션을 덮어쓰지 않습니다.
                if (existingSlotSession.Attempt is not null || attempt is not null) return false;
                replacedSession = existingSlotSession;
            }

            // Repeat the pre-login check under the reservation lock.
            if (CheckLaunchUnsafe(clientIndex, normalizedAccountId, replacedSession) != GameLaunchFailure.None ||
                (_retryCooldownUntilBySlot.TryGetValue(slot, out var until) && until > DateTimeOffset.Now))
                return false;

            _sessionsBySlot[slot] = new LaunchSession(
                slot,
                normalizedAccountId,
                clientInstallPath,
                CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token), attempt);
        }

        if (attempt is not null && !attempt.MarkStarting())
        {
            CancelStart(server, clientIndex, "예약 중 실행 시도 종료", attempt);
            return false;
        }
        CancelSession(replacedSession);
        NotifySessionsChanged();
        return true;
    }

    /// <summary>
    /// 아직 Gersang.exe가 붙지 않은 "켜는 중" 세션을 취소합니다.
    /// </summary>
    public void CancelStart(TServer server, int clientIndex, string reason, GameLaunchAttempt<TServer>? attempt = null)
    {
        GameClientSlot<TServer> slot = new(server, clientIndex);
        LaunchSession? removedSession = null;

        lock (_syncRoot)
        {
            if (_sessionsBySlot.TryGetValue(slot, out LaunchSession? session) &&
                session.State == GameClientState.Starting &&
                (attempt is null || ReferenceEquals(session.Attempt, attempt)))
            {
                removedSession = session;
                _sessionsBySlot.Remove(slot);
                if (session.LauncherStarting || session.LauncherProcessId.HasValue)
                {
                    session.Detached = true;
                    _detachedSessions.Add(session);
                }
            }
        }

        if (removedSession is null)
            return;

        Debug.WriteLine(
            $"[GameSessionManager] 시작 준비 취소. server:{server}, clientIndex:{clientIndex}, account:{removedSession.AccountId}, reason:{reason}");
        removedSession.Attempt?.Fail(reason);
        if (!removedSession.Detached)
        {
            removedSession.Cancellation.Cancel();
            removedSession.Cancellation.Dispose();
        }
        NotifySessionsChanged();
    }

    // Some providers identify the account only after the browser completes authentication.
    public bool BindAccount(LaunchSession session, string account)
    {
        lock (_syncRoot)
        {
            if (string.IsNullOrWhiteSpace(account) || !ContainsSessionUnsafe(session) || session.Detached ||
                session.State != GameClientState.Starting || session.LauncherStarting ||
                AllSessionsUnsafe().Any(s => s != session && SameAccount(s.AccountId, account)))
                return false;
            session.AccountId = account.Trim();
            return true;
        }
    }

    public bool BeginHandoff(LaunchSession session, DateTimeOffset startedAt)
    {
        lock (_syncRoot)
        {
            if (!_sessionsBySlot.TryGetValue(session.Slot, out var current) || current != session ||
                session.State != GameClientState.Starting || session.LauncherStarting ||
                session.Attempt is { IsPending: false } || session.AccountId.Length == 0)
                return false;
            session.LauncherStarting = true;
            session.StartedAt = startedAt;
            return true;
        }
    }

    public void RefreshRetryCooldowns()
    {
        bool changed = false;
        DateTimeOffset now = DateTimeOffset.Now;

        lock (_syncRoot)
        {
            if (_retryCooldownUntilBySlot.Count == 0)
                return;

            foreach (GameClientSlot<TServer> slot in _retryCooldownUntilBySlot
                         .Where(pair => pair.Value <= now)
                         .Select(pair => pair.Key)
                         .ToArray())
            {
                _retryCooldownUntilBySlot.Remove(slot);
                changed = true;
            }
        }

        if (changed)
            NotifySessionsChanged();
    }

    public void RemoveSession(LaunchSession session, string reason)
    {
        bool removed = false;
        lock (_syncRoot)
        {
            if (_sessionsBySlot.TryGetValue(session.Slot, out LaunchSession? currentSession) &&
                ReferenceEquals(currentSession, session))
            {
                _sessionsBySlot.Remove(session.Slot);
                removed = true;
            }
            removed |= _detachedSessions.Remove(session);
        }

        if (!removed)
            return;

        if (session.State == GameClientState.Running) session.Attempt?.MarkExited();
        else session.Attempt?.Fail(reason);
        Debug.WriteLine(
            $"[GameSessionManager] 세션 제거. server:{session.Slot.Server}, clientIndex:{session.Slot.ClientIndex}, account:{session.AccountId}, reason:{reason}");
        session.Cancellation.Cancel();
        session.Cancellation.Dispose();
        NotifySessionsChanged();
    }

    private void CancelSession(LaunchSession? session)
    {
        if (session is null)
            return;

        session.Cancellation.Cancel();
        session.Cancellation.Dispose();
    }

    private bool IsProcessAlreadyTracked(int processId)
    {
        lock (_syncRoot)
        {
            return AllSessionsUnsafe().Any(session => session.GameProcessId == processId);
        }
    }

    private LaunchSession? GetSessionByClientIndexUnsafe(int clientIndex, GameClientSlot<TServer>? excludedSlot = null)
    {
        foreach (LaunchSession session in _sessionsBySlot.Values)
        {
            if (session.Slot.ClientIndex != clientIndex)
                continue;

            if (excludedSlot.HasValue && session.Slot == excludedSlot.Value)
                continue;

            return session;
        }

        return null;
    }

    private IEnumerable<LaunchSession> AllSessionsUnsafe() => _sessionsBySlot.Values.Concat(_detachedSessions);
    private bool ContainsSessionUnsafe(LaunchSession session)
        => (_sessionsBySlot.TryGetValue(session.Slot, out LaunchSession? current) && ReferenceEquals(current, session))
            || _detachedSessions.Contains(session);

    public LaunchSession? GetSession(GameClientSlot<TServer> slot, string accountId)
    {
        lock (_syncRoot)
        {
            if (_sessionsBySlot.TryGetValue(slot, out LaunchSession? session) &&
                session.AccountId.Equals(accountId, StringComparison.OrdinalIgnoreCase))
            {
                return session;
            }
        }

        return null;
    }

    private void NotifySessionsChanged()
    {
        Interlocked.Increment(ref _sessionsVersion);
        Changed?.Invoke();
    }

    private static GameClientActivitySnapshot<TServer> ToSnapshot(LaunchSession session)
        => new(
            session.Slot.Server,
            session.Slot.ClientIndex,
            session.AccountId,
            session.InstallPath,
            session.State,
            session.StartedAt,
            session.LauncherProcessId,
            session.GameProcessId);

    public void Dispose()
    {
        _disposeCts.Cancel();

        LaunchSession[] sessions;
        lock (_syncRoot)
        {
            sessions = AllSessionsUnsafe().ToArray();
            _sessionsBySlot.Clear();
            _detachedSessions.Clear();
            _retryCooldownUntilBySlot.Clear();
        }

        foreach (LaunchSession session in sessions)
        {
            if (session.State == GameClientState.Running) session.Attempt?.MarkExited();
            else session.Attempt?.Cancel("앱 종료");
            session.Cancellation.Cancel();
            session.Cancellation.Dispose();
        }
        _disposeCts.Dispose();
    }
}
