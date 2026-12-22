#:project ../GersangStation.Shared/GersangStation.Shared.csproj
#:property TargetFramework=net10.0-windows10.0.19041.0
#:property Platform=x64
#:property PublishAot=false
using System.Text.Json;
using GersangStation.Shared.GersangWebsite;
using GersangStation.Shared.GersangWebsite.AccountSessions;
using GersangStation.Shared.GersangWebsite.Authentication;

static void Check(bool passed, string scenario)
{
    if (!passed) throw new InvalidOperationException(scenario);
    Console.WriteLine($"PASS {scenario}");
}

var home = new Uri(GersangSite.MainUrl);
Check(GersangSite.IsGersangMainPage(home) && GersangSite.IsGersangMainPage(new(GersangSite.MainIndexUrl)), "main routes");
var loginPage = new Uri(home, "/member/login.gs?returnUrl=/member/loginCertUp.gs");
Check(GersangSite.IsLoginPage(loginPage) && GersangSite.CanSubmitLogin(loginPage) &&
      !GersangSite.IsPhoneVerificationPage(loginPage), "query does not change page identity");
Check(GersangSite.IsPhoneVerificationPage(new(home, "/member/loginCertUp.gs?from=login")) &&
      GersangSite.IsAccountConversionPage(new(home, "/member/convert.gs")) &&
      GersangSite.IsLogoutPage(new(home, "/member/logoutProc.gs")), "account routes");
Check(GersangSite.IsOtpPage(new(GersangSite.OtpUrl)) &&
      !GersangSite.CanSubmitLogin(new(GersangSite.OtpUrl)) &&
      !GersangSite.CanSubmitLogin(new(home, "/member/LOGIN.gs")) &&
      !GersangSite.CanSubmitLogin(new("http://www.gersang.co.kr/member/login.gs")) &&
      !GersangSite.IsLogoutPage(new("https://other.example/member/logoutProc.gs")) &&
      !GersangSite.IsOtpPage(new("/member/otp.gs", UriKind.Relative)), "submission and route boundaries");

foreach (var (message, expected) in new (string?, LoginFailureReason)[]
{
    ("아이디 또는 비밀번호 오류", LoginFailureReason.InvalidCredentials),
    ("아이디 혹은 비밀번호 오류", LoginFailureReason.InvalidCredentials),
    ("아이디 또는 패스워드 오류", LoginFailureReason.InvalidCredentials),
    ("아이디 혹은 패스워드 오류", LoginFailureReason.InvalidCredentials),
    ("인증번호가 다릅니다.", LoginFailureReason.InvalidOtp),
    ("잘못된 암호입니다", LoginFailureReason.InvalidOtp),
    ("연속 5회 오류", LoginFailureReason.PasswordChangeRequired),
    ("ip 차단 고객센터", LoginFailureReason.IpBlocked),
    ("5초 후에 재로그인 가능합니다.", LoginFailureReason.RetryBlocked),
    ("아이디 또는 비밀번호 오류. 5초 후에 재로그인 가능합니다.", LoginFailureReason.RetryBlocked),
    ("인증번호가 다릅니다. IP 차단 고객센터", LoginFailureReason.InvalidOtp),
    ("공지사항", LoginFailureReason.Unknown),
    (null, LoginFailureReason.Unknown)
})
    Check(GersangLoginMessage.Classify(message) == expected, $"message: {expected}");

const string sample = "테스트'\"\\\n";
foreach (var (script, field) in new[]
{
    (GersangLoginScripts.InputId(sample), "GSuserID"),
    (GersangLoginScripts.InputPassword(sample), "GSuserPW"),
    (GersangLoginScripts.InputOtp(sample), "GSotpNo")
})
{
    string prefix = $"document.getElementById('{field}').value = ";
    Check(script.StartsWith(prefix, StringComparison.Ordinal) &&
          JsonSerializer.Deserialize<string>(script[prefix.Length..]) == sample, $"serialized input: {field}");
}
Check(GersangLoginScripts.SubmitLogin == "document.getElementById('btn_Login').click()" &&
      GersangLoginScripts.SubmitOtp == "document.querySelector('form[action=\"otpProc.gs\"]').submit()", "submit actions");

var authenticated = new DomLoginState(false, true, false, null);
var signedOut = new SiteSession(SiteSessionStatus.SignedOut);
var unknown = new SiteSession(SiteSessionStatus.Unknown);
var a = SiteSession.FromPage(home, authenticated, "A");
Check(a.Matches(" %61 "), "normalized member ID");
Check(SiteSession.FromPage(home, authenticated, null) == unknown, "DOM alone cannot confirm identity");
Check(SiteSession.FromPage(new Uri(GersangSite.OtpUrl), authenticated, "A") == unknown, "OTP is inconclusive");
Check(SiteSession.FromPage(new Uri(home, "/member/login.gs"), null, null) == signedOut, "confirmed sign-out");
Check(!GersangSite.IsGersangDomain(new Uri("https://notgersang.co.kr")), "domain boundary");

