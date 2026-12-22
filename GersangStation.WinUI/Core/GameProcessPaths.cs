using System.Diagnostics;
using static GersangStation.Shared.GameLaunch.GameProcessPaths;

namespace Core;

public static class GameProcessPaths
{
    private static readonly string[] ProcessNames = ["Gersang", "Run", "Run2", "AutopatchUpdater"];

    public static HashSet<string> FindRunningInstallPaths(IEnumerable<string> installPaths)
    {
        string[] targets = installPaths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        HashSet<string> running = new(StringComparer.OrdinalIgnoreCase);
        if (targets.Length == 0)
            return running;

        foreach (string processName in ProcessNames)
        {
            Process[] processes = Process.GetProcessesByName(processName);
            if (processes.Length == 0)
                continue;

            try
            {
                var executablePaths = targets.Select(path =>
                    (Path: path, Executable: NormalizeExecutablePath(Path.Combine(path, processName + ".exe")))).ToArray();

                foreach (Process process in processes)
                {
                    string? executable = TryGetExecutablePath(process.Id);
                    if (executable is null)
                        continue;

                    foreach (var target in executablePaths)
                    {
                        if (string.Equals(target.Executable, executable, StringComparison.OrdinalIgnoreCase))
                            running.Add(target.Path);
                    }
                }
            }
            finally
            {
                foreach (Process process in processes)
                    process.Dispose();
            }
        }

        return running;
    }

}
