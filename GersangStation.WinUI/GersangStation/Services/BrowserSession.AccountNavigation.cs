using Microsoft.Web.WebView2.Core;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace GersangStation.Services;

internal sealed partial class BrowserSession
{
    private const int MaxAccountPageRedirects = 3;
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

        bool isWebPage = target.Scheme is "http" or "https";
        var documentReady = new TaskCompletionSource<ulong>(TaskCreationOptions.RunContinuationsAsynchronously);
        ulong? errorPageNavigationId = null;

        void OnContentLoading(CoreWebView2 sender, CoreWebView2ContentLoadingEventArgs args)
        {
            if (args.NavigationId != _accountNavigationId)
                return;

            errorPageNavigationId = args.IsErrorPage ? args.NavigationId : null;
            _accountPageMayRedirect = !args.IsErrorPage;
        }

        void OnDocumentReady(CoreWebView2 sender, CoreWebView2DOMContentLoadedEventArgs args)
        {
            if (isWebPage && args.NavigationId == _accountNavigationId && args.NavigationId != errorPageNavigationId)
                documentReady.TrySetResult(args.NavigationId);
        }

        void OnCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            if (args.NavigationId != _accountNavigationId)
                return;

            if (!args.IsSuccess && args.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled)
            {
                documentReady.TrySetException(new OperationCanceledException("계정 확인 페이지의 탐색이 중단되었습니다."));
            }
            else if (!args.IsSuccess || args.HttpStatusCode >= 400 || args.NavigationId == errorPageNavigationId)
            {
                documentReady.TrySetException(new InvalidOperationException(
                    $"계정 확인 페이지를 불러오지 못했습니다. ({args.WebErrorStatus}, HTTP {args.HttpStatusCode})"));
            }
            else if (!isWebPage)
            {
                // Leave the previous document before changing its cookies and storage.
                documentReady.TrySetResult(args.NavigationId);
            }
            else if (!IsDocumentReady)
            {
                // A provisional document can complete before its automatic redirect starts.
                _accountPageMayRedirect = true;
            }
        }

        _accountNavigationTarget = target;
        _allowAccountRedirect = allowRedirect;
        _remainingAccountPageRedirects = isWebPage ? MaxAccountPageRedirects : 0;
        core.ContentLoading += OnContentLoading;
        core.DOMContentLoaded += OnDocumentReady;
        core.NavigationCompleted += OnCompleted;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (isWebPage)
                NavigateFresh(target);
            else
                Navigate(target.AbsoluteUri);

            ulong navigationId = await documentReady.Task.WaitAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            EnsureCurrentDocument(navigationId);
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
            core.DOMContentLoaded -= OnDocumentReady;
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