var otherMember = new SiteSession(SiteSessionStatus.Authenticated, "B");
var otpPage = new Uri(GersangSite.OtpUrl);
var intermediate = new Uri(home, "/mypage/information.gs");
var external = new Uri("https://other.example/");
foreach (var purpose in new[] { LoginPurpose.Browser, LoginPurpose.GameLaunch })
{
    LoginAttempt Start() => new(" %61 ", purpose);
    Check(Start().CheckSession(a, home) == LoginNextStep.Complete, $"{purpose}: reuse matching session");
    Check(Start().CheckSession(a, intermediate) == (purpose == LoginPurpose.Browser
        ? LoginNextStep.Complete : LoginNextStep.Unverified), $"{purpose}: initial page requirement");
    Check(Start().CheckSession(otherMember, home) == LoginNextStep.Unverified &&
          Start().CheckSession(unknown, home) == LoginNextStep.Unverified, $"{purpose}: no login on mismatch or unknown");
    Check(Start().CheckSession(signedOut, external) == LoginNextStep.Unverified &&
          Start().CheckSession(signedOut, otpPage) == LoginNextStep.Unverified &&
          Start().CheckSession(signedOut, intermediate) == LoginNextStep.Unverified,
          $"{purpose}: only submit on permitted pages");
    var attempt = Start();
    Check(attempt.CheckSession(signedOut, loginPage) == LoginNextStep.SubmitCredentials &&
          attempt.Stage == LoginStage.PreparingCredentials, $"{purpose}: prepare after confirmed logout");
    Check(attempt.Observe(a, home) == LoginNextStep.Wait && attempt.TryBeginOtp(otpPage, 1) is null,
          $"{purpose}: ignore document before submission");
    attempt.MarkCredentialsSubmitted();
    Check(attempt.CheckSession(signedOut, home) == LoginNextStep.Wait &&
          attempt.Observe(signedOut, loginPage) == LoginNextStep.Wait &&
          attempt.Observe(signedOut, home) == LoginNextStep.Unverified, $"{purpose}: never resubmit on navigation");
    Check(attempt.Observe(a, home) == LoginNextStep.Complete &&
          attempt.Observe(otherMember, intermediate) == LoginNextStep.Unverified &&
          attempt.Observe(unknown, home) == LoginNextStep.Unverified &&
          attempt.Observe(unknown, intermediate) == LoginNextStep.Wait, $"{purpose}: post-login verification");
    Check(attempt.TryBeginOtp(external, 1) is null && !attempt.TryBeginOtpFailure(),
          $"{purpose}: unrelated page and unsubmitted failure ignored");
    var firstPrompt = attempt.TryBeginOtp(otpPage, 1)!;
    Check(!firstPrompt.IsRetry && attempt.TryBeginOtp(otpPage, 1) is null &&
          attempt.Stage == LoginStage.AwaitingOtp, $"{purpose}: single OTP prompt");
    using var dialogLifetime = CancellationTokenSource.CreateLinkedTokenSource(firstPrompt.Token);
    int dismissals = 0;
    using var registration = dialogLifetime.Token.Register(() => dismissals++);
    attempt.OnDocumentChanged(1);
    Check(!firstPrompt.Token.IsCancellationRequested, $"{purpose}: same document retains prompt");
    attempt.OnDocumentChanged(2);
    Check(firstPrompt.Token.IsCancellationRequested && attempt.Stage == LoginStage.CredentialsSubmitted,
          $"{purpose}: replacing document cancels the old prompt");
    Check(dismissals == 1, $"{purpose}: superseded dialog receives cancellation");
    var replacement = attempt.TryBeginOtp(otpPage, 2)!;
    attempt.ReleaseOtp(firstPrompt);
    Check(!replacement.IsRetry && !replacement.Token.IsCancellationRequested &&
          attempt.TryBeginOtp(otpPage, 2) is null, $"{purpose}: late cleanup cannot release new prompt");
    var newer = attempt.TryBeginOtp(otpPage, 3)!;
    Check(replacement.Token.IsCancellationRequested && !newer.Token.IsCancellationRequested,
          $"{purpose}: new DOM before old cleanup takes ownership");
    try
    {
        attempt.MarkOtpSubmitted(replacement);
        throw new InvalidOperationException("Replaced prompt submitted OTP");
    }
    catch (OperationCanceledException) { Check(true, $"{purpose}: stale submission rejected"); }

    attempt.MarkOtpSubmitted(newer);
    Check(attempt.Stage == LoginStage.OtpSubmitted && attempt.TryBeginOtp(otpPage, 3) is null,
          $"{purpose}: duplicate DOM after submit ignored");
    Check(attempt.TryBeginOtpFailure() && !attempt.TryBeginOtpFailure() &&
          attempt.TryBeginOtp(otpPage, 4) is null, $"{purpose}: error first reserves one notice");
    attempt.EndOtpFailure();
    var retry = attempt.TryBeginOtp(otpPage, 4)!;
    Check(retry.IsRetry && !attempt.TryBeginOtpFailure(), $"{purpose}: retry after notice requires countdown");
    attempt.MarkOtpSubmitted(retry);

    var early = attempt.TryBeginOtp(otpPage, 5)!;
    using var retryLifetime = CancellationTokenSource.CreateLinkedTokenSource(early.Token);
    Check(early.IsRetry && attempt.TryBeginOtpFailure() && early.Token.IsCancellationRequested &&
          !attempt.TryBeginOtpFailure(), $"{purpose}: reload first still shows failure once");
    Check(retryLifetime.IsCancellationRequested, $"{purpose}: late error interrupts retry countdown");
    attempt.ReleaseOtp(early);
    Check(attempt.Stage == LoginStage.OtpFailureNotice && attempt.TryBeginOtp(otpPage, 5) is null,
          $"{purpose}: no prompt competing with notice");
    attempt.EndOtpFailure();
    var late = attempt.TryBeginOtp(otpPage, 5)!;
    attempt.ReleaseOtp(early);
    Check(late.IsRetry && !late.Token.IsCancellationRequested && !attempt.TryBeginOtpFailure(),
          $"{purpose}: same document can retry after notice without duplicate");
    attempt.ReleaseOtp(late);
    var resumed = attempt.TryBeginOtp(otpPage, 6)!;
    Check(resumed.IsRetry && late.Token.IsCancellationRequested, $"{purpose}: interrupted retry recovers");
    attempt.MarkOtpSubmitted(resumed);
    Check(attempt.TryBeginOtpFailure(), $"{purpose}: subsequent submission gets a fresh notice");
    attempt.EndOtpFailure();
    Check(attempt.TryBeginOtp(new Uri(home, "/member/otpProc.gs"), 7) is null &&
          attempt.TryBeginOtp(otpPage, 8) is { IsRetry: true },
          $"{purpose}: notice before DOM waits for OTP form");
    attempt.CancelOtp();
    var samePage = attempt.TryBeginOtp(otpPage, 9)!;
    attempt.MarkOtpSubmitted(samePage);
    Check(attempt.TryBeginOtpFailure(), $"{purpose}: error without navigation");
    attempt.EndOtpFailure();
    var samePageRetry = attempt.TryBeginOtp(otpPage, 9)!;
    Check(samePageRetry.IsRetry, $"{purpose}: retry on original page");
    attempt.MarkOtpSubmitted(samePageRetry);

    var canceledLogin = Start();
    canceledLogin.CheckSession(signedOut, home);
    canceledLogin.MarkCredentialsSubmitted();
    var canceledPrompt = canceledLogin.TryBeginOtp(otpPage, 9)!;
    canceledLogin.CancelOtp();
    Check(canceledPrompt.Token.IsCancellationRequested && attempt.Stage == LoginStage.OtpSubmitted,
          $"{purpose}: cancellation stays with owning login");
    Check(attempt.Observe(a, intermediate) == (purpose == LoginPurpose.GameLaunch
        ? LoginNextStep.VerifyMainPage : LoginNextStep.Complete), $"{purpose}: OTP completion off main page");
    Check(attempt.Observe(a, home) == LoginNextStep.Complete, $"{purpose}: verified main page after OTP");
    Check(Start().CheckSession(signedOut, home) == LoginNextStep.SubmitCredentials &&
          Start().Observe(a, home) == LoginNextStep.Wait, $"{purpose}: independent attempts");
}

