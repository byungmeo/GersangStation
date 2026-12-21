using GersangStation.Shared.GersangWebsite.AccountSessions;

namespace GersangStation.Shared.GersangWebsite.Authentication;

public enum LoginPurpose { Browser, GameLaunch }
public enum LoginStage { CheckingSession, PreparingCredentials, CredentialsSubmitted, AwaitingOtp, OtpSubmitted }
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

    public void MarkCredentialsSubmitted()
    {
        if (Stage != LoginStage.PreparingCredentials)
            throw new InvalidOperationException("No login form is being prepared.");
        Stage = LoginStage.CredentialsSubmitted;
    }

    public bool TryBeginOtp(Uri? page)
    {
        if (Stage is not (LoginStage.CredentialsSubmitted or LoginStage.OtpSubmitted) || !GersangSite.IsOtpPage(page))
            return false;
        Stage = LoginStage.AwaitingOtp;
        return true;
    }

    // An OTP error can arrive from the form processing URL before the OTP page reloads.
    public bool TryRetryOtp()
    {
        if (Stage != LoginStage.OtpSubmitted)
            return false;
        Stage = LoginStage.AwaitingOtp;
        return true;
    }

    public void MarkOtpSubmitted()
    {
        if (Stage != LoginStage.AwaitingOtp)
            throw new InvalidOperationException("No OTP is pending.");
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
