using GersangStation.Shared.GersangWebsite.AccountSessions;
using GersangStation.Shared.GersangWebsite;
using GersangStation.Shared.GersangWebsite.Authentication;

namespace GersangStation.Modules;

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

// WebView callbacks belong to one submission. Never run modal UI inside a WebView callback.
internal sealed class LoginRequest : IDisposable
{
    private readonly LoginCoordinator login;
    private readonly LoginHost host;
    private readonly CancellationTokenSource lifetime;
    private readonly CancellationToken token;
    private readonly CancellationTokenRegistration registration;
    private int revision;

    public LoginRequest(LoginCoordinator login, LoginHost host, CancellationToken cancellation)
    {
        this.login = login;
        this.host = host;
        lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        token = lifetime.Token;
        registration = token.Register(login.Cancel);
    }

    public Task<LoginResult> Completion => login.Completion;
    public void Cancel() => lifetime.Cancel();
    public void Failed(string message) => login.Fail(message);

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
        catch (OperationCanceledException) { login.Cancel(); }
        catch (TimeoutException) { login.Timeout(); }
        catch (Exception ex) { login.Fault(ex); }
    }

    public void InvalidOtp(string message)
    {
        if (Completion.IsCompleted || !login.TryBeginOtpFailure()) return;
        revision++;
        Dispatch(() => login.RecoverOtpAsync(async () =>
        {
            await host.NotifyInvalidOtpAsync(message);
            await Task.Yield();
        }, PromptAsync, token.ThrowIfCancellationRequested));
    }

    private async Task PromptAsync(OtpPrompt prompt)
    {
        await host.PromptAsync(prompt);
        if (!Completion.IsCompleted && login.Stage == LoginStage.OtpSubmitted)
            Submitted(prompt.NavigationId);
    }

    public void DocumentLoaded(ulong id)
    {
        if (Completion.IsCompleted || login.Preparing || host.Current().Id != id) return;
        int version = ++revision;
        Dispatch(async () =>
        {
            var doc = host.Current();
            if (version != revision || !doc.Ready || doc.Id != id || !GersangSite.IsGersangDomain(doc.Page)) return;
            if (GersangSite.IsOtpPage(doc.Page))
            {
                if (login.TryPromptAsync(PromptAsync) is { } dialog) await dialog;
                return;
            }

            var next = await login.ObserveAsync(() => host.ObserveAsync(id, token), host.Apply,
                () => host.PrepareLaunchAsync(token),
                token.ThrowIfCancellationRequested);
            if (!Completion.IsCompleted && next == LoginNextStep.Wait && version == revision)
                Submitted(id);
        });
    }

    // A form can finish without a new document. A cookie is only a reason to check the
    // official page, never proof of login. Do not interrupt a pending redirect or POST.
    public void Submitted(ulong id)
    {
        int version = revision;
        Dispatch(async () =>
        {
            if (login.Preparing || version != revision || login.Stage is not (LoginStage.CredentialsSubmitted or LoginStage.OtpSubmitted)) return;
            var doc = host.Current();
            if (doc.Id != id || !doc.Ready || !GersangSite.IsGersangDomain(doc.Page)) return;
            if (!await host.HasMemberCookieAsync(token)) return;
            if (Completion.IsCompleted || version != revision || login.Preparing || !host.Current().IsCurrent(doc.Id)) return;
            await login.VerifyMainAsync(() => host.ReadMainAsync(token), host.Apply, token.ThrowIfCancellationRequested);
        });
    }
}
