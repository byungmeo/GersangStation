namespace GersangStation.Shared.GersangWebsite;

public static class GersangSite
{
    public const string MainUrl = "https://www.gersang.co.kr";
    public const string ApexUrl = "https://gersang.co.kr";
    private const string MainIndexPath = "/main/index.gs";
    private const string LoginPath = "/member/login.gs";
    private const string OtpPath = "/member/otp.gs";
    public const string MainIndexUrl = MainUrl + MainIndexPath;
    public const string OtpUrl = MainUrl + OtpPath;
    public const string IpBlockedFaqUrl = MainUrl + "/customer/faq_view.gs?str_thread=00&str_sthread=&str_word=IP&cateUid=52&uid=373&page=1";

    public static bool IsMemberIdCookie(string name) => name.Equals("memberID", StringComparison.OrdinalIgnoreCase);

    public static bool IsGersangHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
            return false;

        return host.Equals("gersang.co.kr", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".gersang.co.kr", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsGersangDomain(Uri? uri)
    {
        return uri is { IsAbsoluteUri: true }
            && uri.Scheme == Uri.UriSchemeHttps
            && IsGersangHost(uri.Host);
    }

    /// <summary>
    /// 현재 URI가 거상 공식 메인 페이지인지 확인합니다.
    /// </summary>
    public static bool IsGersangMainPage(Uri? uri)
    {
        if (!IsGersangDomain(uri))
            return false;

        string path = uri!.AbsolutePath;
        return string.IsNullOrEmpty(path)
            || path == "/"
            || path.Equals(MainIndexPath, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsLoginPage(Uri? uri) =>
        IsGersangDomain(uri) && uri!.AbsolutePath.Equals(LoginPath, StringComparison.OrdinalIgnoreCase);

    // Credential submission requires the exact login path, even when observing a sign-out accepts other casing.
    public static bool CanSubmitLogin(Uri? uri) =>
        IsGersangMainPage(uri) || (IsGersangDomain(uri) && uri!.AbsolutePath == LoginPath);

    public static bool IsLogoutPage(Uri? uri) =>
        IsGersangDomain(uri) && uri!.AbsolutePath.Equals("/member/logoutProc.gs", StringComparison.OrdinalIgnoreCase);

    public static bool IsOtpPage(Uri? uri) =>
        IsGersangDomain(uri) && uri!.AbsolutePath == OtpPath;

    public static bool IsPhoneVerificationPage(Uri? uri) =>
        IsGersangDomain(uri) && uri!.AbsolutePath.Equals("/member/loginCertUp.gs", StringComparison.OrdinalIgnoreCase);

    public static bool IsAccountConversionPage(Uri? uri) =>
        IsGersangDomain(uri) && uri!.AbsolutePath == "/member/convert.gs";

    /// <summary>
    /// 현재 위치와 대표 URL을 조합해 memberID 쿠키가 저장될 수 있는 조회 후보를 만듭니다.
    /// </summary>
    public static IReadOnlyList<string> BuildCookieLookupUris(string? currentSource)
    {
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        List<string> candidates = [];

        void Add(string? rawUri)
        {
            if (!Uri.TryCreate(rawUri, UriKind.Absolute, out Uri? uri))
                return;

            if (!IsGersangDomain(uri))
                return;

            string normalizedUri = uri.GetLeftPart(UriPartial.Path);
            if (seen.Add(normalizedUri))
                candidates.Add(normalizedUri);
        }

        Add(currentSource);
        Add(MainUrl);
        Add(ApexUrl);
        Add(OtpUrl);

        return candidates;
    }

    public static string CreateStorageResetScript() =>
        $$"""
            (() => {
                const host = location.hostname;
                if (location.protocol !== "https:" ||
                    (host !== "gersang.co.kr" && !host.endsWith(".gersang.co.kr"))) return;
                const key = "__gersangstation_browser_context";
                const generation = "{{Guid.NewGuid():N}}";
                if (sessionStorage.getItem(key) !== generation) {
                    sessionStorage.clear();
                    sessionStorage.setItem(key, generation);
                }
            })()
            """;
}
