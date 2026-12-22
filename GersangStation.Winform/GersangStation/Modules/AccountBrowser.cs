using GersangStation.Shared.GersangWebsite;
using GersangStation.Shared.GersangWebsite.AccountSessions;
using GersangStation.Shared.GersangWebsite.Authentication;
using Microsoft.Web.WebView2.Core;
using System.Text.Json;

namespace GersangStation.Modules;

// One adapter per WebView2 profile. All calls and events run on its UI thread.
internal sealed class AccountBrowser : IAccountSessionBrowser<CoreWebView2Cookie>, IDisposable {
    private readonly CoreWebView2 core;
    private string? resetScript;
    private AccountNavigationPolicy? navigation;
    private TaskCompletionSource<ulong>? ready;
    private bool blank;
    private bool errorPage;
    public ulong DocumentId { get; private set; }
    public bool DocumentReady { get; private set; }
    public Uri? Page => Uri.TryCreate(core.Source, UriKind.Absolute, out var uri) ? uri : null;
    public AccountSessionManager<CoreWebView2Cookie> Sessions { get; }
    public string MemberId { get; private set; } = "";
    public event Action<ulong>? DocumentLoaded;
    public event Action<ulong>? DocumentChanged;
    public event Action<string>? Failed;

    public AccountBrowser(CoreWebView2 core) {
        this.core = core;
        Sessions = new(id => MemberId = id);
        core.NavigationStarting += Starting;
        core.ContentLoading += Loading;
        core.SourceChanged += SourceChanged;
        core.DOMContentLoaded += Loaded;
        core.NavigationCompleted += Completed;
    }

