using Core.Models;

namespace Core;

public sealed record CopyPatchClient(string Path, int Version)
{
    public static CopyPatchClient[] ReadConfigured(GameServer server, ClientSettings settings)
        => new[] { settings.InstallPath, settings.ManualClient2Path, settings.ManualClient3Path }
            .Select(path => Read(server, path))
            .OfType<CopyPatchClient>()
            .DistinctBy(client => client.Path, StringComparer.OrdinalIgnoreCase)
            .OrderBy(client => client.Version)
            .ToArray();

    internal static CopyPatchClient? Read(GameServer server, string path)
    {
        if (!GameClientHelper.TryValidateCloneInstallPath(server, path).Success)
            return null;

        string fullPath = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(path.Trim()));
        return PatchManager.TryGetCurrentClientVersion(fullPath) is { Success: true, Version: int version } && version > 0
            ? new(fullPath, version)
            : null;
    }
}
