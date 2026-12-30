using GersangStation.Shared.GameLaunch;

namespace GersangStation.Shared.MouseConfinement;

public readonly record struct MouseConfinementSettings(bool IsEnabled, int Clients, MouseConfinementOffsets Offsets)
{
    public const int AllClients = 0b111;
    public static MouseConfinementSettings Default { get; } = new(false, AllClients, MouseConfinementOffsets.Default);

    public MouseConfinementSettings Normalize() => this with
    {
        Clients = Clients & AllClients,
        Offsets = Offsets.Clamp()
    };

    /// <summary>Use the slot owners from GameSessionManager.WindowClients, including assigned external games.</summary>
    public HashSet<int> GetAllowedProcessIds<TServer>(IEnumerable<GameClientActivitySnapshot<TServer>> windowClients)
    {
        HashSet<int> allowed = [];
        foreach (var client in windowClients)
        {
            if (client.State == GameClientState.Running && client.GameProcessId is int pid &&
                (uint)client.ClientIndex < GameProcesses.MaxConcurrentGames && (Clients & (1 << client.ClientIndex)) != 0)
                allowed.Add(pid);
        }
        return allowed;
    }
}
