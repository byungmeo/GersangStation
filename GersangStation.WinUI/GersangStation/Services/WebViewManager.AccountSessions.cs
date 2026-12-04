using Core;
using Microsoft.Web.WebView2.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GersangStation.Services;

public sealed partial class WebViewManager
{
    private static readonly Uri GersangMainUri = new(Url_Gersang_Main);
    private static readonly Uri GersangMainIndexUri = new(GersangMainUri, "/main/index.gs");
    private readonly Dictionary<string, CoreWebView2Cookie[]> _accountCookies = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _removedAccountKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _gersangOrigins = new(StringComparer.OrdinalIgnoreCase)
    {
        Url_Gersang_Main, Url_Gersang_Main_Apex
    };
    private string? _siteStorageResetScript;
    private string? _cookieAccount;
    private string? _displayedHtmlContent;
    private BrowserDestination? _postLoginDestination;

    public bool IsPreparingAccountSession => _session.IsPreparingAccountSession;

    private enum SiteSessionStatus { Unknown, SignedOut, Authenticated }
    private sealed record SiteSession(SiteSessionStatus Status, string? Account = null)
    {
        internal bool Matches(string account) =>
            Status == SiteSessionStatus.Authenticated && LoginIdComparer.EqualsForComparison(Account, account);
    }

    private sealed record BrowserDestination(Uri? Url, string? Html);

    private BrowserDestination? CaptureBrowserDestination()
    {
        if (_pendingHtmlContent is string pendingHtml)
            return new(null, pendingHtml);
        if (_pendingNavigationUri is Uri pendingUri)
            return new(pendingUri, null);
        if (_isDisplayingHtmlDocument && _displayedHtmlContent is string html)
            return new(null, html);
        return GetBrowserUrl(_webview.Source) is Uri uri ? new(uri, null) : null;
    }

    private static Uri? GetBrowserUrl(Uri? uri) =>
        uri?.Scheme is "http" or "https" ? uri : null;

    private void ReturnToRequestedPage()
    {
        BrowserDestination? destination = _postLoginDestination;
        _postLoginDestination = null;
        if (destination?.Html is string html)
        {
            _displayedHtmlContent = html;
            _isDisplayingHtmlDocument = true;
            _session.NavigateToHtml(html);
        }
        else if (destination?.Url is Uri uri && uri != _webview.Source)
        {
            _isDisplayingHtmlDocument = false;
            _displayedHtmlContent = null;
            _session.NavigateFresh(uri);
        }
    }

    private async Task<SiteSession> PrepareAccountSessionAsync(string id, GameLaunchAttempt? attempt)
    {
        CancellationToken workToken = _session.OperationToken;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(workToken,
            attempt?.Token ?? CancellationToken.None);
        CancellationToken token = cancellation.Token;
        EnsureLaunchAttempt(attempt);
        var core = _session.GetReadyCore();
        string account = LoginIdComparer.NormalizeForComparison(id);
        _removedAccountKeys.Remove(account);

        _session.BeginAccountSessionPreparation();
        OnPropertyChanged(nameof(IsPreparingAccountSession));
        try
        {
            _initialHomeNavigationCompleted = true;
            _pendingNavigationUri = null;
            _pendingHtmlContent = null;
            _isDisplayingHtmlDocument = false;
            _displayedHtmlContent = null;

            if (string.Equals(_cookieAccount, account, StringComparison.OrdinalIgnoreCase) || _cookieAccount is null)
            {
                SiteSession current = await VerifyAccountSessionAsync(token);
                ApplySiteSession(current);
                if (current.Matches(account) || current.Status == SiteSessionStatus.Unknown)
                    return current;
                if (current.Status == SiteSessionStatus.SignedOut && !_accountCookies.ContainsKey(account))
                    return current;
            }

            await SwitchSiteCookiesAsync(core, account, token);
            SiteSession restored = await VerifyAccountSessionAsync(token);
            ApplySiteSession(restored);
            return restored;
        }
        finally
        {
            _session.EndAccountSessionPreparation();
            IsBusy = TryingLogin || TryingLogout || TryingGameStart;
            OnPropertyChanged(nameof(IsPreparingAccountSession));
        }
    }

