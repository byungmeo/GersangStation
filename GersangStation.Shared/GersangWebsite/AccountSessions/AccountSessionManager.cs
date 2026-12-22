using GersangStation.Shared.GersangWebsite.Authentication;

namespace GersangStation.Shared.GersangWebsite.AccountSessions;

/// <summary>Window-lifetime, in-memory sessions. The host serializes switches on the browser thread.</summary>
public sealed class AccountSessionManager<TCookie>(Action<string> setLoginState)
{
    private readonly Dictionary<string, TCookie[]> _saved = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _removed = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _origins = new(StringComparer.OrdinalIgnoreCase)
    {
        GersangSite.MainUrl, GersangSite.ApexUrl
    };
    // Cookie ownership can be known even when the restored login is not yet confirmed.
    private string? _owner;
    private bool _authenticated;

    public void RememberOrigin(Uri page)
    {
        if (GersangSite.IsGersangDomain(page))
            _origins.Add(page.GetLeftPart(UriPartial.Authority));
    }

    public async Task<SiteSession> PrepareAsync(string id, IAccountSessionBrowser<TCookie> browser, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string account = LoginIdComparer.NormalizeForComparison(id);
        _removed.Remove(account);
        if (_owner is null || string.Equals(_owner, account, StringComparison.OrdinalIgnoreCase))
        {
            SiteSession current = await VerifyAsync(browser, token);
            if (current.Matches(id) || current.Status == SiteSessionStatus.Unknown ||
                (current.Status == SiteSessionStatus.SignedOut && !_saved.ContainsKey(account)))
                return current;
        }

        await SwitchAsync(browser, account, token);
        return await VerifyAsync(browser, token);
    }

    private async Task<SiteSession> VerifyAsync(IAccountSessionBrowser<TCookie> browser, CancellationToken token)
    {
        SiteSession site = await SiteSession.ReadMainAsync(browser.ReadPageAsync, token);
        Apply(site);
        return site;
    }

    // A social provider has no known member ID until its interactive sign-in completes.
    public async Task<SiteSession> PrepareNewSessionAsync(IAccountSessionBrowser<TCookie> browser, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        await SwitchAsync(browser, null, token);
        return await VerifyAsync(browser, token);
    }

    private async Task SwitchAsync(IAccountSessionBrowser<TCookie> browser, string? target, CancellationToken token)
    {
        await browser.LeavePageAsync(token);
        bool IsSiteCookie(TCookie cookie) => GersangSite.IsGersangHost(browser.Domain(cookie).TrimStart('.'));
        var current = (await browser.ReadCookiesAsync(token)).Where(IsSiteCookie).ToArray();
        token.ThrowIfCancellationRequested();
        if (_authenticated && _owner is string previous && !_removed.Contains(previous) &&
            current.Any(cookie => browser.MemberId(cookie) is string id &&
                string.Equals(LoginIdComparer.NormalizeForComparison(id), previous, StringComparison.OrdinalIgnoreCase)))
        {
            _saved[previous] = current.Select(browser.Copy).ToArray();
        }

        _owner = null;
        foreach (var cookie in current)
            _origins.Add($"https://{browser.Domain(cookie).TrimStart('.')}");
        await browser.ResetStorageAndHistoryAsync(_origins.ToArray(), token);
        token.ThrowIfCancellationRequested();

        try
        {
            // Read again after the previous document and its origin storage are gone.
            var live = await browser.ReadCookiesAsync(token);
            token.ThrowIfCancellationRequested();
            foreach (var cookie in live.Where(IsSiteCookie))
                browser.Delete(cookie);

            if (target is not null && _saved.TryGetValue(target, out var saved))
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                foreach (var cookie in saved)
                    if (browser.IsValidAt(cookie, now))
                        browser.Restore(browser.Copy(cookie));
                _owner = target;
            }
        }
        finally
        {
            _authenticated = false;
            setLoginState(string.Empty);
        }
    }

    public void Apply(SiteSession site)
    {
        switch (site.Status)
        {
            case SiteSessionStatus.Authenticated:
                ArgumentException.ThrowIfNullOrWhiteSpace(site.Account);
                _owner = LoginIdComparer.NormalizeForComparison(site.Account);
                _authenticated = true;
                setLoginState(site.Account);
                break;
            case SiteSessionStatus.SignedOut:
                InvalidateActiveSession();
                setLoginState(string.Empty);
                break;
        }
    }

    public void InvalidateActiveSession()
    {
        // Retain the owner until its live origin storage has been cleared.
        _authenticated = false;
        if (_owner is string account)
            _saved.Remove(account);
    }

    public void Forget(string id)
    {
        string key = LoginIdComparer.NormalizeForComparison(id);
        _saved.Remove(key);
        _removed.Add(key);
    }

    public void Clear()
    {
        _owner = null;
        _authenticated = false;
        _saved.Clear();
        _removed.Clear();
    }
}
