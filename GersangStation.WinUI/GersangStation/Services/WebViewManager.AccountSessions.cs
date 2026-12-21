using GersangStation.Shared.GersangWebsite.AccountSessions;
using static GersangStation.Shared.GersangWebsite.GersangSite;
using Microsoft.Web.WebView2.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GersangStation.Services;

public sealed partial class WebViewManager
{
    private readonly AccountSessionManager<CoreWebView2Cookie> _accounts;
    private string? _siteStorageResetScript;
    private string? _displayedHtmlContent;
    private BrowserDestination? _postLoginDestination;

    public bool IsPreparingAccountSession => _session.IsPreparingAccountSession;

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

        _session.BeginAccountSessionPreparation();
        OnPropertyChanged(nameof(IsPreparingAccountSession));
        try
        {
            _initialHomeNavigationCompleted = true;
            _pendingNavigationUri = null;
            _pendingHtmlContent = null;
            _isDisplayingHtmlDocument = false;
            _displayedHtmlContent = null;

            return await _accounts.PrepareAsync(id, new AccountBrowser(this, core), token);
        }
        finally
        {
            _session.EndAccountSessionPreparation();
            IsBusy = TryingLogin || TryingLogout || TryingGameStart;
            OnPropertyChanged(nameof(IsPreparingAccountSession));
        }
    }

    private async Task<SiteSession> ReadAccountPageAsync(Uri page, CancellationToken token)
    {
        try
        {
            await _session.NavigateForAccountAsync(page, token);
            return await ObserveSiteSessionAsync(token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            Debug.WriteLine($"[WebViewManager] Account verification interrupted at {page.AbsolutePath}; navigation={_session.NavigationId}, DOM ready={_session.IsDocumentReady}.");
            return new(SiteSessionStatus.Unknown);
        }
    }

    private sealed class AccountBrowser(WebViewManager owner, CoreWebView2 core)
        : IAccountSessionBrowser<CoreWebView2Cookie>
    {
        public Task<SiteSession> ReadPageAsync(Uri page, CancellationToken token) =>
            owner.ReadAccountPageAsync(page, token);

        public Task LeavePageAsync(CancellationToken token) =>
            owner._session.NavigateForAccountAsync(new Uri("about:blank"), token);

        public async Task<IReadOnlyList<CoreWebView2Cookie>> ReadCookiesAsync(CancellationToken token) =>
            await core.CookieManager.GetCookiesAsync(string.Empty).AsTask().WaitAsync(token);

        public string Domain(CoreWebView2Cookie cookie) => cookie.Domain;
        public string? MemberId(CoreWebView2Cookie cookie) => IsMemberIdCookie(cookie.Name) ? cookie.Value : null;
        public CoreWebView2Cookie Copy(CoreWebView2Cookie cookie) => core.CookieManager.CopyCookie(cookie);
        public bool IsValidAt(CoreWebView2Cookie cookie, long unixSeconds) => cookie.IsSession || cookie.Expires > unixSeconds;
        public void Delete(CoreWebView2Cookie cookie) => core.CookieManager.DeleteCookie(cookie);
        public void Restore(CoreWebView2Cookie cookie) => core.CookieManager.AddOrUpdateCookie(cookie);

        public Task ResetStorageAndHistoryAsync(IEnumerable<string> origins, CancellationToken token) =>
            owner.ResetStorageAndHistoryAsync(core, origins, token);
    }

    private async Task ResetStorageAndHistoryAsync(CoreWebView2 core, IEnumerable<string> origins, CancellationToken token)
    {
        foreach (string origin in origins)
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
    }

    private async Task ResetGersangSessionStorageAsync(CoreWebView2 core)
    {
        string next = await core.AddScriptToExecuteOnDocumentCreatedAsync(CreateStorageResetScript());
        if (_siteStorageResetScript is string previous)
            core.RemoveScriptToExecuteOnDocumentCreated(previous);
        _siteStorageResetScript = next;
    }

    private async Task<SiteSession> ObserveSiteSessionAsync(CancellationToken token)
    {
        Uri? page = _webview.Source;
        if (page is null || !SiteSession.CanObserve(page))
            return new(SiteSessionStatus.Unknown);

        _accounts.RememberOrigin(page);
        ulong navigationId = _session.NavigationId;
        DomLoginState? dom = await TryDetectLoggedInFromDomAsync();
        token.ThrowIfCancellationRequested();
        _session.EnsureCurrentDocument(navigationId);
        string? memberId = null;
        if (dom?.LooksAuthenticated == true)
        {
            memberId = await TryGetLoggedInMemberIdFromCookiesAsync(_session.GetReadyCore());
            token.ThrowIfCancellationRequested();
            _session.EnsureCurrentDocument(navigationId);
        }
        return SiteSession.FromPage(page, dom, memberId);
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

    internal void ForgetSavedAccount(string id) => _accounts.Forget(id);
}
