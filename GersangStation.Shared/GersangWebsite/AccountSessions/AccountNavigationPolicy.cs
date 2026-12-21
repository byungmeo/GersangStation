namespace GersangStation.Shared.GersangWebsite.AccountSessions;

/// <summary>Accepts the requested page and bounded automatic redirects before DOM readiness.</summary>
public sealed class AccountNavigationPolicy(Uri target)
{
    private int _remaining = target.Scheme is "https" or "http" ? 3 : 0;
    public ulong? NavigationId { get; private set; }
    public bool MayRedirect { get; set; }

    public bool Accept(string url, ulong id, bool userInitiated, bool documentReady)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return false;
        if (NavigationId is null)
        {
            if (uri != target)
                return false;
        }
        else
        {
            bool allowed = GersangSite.IsGersangDomain(target) && GersangSite.IsGersangDomain(uri);
            if (NavigationId == id)
                return uri == target || allowed;
            if (!MayRedirect || documentReady || userInitiated || _remaining == 0 || !allowed)
                return false;
            _remaining--;
            MayRedirect = false;
        }

        NavigationId = id;
        return true;
    }
}