    private async Task<SiteSession> VerifyAccountSessionAsync(CancellationToken token)
    {
        SiteSession site = await ReadAccountPageAsync(GersangMainUri, token);
        if (site.Status != SiteSessionStatus.Unknown)
            return site;

        // A canceled or unreadable document can still have a valid session. Check the
        // canonical main page once with the same cookies before changing login state.
        return await ReadAccountPageAsync(GersangMainIndexUri, token);
    }

    private async Task<SiteSession> ReadAccountPageAsync(Uri page, CancellationToken token)
    {
        try
        {
            await _session.NavigateForAccountAsync(page, IsGersangDomain, token);
            return await ObserveSiteSessionAsync(token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            Debug.WriteLine($"[WebViewManager] Account verification interrupted at {page.AbsolutePath}; navigation={_session.NavigationId}, DOM ready={_session.IsDocumentReady}.");
            return new(SiteSessionStatus.Unknown);
        }
    }

    private async Task SwitchSiteCookiesAsync(CoreWebView2 core, string targetAccount, CancellationToken token)
    {
        await _session.NavigateForAccountAsync(new Uri("about:blank"), static _ => false, token);
        var manager = core.CookieManager;
        CoreWebView2Cookie[] current = await GetGersangCookiesAsync(manager, token);
        if (LoggedIn && _cookieAccount is string previous && !_removedAccountKeys.Contains(previous)
            && current.Any(cookie =>
                IsMemberIdCookie(cookie) && string.Equals(LoginIdComparer.NormalizeForComparison(cookie.Value), previous, StringComparison.OrdinalIgnoreCase)))
        {
            _accountCookies[previous] = current.Select(manager.CopyCookie).ToArray();
        }

        _cookieAccount = null;
        foreach (CoreWebView2Cookie cookie in current)
            _gersangOrigins.Add($"https://{cookie.Domain.TrimStart('.')}");

        foreach (string origin in _gersangOrigins)
        {
            token.ThrowIfCancellationRequested();
            string parameters = JsonSerializer.Serialize(new
            {
                origin,
                storageTypes = "local_storage,indexeddb,cache_storage,service_workers"
            });
            // 수정 작업이 끝나야 정리나 다음 전환이 동일한 저장소를 사용할 수 있습니다.
            await core.CallDevToolsProtocolMethodAsync("Storage.clearDataForOrigin", parameters);
        }
        token.ThrowIfCancellationRequested();

        await ResetGersangSessionStorageAsync(core);
        token.ThrowIfCancellationRequested();

        // 라이브 탐색 기록에는 이전 계정의 문서가 남을 수 있습니다.
        await core.CallDevToolsProtocolMethodAsync("Page.resetNavigationHistory", "{}");
        token.ThrowIfCancellationRequested();

        try
        {
            foreach (CoreWebView2Cookie cookie in await GetGersangCookiesAsync(manager, token))
                manager.DeleteCookie(cookie);

            if (_accountCookies.TryGetValue(targetAccount, out var saved))
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                foreach (CoreWebView2Cookie cookie in saved)
                    if (cookie.IsSession || cookie.Expires > now)
                        manager.AddOrUpdateCookie(manager.CopyCookie(cookie));

                // Keep the owner distinct from the last confirmed login. A failed
                // verification must still allow switching to another saved account.
                _cookieAccount = targetAccount;
            }
        }
        catch
        {
            // 중간 실패 시 다음 요청은 새 페이지에서 실제 계정을 다시 확인합니다.
            SetLoginState(string.Empty);
            throw;
        }
        SetLoginState(string.Empty);
    }

