namespace GersangStation.Shared.GersangWebsite.Authentication;

/// <summary>One input request, owned by a single login and browser document.</summary>
public sealed class OtpPrompt
{
    private readonly CancellationTokenSource _lifetime = new();

    internal OtpPrompt(ulong navigationId, bool isRetry)
    {
        NavigationId = navigationId;
        IsRetry = isRetry;
        Token = _lifetime.Token;
    }

    public ulong NavigationId { get; }
    public bool IsRetry { get; }
    public CancellationToken Token { get; }

    internal void Complete() => _lifetime.Dispose();

    internal void Cancel()
    {
        _lifetime.Cancel();
        _lifetime.Dispose();
    }
}
