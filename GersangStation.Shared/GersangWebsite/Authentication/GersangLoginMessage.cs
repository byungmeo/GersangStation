namespace GersangStation.Shared.GersangWebsite.Authentication;

public static class GersangLoginMessage
{
    public static LoginFailureReason Classify(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return LoginFailureReason.Unknown;

        // Preserve the order in which the browser handles overlapping website messages.
        if (IsOtpFailureMessage(message)) return LoginFailureReason.InvalidOtp;
        if (IsIpBlockedMessage(message)) return LoginFailureReason.IpBlocked;
        if (IsRetryBlockedMessage(message)) return LoginFailureReason.RetryBlocked;
        if (IsPasswordChangeRequiredMessage(message)) return LoginFailureReason.PasswordChangeRequired;
        if (IsCredentialFailureMessage(message)) return LoginFailureReason.InvalidCredentials;
        return LoginFailureReason.Unknown;
    }

    private static bool IsCredentialFailureMessage(string message)
        => message.Contains("아이디 또는 비밀번호 오류", StringComparison.OrdinalIgnoreCase)
            || message.Contains("아이디 또는 패스워드 오류", StringComparison.OrdinalIgnoreCase)
            || message.Contains("아이디 혹은 비밀번호 오류", StringComparison.OrdinalIgnoreCase)
            || message.Contains("아이디 혹은 패스워드 오류", StringComparison.OrdinalIgnoreCase);

    private static bool IsPasswordChangeRequiredMessage(string message)
        => message.Contains("연속", StringComparison.OrdinalIgnoreCase)
            && message.Contains("5회", StringComparison.OrdinalIgnoreCase)
            && message.Contains("오류", StringComparison.OrdinalIgnoreCase);

    private static bool IsIpBlockedMessage(string message)
        => message.Contains("IP", StringComparison.OrdinalIgnoreCase)
            && message.Contains("차단", StringComparison.OrdinalIgnoreCase)
            && message.Contains("고객센터", StringComparison.OrdinalIgnoreCase);

    private static bool IsRetryBlockedMessage(string message)
        => message.Contains("5초 후에 재로그인 가능합니다", StringComparison.OrdinalIgnoreCase);

    private static bool IsOtpFailureMessage(string message)
        => message.Contains("인증번호가 다릅니다", StringComparison.OrdinalIgnoreCase)
            || message.Contains("잘못된 암호입니다", StringComparison.OrdinalIgnoreCase);
}
