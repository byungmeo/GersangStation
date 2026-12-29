using System.Diagnostics;
using static GersangStation.Shared.GameLaunch.GameProcesses;

namespace GersangStation.Shared.GameLaunch;

public sealed partial class GameSessionManager<TServer>
{
    private DiscoveryCheckpoint? _exhaustedDiscovery;
    private sealed record DiscoveryCheckpoint(HashSet<int> ProcessIds, int PathsVersion, int SessionsVersion);

    /// <summary>
    /// 설치 경로와 시작 시각을 기준으로 현재 세션에 해당하는 Gersang.exe를 연결합니다.
    /// </summary>
    public bool TryAttachGameProcess(LaunchSession session, HashSet<int> existingGameProcessIds)
    {
        if (session.State != GameClientState.Starting)
            return false;

        foreach (var game in NewGames(session.InstallPath, session.StartedAt, existingGameProcessIds, IsProcessAlreadyTracked))
        {
            if (!PromoteSessionToRunning(session, game.Id, game.StartedAt)) continue;
            existingGameProcessIds.Add(game.Id);
            Debug.WriteLine($"[GameSessionManager] Gersang.exe 추적 시작. server:{session.Slot.Server}, clientIndex:{session.Slot.ClientIndex}, pid:{game.Id}, account:{session.AccountId}, path:{session.InstallPath}");
            return true;
        }
        return false;
    }

    public bool PromoteSessionToRunning(LaunchSession session, int processId, DateTimeOffset processStartedAt)
    {
        GameClientActivitySnapshot<TServer>? startedClient;
        lock (_syncRoot)
        {
            if (!ContainsSessionUnsafe(session) || session.State != GameClientState.Starting
                || AllSessionsUnsafe().Any(candidate => candidate.GameProcessId == processId))
            {
                return false;
            }

            if (!session.Detached && session.Attempt is not null && !session.Attempt.MarkRunning())
            {
                _sessionsBySlot.Remove(session.Slot);
                session.Detached = true;
                _detachedSessions.Add(session);
            }
            session.State = GameClientState.Running;
            session.GameProcessId = processId;
            session.StartedAt = processStartedAt;
            startedClient = session.Detached ? null : ToSnapshot(session);
        }

        NotifySessionsChanged();
        if (startedClient is not null)
            StationClientStarted?.Invoke(startedClient);
        return true;
    }

    /// <summary>
    /// 실행 중 세션의 종료 여부를 반영해 상태를 최신화합니다.
    /// </summary>
    public void RefreshSessions()
    {
        LaunchSession[] sessions;
        lock (_syncRoot)
        {
            sessions = AllSessionsUnsafe().ToArray();
        }

        foreach (LaunchSession session in sessions)
        {
            if (session.LauncherProcessId.HasValue && !IsProcessAlive(session.LauncherProcessId.Value))
                ClearLauncherProcess(session);

            if (session.State != GameClientState.Running || !session.GameProcessId.HasValue)
                continue;

            if (IsProcessAlive(session.GameProcessId.Value, session.StartedAt, session.InstallPath))
                continue;

            RemoveSession(session, "Gersang.exe 종료 감지");
        }
    }

    public void UpdateSessionAfterLauncherStart(LaunchSession session, DateTimeOffset startedAt, int launcherProcessId)
    {
        lock (_syncRoot)
        {
            if (!ContainsSessionUnsafe(session))
            {
                return;
            }

            session.StartedAt = startedAt;
            session.LauncherProcessId = launcherProcessId;
        }

        NotifySessionsChanged();
    }

    public void ClearLauncherProcess(LaunchSession session)
    {
        bool changed = false;
        lock (_syncRoot)
        {
            if (!ContainsSessionUnsafe(session) || session.LauncherProcessId is null)
            {
                return;
            }

            session.LauncherProcessId = null;
            changed = true;
        }

        if (changed)
            NotifySessionsChanged();
    }

    // Called by a single monitor. Hosts supply versioned, immutable path maps.
    public async Task<int?> DiscoverExternalGamesAsync(Func<int> pathsVersionNow,
        Func<int, Task<IReadOnlyDictionary<string, GameClientSlot<TServer>?>?>> loadPaths, CancellationToken cancellationToken)
    {
        HashSet<int> trackedIds;
        int sessionsVersion;
        lock (_syncRoot)
        {
            if (_sessionsBySlot.Count + _detachedSessions.Count >= MaxConcurrentGames)
                return null;
            trackedIds = AllSessionsUnsafe().Where(session => session.GameProcessId.HasValue)
                .Select(session => session.GameProcessId!.Value).ToHashSet();
            sessionsVersion = Volatile.Read(ref _sessionsVersion);
        }

        // With three or more games and no free match, check only for changes that can reopen discovery.
        HashSet<int> processIds = SnapshotCurrentGameProcessIds();
        int pathsVersion = pathsVersionNow();
        if (_exhaustedDiscovery is { } checkpoint && checkpoint.SessionsVersion == sessionsVersion &&
            checkpoint.PathsVersion == pathsVersion && checkpoint.ProcessIds.SetEquals(processIds))
        {
            return processIds.Count;
        }

        _exhaustedDiscovery = null;
        if (processIds.IsSubsetOf(trackedIds)) return processIds.Count;
        var paths = await loadPaths(pathsVersion).ConfigureAwait(false);
        if (paths is null) return processIds.Count;

        bool added = false;
        foreach (var (slot, game) in External(processIds, trackedIds, paths, cancellationToken))
        {
            int pid = game.Id;
            lock (_syncRoot)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_disposeCts.IsCancellationRequested || pathsVersionNow() != pathsVersion || Version != sessionsVersion ||
                    _sessionsBySlot.Count + _detachedSessions.Count >= MaxConcurrentGames)
                {
                    break;
                }

                if (!CanAssign(AllSessionsUnsafe(), slot.ClientIndex, pid,
                    session => session.Slot.ClientIndex, session => session.GameProcessId))
                {
                    continue;
                }

                _sessionsBySlot.Add(slot, new LaunchSession(slot, string.Empty, Path.GetDirectoryName(game.Path)!,
                    CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token), attempt: null)
                {
                    State = GameClientState.Running,
                    GameProcessId = pid,
                    StartedAt = game.StartedAt
                });
                added = true;
            }
        }

        if (added)
            NotifySessionsChanged();
        else if (processIds.Count >= MaxConcurrentGames)
            _exhaustedDiscovery = new(processIds, pathsVersion, sessionsVersion);
        return processIds.Count;
    }
}
