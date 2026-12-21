using Microsoft.Web.WebView2.Core;
using System;
using GersangStation.Shared.GersangWebsite.AccountSessions;
using System.Threading;
using System.Threading.Tasks;

namespace GersangStation.Services;

internal sealed partial class BrowserSession
{
    private AccountNavigationPolicy? _accountNavigation;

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

    internal async Task NavigateForAccountAsync(Uri target,
        CancellationToken cancellationToken)
    {
        var core = GetReadyCore();
        if (!IsPreparingAccountSession || _accountNavigation is not null)
            throw new InvalidOperationException("계정 전환 탐색을 시작할 수 없습니다.");

        var policy = new AccountNavigationPolicy(target);
        bool isWebPage = target.Scheme is "http" or "https";
        var documentReady = new TaskCompletionSource<ulong>(TaskCreationOptions.RunContinuationsAsynchronously);
        ulong? errorPageNavigationId = null;

        void OnContentLoading(CoreWebView2 sender, CoreWebView2ContentLoadingEventArgs args)
        {
            if (args.NavigationId != policy.NavigationId)
                return;

            errorPageNavigationId = args.IsErrorPage ? args.NavigationId : null;
            policy.MayRedirect = !args.IsErrorPage;
        }

        void OnDocumentReady(CoreWebView2 sender, CoreWebView2DOMContentLoadedEventArgs args)
        {
            if (isWebPage && args.NavigationId == policy.NavigationId && args.NavigationId != errorPageNavigationId)
                documentReady.TrySetResult(args.NavigationId);
        }

        void OnCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            if (args.NavigationId != policy.NavigationId)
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
                policy.MayRedirect = true;
            }
        }

        _accountNavigation = policy;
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
            _accountNavigation = null;
        }
    }

    internal void NavigateFresh(Uri uri)
    {
        var core = GetReadyCore();
        var request = core.Environment.CreateWebResourceRequest(uri.AbsoluteUri, "GET", null, "Cache-Control: no-cache");
        IsDocumentReady = false;
        core.NavigateWithWebResourceRequest(request);
    }

    private bool AcceptAccountNavigation(CoreWebView2NavigationStartingEventArgs args) =>
        _accountNavigation?.Accept(args.Uri, args.NavigationId, args.IsUserInitiated, IsDocumentReady) == true;
}
