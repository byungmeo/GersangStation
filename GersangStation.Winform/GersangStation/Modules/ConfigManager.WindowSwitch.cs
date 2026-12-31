using GersangStation.Shared.GameWindows.Switching;
using System.Globalization;

namespace GersangStation.Modules;

internal sealed record WindowSwitchOptions(bool IsEnabled, WindowSwitchSettings Settings,
    GameWindowSwitchMethod CycleMethod, GameWindowSwitchMethod DirectMethod) {
    internal static WindowSwitchOptions Default { get; } = new(false, WindowSwitchSettings.Default,
        WindowSwitchSettings.GetDefaultMethod(WindowSwitchMode.Cycle),
        WindowSwitchSettings.GetDefaultMethod(WindowSwitchMode.Direct));

    internal GameWindowSwitchMethod Method => Settings.Mode == WindowSwitchMode.Cycle ? CycleMethod : DirectMethod;

    internal bool IsValid() => Settings.IsValid() && Enum.IsDefined(CycleMethod) && Enum.IsDefined(DirectMethod);
}

internal static partial class ConfigManager {
    private const string WindowSwitchKey = "game_window_switch";

    internal static WindowSwitchOptions GetWindowSwitchOptions() {
        string[] fields = GetConfig(WindowSwitchKey).Split(';');
        if (fields.Length != 15 || !bool.TryParse(fields[0], out bool enabled) ||
            !bool.TryParse(fields[2], out bool gameOnly) || !bool.TryParse(fields[3], out bool minimized))
            throw new InvalidDataException("저장된 창 전환 설정 형식이 올바르지 않습니다.");

        var settings = new WindowSwitchSettings((WindowSwitchMode)Number(1), Hotkey(5), Hotkey(7), Hotkey(9), Hotkey(11)) {
            GameForegroundOnly = gameOnly, ExcludeMinimized = minimized, ExcludedClientsMask = Number(4)
        };
        var options = new WindowSwitchOptions(enabled, settings, (GameWindowSwitchMethod)Number(13),
            (GameWindowSwitchMethod)Number(14));
        if (!options.IsValid()) throw new InvalidDataException("저장된 창 전환 설정이 올바르지 않습니다.");
        return options;

        int Number(int index) => int.Parse(fields[index], NumberStyles.Integer, CultureInfo.InvariantCulture);
        WindowSwitchHotkey Hotkey(int index) => new((WindowSwitchModifiers)Number(index), Number(index + 1));
    }

    private static string FormatWindowSwitch(WindowSwitchOptions options) {
        if (!options.IsValid()) throw new ArgumentOutOfRangeException(nameof(options));
        var s = options.Settings;
        return FormattableString.Invariant($"{options.IsEnabled};{(int)s.Mode};{s.GameForegroundOnly};{s.ExcludeMinimized};{s.ExcludedClientsMask};") +
            Format(s.CycleHotkey) + Format(s.Client1Hotkey) + Format(s.Client2Hotkey) + Format(s.Client3Hotkey) +
            FormattableString.Invariant($"{(int)options.CycleMethod};{(int)options.DirectMethod}");

        static string Format(WindowSwitchHotkey key) => FormattableString.Invariant($"{(int)key.Modifiers};{key.Key};");
    }

    internal static void SetWindowSwitchOptions(WindowSwitchOptions value) =>
        SetConfig(WindowSwitchKey, FormatWindowSwitch(value));
}
