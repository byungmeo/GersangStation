using System.Text.Json;

namespace GersangStation.Shared.GersangWebsite.Authentication;

public static class GersangLoginScripts
{
    public const string SubmitLogin = "document.getElementById('btn_Login').click()";
    public const string SubmitOtp = "document.querySelector('form[action=\"otpProc.gs\"]').submit()";

    public static string InputId(string id) => $"document.getElementById('GSuserID').value = {JsonSerializer.Serialize(id)}";
    public static string InputPassword(string password) => $"document.getElementById('GSuserPW').value = {JsonSerializer.Serialize(password)}";
    public static string InputOtp(string otpCode) => $"document.getElementById('GSotpNo').value = {JsonSerializer.Serialize(otpCode)}";

    public const string DetectLoginState =
        """
        (() => {
            const headerMember = document.querySelector('.top_wrap .member');
            const hasHeaderLoginLink = !!headerMember?.querySelector('a[href*="/member/login.gs"]');
            const hasHeaderLogoutLink = !!headerMember?.querySelector('a[href*="logoutProc.gs"]');
            const hasHeaderMyPageLink = !!headerMember?.querySelector('a[href*="/mypage/information.gs"]');

            return {
                HasHeaderLoginLink: hasHeaderLoginLink,
                HasHeaderLogoutLink: hasHeaderLogoutLink,
                HasHeaderMyPageLink: hasHeaderMyPageLink,
                LocationHref: window.location.href
            };
        })()
        """;
}
