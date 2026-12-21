using System.Runtime.InteropServices;
using System.Text;

namespace GersangStation.Shared.GameWindows;

public readonly record struct WindowPosition(int X, int Y);

public static class GameWindow
{
    private const string GersangMainWindowClass = "Gersang";
    private const uint GwOwner = 4;
    private const int GwlExStyle = -20;
    private const int WsExTopmost = 0x00000008;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpAsyncWindowPos = 0x4000;
    private static readonly nint HwndTopmost = new(-1);
    private static readonly nint HwndNotTopmost = new(-2);

    public static bool TryGetTopLevelWindow(int processId, out nint window)
        => TryGetTopLevelWindow(processId, requiredClass: null, out window);

    public static bool TryGetGersangMainWindow(int processId, out nint window)
        => TryGetTopLevelWindow(processId, GersangMainWindowClass, out window);

    internal static bool TryGetGersangMainWindow(int processId, bool includeMinimized, out nint window)
        => TryGetTopLevelWindow(processId, GersangMainWindowClass, out window, includeMinimized);

    private static bool TryGetTopLevelWindow(int processId, string? requiredClass, out nint window, bool includeMinimized = false)
    {
        nint result = 0;
        if (processId > 0)
        {
            EnumWindows((candidate, _) =>
            {
                if (!IsWindowVisible(candidate) || (!includeMinimized && IsIconic(candidate)) || GetWindow(candidate, GwOwner) != 0)
                    return true;

                GetWindowThreadProcessId(candidate, out int candidatePid);
                if (candidatePid != processId)
                    return true;

                if (requiredClass is not null)
                {
                    StringBuilder windowClass = new(256);
                    if (GetClassName(candidate, windowClass, windowClass.Capacity) == 0 ||
                        !string.Equals(windowClass.ToString(), requiredClass, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }

                result = candidate;
                return false;
            }, 0);
        }

        window = result;
        return window != 0;
    }

    public static bool TryGetPosition(nint window, out WindowPosition position, out int errorCode)
    {
        bool read = GetWindowRect(window, out Rect bounds);
        errorCode = read ? 0 : Marshal.GetLastPInvokeError();
        position = read ? new WindowPosition(bounds.Left, bounds.Top) : default;
        return read;
    }

    /// <summary>Requests a move in screen coordinates and raises the window without activating or resizing it.</summary>
    public static bool TryRequestMove(nint window, int x, int y, out int errorCode)
    {
        const uint flags = SwpNoSize | SwpNoActivate | SwpAsyncWindowPos;
        bool wasTopmost = (GetWindowLong(window, GwlExStyle) & WsExTopmost) != 0;

        // Temporarily raise a regular window above the active window, then restore its regular Z-order group.
        bool accepted = SetWindowPos(window, HwndTopmost, x, y, 0, 0, flags)
            && (wasTopmost || SetWindowPos(window, HwndNotTopmost, 0, 0, 0, 0, flags | SwpNoMove));
        errorCode = accepted ? 0 : Marshal.GetLastPInvokeError();
        return accepted;
    }

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hwnd, uint command);

    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(nint hwnd, out int processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hwnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hwnd, out Rect bounds);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint hwnd, int index);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int width, int height, uint flags);
}
