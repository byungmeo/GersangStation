using System.Runtime.InteropServices;

namespace GersangStation.Shared.Input;

public static class GameWindow
{
    private const uint GwOwner = 4;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpAsyncWindowPos = 0x4000;

    public static bool TryGetTopLevelWindow(int processId, out nint window)
    {
        nint result = 0;
        if (processId > 0)
        {
            EnumWindows((candidate, _) =>
            {
                if (!IsWindowVisible(candidate) || IsIconic(candidate) || GetWindow(candidate, GwOwner) != 0)
                    return true;

                GetWindowThreadProcessId(candidate, out int candidatePid);
                if (candidatePid != processId)
                    return true;

                result = candidate;
                return false;
            }, 0);
        }

        window = result;
        return window != 0;
    }

    /// <summary>Requests a position change in screen coordinates without activating or resizing the window.</summary>
    public static bool TryRequestMove(nint window, int x, int y, out int errorCode)
    {
        bool accepted = SetWindowPos(window, 0, x, y, 0, 0,
            SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpAsyncWindowPos);
        errorCode = accepted ? 0 : Marshal.GetLastPInvokeError();
        return accepted;
    }

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hwnd, uint command);

    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(nint hwnd, out int processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int width, int height, uint flags);
}
