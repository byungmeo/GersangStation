using GersangStation.Shared.GersangWebsite.AccountSessions;

namespace GersangStation.Shared.GersangWebsite.Authentication;

/// <summary>Processes one observed document. Waiting never schedules navigation or a deadline.</summary>
public static class LoginFlow
{
    public static async Task<LoginNextStep> ResolveAsync(LoginAttempt login, SiteSession site,
        Func<Uri?> currentPage, Func<Task<SiteSession>>? prepareLaunch, Action ensureCurrent)
    {
        var next = login.Observe(site, currentPage());
        if (next != LoginNextStep.VerifyMainPage) return next;
        if (prepareLaunch is null) return LoginNextStep.Wait;

        var main = await prepareLaunch();
        ensureCurrent();
        return login.Observe(main, currentPage()) == LoginNextStep.Complete
            ? LoginNextStep.Complete : LoginNextStep.Unverified;
    }

    public static async Task RunOtpPromptAsync(LoginAttempt login, OtpPrompt prompt, Func<OtpPrompt, Task> show)
    {
        try { await show(prompt); }
        catch (OperationCanceledException) when (prompt.Token.IsCancellationRequested)
        {
            // A replacement document or late failure superseded this prompt.
        }
        finally { login.ReleaseOtp(prompt); }
    }
}
