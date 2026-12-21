namespace GersangStation.Shared.AccountSessions;

public static class GersangSite
{
    public const string MainUrl = "https://www.gersang.co.kr";
    public const string ApexUrl = "https://gersang.co.kr";
    public const string OtpUrl = "https://www.gersang.co.kr/member/otp.gs";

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
        return uri is not null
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
            || path.Equals("/main/index.gs", StringComparison.OrdinalIgnoreCase);
    }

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

            if (uri.Scheme != Uri.UriSchemeHttps || !IsGersangHost(uri.Host))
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

    public const string DetectAuthenticatedDomStateScript =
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
