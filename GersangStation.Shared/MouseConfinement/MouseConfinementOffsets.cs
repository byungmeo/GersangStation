namespace GersangStation.Shared.MouseConfinement;

/// <summary>Signed distances in screen pixels. Positive values move an edge inward.</summary>
public readonly record struct MouseConfinementOffsets(int Left, int Top, int Right, int Bottom)
{
    public const int Minimum = -10;
    public const int Maximum = 10;
    public const int DefaultOffset = 2;

    public static MouseConfinementOffsets Default { get; } =
        new(DefaultOffset, DefaultOffset, DefaultOffset, DefaultOffset);

    // Both UIs show expansion as positive, while the engine stores positive insets.
    public MouseConfinementOffsets ReverseSigns() => new(-Left, -Top, -Right, -Bottom);

    public MouseConfinementOffsets Clamp() => new(
        Math.Clamp(Left, Minimum, Maximum),
        Math.Clamp(Top, Minimum, Maximum),
        Math.Clamp(Right, Minimum, Maximum),
        Math.Clamp(Bottom, Minimum, Maximum));
}
