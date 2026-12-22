using GersangStation.Shared.GersangWebsite.AccountSessions;

namespace GersangStation.Shared.GersangWebsite.Authentication;

public readonly record struct LoginDocument(ulong Id, Uri? Page, bool Ready)
{
    // History changes can change the URL without loading another DOM.
    public bool IsCurrent(ulong navigationId) =>
        Ready && Id == navigationId && GersangSite.IsGersangDomain(Page);
}
public enum LoginOutcome { Authenticated, Unverified, Failed, TimedOut }
public sealed record LoginResult(LoginOutcome Outcome, string? Account = null, string? Message = null);

/// <summary>One explicit browser or launch request. Drive document and dialog events on the browser thread.</summary>
public sealed class LoginCoordinator(string accountId, LoginPurpose purpose, Func<LoginDocument> current)
{
    private readonly LoginAttempt attempt = new(accountId, purpose);
    private readonly TaskCompletionSource<LoginResult> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int revision;
    private bool preparing;
    private bool identifyOnSignIn;
    private bool submissionStarted;

    public string AccountId => attempt.AccountId;
    public LoginPurpose Purpose => attempt.Purpose;
    public LoginStage Stage => attempt.Stage;
    public Task<LoginResult> Completion => completion.Task;
    public bool Preparing => preparing;

    public async Task<LoginNextStep> StartAsync(Func<Task<SiteSession>> prepare, Action ensureCurrent)
    {
        if (preparing || Stage != LoginStage.CheckingSession || Completion.IsCompleted)
            throw new InvalidOperationException("Login request already started.");
        preparing = true;
        try
        {
            var site = await prepare();
            EnsureActive();
            ensureCurrent();
            return Finish(attempt.CheckSession(site, current().Page), site);
        }
        finally { preparing = false; }
    }

    private void EnsureActive()
    {
        if (Completion.IsCompleted) throw new OperationCanceledException("Login request ended.");
    }

    private void BeginSubmission()
    {
        EnsureActive();
        if (submissionStarted || Stage != LoginStage.PreparingCredentials)
            throw new InvalidOperationException("No login submission is pending.");
        submissionStarted = true;
    }

    public Task SubmitCredentialsAsync(string password, Func<string, Task> execute, Action ensureCurrent)
    {
        BeginSubmission();
        return attempt.SubmitCredentialsAsync(password, execute, () => { EnsureActive(); ensureCurrent(); });
    }

    public void BeginInteractiveLogin(bool identifyOnSignIn)
    {
        BeginSubmission();
        attempt.MarkCredentialsSubmitted();
        this.identifyOnSignIn = identifyOnSignIn;
    }

    public Task SubmitOtpAsync(OtpPrompt prompt, string code, Func<string, Task> execute, Action ensureCurrent) =>
        attempt.SubmitOtpAsync(prompt, code, execute, () => { EnsureActive(); ensureCurrent(); });

    public void OnDocumentChanged(ulong id) => attempt.OnDocumentChanged(id);

    public Task? TryPromptAsync(Func<OtpPrompt, Task> show)
    {
        if (Completion.IsCompleted || preparing) return null;
        var doc = current();
        if (!doc.Ready || attempt.TryBeginOtp(doc.Page, doc.Id) is not { } prompt) return null;
        return LoginFlow.RunOtpPromptAsync(attempt, prompt, show);
    }

    // Claim the failure synchronously before the host defers its dialog outside WebView's callback.
    public bool TryBeginOtpFailure()
    {
        if (Completion.IsCompleted || !attempt.TryBeginOtpFailure()) return false;
        revision++;
        return true;
    }

    public async Task RecoverOtpAsync(Func<Task> notify, Func<OtpPrompt, Task> show, Action ensureCurrent)
    {
        if (Completion.IsCompleted || Stage != LoginStage.OtpFailureNotice) return;
        try { await notify(); }
        finally { attempt.EndOtpFailure(); }
        if (Completion.IsCompleted) return;
        ensureCurrent();
        if (TryPromptAsync(show) is { } retry) await retry;
    }

