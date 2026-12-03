using Core;
using Core.Models;
using Microsoft.Win32.SafeHandles;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GersangStation.Services;

internal enum GameLaunchBlock
{
    None,
    PathAlreadyRunning,
    ProcessLimit
}

public sealed partial class GameStarter
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private static readonly int CurrentWindowsSessionId = GetCurrentWindowsSessionId();
    private Dictionary<string, GameClientSlot?> _configuredGamePaths = new(StringComparer.OrdinalIgnoreCase);
    private int _configuredPathsVersion = -1;
    private int _sessionsVersion;
    private DiscoveryCheckpoint? _exhaustedDiscovery;

    internal GameClientActivitySnapshot? GetRunningClient(int clientIndex)
    {
        lock (_syncRoot)
            return GetSessionByClientIndexUnsafe(clientIndex) is { State: GameClientState.Running } session
                ? ToSnapshot(session) : null;
    }

    internal bool IsSlotRunning(int clientIndex) => GetRunningClient(clientIndex) is not null;

    internal static GameLaunchBlock CheckLaunchPath(string installPath)
        => CheckLaunchPath(installPath, SnapshotCurrentGameProcessIds());

    private static GameLaunchBlock CheckLaunchPath(string installPath, HashSet<int> processIds)
    {
        string? expectedPath = GetGameExecutablePath(installPath);
        if (expectedPath is null)
            return GameLaunchBlock.None;

        foreach (int pid in processIds)
        {
            string? path = TryGetExecutablePath(pid);
            if (string.Equals(expectedPath, path, StringComparison.OrdinalIgnoreCase))
                return GameLaunchBlock.PathAlreadyRunning;
        }

        return processIds.Count >= MaxConcurrentGames ? GameLaunchBlock.ProcessLimit : GameLaunchBlock.None;
    }

    private async Task DiscoverExternalGamesAsync(CancellationToken cancellationToken)
    {
        HashSet<int> trackedIds;
        int sessionsVersion;
        lock (_syncRoot)
        {
            if (_sessionsBySlot.Count + _detachedSessions.Count >= MaxConcurrentGames)
                return;
            trackedIds = AllSessionsUnsafe().Where(session => session.GameProcessId.HasValue)
                .Select(session => session.GameProcessId!.Value).ToHashSet();
            sessionsVersion = Volatile.Read(ref _sessionsVersion);
        }

        // With three or more games and no free match, check only for changes that can reopen discovery.
        HashSet<int> processIds = SnapshotCurrentGameProcessIds();
        int pathsVersion = AppDataManager.ServerInstallPathsVersion;
        if (_exhaustedDiscovery is { } checkpoint && checkpoint.SessionsVersion == sessionsVersion &&
            checkpoint.PathsVersion == pathsVersion && checkpoint.ProcessIds.SetEquals(processIds))
        {
            return;
        }

        _exhaustedDiscovery = null;
        if (processIds.IsSubsetOf(trackedIds) || !await LoadConfiguredGamePathsAsync(pathsVersion).ConfigureAwait(false))
            return;

        bool added = false;
        foreach (int pid in processIds.Order())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (trackedIds.Contains(pid))
                continue;

            string? path = TryGetExecutablePath(pid, out DateTimeOffset? processStartTime);
            if (path is null || !_configuredGamePaths.TryGetValue(path, out GameClientSlot? match) ||
                match is not GameClientSlot slot || processStartTime is not DateTimeOffset startedAt)
            {
                continue;
            }

            lock (_syncRoot)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (AppDataManager.ServerInstallPathsVersion != pathsVersion ||
                    _sessionsBySlot.Count + _detachedSessions.Count >= MaxConcurrentGames)
                {
                    break;
                }

                if (AllSessionsUnsafe().Any(session => session.GameProcessId == pid ||
                    session.Slot.ClientIndex == slot.ClientIndex))
                {
                    continue;
                }

                _sessionsBySlot.Add(slot, new LaunchSession(slot, string.Empty, Path.GetDirectoryName(path)!,
                    CancellationTokenSource.CreateLinkedTokenSource(cancellationToken), attempt: null)
                {
                    State = GameClientState.Running,
                    GameProcessId = pid,
                    StartedAt = startedAt
                });
                added = true;
            }
        }

        if (added)
            NotifySessionsChanged();
        else if (processIds.Count >= MaxConcurrentGames)
            _exhaustedDiscovery = new(processIds, pathsVersion, sessionsVersion);
    }

    private async Task<bool> LoadConfiguredGamePathsAsync(int pathsVersion)
    {
        if (_configuredPathsVersion == pathsVersion)
            return true;

        Dictionary<string, GameClientSlot?> paths = new(StringComparer.OrdinalIgnoreCase);
        foreach (GameServer server in GameServerHelper.GameServers)
        {
            var (settings, result) = await AppDataManager.LoadServerClientSettingsAsync(server).ConfigureAwait(false);
            if (!result.Success)
                return false;

            string[] installPaths = [settings.InstallPath, settings.Client2Path, settings.Client3Path];
            for (int index = 0; index < installPaths.Length; index++)
            {
                string? path = GetGameExecutablePath(installPaths[index]);
                if (path is not null && !paths.TryAdd(path, new GameClientSlot(server, index)))
                    paths[path] = null;
            }
        }

        if (AppDataManager.ServerInstallPathsVersion != pathsVersion)
            return false;
        _configuredGamePaths = paths;
        _configuredPathsVersion = pathsVersion;
        return true;
    }

    private static int GetCurrentWindowsSessionId()
    {
        using Process process = Process.GetCurrentProcess();
        return process.SessionId;
    }

    private static string? GetGameExecutablePath(string installPath)
        => string.IsNullOrWhiteSpace(installPath) ? null : NormalizeExecutablePath(Path.Combine(installPath.Trim(), GameExecutableName));

    private static string? TryGetExecutablePath(int pid) => TryGetExecutablePath(pid, out _);

    private static string? TryGetExecutablePath(int pid, out DateTimeOffset? startedAt)
    {
        startedAt = null;
        using SafeProcessHandle process = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (process.IsInvalid)
            return null;

        StringBuilder path = new(1024);
        int length = path.Capacity;
        if (!QueryFullProcessImageNameW(process, 0, path, ref length))
        {
            const int insufficientBuffer = 122;
            if (Marshal.GetLastPInvokeError() != insufficientBuffer)
                return null;
            path.EnsureCapacity(32768);
            length = path.Capacity;
            if (!QueryFullProcessImageNameW(process, 0, path, ref length))
                return null;
        }

        if (GetProcessTimes(process, out long created, out long exited, out _, out _))
        {
            if (exited != 0)
                return null;
            startedAt = DateTimeOffset.FromFileTime(created);
        }
        return NormalizeExecutablePath(path.ToString());
    }

    private static string? NormalizeExecutablePath(string path)
    {
        if (!Path.IsPathFullyQualified(path))
            return null;

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return null;
        }

        try
        {
            using SafeFileHandle file = File.OpenHandle(fullPath, share: FileShare.ReadWrite | FileShare.Delete);
            StringBuilder finalPath = new(1024);
            uint written = GetFinalPathNameByHandleW(file, finalPath, (uint)finalPath.Capacity, 0);
            if (written > finalPath.Capacity)
            {
                finalPath.EnsureCapacity((int)written);
                written = GetFinalPathNameByHandleW(file, finalPath, (uint)finalPath.Capacity, 0);
            }
            if (written > 0 && written < finalPath.Capacity)
                fullPath = finalPath.ToString();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // A lexical comparison is still possible if the executable file cannot be opened.
        }

        if (fullPath.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
            return @"\\" + fullPath[8..];
        return fullPath.StartsWith(@"\\?\", StringComparison.Ordinal) ? fullPath[4..] : fullPath;
    }

    private sealed record DiscoveryCheckpoint(HashSet<int> ProcessIds, int PathsVersion, int SessionsVersion);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, StringBuilder path, ref int length);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessTimes(SafeProcessHandle process, out long creationTime, out long exitTime,
        out long kernelTime, out long userTime);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder path, uint length, uint flags);
}
