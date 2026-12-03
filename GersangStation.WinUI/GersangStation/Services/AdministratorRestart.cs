using Microsoft.Win32.SafeHandles;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel;

namespace GersangStation.Services;

internal sealed class AdministratorRestart : IDisposable
{
    private const int ErrorCancelled = 1223;
    private const uint InvokeIdList = 0x0000000C;
    private const uint NoAsync = 0x00000100;
    private const uint LogUsage = 0x04000000;
    private const int ShowNormal = 1;
    private const byte Ready = 1;
    private const byte Proceed = 2;
    private const int HandoffTimeoutMilliseconds = 15000;
    private readonly NamedPipeServerStream _pipe;

    internal AdministratorRestart()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        SecurityIdentifier user = identity.User!;
        PipeSecurity security = new();
        security.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.FullControl, AccessControlType.Allow));
        _pipe = NamedPipeServerStreamAcl.Create(GetPipeName(user), PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance, 0, 0, security);
    }

    internal async Task<bool> StartAsync(nint ownerWindow)
    {
        if (!LaunchWithElevation(ownerWindow))
            return false;

        using CancellationTokenSource timeout = new(HandoffTimeoutMilliseconds);
        try
        {
            await _pipe.WaitForConnectionAsync(timeout.Token);
            await ExpectAsync(_pipe, Ready, timeout.Token);
            return true;
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            throw new TimeoutException("관리자 권한으로 실행한 거상스테이션이 응답하지 않았습니다.");
        }
    }

    internal void Commit() => _pipe.WriteByte(Proceed);

    internal static bool IsCurrentProcessElevated()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    // Called before AppInstance registration so the new process cannot redirect back to the old one.
    internal static bool WaitForPreviousInstance()
    {
        if (!IsCurrentProcessElevated())
            return true;

        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        using NamedPipeClientStream pipe = new(".", GetPipeName(identity.User!), PipeDirection.InOut,
            PipeOptions.Asynchronous, TokenImpersonationLevel.Anonymous);
        try { pipe.Connect(0); }
        catch (TimeoutException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
        catch (IOException) { return true; }

        try
        {
            if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out int previousProcessId))
                return false;
            using Process previousProcess = Process.GetProcessById(previousProcessId);
            _ = previousProcess.SafeHandle;
            using CancellationTokenSource timeout = new(HandoffTimeoutMilliseconds);
            pipe.WriteByte(Ready);
            ExpectAsync(pipe, Proceed, timeout.Token).GetAwaiter().GetResult();
            return previousProcess.WaitForExit(HandoffTimeoutMilliseconds);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ArgumentException or Win32Exception)
        {
            return false;
        }
    }

    private static string GetPipeName(SecurityIdentifier user)
    {
        using Process process = Process.GetCurrentProcess();
        return $"GersangStation.AdminRestart.{Package.Current.Id.FamilyName}.{process.SessionId}.{user.Value}";
    }

    private static async Task ExpectAsync(PipeStream pipe, byte expected, CancellationToken cancellationToken)
    {
        byte[] message = new byte[1];
        if (await pipe.ReadAsync(message, cancellationToken).ConfigureAwait(false) != 1 || message[0] != expected)
            throw new IOException("관리자 권한으로 다시 시작하는 중 인스턴스 연결이 끊어졌습니다.");
    }

    private static bool LaunchWithElevation(nint ownerWindow)
    {
        string shellItem = $@"shell:AppsFolder\{Package.Current.Id.FamilyName}!App";
        Marshal.ThrowExceptionForHR(SHParseDisplayName(shellItem, 0, out nint itemIdList, 0, out _));
        try
        {
            ShellExecuteInfo info = new()
            {
                Size = Marshal.SizeOf<ShellExecuteInfo>(),
                Mask = InvokeIdList | NoAsync | LogUsage,
                Owner = ownerWindow,
                Verb = "runas",
                Show = ShowNormal,
                ItemIdList = itemIdList
            };
            if (ShellExecuteEx(ref info))
                return true;

            int error = Marshal.GetLastPInvokeError();
            if (error == ErrorCancelled)
                return false;
            throw new Win32Exception(error);
        }
        finally { Marshal.FreeCoTaskMem(itemIdList); }
    }

    public void Dispose() => _pipe.Dispose();

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellExecuteInfo
    {
        public int Size;
        public uint Mask;
        public nint Owner;
        public string? Verb;
        public string? File;
        public string? Parameters;
        public string? Directory;
        public int Show;
        public nint Instance;
        public nint ItemIdList;
        public string? Class;
        public nint ClassKey;
        public uint HotKey;
        public nint IconOrMonitor;
        public nint Process;
    }

    [DllImport("shell32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(string name, nint bindContext, out nint itemIdList,
        uint attributes, out uint foundAttributes);

    [DllImport("shell32.dll", EntryPoint = "ShellExecuteExW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellExecuteEx(ref ShellExecuteInfo info);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out int processId);
}