var submission = new LoginAttempt("A", LoginPurpose.Browser);
submission.CheckSession(signedOut, home);
var scripts = new List<string>();
Task Execute(string script)
{
    scripts.Add(script);
    return Task.CompletedTask;
}
await submission.SubmitCredentialsAsync("sample", Execute, () => { });
Check(scripts.SequenceEqual(new[] { GersangLoginScripts.InputId("A"), GersangLoginScripts.InputPassword("sample"),
    GersangLoginScripts.SubmitLogin }) && submission.Stage == LoginStage.CredentialsSubmitted, "credential script order");
var activePrompt = submission.TryBeginOtp(otpPage, 20)!;
await submission.SubmitOtpAsync(activePrompt, "12345678", Execute, () => { });
Check(scripts.Count == 5 && scripts[3] == GersangLoginScripts.InputOtp("12345678") &&
      scripts[4] == GersangLoginScripts.SubmitOtp && submission.Stage == LoginStage.OtpSubmitted, "OTP script order");
var interrupted = new LoginAttempt("A", LoginPurpose.Browser);
interrupted.CheckSession(signedOut, home);
scripts.Clear();
try
{
    await interrupted.SubmitCredentialsAsync("sample", Execute, () =>
    {
        if (scripts.Count == 1) throw new OperationCanceledException();
    });
    throw new Exception("replaced document accepted credentials");
}
catch (OperationCanceledException)
{
    Check(scripts.Count == 1, "replaced document never receives password or submit");
}
int lookups = 0;
Task<string?> Lookup(string _) => Task.FromResult<string?>(++lookups == 1 ? null : "A");
Check(await SiteSession.ObserveAsync(home, _ => Task.FromResult("{"), Lookup, () => { }) == unknown &&
    lookups == 0, "invalid DOM does not authenticate or query cookies");
