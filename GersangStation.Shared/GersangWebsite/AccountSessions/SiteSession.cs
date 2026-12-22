using GersangStation.Shared.GersangWebsite.Authentication;
using System.Text.Json;

namespace GersangStation.Shared.GersangWebsite.AccountSessions;

public sealed record DomLoginState(
    bool HasHeaderLoginLink,
    bool HasHeaderLogoutLink,
    bool HasHeaderMyPageLink,
    string? LocationHref)
{
    public bool LooksAuthenticated => HasHeaderLogoutLink || HasHeaderMyPageLink;
}

public enum SiteSessionStatus { Unknown, SignedOut, Authenticated }

public sealed record SiteSession(SiteSessionStatus Status, string? Account = null)
{
    public bool Matches(string account) =>
        Status == SiteSessionStatus.Authenticated && LoginIdComparer.EqualsForComparison(Account, account);

    public static bool CanObserve(Uri? page) =>
        GersangSite.IsGersangDomain(page) && !GersangSite.IsOtpPage(page) && !GersangSite.IsPhoneVerificationPage(page);

    public static async Task<SiteSession> ObserveAsync(Uri page, Func<string, Task<string>> execute,
        Func<string, Task<string?>> readMember, Action ensureCurrent)
    {
        if (!CanObserve(page)) return new(SiteSessionStatus.Unknown);
        ensureCurrent();
        string json = await execute(GersangLoginScripts.DetectLoginState);
        ensureCurrent();
        DomLoginState? dom;
        try { dom = JsonSerializer.Deserialize<DomLoginState>(json); }
        catch (JsonException) { dom = null; }

        string? member = null;
        if (dom?.LooksAuthenticated == true)
        {
            foreach (string url in GersangSite.BuildCookieLookupUris(page.AbsoluteUri))
            {
                member = await readMember(url);
                ensureCurrent();
                if (!string.IsNullOrWhiteSpace(member)) break;
            }
        }
        return FromPage(page, dom, member);
    }

    public static async Task<SiteSession> ReadMainAsync(Func<Uri, CancellationToken, Task<SiteSession>> read,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var site = await read(new Uri(GersangSite.MainUrl), token);
        token.ThrowIfCancellationRequested();
        if (site.Status == SiteSessionStatus.Unknown)
        {
            site = await read(new Uri(GersangSite.MainIndexUrl), token);
            token.ThrowIfCancellationRequested();
        }
        return site;
    }

    public static SiteSession FromPage(Uri page, DomLoginState? dom, string? memberId)
    {
        if (!CanObserve(page))
            return new(SiteSessionStatus.Unknown);
        if (dom?.LooksAuthenticated == true)
            return string.IsNullOrWhiteSpace(memberId)
                ? new(SiteSessionStatus.Unknown)
                : new(SiteSessionStatus.Authenticated, memberId);

        bool loginPage = GersangSite.IsLoginPage(page);
        return new(loginPage || dom?.HasHeaderLoginLink == true
            ? SiteSessionStatus.SignedOut : SiteSessionStatus.Unknown);
    }
}