    // Passive page observations never start a login. Only the newest live document may finish one.
    public async Task<LoginNextStep> ObserveAsync(Func<Task<SiteSession>> observe, Action<SiteSession> apply,
        Func<Task<SiteSession>>? prepareLaunch, Action ensureCurrent)
    {
        if (Completion.IsCompleted || preparing || Stage is LoginStage.CheckingSession or LoginStage.PreparingCredentials)
            return LoginNextStep.Wait;
        var doc = current();
        if (!doc.Ready || !GersangSite.IsGersangDomain(doc.Page)) return LoginNextStep.Wait;
        int version = ++revision;
        SiteSession site;
        try { site = await observe(); }
        catch (OperationCanceledException) when (Completion.IsCompleted || version != revision || !current().IsCurrent(doc.Id))
        {
            return LoginNextStep.Wait;
        }
        if (Completion.IsCompleted || version != revision || !current().IsCurrent(doc.Id)) return LoginNextStep.Wait;
        ensureCurrent();
        apply(site);
        if (Completion.IsCompleted || version != revision) return LoginNextStep.Wait;
        if (identifyOnSignIn && site.Status == SiteSessionStatus.Authenticated && !string.IsNullOrWhiteSpace(site.Account))
        {
            if (Purpose == LoginPurpose.Browser || GersangSite.IsGersangMainPage(current().Page))
                return Finish(LoginNextStep.Complete, site);
            if (prepareLaunch == null) return LoginNextStep.Wait;
            return await VerifyMainAsync(prepareLaunch, apply, ensureCurrent, site.Account);
        }

        async Task<SiteSession> PrepareLaunchAsync()
        {
            preparing = true;
            try { return await prepareLaunch!(); }
            finally { preparing = false; }
        }

        var next = await LoginFlow.ResolveAsync(attempt, site, () => current().Page,
            prepareLaunch == null ? null : PrepareLaunchAsync, () => { EnsureActive(); ensureCurrent(); });
        if (Completion.IsCompleted || version != revision) return LoginNextStep.Wait;
        return Finish(next, site);
    }

    // The host decides when a fresh verification is warranted. A cookie alone cannot complete a request.
    public Task<LoginNextStep> VerifyMainAsync(Func<Task<SiteSession>> readMain,
        Action<SiteSession> apply, Action ensureCurrent) =>
        VerifyMainAsync(readMain, apply, ensureCurrent, identifyOnSignIn ? null : AccountId);

    private async Task<LoginNextStep> VerifyMainAsync(Func<Task<SiteSession>> readMain,
        Action<SiteSession> apply, Action ensureCurrent, string? expected)
    {
        if (Completion.IsCompleted || preparing ||
            Stage is not (LoginStage.CredentialsSubmitted or LoginStage.OtpSubmitted)) return LoginNextStep.Wait;
        int version = ++revision;
        preparing = true;
        try
        {
            var site = await readMain();
            if (Completion.IsCompleted || version != revision) return LoginNextStep.Wait;
            ensureCurrent();
            var doc = current();
            bool verified = doc.Ready && GersangSite.IsGersangMainPage(doc.Page) &&
                site.Status == SiteSessionStatus.Authenticated && !string.IsNullOrWhiteSpace(site.Account) &&
                (expected == null || site.Matches(expected));
            if (verified || site.Status == SiteSessionStatus.SignedOut) apply(site);
            return Finish(verified ? LoginNextStep.Complete : LoginNextStep.Unverified, site);
        }
        finally { preparing = false; }
    }

    private LoginNextStep Finish(LoginNextStep next, SiteSession site)
    {
        if (next == LoginNextStep.Complete) Complete(new(LoginOutcome.Authenticated, site.Account));
        if (next == LoginNextStep.Unverified) Complete(new(LoginOutcome.Unverified));
        return next;
    }

    public void Fail(string message) => Complete(new(LoginOutcome.Failed, Message: message));
    public void Timeout() => Complete(new(LoginOutcome.TimedOut));

    private void Complete(LoginResult result)
    {
        if (completion.TrySetResult(result)) attempt.CancelOtp();
    }

    public void Cancel()
    {
        if (completion.TrySetCanceled()) attempt.CancelOtp();
    }

    public void Fault(Exception error)
    {
        if (completion.TrySetException(error)) attempt.CancelOtp();
    }
}
