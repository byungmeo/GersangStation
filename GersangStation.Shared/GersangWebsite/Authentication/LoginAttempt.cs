using GersangStation.Shared.GersangWebsite.AccountSessions;

namespace GersangStation.Shared.GersangWebsite.Authentication;

public enum LoginPurpose { Browser, GameLaunch }
public enum LoginStage { CheckingSession, PreparingCredentials, CredentialsSubmitted, AwaitingOtp, OtpSubmitted, OtpFailureNotice }
public enum LoginNextStep { Wait, SubmitCredentials, VerifyMainPage, Complete, Unverified }

/// <summary>One explicit account request. Discard it on completion or cancellation. Never stores passwords or OTPs.</summary>
public sealed class LoginAttempt
{
    public LoginAttempt(string accountId, LoginPurpose purpose)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountId);
        AccountId = accountId;
        Purpose = purpose;
    }

    public string AccountId { get; }
    public LoginPurpose Purpose { get; }
    public LoginStage Stage { get; private set; }

    /// <summary>Only a confirmed sign-out during initial verification can start credential submission.</summary>
    public LoginNextStep CheckSession(SiteSession site, Uri? page)
    {
        if (Stage != LoginStage.CheckingSession)
            return LoginNextStep.Wait;
        if (!GersangSite.IsGersangDomain(page))
            return LoginNextStep.Unverified;
        if (site.Matches(AccountId) && (Purpose == LoginPurpose.Browser || GersangSite.IsGersangMainPage(page)))
            return LoginNextStep.Complete;
        if (site.Status != SiteSessionStatus.SignedOut || !GersangSite.CanSubmitLogin(page))
            return LoginNextStep.Unverified;

        Stage = LoginStage.PreparingCredentials;
        return LoginNextStep.SubmitCredentials;
    }

    public async Task SubmitCredentialsAsync(string password, Func<string, Task> execute, Action ensureCurrent)
    {
        if (Stage != LoginStage.PreparingCredentials)
            throw new InvalidOperationException("No login form is being prepared.");
        ensureCurrent();
        await execute(GersangLoginScripts.InputId(AccountId));
        ensureCurrent();
        await execute(GersangLoginScripts.InputPassword(password));
        ensureCurrent();
        MarkCredentialsSubmitted();
        await execute(GersangLoginScripts.SubmitLogin);
    }

    public async Task SubmitOtpAsync(OtpPrompt prompt, string code, Func<string, Task> execute, Action ensureCurrent)
    {
        prompt.Token.ThrowIfCancellationRequested();
        ensureCurrent();
        await execute(GersangLoginScripts.InputOtp(code));
        prompt.Token.ThrowIfCancellationRequested();
        ensureCurrent();
        MarkOtpSubmitted(prompt);
        await execute(GersangLoginScripts.SubmitOtp);
    }

    public void MarkCredentialsSubmitted()
    {
        if (Stage != LoginStage.PreparingCredentials)
            throw new InvalidOperationException("No login form is being prepared.");
        Stage = LoginStage.CredentialsSubmitted;
    }

    private OtpPrompt? _prompt;
    private ulong? _submittedDocument;
    private bool _failureReported;

    // A replacement document can request input before the old dialog finishes closing.
    public OtpPrompt? TryBeginOtp(Uri? page, ulong navigationId)
    {
        if (Stage is not (LoginStage.CredentialsSubmitted or LoginStage.OtpSubmitted or LoginStage.AwaitingOtp)
            || !GersangSite.IsOtpPage(page) || _prompt?.NavigationId == navigationId
            || (_submittedDocument == navigationId && !_failureReported))
            return null;

        var previous = _prompt;
        var prompt = new OtpPrompt(navigationId, _submittedDocument.HasValue);
        _prompt = prompt;
        Stage = LoginStage.AwaitingOtp;
        previous?.Cancel();
        return prompt;
    }

    public void ReleaseOtp(OtpPrompt prompt)
    {
        if (!ReferenceEquals(_prompt, prompt))
            return;
        _prompt = null;
        Stage = _submittedDocument.HasValue ? LoginStage.OtpSubmitted : LoginStage.CredentialsSubmitted;
        prompt.Cancel();
    }

    public void OnDocumentChanged(ulong navigationId)
    {
        if (_prompt is { } prompt && prompt.NavigationId != navigationId)
            ReleaseOtp(prompt);
    }

    public void CancelOtp()
    {
        if (_prompt is { } prompt)
            ReleaseOtp(prompt);
    }

    public void MarkOtpSubmitted(OtpPrompt prompt)
    {
        if (!ReferenceEquals(_prompt, prompt))
            throw new OperationCanceledException("The OTP prompt was replaced.");
        _submittedDocument = prompt.NavigationId;
        _failureReported = false;
        _prompt = null;
        Stage = LoginStage.OtpSubmitted;
        prompt.Complete();
    }

    // The failure message and the next OTP document can arrive in either order.
    public bool TryBeginOtpFailure()
    {
        if (!_submittedDocument.HasValue || _failureReported)
            return false;
        _failureReported = true;
        Stage = LoginStage.OtpFailureNotice;
        var previous = _prompt;
        _prompt = null;
        previous?.Cancel();
        return true;
    }

    public void EndOtpFailure()
    {
        if (Stage == LoginStage.OtpFailureNotice)
            Stage = LoginStage.OtpSubmitted;
    }

    /// <summary>Intermediate documents may be inconclusive. Never resubmit credentials on navigation.</summary>
    public LoginNextStep Observe(SiteSession site, Uri? page)
    {
        if (Stage is LoginStage.CheckingSession or LoginStage.PreparingCredentials || !GersangSite.IsGersangDomain(page))
            return LoginNextStep.Wait;

        bool main = GersangSite.IsGersangMainPage(page);
        if (site.Matches(AccountId))
            return Purpose == LoginPurpose.GameLaunch && !main
                ? LoginNextStep.VerifyMainPage : LoginNextStep.Complete;

        return main || site.Status == SiteSessionStatus.Authenticated
            ? LoginNextStep.Unverified : LoginNextStep.Wait;
    }
}
