using System.Runtime.InteropServices;
using System.Text;

namespace GersangStation.Shared.GameWindows.Switching;

[Flags]
public enum WindowSwitchModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8
}

/// <summary>A Windows virtual key and its exact modifier combination.</summary>
public readonly record struct WindowSwitchHotkey(WindowSwitchModifiers Modifiers, int Key)
{
    private const WindowSwitchModifiers SupportedModifiers =
        WindowSwitchModifiers.Alt | WindowSwitchModifiers.Control | WindowSwitchModifiers.Shift;
    private const WindowSwitchModifiers ControlAlt = WindowSwitchModifiers.Control | WindowSwitchModifiers.Alt;

    public bool IsValid =>
        Modifiers != WindowSwitchModifiers.None && (Modifiers & ~SupportedModifiers) == 0
        && IsSupportedKey(Key) && Key != 0x7B
        && (!Modifiers.HasFlag(WindowSwitchModifiers.Alt) || Key != 0x73)
        && ((Modifiers & ControlAlt) != ControlAlt || Key != 0x2E);

    public override string ToString() => FormatKeys(Modifiers, [Key]);

    public static bool IsSupportedKey(int key) => key is
        >= 0x21 and <= 0x28 or 0x2D or 0x2E or             // Navigation
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A or       // Digits and letters
        >= 0x60 and <= 0x69 or 0x6A or 0x6B or 0x6D or 0x6E or 0x6F or
        >= 0x70 and <= 0x87 or                             // Function keys
        >= 0xBA and <= 0xC0 or >= 0xDB and <= 0xDF or 0xE2; // OEM punctuation

    public static bool IsKeyDown(int virtualKey) => GetAsyncKeyState(virtualKey) < 0;

    public static WindowSwitchModifiers ReadModifiers()
    {
        WindowSwitchModifiers modifiers = WindowSwitchModifiers.None;
        if (IsKeyDown(0x12))
            modifiers |= WindowSwitchModifiers.Alt;
        if (IsKeyDown(0x11))
            modifiers |= WindowSwitchModifiers.Control;
        if (IsKeyDown(0x10))
            modifiers |= WindowSwitchModifiers.Shift;
        if (IsKeyDown(0x5B) || IsKeyDown(0x5C))
            modifiers |= WindowSwitchModifiers.Windows;

        return modifiers;
    }

    public static string FormatKeys(WindowSwitchModifiers modifiers, IEnumerable<int> keys)
    {
        List<string> names = [];
        if (modifiers.HasFlag(WindowSwitchModifiers.Control))
            names.Add("Ctrl");
        if (modifiers.HasFlag(WindowSwitchModifiers.Alt))
            names.Add("Alt");
        if (modifiers.HasFlag(WindowSwitchModifiers.Shift))
            names.Add("Shift");
        if (modifiers.HasFlag(WindowSwitchModifiers.Windows))
            names.Add("Win");

        names.AddRange(keys.Select(GetKeyName));
        return string.Join(" + ", names);
    }

    private static string GetKeyName(int key)
    {
        if (key is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A)
            return ((char)key).ToString();
        if (key is >= 0x60 and <= 0x69)
            return $"Num {key - 0x60}";
        if (key is >= 0x70 and <= 0x87)
            return $"F{key - 0x6F}";

        uint scanCode = MapVirtualKeyW((uint)key, 4); // MAPVK_VK_TO_VSC_EX
        int keyData = (int)((scanCode & 0xFF) << 16);
        if ((scanCode & 0xFF00) != 0)
            keyData |= 1 << 24;

        StringBuilder name = new(64);
        return GetKeyNameTextW(keyData, name, name.Capacity) > 0
            ? name.ToString()
            : $"VK {key:X2}";
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint MapVirtualKeyW(uint code, uint mapType);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int GetKeyNameTextW(int keyData, StringBuilder name, int size);
}
