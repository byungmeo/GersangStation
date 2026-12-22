#:project ../GersangStation.Shared/GersangStation.Shared.csproj
#:property TargetFramework=net10.0-windows10.0.19041.0
#:property Platform=x64
#:property PublishAot=false
using GersangStation.Shared.GersangWebsite;
using GersangStation.Shared.GersangWebsite.AccountSessions;
using GersangStation.Shared.GersangWebsite.Authentication;

var home = new Uri(GersangSite.MainUrl);
var intermediate = new Uri(home, "/mypage/information.gs");
var otp = new Uri(GersangSite.OtpUrl);
var a = new SiteSession(SiteSessionStatus.Authenticated, "A");
var b = new SiteSession(SiteSessionStatus.Authenticated, "B");
var signedOut = new SiteSession(SiteSessionStatus.SignedOut);
var unknown = new SiteSession(SiteSessionStatus.Unknown);
static void Ensure() { }

foreach (var purpose in new[] { LoginPurpose.Browser, LoginPurpose.GameLaunch })
{
    void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        Console.WriteLine($"PASS {purpose} {name}");
    }

    var doc = new LoginDocument(1, home, true);
    LoginCoordinator NewRequest() => new("A", purpose, () => doc);
    async Task<LoginCoordinator> Start()
    {
        var login = NewRequest();
        await login.StartAsync(() => Task.FromResult(signedOut), Ensure);
        return login;
    }
    foreach (var destination in new[] { new Uri(home, "/?history=1"), new Uri(home, "/#notice"),
        intermediate, new Uri("https://example.com/") })
    {
        doc = new(1, home, true);
        var history = await Start();
        await history.SubmitCredentialsAsync("test", _ => Task.CompletedTask, Ensure);
        var observation = new TaskCompletionSource<SiteSession>();
        int reads = 0, writes = 0;
        var pending = history.ObserveAsync(() => observation.Task, _ => writes++, () =>
        {
            reads++;
            doc = new(2, home, true);
            return Task.FromResult(a);
        }, Ensure);
        doc = doc with { Page = destination };
        observation.SetResult(a);
        bool official = GersangSite.IsGersangDomain(destination);
        int expectedReads = purpose == LoginPurpose.GameLaunch && destination == intermediate ? 1 : 0;
        Check(await pending == (official ? LoginNextStep.Complete : LoginNextStep.Wait) &&
            history.Completion.IsCompleted == official && writes == (official ? 1 : 0) && reads == expectedReads,
            $"same document URL change to {destination}");
        history.Cancel();
    }

    doc = new(1, home, true);
    var cached = NewRequest();
    Check(await cached.StartAsync(() => Task.FromResult(a), Ensure) == LoginNextStep.Complete &&
        (await cached.Completion).Account == "A", "reuse session");
    var uncertain = NewRequest();
    Check(await uncertain.StartAsync(() => Task.FromResult(unknown), Ensure) == LoginNextStep.Unverified &&
        (await uncertain.Completion).Outcome == LoginOutcome.Unverified, "unknown session never submits");

    var request = await Start();
    var resume = new TaskCompletionSource();
    int scripts = 0;
    var submission = request.SubmitCredentialsAsync("test", _ => { scripts++; return resume.Task; }, Ensure);
    bool rejected = false;
    try { await request.SubmitCredentialsAsync("test", _ => Task.CompletedTask, Ensure); }
    catch (InvalidOperationException) { rejected = true; }
    Check(rejected, "duplicate credential submission stopped");
    request.Cancel();
    resume.SetResult();
    try { await submission; }
    catch (OperationCanceledException) { }
    Check(scripts == 1 && request.Completion.IsCanceled, "cancel between credential scripts");

    request = await Start();
    await request.SubmitCredentialsAsync("test", _ => Task.CompletedTask, Ensure);
    int applied = 0, preparations = 0;
    var old = new TaskCompletionSource<SiteSession>();
    Task<LoginNextStep> Observe(Task<SiteSession> result) => request.ObserveAsync(
        () => result, _ => applied++, () => {
            preparations++;
            doc = new(5, home, true);
            return Task.FromResult(a);
        }, Ensure);
    var stale = Observe(old.Task);
    doc = new(2, home, true);
    old.SetResult(b);
    Check(await stale == LoginNextStep.Wait && applied == 0, "obsolete document ignored");
    doc = new(2, intermediate, true);
    Check(await Observe(Task.FromResult(unknown)) == LoginNextStep.Wait && !request.Completion.IsCompleted &&
        preparations == 0, "inconclusive document does not navigate");
    Check(await Observe(Task.FromResult(a)) == LoginNextStep.Complete &&
        preparations == (purpose == LoginPurpose.GameLaunch ? 1 : 0), "main page verification policy");
    request.Cancel();
    Check(await Observe(Task.FromResult(b)) == LoginNextStep.Wait && applied == 2 &&
        (await request.Completion).Account == "A", "terminal result cannot be replaced");

    doc = new(6, home, true);
    request = await Start();
    await request.SubmitCredentialsAsync("test", _ => Task.CompletedTask, Ensure);
    doc = new(7, otp, true);
    await request.TryPromptAsync(p => request.SubmitOtpAsync(p, "123456", _ => Task.CompletedTask, Ensure))!;
    Check(request.TryBeginOtpFailure() && !request.TryBeginOtpFailure(), "one OTP failure notice");
    int retries = 0;
    await request.RecoverOtpAsync(() => {
        doc = new(8, otp, false);
        request.OnDocumentChanged(doc.Id);
        return Task.CompletedTask;
    }, _ => { retries++; return Task.CompletedTask; }, Ensure);
    Check(retries == 0, "retry waits for DOM");
    doc = doc with { Ready = true };
    await request.TryPromptAsync(p => {
        if (p.IsRetry) retries++;
        request.Cancel();
        return Task.CompletedTask;
    })!;
    Check(retries == 1 && request.Completion.IsCanceled && request.TryPromptAsync(_ => Task.CompletedTask) == null,
        "canceled OTP cannot reopen");

    doc = new(9, home, true);
    request = await Start();
    request.BeginInteractiveLogin(true);
    doc = new(10, intermediate, true);
    Check(await Observe(Task.FromResult(b)) == (purpose == LoginPurpose.GameLaunch
        ? LoginNextStep.Unverified : LoginNextStep.Complete), "interactive identity checked on main");
}
