namespace GersangStation.Shared.GersangWebsite.Authentication;

public enum LoginFailureReason
{
    Unknown,
    InvalidCredentials,
    InvalidOtp,
    PasswordChangeRequired,
    IpBlocked,
    RetryBlocked
}
