namespace GersangStation.Shared.GameLaunch;

public readonly record struct LaunchButtonState(bool Busy, bool Running, bool Enabled)
{
    public string ToolTip => Busy ? "게임 실행 취소" : Running ? "게임 실행 중" : "게임 실행";

    public static LaunchButtonState Resolve(bool pendingHere, bool running, bool canStart, bool maintenance = false)
    {
        bool busy = !running && pendingHere;
        return new(busy, running, !running && !maintenance && (busy || canStart));
    }
}