Check(await SiteSession.ObserveAsync(home, _ => Task.FromResult(JsonSerializer.Serialize(authenticated)),
    Lookup, () => { }) == a && lookups == 2, "authenticated DOM checks member cookie on fallback origin");

// WinUI processes one document at a time. Waiting must not initiate navigation.
foreach (var purpose in new[] { LoginPurpose.Browser, LoginPurpose.GameLaunch })
{
    var request = new LoginAttempt("A", purpose);
    request.CheckSession(signedOut, home);
    request.MarkCredentialsSubmitted();
    var prompt = request.TryBeginOtp(otpPage, 1)!;
    await LoginFlow.RunOtpPromptAsync(request, prompt, p =>
    {
        request.MarkOtpSubmitted(p);
        return Task.CompletedTask;
    });

    int preparations = 0, checks = 0;
    Uri current = intermediate;
    Task<SiteSession> Prepare()
    {
        preparations++;
        current = home;
        return Task.FromResult(a);
    }
    Task<LoginNextStep> Resolve(SiteSession site) =>
        LoginFlow.ResolveAsync(request, site, () => current, Prepare, () => checks++);

    Check(await Resolve(unknown) == LoginNextStep.Wait && preparations == 0 && checks == 0 &&
          request.Stage == LoginStage.OtpSubmitted, $"{purpose}: inconclusive OTP document waits for the next event");
    Check(await Resolve(a) == LoginNextStep.Complete && preparations == (purpose == LoginPurpose.GameLaunch ? 1 : 0)
          && checks == preparations, $"{purpose}: only an off-main launch prepares the account again");
    current = home;
    Check(await Resolve(unknown) == LoginNextStep.Unverified && await Resolve(otherMember) == LoginNextStep.Unverified,
          $"{purpose}: inconclusive or mismatched main page fails");
    if (purpose != LoginPurpose.GameLaunch) continue;
    current = intermediate;
    Check(await LoginFlow.ResolveAsync(request, a, () => current, null, () => checks++) == LoginNextStep.Wait,
          "no launch preparation without an active slot");
    Check(await LoginFlow.ResolveAsync(request, a, () => current, () => Task.FromResult(a), () => checks++)
          == LoginNextStep.Unverified, "off-main verification never launches");
    try
    {
        await LoginFlow.ResolveAsync(request, a, () => current, Prepare, () => throw new OperationCanceledException());
        throw new Exception("stale launch resumed");
    }
    catch (OperationCanceledException) { Check(true, "stale launch blocked after preparation"); }
}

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
// Interactive SNS authentication starts without a target member ID.
browser.Live.Clear();
browser.Live.AddRange([first, other]);
sessions.Apply(a);
Check(await sessions.PrepareNewSessionAsync(browser, CancellationToken.None) == signedOut &&
      browser.Live.SequenceEqual([other]), "new social login leaves saved account and unrelated cookies intact");
browser.Live.Add(new Cookie(".gersang.co.kr", "socialMember"));
sessions.Apply(new SiteSession(SiteSessionStatus.Authenticated, "socialMember"));
Check((await Switch("A")).Matches("A") && (await Switch("socialMember")).Matches("socialMember"),
      "restore regular and social accounts by verified member ID");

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
