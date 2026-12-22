using Core;
using Core.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using static GersangStation.Shared.GameLaunch.GameProcesses;

namespace GersangStation.Services;

public sealed partial class GameStarter
{
    private Dictionary<string, GameClientSlot?> _configuredGamePaths = new(StringComparer.OrdinalIgnoreCase);
    private int _configuredPathsVersion = -1;

    internal GameClientActivitySnapshot? GetRunningClient(int clientIndex)
        => _sessions.GetRunningClient(clientIndex);

    internal bool IsSlotRunning(int clientIndex) => GetRunningClient(clientIndex) is not null;

    private async Task<IReadOnlyDictionary<string, GameClientSlot?>?> LoadConfiguredGamePathsAsync(int pathsVersion)
    {
        if (_configuredPathsVersion == pathsVersion)
            return _configuredGamePaths;

        Dictionary<string, GameClientSlot?> paths = new(StringComparer.OrdinalIgnoreCase);
        foreach (GameServer server in GameServerHelper.GameServers)
        {
            var (settings, result) = await AppDataManager.LoadServerClientSettingsAsync(server).ConfigureAwait(false);
            if (!result.Success)
                return null;

            for (int index = 0; index < MaxConcurrentGames; index++)
            {
                RegisterPath(paths, settings.GetLaunchInstallPath(index), new GameClientSlot(server, index));
            }
        }

        if (AppDataManager.ServerInstallPathsVersion != pathsVersion)
            return null;
        _configuredGamePaths = paths;
        _configuredPathsVersion = pathsVersion;
        return _configuredGamePaths;
    }
}
