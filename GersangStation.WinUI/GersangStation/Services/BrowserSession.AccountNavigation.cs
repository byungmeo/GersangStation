using Microsoft.Web.WebView2.Core;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace GersangStation.Services;

internal sealed partial class BrowserSession
{
    private Uri? _accountNavigationTarget;
    private ulong? _accountNavigationId;
    private Func<Uri, bool>? _allowAccountRedirect;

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
        void OnCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            if (args.NavigationId == _accountNavigationId)
                completed.TrySetResult(args);
        }

        _accountNavigationTarget = target;
        _allowAccountRedirect = allowRedirect;
        core.NavigationCompleted += OnCompleted;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (target.Scheme is "http" or "https")
                NavigateFresh(target);
            else
                Navigate(target.AbsoluteUri);

            var result = await completed.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            if (!result.IsSuccess || result.HttpStatusCode >= 400)
                throw new InvalidOperationException(
                    $"계정 확인 페이지를 불러오지 못했습니다. ({result.WebErrorStatus}, HTTP {result.HttpStatusCode})");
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
            core.NavigationCompleted -= OnCompleted;
            _accountNavigationTarget = null;
            _accountNavigationId = null;
            _allowAccountRedirect = null;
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
            return id == args.NavigationId && (uri == _accountNavigationTarget || _allowAccountRedirect!(uri));

        if (uri != _accountNavigationTarget)
            return false;

        _accountNavigationId = args.NavigationId;
        return true;
    }
}

