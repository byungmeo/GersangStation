using GersangStation.Shared.GersangWebsite.Authentication;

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
