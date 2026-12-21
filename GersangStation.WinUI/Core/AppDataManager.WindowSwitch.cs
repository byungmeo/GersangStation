using Core.Models;
using GersangStation.Shared.GameWindows.Switching;
using Windows.Storage;

namespace Core;

public static partial class AppDataManager
{
    private const string WindowSwitchPreferencesSettingKey = "WindowSwitchPreferences";

    public static event EventHandler<WindowSwitchSettings>? WindowSwitchPreferencesChanged;
    public static event EventHandler<WindowSwitchMode>? WindowSwitchMethodChanged;

    public static GameWindowSwitchMethod GetWindowSwitchMethod(WindowSwitchMode mode)
    {
        if (LocalSettings.Values.TryGetValue(GetWindowSwitchMethodKey(mode), out object? stored) &&
            stored is int method && Enum.IsDefined((GameWindowSwitchMethod)method))
            return (GameWindowSwitchMethod)method;

        return mode == WindowSwitchMode.Cycle ? GameWindowSwitchMethod.AttachedInput : GameWindowSwitchMethod.WindowHotkey;
    }

    public static void SetWindowSwitchMethod(WindowSwitchMode mode, GameWindowSwitchMethod method)
    {
        if (!Enum.IsDefined(method))
            throw new ArgumentOutOfRangeException(nameof(method));
        SaveLocalSetting(GetWindowSwitchMethodKey(mode), (int)method);
        WindowSwitchMethodChanged?.Invoke(null, mode);
    }

    private static string GetWindowSwitchMethodKey(WindowSwitchMode mode) => mode switch
    {
        WindowSwitchMode.Cycle => "WindowSwitchCycleMethod",
        WindowSwitchMode.Direct => "WindowSwitchDirectMethod",
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    public static WindowSwitchSettings WindowSwitchPreferences
    {
        get
        {
            if (!LocalSettings.Values.TryGetValue(WindowSwitchPreferencesSettingKey, out object? stored))
                return WindowSwitchSettings.Default;

            if (stored is not ApplicationDataCompositeValue values ||
                !TryReadInt(values, nameof(WindowSwitchSettings.Mode), out int mode) ||
                !TryReadInt(values, nameof(WindowSwitchSettings.CycleHotkey), out int cycle) ||
                !TryReadInt(values, nameof(WindowSwitchSettings.Client1Hotkey), out int client1) ||
                !TryReadInt(values, nameof(WindowSwitchSettings.Client2Hotkey), out int client2) ||
                !TryReadInt(values, nameof(WindowSwitchSettings.Client3Hotkey), out int client3))
            {
                throw new InvalidDataException("저장된 창 전환 설정 형식이 올바르지 않습니다.");
            }

            bool gameForegroundOnly = false;
            if (values.TryGetValue(nameof(WindowSwitchSettings.GameForegroundOnly), out object? foregroundOnly))
            {
                if (foregroundOnly is not bool enabled)
                    throw new InvalidDataException("저장된 창 전환 사용 범위 형식이 올바르지 않습니다.");

                gameForegroundOnly = enabled;
            }

            bool excludeMinimized = false;
            if (values.TryGetValue(nameof(WindowSwitchSettings.ExcludeMinimized), out object? minimized))
            {
                if (minimized is not bool exclude)
                    throw new InvalidDataException("저장된 최소화 창 제외 설정 형식이 올바르지 않습니다.");
                excludeMinimized = exclude;
            }

            int excludedClientsMask = 0;
            if (values.TryGetValue(nameof(WindowSwitchSettings.ExcludedClientsMask), out object? excludedClients))
            {
                if (excludedClients is not int mask || !WindowSwitchSettings.IsValidExcludedClientsMask(mask))
                    throw new InvalidDataException("저장된 창 전환 제외 클라이언트 설정 형식이 올바르지 않습니다.");
                excludedClientsMask = mask;
            }
            else if (values.TryGetValue("ExcludedClientIndex", out object? excludedClient))
            {
                if (excludedClient is not int slot || slot is < 0 or > 2)
                    throw new InvalidDataException("저장된 창 전환 제외 클라이언트 설정 형식이 올바르지 않습니다.");
                excludedClientsMask = 1 << slot;
            }

            WindowSwitchSettings settings = new((WindowSwitchMode)mode,
                UnpackHotkey(cycle), UnpackHotkey(client1), UnpackHotkey(client2), UnpackHotkey(client3))
            {
                GameForegroundOnly = gameForegroundOnly,
                ExcludeMinimized = excludeMinimized,
                ExcludedClientsMask = excludedClientsMask
            };
            if (!settings.IsValid())
                throw new InvalidDataException("저장된 창 전환 설정에 사용할 수 없는 단축키나 모드가 있습니다.");

            return settings;
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (!value.IsValid())
                throw new ArgumentException("창 전환 설정에 사용할 수 없는 단축키나 모드가 있습니다.", nameof(value));

            var values = new ApplicationDataCompositeValue
            {
                [nameof(WindowSwitchSettings.Mode)] = (int)value.Mode,
                [nameof(WindowSwitchSettings.CycleHotkey)] = PackHotkey(value.CycleHotkey),
                [nameof(WindowSwitchSettings.Client1Hotkey)] = PackHotkey(value.Client1Hotkey),
                [nameof(WindowSwitchSettings.Client2Hotkey)] = PackHotkey(value.Client2Hotkey),
                [nameof(WindowSwitchSettings.Client3Hotkey)] = PackHotkey(value.Client3Hotkey),
                [nameof(WindowSwitchSettings.GameForegroundOnly)] = value.GameForegroundOnly,
                [nameof(WindowSwitchSettings.ExcludeMinimized)] = value.ExcludeMinimized,
                [nameof(WindowSwitchSettings.ExcludedClientsMask)] = value.ExcludedClientsMask
            };
            SaveLocalSetting(WindowSwitchPreferencesSettingKey, values);
            WindowSwitchPreferencesChanged?.Invoke(null, value);
        }
    }

    private static int PackHotkey(WindowSwitchHotkey hotkey) => ((int)hotkey.Modifiers << 8) | hotkey.Key;

    private static WindowSwitchHotkey UnpackHotkey(int value) => new((WindowSwitchModifiers)(value >> 8), value & 0xFF);

    private static bool TryReadInt(ApplicationDataCompositeValue values, string key, out int value)
    {
        if (values.TryGetValue(key, out object? stored) && stored is int number)
        {
            value = number;
            return true;
        }

        value = 0;
        return false;
    }
}
