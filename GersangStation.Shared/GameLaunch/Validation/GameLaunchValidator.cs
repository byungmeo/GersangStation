using static GersangStation.Shared.GameLaunch.GameProcesses;

namespace GersangStation.Shared.GameLaunch;

public enum GameLaunchFailure
{
    None, Installation, AccountMissing, Credentials, Patch, PathAlreadyRunning,
    ProcessLimit, SlotOccupied, LaunchInProgress, SessionLimit, AccountAlreadyRunning
}

public static class GameLaunchValidator
{
    // WinUI checks managed paths before setup and manually configured paths after setup.
    public static async Task<GameLaunchFailure> ValidateAsync(
        bool manualPaths, Func<Task<bool>> installationReady,
        bool accountSelected, Func<bool> credentialsReady, Func<Task<bool>> patchReady,
        Func<Task<GameLaunchBlock>> checkPath, Func<GameLaunchFailure> checkSessions,
        CancellationToken token)
    {
        async Task<GameLaunchFailure> CheckPathAsync()
        {
            var block = await checkPath();
            token.ThrowIfCancellationRequested();
            return block switch
            {
                GameLaunchBlock.None => GameLaunchFailure.None,
                GameLaunchBlock.PathAlreadyRunning => GameLaunchFailure.PathAlreadyRunning,
                GameLaunchBlock.ProcessLimit => GameLaunchFailure.ProcessLimit,
                _ => throw new ArgumentOutOfRangeException(nameof(block))
            };
        }

        token.ThrowIfCancellationRequested();
        if (!manualPaths && await CheckPathAsync() is { } early && early != GameLaunchFailure.None)
            return early;
        if (!await installationReady()) return GameLaunchFailure.Installation;
        token.ThrowIfCancellationRequested();
        if (manualPaths && await CheckPathAsync() is { } manual && manual != GameLaunchFailure.None)
            return manual;
        if (!accountSelected) return GameLaunchFailure.AccountMissing;
        if (!credentialsReady()) return GameLaunchFailure.Credentials;
        token.ThrowIfCancellationRequested();
        if (!await patchReady()) return GameLaunchFailure.Patch;
        token.ThrowIfCancellationRequested();
        var result = await CheckPathAsync();
        return result == GameLaunchFailure.None ? checkSessions() : result;
    }

    public static bool RequiresPatch(int current, int latest) => current < latest;

    public static (HashSet<int> Baseline, GameLaunchBlock Block) InspectProcesses(string path)
    {
        var ids = SnapshotCurrentGameProcessIds();
        return (ids, CheckLaunchPath(path, ids));
    }

    public static int? FindDuplicateInstallSlot(IReadOnlyList<string> installPaths, int clientIndex)
    {
        // Run.exe is present in every valid installation. Its final path also resolves directory aliases.
        static string? GetLauncherPath(string path) => string.IsNullOrWhiteSpace(path)
            ? null : GameProcessPaths.NormalizeExecutablePath(Path.Combine(path.Trim(), "Run.exe"));

        string? launcherPath = GetLauncherPath(installPaths[clientIndex]);
        if (launcherPath is null)
            return null;

        for (int index = 0; index < installPaths.Count; index++)
        {
            if (index != clientIndex && string.Equals(launcherPath, GetLauncherPath(installPaths[index]), StringComparison.OrdinalIgnoreCase))
                return index;
        }

        return null;
    }
}
