namespace GersangStation.Shared.GameWindows.Placement;

public static class GameWindowPlacement
{
    private const int WindowWaitMilliseconds = 60000;
    private static readonly TimeSpan WindowPollInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>Waits for the main game window of a host-launched client and requests its saved position.</summary>
    /// <param name="processId">The process ID supplied by the host when its client starts.</param>
    /// <param name="clientIndex">The zero-based client slot.</param>
    /// <param name="isCurrentLaunch">Checks that the slot still belongs to the same launch, including if the process ID was reused.</param>
    /// <param name="getSettings">Reads current placement settings so changes during startup take effect.</param>
    /// <param name="cancellationToken">Cancels the wait when the host shuts down.</param>
    /// <returns>The Windows error code if the move request failed, or null otherwise.</returns>
    public static async Task<int?> MoveOnLaunchAsync(
        int processId,
        int clientIndex,
        Func<bool> isCurrentLaunch,
        Func<GameWindowPlacementSettings> getSettings,
        CancellationToken cancellationToken)
    {
        if (!getSettings().ShouldMoveOnLaunch(clientIndex))
            return null;

        long deadline = Environment.TickCount64 + WindowWaitMilliseconds;
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!isCurrentLaunch())
                return null;

            if (GameWindow.TryGetGersangMainWindow(processId, out nint window))
            {
                GameWindowPlacementSettings settings = getSettings();
                if (!settings.ShouldMoveOnLaunch(clientIndex))
                    return null;

                WindowPosition position = settings.GetPosition(clientIndex);
                return GameWindow.TryRequestMove(window, position.X, position.Y, out int errorCode) ? null : errorCode;
            }

            await Task.Delay(WindowPollInterval, cancellationToken);
        }
        while (Environment.TickCount64 < deadline);

        return null;
    }
}
