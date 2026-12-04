using Microsoft.Web.WebView2.Core;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace GersangStation.Services;

internal sealed partial class BrowserSession
{
    private const int MaxAccountPageRedirects = 3;
    private static readonly TimeSpan AccountPageRedirectWait = TimeSpan.FromSeconds(1);
    private Uri? _accountNavigationTarget;
    private ulong? _accountNavigationId;
    private Func<Uri, bool>? _allowAccountRedirect;
    private int _remainingAccountPageRedirects;
    private bool _accountPageMayRedirect;

    internal bool IsPreparingAccountSession { get; private set; }

    internal void BeginAccountSessionPreparation()
    {
        var core = GetReadyCore();
        IsPreparingAccountSession = true;
        try { core.Stop(); }
        catch
        {
            IsPreparingAccountSession = false;
            throw;
        }
    }

    internal void EndAccountSessionPreparation()
    {
        IsPreparingAccountSession = false;
    }

    internal async Task NavigateForAccountAsync(Uri target, Func<Uri, bool> allowRedirect,
        CancellationToken cancellationToken)
    {
        var core = GetReadyCore();
        if (!IsPreparingAccountSession || _accountNavigationTarget is not null)
            throw new InvalidOperationException("계정 전환 탐색을 시작할 수 없습니다.");

        var completed = new TaskCompletionSource<CoreWebView2NavigationCompletedEventArgs>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        void OnContentLoading(CoreWebView2 sender, CoreWebView2ContentLoadingEventArgs args)
        {
            if (args.NavigationId == _accountNavigationId && !args.IsErrorPage)
                _accountPageMayRedirect = true;
        }

        void OnCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            if (args.NavigationId != _accountNavigationId)
                return;

            if (args.IsSuccess && args.HttpStatusCode < 400 && !IsDocumentReady && _remainingAccountPageRedirects > 0)
            {
                // A page that immediately uses location.replace can complete before the
                // follow-up NavigationStarting event and never raise DOMContentLoaded.
                _accountPageMayRedirect = true;
                _ = WaitForRedirectAsync(args);
            }
            else
            {
                completed.TrySetResult(args);
            }
        }

        async Task WaitForRedirectAsync(CoreWebView2NavigationCompletedEventArgs args)
        {
            await Task.Delay(AccountPageRedirectWait);
            if (args.NavigationId == _accountNavigationId)
                completed.TrySetResult(args);
        }

        _accountNavigationTarget = target;
        _allowAccountRedirect = allowRedirect;
        _remainingAccountPageRedirects = target.Scheme is "http" or "https" ? MaxAccountPageRedirects : 0;
        core.ContentLoading += OnContentLoading;
        core.NavigationCompleted += OnCompleted;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (target.Scheme is "http" or "https")
                NavigateFresh(target);
            else
                Navigate(target.AbsoluteUri);

            var result = await completed.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!result.IsSuccess && result.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled)
                throw new OperationCanceledException("계정 확인 페이지의 탐색이 중단되었습니다.");
            if (!result.IsSuccess || result.HttpStatusCode >= 400)
                throw new InvalidOperationException(
                    $"계정 확인 페이지를 불러오지 못했습니다. ({result.WebErrorStatus}, HTTP {result.HttpStatusCode})");
            if (!IsDocumentReady || !IsCurrentDocument(result.NavigationId))
                Debug.WriteLine($"[BrowserSession] Account navigation: completed={result.NavigationId}, current={NavigationId}, DOM ready={IsDocumentReady}.");
            EnsureCurrentDocument(result.NavigationId);
        }
        catch
        {
            if (IsReady && !IsSuspended)
            {
                try { core.Stop(); }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[BrowserSession] 계정 전환 탐색 중단 실패: {ex.GetType().Name}");
                }
            }
            throw;
        }
        finally
        {
            core.ContentLoading -= OnContentLoading;
            core.NavigationCompleted -= OnCompleted;
            _accountNavigationTarget = null;
            _accountNavigationId = null;
            _allowAccountRedirect = null;
            _accountPageMayRedirect = false;
        }
    }

    internal void NavigateFresh(Uri uri)
    {
        var core = GetReadyCore();
        var request = core.Environment.CreateWebResourceRequest(uri.AbsoluteUri, "GET", null, "Cache-Control: no-cache");
        IsDocumentReady = false;
        core.NavigateWithWebResourceRequest(request);
    }

    private bool AcceptAccountNavigation(CoreWebView2NavigationStartingEventArgs args)
    {
        if (_accountNavigationTarget is null || !Uri.TryCreate(args.Uri, UriKind.Absolute, out Uri? uri))
            return false;

        if (_accountNavigationId is ulong id)
        {
            if (id == args.NavigationId)
                return uri == _accountNavigationTarget || _allowAccountRedirect!(uri);

            // Only follow automatic site navigation from a provisional account document.
            if (!_accountPageMayRedirect || IsDocumentReady || args.IsUserInitiated
                || _remainingAccountPageRedirects == 0 || !_allowAccountRedirect!(uri))
                return false;

            --_remainingAccountPageRedirects;
            _accountPageMayRedirect = false;
            Debug.WriteLine($"[BrowserSession] Account page redirected: {id} -> {args.NavigationId}.");
            _accountNavigationId = args.NavigationId;
            return true;
        }

        if (uri != _accountNavigationTarget)
            return false;

        _accountNavigationId = args.NavigationId;
        return true;
    }
}

