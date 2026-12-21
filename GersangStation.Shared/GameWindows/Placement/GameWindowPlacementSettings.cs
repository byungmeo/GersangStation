namespace GersangStation.Shared.GameWindows.Placement;

public readonly record struct GameWindowPlacementSettings(
    bool IsEnabled,
    bool MoveOnLaunch,
    int AutoMoveClients,
    WindowPosition Client1,
    WindowPosition Client2,
    WindowPosition Client3)
{
    public const int AllClients = 0b111;

    public static GameWindowPlacementSettings Default { get; } = new(false, false, AllClients, default, default, default);

    public bool ShouldMoveOnLaunch(int clientIndex)
        => IsEnabled && MoveOnLaunch && (uint)clientIndex < 3 && (AutoMoveClients & (1 << clientIndex)) != 0;

    public WindowPosition GetPosition(int clientIndex) => clientIndex switch
    {
        0 => Client1,
        1 => Client2,
        2 => Client3,
        _ => throw new ArgumentOutOfRangeException(nameof(clientIndex))
    };

    public GameWindowPlacementSettings WithPosition(int clientIndex, WindowPosition position) => clientIndex switch
    {
        0 => this with { Client1 = position },
        1 => this with { Client2 = position },
        2 => this with { Client3 = position },
        _ => throw new ArgumentOutOfRangeException(nameof(clientIndex))
    };
}
