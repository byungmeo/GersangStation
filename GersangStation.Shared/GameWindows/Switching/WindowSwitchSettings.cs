namespace GersangStation.Shared.GameWindows.Switching;

public enum WindowSwitchMode
{
    Cycle,
    Direct
}

public sealed record WindowSwitchSettings(
    WindowSwitchMode Mode,
    WindowSwitchHotkey CycleHotkey,
    WindowSwitchHotkey Client1Hotkey,
    WindowSwitchHotkey Client2Hotkey,
    WindowSwitchHotkey Client3Hotkey)
{
    public bool GameForegroundOnly { get; init; }
    public bool ExcludeMinimized { get; init; }
    public int ExcludedClientsMask { get; init; }

    public static WindowSwitchSettings Default { get; } = new(
        WindowSwitchMode.Cycle,
        new(WindowSwitchModifiers.Alt, 0xC0),
        new(WindowSwitchModifiers.Alt, '3'),
        new(WindowSwitchModifiers.Alt, '4'),
        new(WindowSwitchModifiers.Alt, '5'));

    public static GameWindowSwitchMethod GetDefaultMethod(WindowSwitchMode mode) =>
        mode == WindowSwitchMode.Cycle ? GameWindowSwitchMethod.AttachedInput : GameWindowSwitchMethod.WindowHotkey;

    public static bool IsValidExcludedClientsMask(int mask) => mask is >= 0 and < 0b111;

    public bool IsValid() =>
        Mode is WindowSwitchMode.Cycle or WindowSwitchMode.Direct &&
        IsValidExcludedClientsMask(ExcludedClientsMask) &&
        CycleHotkey.IsValid && Client1Hotkey.IsValid && Client2Hotkey.IsValid && Client3Hotkey.IsValid &&
        Client1Hotkey != Client2Hotkey && Client1Hotkey != Client3Hotkey && Client2Hotkey != Client3Hotkey;

    public IReadOnlyList<WindowSwitchBinding> GetBindings() => Mode == WindowSwitchMode.Cycle
        ? [new(CycleHotkey)]
        : [new(Client1Hotkey, 0), new(Client2Hotkey, 1), new(Client3Hotkey, 2)];

    public WindowSwitchSettings WithHotkey(int? clientIndex, WindowSwitchHotkey hotkey) => clientIndex switch
    {
        null => this with { CycleHotkey = hotkey },
        0 => this with { Client1Hotkey = hotkey },
        1 => this with { Client2Hotkey = hotkey },
        2 => this with { Client3Hotkey = hotkey },
        _ => throw new ArgumentOutOfRangeException(nameof(clientIndex))
    };
}