    private async Task ResetGersangSessionStorageAsync(CoreWebView2 core)
    {
        // An origin's sessionStorage survives navigating to another site in this WebView.
        // Clear it before the first script runs when that origin is next opened.
        string script = $$"""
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

        string next = await core.AddScriptToExecuteOnDocumentCreatedAsync(script);
        if (_siteStorageResetScript is string previous)
            core.RemoveScriptToExecuteOnDocumentCreated(previous);
        _siteStorageResetScript = next;
    }

    private static async Task<CoreWebView2Cookie[]> GetGersangCookiesAsync(
        CoreWebView2CookieManager manager, CancellationToken token)
    {
        var cookies = await manager.GetCookiesAsync(string.Empty).AsTask().WaitAsync(token);
        return cookies.Where(cookie => IsGersangHost(cookie.Domain.TrimStart('.'))).ToArray();
    }

    private async Task<SiteSession> ObserveSiteSessionAsync(CancellationToken token)
    {
        if (!IsGersangDomain(_webview.Source)
            || _webview.Source!.AbsolutePath is "/member/otp.gs" or "/member/loginCertUp.gs")
            return new(SiteSessionStatus.Unknown);

        _gersangOrigins.Add(_webview.Source!.GetLeftPart(UriPartial.Authority));
        ulong navigationId = _session.NavigationId;
        DomLoginState? dom = await TryDetectLoggedInFromDomAsync();
        token.ThrowIfCancellationRequested();
        _session.EnsureCurrentDocument(navigationId);
        if (dom?.LooksAuthenticated == true)
        {
            string memberId = await TryGetLoggedInMemberIdFromCookiesAsync(_session.GetReadyCore());
            token.ThrowIfCancellationRequested();
            _session.EnsureCurrentDocument(navigationId);
            if (!string.IsNullOrWhiteSpace(memberId))
                return new(SiteSessionStatus.Authenticated, memberId);
            return new(SiteSessionStatus.Unknown);
        }

        bool isLoginPage = _webview.Source!.AbsolutePath.Equals("/member/login.gs", StringComparison.OrdinalIgnoreCase);
        return new(isLoginPage || dom?.HasHeaderLoginLink == true
            ? SiteSessionStatus.SignedOut : SiteSessionStatus.Unknown);
    }

    private void ApplySiteSession(SiteSession site)
    {
        switch (site.Status)
        {
            case SiteSessionStatus.Authenticated:
                _cookieAccount = LoginIdComparer.NormalizeForComparison(site.Account);
                SetLoginState(site.Account!);
                break;
            case SiteSessionStatus.SignedOut:
                InvalidateActiveSession();
                SetLoginState(string.Empty);
                break;
        }
    }

    private void SetLoginState(string memberId)
    {
        bool loggedIn = !string.IsNullOrWhiteSpace(memberId);
        bool changed = LoggedIn != loggedIn || !string.Equals(LoggedInMemberId, memberId, StringComparison.Ordinal);
        LoggedInMemberId = memberId;
        LoggedIn = loggedIn;
        if (changed)
            LoggedInChanged?.Invoke(this, EventArgs.Empty);
    }

    private void InvalidateActiveSession()
    {
        // Keep the owner until the live profile is cleared. The signed-out page can
        // still have that account's origin storage.
        if (_cookieAccount is string account)
            _accountCookies.Remove(account);
    }

    internal void ForgetSavedAccount(string id)
    {
        string key = LoginIdComparer.NormalizeForComparison(id);
        _accountCookies.Remove(key);
        _removedAccountKeys.Add(key);
    }

    private void ClearRememberedAccounts()
    {
        _cookieAccount = null;
        _accountCookies.Clear();
        _removedAccountKeys.Clear();
    }

    private static bool IsMemberIdCookie(CoreWebView2Cookie cookie) =>
        cookie.Name.Equals("memberID", StringComparison.OrdinalIgnoreCase);
}

