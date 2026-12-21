using GersangStation.Shared.GameWindows;
using GersangStation.Shared.GameWindows.Placement;
using Windows.Storage;

namespace Core;

public static partial class AppDataManager
{
    private const string GameWindowPlacementSettingKey = "GameWindowPlacement";

    public static GameWindowPlacementSettings GameWindowPlacementPreferences
    {
        get
        {
            if (!LocalSettings.Values.TryGetValue(GameWindowPlacementSettingKey, out object? stored))
                return GameWindowPlacementSettings.Default;

            if (stored is not ApplicationDataCompositeValue values ||
                !values.TryGetValue(nameof(GameWindowPlacementSettings.IsEnabled), out object? enabled) || enabled is not bool isEnabled ||
                !values.TryGetValue(nameof(GameWindowPlacementSettings.MoveOnLaunch), out object? auto) || auto is not bool moveOnLaunch ||
                !TryReadInt(values, nameof(GameWindowPlacementSettings.AutoMoveClients), out int clients) ||
                (clients & ~GameWindowPlacementSettings.AllClients) != 0)
            {
                throw new InvalidDataException("저장된 게임 창 위치 설정 형식이 올바르지 않습니다.");
            }

            return new(isEnabled, moveOnLaunch, clients, ReadGameWindowPosition(values, 1),
                ReadGameWindowPosition(values, 2), ReadGameWindowPosition(values, 3));
        }
        set
        {
            if ((value.AutoMoveClients & ~GameWindowPlacementSettings.AllClients) != 0)
                throw new ArgumentOutOfRangeException(nameof(value));

            ApplicationDataCompositeValue values = new()
            {
                [nameof(GameWindowPlacementSettings.IsEnabled)] = value.IsEnabled,
                [nameof(GameWindowPlacementSettings.MoveOnLaunch)] = value.MoveOnLaunch,
                [nameof(GameWindowPlacementSettings.AutoMoveClients)] = value.AutoMoveClients
            };
            for (int index = 0; index < 3; index++)
            {
                WindowPosition position = value.GetPosition(index);
                values[$"Client{index + 1}X"] = position.X;
                values[$"Client{index + 1}Y"] = position.Y;
            }

            SaveLocalSetting(GameWindowPlacementSettingKey, values);
        }
    }

    private static WindowPosition ReadGameWindowPosition(ApplicationDataCompositeValue values, int clientNumber)
    {
        if (!TryReadInt(values, $"Client{clientNumber}X", out int x) || !TryReadInt(values, $"Client{clientNumber}Y", out int y))
            throw new InvalidDataException($"{clientNumber}번 클라이언트의 저장된 창 위치 형식이 올바르지 않습니다.");

        return new(x, y);
    }
}
