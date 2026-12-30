using GersangStation.Shared.MouseConfinement;
using System.Globalization;

namespace GersangStation.Modules;

internal static partial class ConfigManager {
    // Spaces cannot occur in account IDs, which share the same appSettings collection.
    private const string MouseConfinementKey = "Mouse Confinement";

    public static MouseConfinementSettings GetMouseConfinementSettings() {
        string[] values = GetConfig(MouseConfinementKey).Split(';');
        if (values.Length != 6) return MouseConfinementSettings.Default;

        static int Read(string value, int fallback) =>
            int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) ? number : fallback;

        var defaults = MouseConfinementSettings.Default;
        return new MouseConfinementSettings(
            bool.TryParse(values[0], out bool enabled) && enabled,
            Read(values[1], defaults.Clients),
            new(Read(values[2], defaults.Offsets.Left), Read(values[3], defaults.Offsets.Top),
                Read(values[4], defaults.Offsets.Right), Read(values[5], defaults.Offsets.Bottom))).Normalize();
    }

    private static string FormatMouseConfinement(MouseConfinementSettings settings) {
        var (enabled, clients, offsets) = settings.Normalize();
        return FormattableString.Invariant($"{enabled};{clients};{offsets.Left};{offsets.Top};{offsets.Right};{offsets.Bottom}");
    }

    public static void SetMouseConfinementSettings(MouseConfinementSettings settings) =>
        SetConfig(MouseConfinementKey, FormatMouseConfinement(settings));
}
