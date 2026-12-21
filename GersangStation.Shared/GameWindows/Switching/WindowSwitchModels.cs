namespace GersangStation.Shared.GameWindows.Switching;

/// <summary>A running client slot and its game process.</summary>
public readonly record struct WindowSwitchClient(int ClientIndex, int ProcessId);

/// <summary>A shortcut for one client slot, or a cycling shortcut when ClientIndex is null.</summary>
public readonly record struct WindowSwitchBinding(WindowSwitchHotkey Hotkey, int? ClientIndex = null);

public sealed record WindowSwitchDiagnostic(string Operation, Exception Exception)
{
    public bool NotifyUser { get; init; } = true;
}

public enum GameWindowSwitchMethod
{
    WindowHotkey,
    AttachedInput
}

internal readonly record struct GameWindowSwitchTarget(int Slot, int ProcessId, nint Window)
{
    internal bool Exists => GameWindow.GetWindowThreadProcessId(Window, out int pid) != 0 && pid == ProcessId;
}
