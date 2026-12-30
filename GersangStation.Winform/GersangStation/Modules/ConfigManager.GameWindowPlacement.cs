using GersangStation.Shared.GameWindows.Placement;
using System.Globalization;

namespace GersangStation.Modules;

internal static partial class ConfigManager {
    private const string GameWindowPlacementKey = "game_window_placement";

    internal static GameWindowPlacementSettings GetGameWindowPlacementSettings() {
        string[] values = GetConfig(GameWindowPlacementKey).Split(';');
        if (values.Length != 9 || !bool.TryParse(values[0], out bool enabled) ||
            !bool.TryParse(values[1], out bool moveOnLaunch) || !Read(values[2], out int clients) ||
            (clients & ~GameWindowPlacementSettings.AllClients) != 0 ||
            !Read(values[3], out int x1) || !Read(values[4], out int y1) ||
            !Read(values[5], out int x2) || !Read(values[6], out int y2) ||
            !Read(values[7], out int x3) || !Read(values[8], out int y3))
            throw new InvalidDataException("저장된 게임 창 위치 설정 형식이 올바르지 않습니다.");

        return new(enabled, moveOnLaunch, clients, new(x1, y1), new(x2, y2), new(x3, y3));

        static bool Read(string text, out int value) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static string FormatGameWindowPlacement(GameWindowPlacementSettings settings) {
        var (enabled, moveOnLaunch, clients, first, second, third) = settings;
        if ((clients & ~GameWindowPlacementSettings.AllClients) != 0)
            throw new ArgumentOutOfRangeException(nameof(settings));

        return FormattableString.Invariant($"{enabled};{moveOnLaunch};{clients};{first.X};{first.Y};{second.X};{second.Y};{third.X};{third.Y}");
    }

    internal static void SetGameWindowPlacementSettings(GameWindowPlacementSettings settings) =>
        SetConfig(GameWindowPlacementKey, FormatGameWindowPlacement(settings));
}