    private void Starting(object? sender, CoreWebView2NavigationStartingEventArgs e) {
        if (e.Cancel) return;
        if (navigation != null && !navigation.Accept(e.Uri, e.NavigationId, e.IsUserInitiated, DocumentReady)) {
            e.Cancel = true;
            return;
        }
        DocumentId = e.NavigationId;
        DocumentReady = false;
        errorPage = false;
        if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var target) && GersangSite.IsLogoutPage(target))
            Sessions.Apply(new(SiteSessionStatus.SignedOut));
    }

    private void SourceChanged(object? sender, CoreWebView2SourceChangedEventArgs e) {
        if (!e.IsNewDocument && !errorPage) DocumentReady = true;
    }

    private void Loading(object? sender, CoreWebView2ContentLoadingEventArgs e) {
        if (e.NavigationId != DocumentId) return;
        errorPage = e.IsErrorPage;
        if (navigation != null) navigation.MayRedirect = !errorPage;
        DocumentChanged?.Invoke(DocumentId);
    }

    private void Loaded(object? sender, CoreWebView2DOMContentLoadedEventArgs e) {
        if (e.NavigationId != DocumentId || errorPage) return;
        DocumentReady = true;
        if (navigation == null) DocumentLoaded?.Invoke(DocumentId);
        else if (!blank && navigation.NavigationId == e.NavigationId) ready?.TrySetResult(DocumentId);
    }

    private void Completed(object? sender, CoreWebView2NavigationCompletedEventArgs e) {
        if (e.NavigationId != DocumentId || navigation != null && navigation.NavigationId != e.NavigationId) return;
        if (!e.IsSuccess || e.HttpStatusCode >= 400 || errorPage) {
            DocumentReady = false;
            string message = $"거상 홈페이지를 불러오지 못했습니다. ({e.WebErrorStatus}, HTTP {e.HttpStatusCode})";
            if (ready != null) ready.TrySetException(new InvalidOperationException(message));
            else if (e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled) Failed?.Invoke(message);
        } else if (navigation != null && blank) {
            DocumentReady = true;
            ready?.TrySetResult(DocumentId);
        } else if (navigation != null && !DocumentReady) {
            navigation.MayRedirect = true;
        }
    }

    public void EnsureDocument(ulong id, CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if (!DocumentReady || DocumentId != id)
            throw new OperationCanceledException("브라우저 문서가 변경되었습니다.");
    }

    private async Task NavigateAsync(Uri page, CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if (navigation != null) throw new InvalidOperationException("계정 전환이 진행 중입니다.");
        core.Stop();
        navigation = new(page);
        blank = page.Scheme == "about";
        ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        DocumentReady = false;
        try {
            if (blank) core.Navigate(page.AbsoluteUri);
            else core.NavigateWithWebResourceRequest(core.Environment.CreateWebResourceRequest(
                page.AbsoluteUri, "GET", null, "Cache-Control: no-cache"));
            ulong id = await ready.Task.WaitAsync(TimeSpan.FromSeconds(30), token);
            EnsureDocument(id, token);
        } catch {
            if (!token.IsCancellationRequested) core.Stop();
            throw;
        } finally {
            ready = null;
            navigation = null;
        }
    }

    public Task LeavePageAsync(CancellationToken token) => NavigateAsync(new Uri("about:blank"), token);

    public async Task<SiteSession> ReadPageAsync(Uri page, CancellationToken token) {
        try {
            await NavigateAsync(page, token);
            return await ObserveAsync(DocumentId, token);
        } catch (OperationCanceledException) when (!token.IsCancellationRequested) {
            return new(SiteSessionStatus.Unknown);
        }
    }

    public async Task<SiteSession> ObserveAsync(ulong id, CancellationToken token) {
        EnsureDocument(id, token);
        Uri? page = Page;
        if (page == null || !SiteSession.CanObserve(page)) return new(SiteSessionStatus.Unknown);
        Sessions.RememberOrigin(page);
        return await SiteSession.ObserveAsync(page, script => core.ExecuteScriptAsync(script).WaitAsync(token), async url => {
            var cookies = await core.CookieManager.GetCookiesAsync(url).WaitAsync(token);
            return cookies.FirstOrDefault(c => GersangSite.IsMemberIdCookie(c.Name) && !string.IsNullOrWhiteSpace(c.Value))?.Value;
        }, () => EnsureDocument(id, token));
    }

    public async Task<IReadOnlyList<CoreWebView2Cookie>> ReadCookiesAsync(CancellationToken token) =>
        await core.CookieManager.GetCookiesAsync("").WaitAsync(token);

    public string Domain(CoreWebView2Cookie cookie) => cookie.Domain;
    string? IAccountSessionBrowser<CoreWebView2Cookie>.MemberId(CoreWebView2Cookie cookie) =>
        GersangSite.IsMemberIdCookie(cookie.Name) ? cookie.Value : null;
    public CoreWebView2Cookie Copy(CoreWebView2Cookie cookie) => core.CookieManager.CopyCookie(cookie);
    public bool IsValidAt(CoreWebView2Cookie cookie, long unixSeconds) =>
        cookie.IsSession || cookie.Expires.ToUniversalTime() > DateTimeOffset.FromUnixTimeSeconds(unixSeconds).UtcDateTime;
    public void Delete(CoreWebView2Cookie cookie) => core.CookieManager.DeleteCookie(cookie);
    public void Restore(CoreWebView2Cookie cookie) => core.CookieManager.AddOrUpdateCookie(cookie);

    public async Task ResetStorageAndHistoryAsync(IEnumerable<string> origins, CancellationToken token) {
        foreach (string origin in origins) {
            token.ThrowIfCancellationRequested();
            string args = JsonSerializer.Serialize(new {
                origin, storageTypes = "local_storage,indexeddb,cache_storage,service_workers"
            });
            await core.CallDevToolsProtocolMethodAsync("Storage.clearDataForOrigin", args);
        }
        token.ThrowIfCancellationRequested();
        string next = await core.AddScriptToExecuteOnDocumentCreatedAsync(GersangSite.CreateStorageResetScript());
        if (resetScript != null) core.RemoveScriptToExecuteOnDocumentCreated(resetScript);
        resetScript = next;
        token.ThrowIfCancellationRequested();
        await core.CallDevToolsProtocolMethodAsync("Page.resetNavigationHistory", "{}");
    }

    public void Dispose() {
        core.NavigationStarting -= Starting;
        core.ContentLoading -= Loading;
        core.SourceChanged -= SourceChanged;
        core.DOMContentLoaded -= Loaded;
        core.NavigationCompleted -= Completed;
        Sessions.Clear();
        ready?.TrySetCanceled();
    }
}
