using System.Diagnostics;
using static GersangStation.Shared.GameLaunch.GameProcessPaths;

namespace GersangStation.Shared.GameLaunch;

public enum GameLaunchBlock { None, PathAlreadyRunning, ProcessLimit }

public readonly record struct GameProcess(int Id, DateTimeOffset StartedAt, string? Path);

public static class GameProcesses
{
    public const int MaxConcurrentGames = 3;
    public static readonly TimeSpan MonitorInterval = TimeSpan.FromSeconds(1);
    private const string GameProcessName = "Gersang";
    private static readonly int CurrentWindowsSessionId = GetCurrentWindowsSessionId();

    private static int GetCurrentWindowsSessionId()
    {
        using var current = Process.GetCurrentProcess();
        return current.SessionId;
    }

    public static string? GetGameExecutablePath(string installPath) =>
        string.IsNullOrWhiteSpace(installPath) ? null : NormalizeExecutablePath(Path.Combine(installPath.Trim(), "Gersang.exe"));

    public static GameLaunchBlock CheckLaunchPath(string installPath, HashSet<int> processIds)
    {
        string? expectedPath = GetGameExecutablePath(installPath);
        if (expectedPath is null) return GameLaunchBlock.None;
        foreach (int pid in processIds)
            if (string.Equals(expectedPath, TryGetExecutablePath(pid), StringComparison.OrdinalIgnoreCase))
                return GameLaunchBlock.PathAlreadyRunning;
        return processIds.Count >= MaxConcurrentGames ? GameLaunchBlock.ProcessLimit : GameLaunchBlock.None;
    }

    public static void RegisterPath<T>(Dictionary<string, T?> paths, string installPath, T slot) where T : struct
    {
        string? path = GetGameExecutablePath(installPath);
        if (path != null && !paths.TryAdd(path, slot)) paths[path] = null;
    }

    // Slot numbers are global across all servers. Unknown external accounts never claim an ID.
    public static bool CanAssign<T>(IEnumerable<T> sessions, int index, int pid,
        Func<T, int> slot, Func<T, int?> processId) =>
        !sessions.Any(session => slot(session) == index || processId(session) == pid);

    public static IEnumerable<(T Slot, GameProcess Game)> External<T>(IEnumerable<int> ids,
        IReadOnlySet<int> tracked, IReadOnlyDictionary<string, T?> paths, CancellationToken token) where T : struct
    {
        foreach (int pid in ids.Order())
        {
            token.ThrowIfCancellationRequested();
            if (tracked.Contains(pid)) continue;
            string? path = TryGetExecutablePath(pid, out DateTimeOffset? started);
            if (path != null && started.HasValue && paths.TryGetValue(path, out var slot) && slot.HasValue)
                yield return (slot.Value, new(pid, started.Value, path));
        }
    }

    public static bool MatchesLaunch(GameProcess game, string? expected, DateTimeOffset requestedAt) =>
        game.StartedAt >= requestedAt.AddSeconds(-1) &&
        (expected == null || game.Path == null || string.Equals(game.Path, expected, StringComparison.OrdinalIgnoreCase));

    public static IEnumerable<GameProcess> NewGames(string installPath, DateTimeOffset requestedAt,
        IReadOnlySet<int> baseline, Func<int, bool> tracked)
    {
        string? expected = GetGameExecutablePath(installPath);
        var processes = Process.GetProcessesByName(GameProcessName);
        try
        {
            foreach (var process in processes)
            {
                if (baseline.Contains(process.Id) || tracked(process.Id) || !InCurrentSession(process)) continue;
                if (TryGetProcessStartTime(process) is not DateTimeOffset started) continue;
                var game = new GameProcess(process.Id, started, TryGetExecutablePath(process.Id));
                if (MatchesLaunch(game, expected, requestedAt)) yield return game;
            }
        }
        finally { foreach (var process in processes) process.Dispose(); }
    }

    private static bool InCurrentSession(Process process)
    {
        try { return process.SessionId == CurrentWindowsSessionId; }
        catch (InvalidOperationException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    public static HashSet<int> SnapshotCurrentGameProcessIds()
    {
        HashSet<int> processIds = [];
        Process[] processes = Process.GetProcessesByName(GameProcessName);
        foreach (Process process in processes)
        {
            using (process)
            {
                if (InCurrentSession(process))
                    processIds.Add(process.Id);
            }
        }

        return processIds;
    }

    public static bool IsProcessAlive(int processId, DateTimeOffset? expectedStartTime = null)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            return !process.HasExited && (expectedStartTime is null ||
                TryGetProcessStartTime(process) is not DateTimeOffset startedAt || startedAt == expectedStartTime);
        }
        catch
        {
            return false;
        }
    }

    public static DateTimeOffset? TryGetProcessStartTime(Process process)
    {
        try
        {
            return process.StartTime;
        }
        catch
        {
            return null;
        }
    }

}
