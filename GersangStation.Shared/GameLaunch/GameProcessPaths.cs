using Microsoft.Win32.SafeHandles;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace GersangStation.Shared.GameLaunch;

public static class GameProcessPaths
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    public static string? TryGetExecutablePath(int pid) => TryGetExecutablePath(pid, out _);

    public static string? TryGetExecutablePath(int pid, out DateTimeOffset? startedAt)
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

    public static string? NormalizeExecutablePath(string path)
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
