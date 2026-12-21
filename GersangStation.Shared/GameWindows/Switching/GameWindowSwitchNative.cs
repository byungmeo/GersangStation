using System.Runtime.InteropServices;

namespace GersangStation.Shared.GameWindows.Switching;

internal static class GameWindowSwitchNative
{
    internal const int HotkeyConflict = 1409;
    private const uint WmSetHotkey = 0x32, WmGetHotkey = 0x33;

    internal static int Encode(WindowSwitchHotkey hotkey)
    {
        int flags = 0;
        if (hotkey.Modifiers.HasFlag(WindowSwitchModifiers.Shift)) flags |= 1;
        if (hotkey.Modifiers.HasFlag(WindowSwitchModifiers.Control)) flags |= 2;
        if (hotkey.Modifiers.HasFlag(WindowSwitchModifiers.Alt)) flags |= 4;
        if ((MapVirtualKeyW((uint)hotkey.Key, 4) >> 8) == 0xE0) flags |= 8;
        return (flags << 8) | hotkey.Key;
    }

    internal static bool Read(nint window, out nint value, out int error)
        => Send(window, WmGetHotkey, 0, out value, out error);

    internal static bool Write(nint window, int value, out nint result, out int error)
        => Send(window, WmSetHotkey, value, out result, out error);

    private static bool Send(nint window, uint message, int value, out nint result, out int error)
    {
        bool sent = SendMessageTimeoutW(window, message, value, 0, 0x23, 80, out result) != 0;
        error = sent ? 0 : Marshal.GetLastPInvokeError();
        return sent;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint MapVirtualKeyW(uint code, uint mapType);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern nint SendMessageTimeoutW(nint hwnd, uint message, nint wParam, nint lParam,
        uint flags, uint timeout, out nint result);

    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();

    [DllImport("user32.dll")] internal static extern nint GetAncestor(nint window, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool UnregisterHotKey(nint window, int id);
}
