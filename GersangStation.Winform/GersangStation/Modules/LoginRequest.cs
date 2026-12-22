using GersangStation.Shared.GersangWebsite.AccountSessions;
using GersangStation.Shared.GersangWebsite;
using GersangStation.Shared.GersangWebsite.Authentication;

namespace GersangStation.Modules;

internal readonly record struct LoginDocument(ulong Id, Uri? Page, bool Ready);

/// <summary>All callbacks run on the host's browser thread.</summary>
internal sealed record LoginHost(
    Func<LoginDocument> Current,
    Func<ulong, CancellationToken, Task<SiteSession>> ObserveAsync,
    Func<CancellationToken, Task<bool>> HasMemberCookieAsync,
    Func<CancellationToken, Task<SiteSession>> ReadMainAsync,
    Func<CancellationToken, Task<SiteSession>> PrepareLaunchAsync,
    Action<SiteSession> Apply,
    Func<OtpPrompt, Task> PromptAsync,
    Func<string, Task> NotifyInvalidOtpAsync);

internal enum LoginOutcome { Authenticated, Unverified, Failed, TimedOut }
internal sealed record LoginResult(LoginOutcome Outcome, string? Account = null, string? Message = null);

// WebView callbacks belong to one submission. Never run modal UI inside a WebView callback.
internal sealed class LoginRequest : IDisposable
{
    private readonly LoginAttempt login;
    private readonly LoginHost host;
    private readonly bool discoverMember;
    private readonly CancellationTokenSource lifetime;
    private readonly CancellationToken token;
    private readonly CancellationTokenRegistration registration;
    private readonly TaskCompletionSource<LoginResult> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool verifying;
    private int revision;

    public LoginRequest(LoginAttempt login, LoginHost host, bool discoverMember, CancellationToken cancellation)
    {
        this.login = login;
        this.host = host;
        this.discoverMember = discoverMember;
        lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        token = lifetime.Token;
        registration = token.Register(() => {
            login.CancelOtp();
            completion.TrySetCanceled(token);
        });
    }

    public Task<LoginResult> Completion => completion.Task;
    public void Cancel() => lifetime.Cancel();
    public void Failed(string message) => completion.TrySetResult(new(LoginOutcome.Failed, Message: message));

    public void Dispose()
    {
        Cancel();
        registration.Dispose();
        lifetime.Dispose();
    }

    private async void Dispatch(Func<Task> handle)
    {
        try
        {
            await Task.Yield();
            if (!Completion.IsCompleted) await handle();
        }
        catch (OperationCanceledException) { completion.TrySetCanceled(); }
        catch (TimeoutException) { completion.TrySetResult(new(LoginOutcome.TimedOut)); }
        catch (Exception ex) { completion.TrySetException(ex); }
    }

    public void InvalidOtp(string message)
    {
        if (Completion.IsCompleted || !login.TryBeginOtpFailure()) return;
        revision++;
        Dispatch(async () =>
        {
            try { await host.NotifyInvalidOtpAsync(message); }
            finally { login.EndOtpFailure(); }
            await Task.Yield();
            token.ThrowIfCancellationRequested();
            var doc = host.Current();
            if (doc.Ready && GersangSite.IsOtpPage(doc.Page)) await PromptAsync(doc);
        });
    }

    private async Task PromptAsync(LoginDocument doc)
    {
        if (login.TryBeginOtp(doc.Page, doc.Id) is not { } prompt) return;
        await LoginFlow.RunOtpPromptAsync(login, prompt, host.PromptAsync);
        if (!Completion.IsCompleted && login.Stage == LoginStage.OtpSubmitted)
            Submitted(doc.Id);
    }

    public void DocumentLoaded(ulong id)
    {
        if (Completion.IsCompleted || verifying || host.Current().Id != id) return;
        int version = ++revision;
        Dispatch(async () =>
        {
            var doc = host.Current();
            if (version != revision || !doc.Ready || doc.Id != id || !GersangSite.IsGersangDomain(doc.Page)) return;
            if (GersangSite.IsOtpPage(doc.Page))
            {
                await PromptAsync(doc);
                return;
            }

            SiteSession site;
            try { site = await host.ObserveAsync(id, token); }
            catch (OperationCanceledException) when (!token.IsCancellationRequested && host.Current() != doc) { return; }
            if (Completion.IsCompleted || version != revision || host.Current() != doc) return;
            host.Apply(site);
            if (discoverMember && site.Status == SiteSessionStatus.Authenticated)
            {
                if (login.Purpose == LoginPurpose.GameLaunch && !GersangSite.IsGersangMainPage(doc.Page))
                    await VerifyLiveAsync(site.Account);
                else completion.TrySetResult(new(LoginOutcome.Authenticated, site.Account));
                return;
            }

            var next = await LoginFlow.ResolveAsync(login, site, () => host.Current().Page, () =>
            {
                verifying = true;
                return host.PrepareLaunchAsync(token);
            }, token.ThrowIfCancellationRequested);
            if (Completion.IsCompleted || version != revision) return;
            switch (next)
            {
                case LoginNextStep.Complete:
                    completion.TrySetResult(new(LoginOutcome.Authenticated, site.Account));
                    break;
                case LoginNextStep.Unverified:
                    completion.TrySetResult(new(LoginOutcome.Unverified));
                    break;
                case LoginNextStep.Wait:
                    Submitted(id);
                    break;
            }
        });
    }

    // A form can finish without a new document. A cookie is only a reason to check the
    // official page, never proof of login. Do not interrupt a pending redirect or POST.
    public void Submitted(ulong id)
    {
        int version = revision;
        Dispatch(async () =>
        {
            if (verifying || version != revision || login.Stage is not (LoginStage.CredentialsSubmitted or LoginStage.OtpSubmitted)) return;
            var doc = host.Current();
            if (doc.Id != id || !doc.Ready || !GersangSite.IsGersangDomain(doc.Page)) return;
            if (!await host.HasMemberCookieAsync(token)) return;
            if (Completion.IsCompleted || version != revision || verifying || host.Current() != doc) return;
            await VerifyLiveAsync(discoverMember ? null : login.AccountId);
        });
    }

    private async Task VerifyLiveAsync(string? expected)
    {
        verifying = true;
        var site = await host.ReadMainAsync(token);
        token.ThrowIfCancellationRequested();
        var doc = host.Current();
        if (Completion.IsCompleted) return;
        if (doc.Ready && GersangSite.IsGersangMainPage(doc.Page) &&
            site.Status == SiteSessionStatus.Authenticated && (expected == null || site.Matches(expected)))
        {
            host.Apply(site);
            completion.TrySetResult(new(LoginOutcome.Authenticated, site.Account));
        }
        else
        {
            if (site.Status == SiteSessionStatus.SignedOut) host.Apply(site);
            completion.TrySetResult(new(LoginOutcome.Unverified));
        }
    }
}
