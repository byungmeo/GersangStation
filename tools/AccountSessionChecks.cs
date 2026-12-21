#:project ../GersangStation.Shared/GersangStation.Shared.csproj
#:property TargetFramework=net10.0-windows10.0.19041.0
#:property Platform=x64
#:property PublishAot=false
using GersangStation.Shared.AccountSessions;

static void Check(bool passed, string scenario)
{
    if (!passed) throw new InvalidOperationException(scenario);
    Console.WriteLine($"PASS {scenario}");
}

var home = new Uri(GersangSite.MainUrl);
var authenticated = new DomLoginState(false, true, false, null);
var signedOut = new SiteSession(SiteSessionStatus.SignedOut);
var unknown = new SiteSession(SiteSessionStatus.Unknown);
var a = SiteSession.FromPage(home, authenticated, "A");
Check(a.Matches(" %61 "), "normalized member ID");
Check(SiteSession.FromPage(home, authenticated, null) == unknown, "DOM alone cannot confirm identity");
Check(SiteSession.FromPage(new Uri(GersangSite.OtpUrl), authenticated, "A") == unknown, "OTP is inconclusive");
Check(SiteSession.FromPage(new Uri(home, "/member/login.gs"), null, null) == signedOut, "confirmed sign-out");
Check(!GersangSite.IsGersangDomain(new Uri("https://notgersang.co.kr")), "domain boundary");

var nav = new AccountNavigationPolicy(home);
Check(nav.Accept(home.AbsoluteUri, 1, false, false), "initial navigation");
nav.MayRedirect = true;
Check(!nav.Accept("https://other.example", 2, false, false) &&
      !nav.Accept(home.AbsoluteUri, 2, true, false) &&
      !nav.Accept(home.AbsoluteUri, 2, false, true), "reject external, user and late redirects");
for (ulong i = 2; i <= 5; i++)
{
    nav.MayRedirect = true;
    Check(nav.Accept(home.AbsoluteUri, i, false, false) == (i <= 4), $"redirect budget {i - 1}");
}

string login = "";
var sessions = new AccountSessionManager<Cookie>(id => login = id);
var browser = new Browser();
Task<SiteSession> Switch(string id) => sessions.PrepareAsync(id, browser, CancellationToken.None);
var other = new Cookie("other.example", "unrelated");
var first = new Cookie(".gersang.co.kr", "A");
browser.Live.AddRange([other, first, new Cookie("www.gersang.co.kr", null, true)]);
Check((await Switch("a")).Matches("A") && browser.Resets == 0, "reuse verified current account");
browser.UnknownReads = 2;
Check(await Switch("a") == unknown && login == "A" && browser.LastPage?.AbsolutePath == "/main/index.gs" &&
      browser.Resets == 0, "retry unknown once and preserve active session");
Check(await Switch("B") == signedOut && browser.Live.SequenceEqual([other]), "only site cookies cleared");
browser.Live.Add(new Cookie("gersang.co.kr", "B"));
sessions.Apply(new SiteSession(SiteSessionStatus.Authenticated, "B"));
browser.UnknownReads = 2;
Check(await Switch("A") == unknown && login == "" && browser.Live.SequenceEqual([other, first]) &&
      !ReferenceEquals(browser.Live.Last(), first), "restore unexpired copies without claiming login");
Check((await Switch("B")).Matches("B"), "switch away after inconclusive restore");
Check((await Switch("A")).Matches("A"), "saved session survives inconclusive verification");
sessions.Forget("a");
Check((await Switch("B")).Matches("B") && await Switch("A") == signedOut, "forgotten account is not saved again");
Check((await Switch("B")).Matches("B"), "other account remains available");
sessions.Apply(signedOut);
await Switch("A");
Check(await Switch("B") == signedOut, "confirmed sign-out invalidates saved session");

browser.Live.Add(first);
sessions.Apply(a);
await Switch("B");
sessions.Clear();
Check(await Switch("A") == signedOut, "maintenance clears saved sessions");
using var canceled = new CancellationTokenSource();
canceled.Cancel();
try
{
    await sessions.PrepareAsync("B", browser, canceled.Token);
    throw new InvalidOperationException("Cancellation ignored");
}
catch (OperationCanceledException) { Check(true, "canceled operation"); }

sealed record Cookie(string Domain, string? Member, bool Expired = false);

sealed class Browser : IAccountSessionBrowser<Cookie>
{
    public List<Cookie> Live { get; } = [];
    public int UnknownReads, Resets;
    public Uri? LastPage;
    public Task<SiteSession> ReadPageAsync(Uri page, CancellationToken token)
    {
        LastPage = page;
        var member = Live.FirstOrDefault(c => GersangSite.IsGersangHost(c.Domain.TrimStart('.')))?.Member;
        return Task.FromResult(UnknownReads-- > 0 ? new SiteSession(SiteSessionStatus.Unknown) :
            member == null ? new SiteSession(SiteSessionStatus.SignedOut) :
            new SiteSession(SiteSessionStatus.Authenticated, member));
    }

    public Task LeavePageAsync(CancellationToken token) => Task.CompletedTask;
    public Task<IReadOnlyList<Cookie>> ReadCookiesAsync(CancellationToken token) =>
        Task.FromResult<IReadOnlyList<Cookie>>(Live.ToArray());
    public string Domain(Cookie cookie) => cookie.Domain;
    public string? MemberId(Cookie cookie) => cookie.Member;
    public Cookie Copy(Cookie cookie) => cookie with { };
    public bool IsValidAt(Cookie cookie, long unixSeconds) => !cookie.Expired;
    public void Delete(Cookie cookie) => Live.Remove(cookie);
    public void Restore(Cookie cookie) => Live.Add(cookie);
    public Task ResetStorageAndHistoryAsync(IEnumerable<string> origins, CancellationToken token)
    {
        if (origins.Any(o => !GersangSite.IsGersangDomain(new Uri(o))))
            throw new InvalidOperationException("Unrelated storage reset");
        Resets++;
        return Task.CompletedTask;
    }
}
