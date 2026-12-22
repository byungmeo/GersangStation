using GersangStation.Modules;
using GersangStation.Shared.GersangWebsite;
using GersangStation.Shared.GersangWebsite.AccountSessions;
using GersangStation.Shared.GersangWebsite.Authentication;

static void Check(bool passed, string scenario)
{
    if (!passed) throw new InvalidOperationException(scenario);
    Console.WriteLine($"PASS {scenario}");
}

var home = new Uri(GersangSite.MainUrl);
var otpPage = new Uri(GersangSite.OtpUrl);
var intermediate = new Uri(home, "/mypage/information.gs");
var a = new SiteSession(SiteSessionStatus.Authenticated, "A");
var otherMember = new SiteSession(SiteSessionStatus.Authenticated, "B");
var signedOut = new SiteSession(SiteSessionStatus.SignedOut);
var unknown = new SiteSession(SiteSessionStatus.Unknown);

async Task CheckFlowAsync(LoginPurpose purpose, string scenario)
{
    LoginRequest flow = null!;
    using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    var document = new LoginDocument(1, home, true);
    var login = new LoginCoordinator("A", purpose, () => document);
    await login.StartAsync(() => Task.FromResult(signedOut), lifetime.Token.ThrowIfCancellationRequested);
    await login.SubmitCredentialsAsync("test", _ => Task.CompletedTask, lifetime.Token.ThrowIfCancellationRequested);
    document = new(1, otpPage, true);
    int reads = 0, prompts = 0, notices = 0;
    SiteSession? applied = null;
    var host = new LoginHost(
        () => document,
        (id, token) => Task.FromResult(scenario == "intermediate" ? unknown : a),
        ct => Task.FromResult(true),
        ct => SiteSession.ReadMainAsync((page, token) =>
        {
            reads++;
            if (!GersangSite.IsGersangMainPage(page)) throw new Exception("unexpected verification URI");
            document = new(3, page, true);
            if (scenario == "unknown first" && reads == 1) return Task.FromResult(unknown);
            if (scenario == "signed out") return Task.FromResult(signedOut);
            if (scenario == "timeout") throw new TimeoutException();
            if (scenario == "cancel during verification") flow.Cancel();
            return Task.FromResult(scenario == "wrong account" ? otherMember : a);
        }, ct),
        token =>
        {
            token.ThrowIfCancellationRequested();
            reads++;
            document = new(3, home, true);
            applied = a;
            return Task.FromResult(a);
        },
        site => applied = site,
        prompt =>
        {
            prompts++;
            if (prompts > 2 || prompt.IsRetry != (prompts == 2)) throw new Exception("unexpected OTP retry");
            if (scenario == "cancel prompt")
            {
                flow.Cancel();
                if (!prompt.Token.IsCancellationRequested) throw new Exception("prompt stayed open");
                return Task.CompletedTask;
            }
            login.SubmitOtpAsync(prompt, "123456", _ => Task.CompletedTask, lifetime.Token.ThrowIfCancellationRequested).GetAwaiter().GetResult();
            if (scenario == "retry" && prompts == 1)
            {
                flow.InvalidOtp("retry");
                flow.InvalidOtp("duplicate");
            }
            else if (scenario == "cancel")
                flow.Cancel();
            else if (scenario == "failure")
                flow.Failed("failed");
            else if (scenario is "retry" or "success" or "intermediate" or "off main")
            {
                document = new(2, scenario is "retry" or "success" ? home : intermediate, true);
                flow.DocumentLoaded(1);
                flow.DocumentLoaded(2);
            }
            return Task.CompletedTask;
        },
        message => { notices++; return Task.CompletedTask; });

    using var request = flow = new LoginRequest(login, host, lifetime.Token);
    if (scenario.StartsWith("ordinary"))
    {
        document = new(1, home, true);
        if (scenario == "ordinary same document") flow.Submitted(1);
        else if (scenario == "ordinary canceled")
        {
            flow.Cancel();
            flow.DocumentLoaded(1);
        }
        else flow.DocumentLoaded(1);
    }
    else flow.DocumentLoaded(1);
    string label = $"{purpose} flow: {scenario}";
    try
    {
        var result = await flow.Completion;
        var expected = scenario switch
        {
            "timeout" => LoginOutcome.TimedOut,
            "failure" => LoginOutcome.Failed,
            "wrong account" or "signed out" => LoginOutcome.Unverified,
            "ordinary canceled" or "cancel" or "cancel prompt" or "cancel during verification" => throw new Exception("canceled flow returned a result"),
            _ => LoginOutcome.Authenticated
        };
        int expectedReads = scenario switch
        {
            "unknown first" => 2,
            "ordinary same document" or "no navigation" or "intermediate" or "wrong account" or "signed out" or "timeout" => 1,
            "off main" when purpose == LoginPurpose.GameLaunch => 1,
            _ => 0
        };
        SiteSession? expectedSite = expected == LoginOutcome.Authenticated ? a : scenario == "signed out" ? signedOut : null;
        Check(result.Outcome == expected && reads == expectedReads &&
              result.Account == expectedSite?.Account && applied == expectedSite &&
              prompts == (scenario.StartsWith("ordinary") ? 0 : scenario == "retry" ? 2 : 1) &&
              notices == (scenario == "retry" ? 1 : 0), label);
    }
    catch (OperationCanceledException) when (!lifetime.IsCancellationRequested)
    {
        Check((scenario is "ordinary canceled" or "cancel" or "cancel prompt" or "cancel during verification") && applied == null, label);
    }
}

await Task.WhenAll(
    from purpose in new[] { LoginPurpose.Browser, LoginPurpose.GameLaunch }
    from scenario in new[] { "ordinary", "ordinary same document", "ordinary canceled", "success", "no navigation", "intermediate", "retry", "failure", "cancel",
        "off main", "unknown first", "wrong account", "signed out", "timeout", "cancel prompt", "cancel during verification" }
    select CheckFlowAsync(purpose, scenario));
