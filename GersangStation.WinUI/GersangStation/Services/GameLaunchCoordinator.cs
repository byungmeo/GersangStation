using Core.Models;
using GersangStation.Shared.GameLaunch;
using GersangStation.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace GersangStation.Services;

public sealed class GameLaunchAttempt(GameServer server, int clientIndex, string accountId, string installPath)
    : GameLaunchAttempt<GameServer>(server, clientIndex, accountId, installPath)
{
    internal GameLaunchBlock ProcessBlock { get; set; }
    internal bool PreserveDocumentOnCancel { get; set; }
}

public sealed class GameLaunchButtonState : INotifyPropertyChanged
{
    private LaunchButtonState _state = new(false, false, true);
    public bool IsBusy => _state.Busy;
    public bool IsEnabled => _state.Enabled;
    public Visibility ProgressVisibility => _state.Busy ? Visibility.Visible : Visibility.Collapsed;
    public Visibility IconVisibility => _state.Busy ? Visibility.Collapsed : Visibility.Visible;
    public string Glyph => _state.Running ? "\uE8FB" : "\uE768";
    public string ToolTip => _state.ToolTip;
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Update(LaunchButtonState state)
    {
        if (_state == state) return;
        _state = state;
        foreach (string name in new[] { nameof(IsBusy), nameof(IsEnabled), nameof(ProgressVisibility),
            nameof(IconVisibility), nameof(Glyph), nameof(ToolTip) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

/// <summary>MainWindow 수명의 실행 버튼 상태. 페이지 활성 상태에 의존하지 않습니다.</summary>
public sealed class GameLaunchCoordinator : INotifyPropertyChanged, IDisposable
{
    private readonly DispatcherQueue _dispatcher;
    private readonly WebViewManager _browser;
    private readonly GameStarter _gameStarter;
    private readonly GameLaunchAttempt?[] _attempts = new GameLaunchAttempt?[3];
    private readonly bool[] _slotEnabled = [true, true, true];
    private bool _disposed;

    public GameLaunchCoordinator(DispatcherQueue dispatcher, WebViewManager browser, GameStarter gameStarter)
    {
        (_dispatcher, _browser, _gameStarter) = (dispatcher, browser, gameStarter);
        browser.PropertyChanged += OnBrowserChanged;
        gameStarter.PropertyChanged += OnGameStarterChanged;
        Refresh();
    }

    public GameLaunchButtonState Client1 { get; } = new();
    public GameLaunchButtonState Client2 { get; } = new();
    public GameLaunchButtonState Client3 { get; } = new();
    public bool CanLogin => !_browser.IsMaintenanceInProgress && !_browser.IsPreparingAccountSession && !HasPending && !_browser.TryingLogin && !_browser.TryingLogout;
    private bool HasPending => Array.Exists(_attempts, attempt => attempt?.IsPending == true);
    internal bool IsCurrentAttempt(GameLaunchAttempt attempt)
        => !_disposed && attempt.ClientIndex >= 0 && attempt.ClientIndex < _attempts.Length
            && ReferenceEquals(_attempts[attempt.ClientIndex], attempt)
            && attempt.Phase == GameLaunchPhase.Failed;
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void SetSlotEnabled(int index, bool enabled)
    {
        _slotEnabled[index] = enabled;
        Refresh();
    }

    internal async Task ToggleAsync(GameServer server, int index, string accountId, string installPath,
        Func<GameLaunchAttempt, Task<bool>> execute)
    {
        if (_disposed || _browser.IsMaintenanceInProgress) return;
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _attempts.Length);
        if (IsRunning(index)) return;
        if (_attempts[index] is { IsPending: true } pending)
        {
            pending.Cancel();
            return;
        }
        if (HasPending || _browser.IsPreparingAccountSession || !_slotEnabled[index]) return;
        if (_browser.TryingLogin || _browser.TryingLogout) return;

        if (_attempts[index] is { } previous) previous.Changed -= OnAttemptChanged;
        var attempt = new GameLaunchAttempt(server, index, accountId, installPath);
        _attempts[index] = attempt;
        attempt.Changed += OnAttemptChanged;
        Refresh();
        try
        {
            if (!await execute(attempt)) attempt.Fail("실행 전 검사 또는 실행 준비 실패");
        }
        catch (OperationCanceledException) when (attempt.Token.IsCancellationRequested) { }
        catch
        {
            attempt.Fail("실행 중 예외");
            throw;
        }
    }

    private void OnAttemptChanged(object? sender, EventArgs e)
    {
        void Apply()
        {
            if (_disposed || sender is not GameLaunchAttempt attempt
                || !ReferenceEquals(_attempts[attempt.ClientIndex], attempt)) return;
            Refresh();
            if (attempt.Phase is GameLaunchPhase.Canceled or GameLaunchPhase.Failed)
                _browser.CancelLaunchAttempt(attempt.Server, attempt.ClientIndex, attempt.Reason!, attempt);
        }
        if (_dispatcher.HasThreadAccess) Apply();
        else _dispatcher.TryEnqueue(() => FatalErrorHandler.Current.RunCallback(Apply, "GameLaunchCoordinator.AttemptChanged"));
    }

    private void Refresh()
    {
        bool pending = HasPending;
        GameLaunchButtonState[] buttons = [Client1, Client2, Client3];
        for (int i = 0; i < buttons.Length; i++)
        {
            bool running = IsRunning(i);
            bool canStart = !pending && !_browser.IsPreparingAccountSession && !_browser.TryingLogin && !_browser.TryingLogout && _slotEnabled[i];
            buttons[i].Update(LaunchButtonState.Resolve(_attempts[i]?.IsPending == true, running, canStart, _browser.IsMaintenanceInProgress));
        }
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanLogin)));
    }

    public void Dispose()
    {
        _browser.PropertyChanged -= OnBrowserChanged;
        _gameStarter.PropertyChanged -= OnGameStarterChanged;
        foreach (GameLaunchAttempt? attempt in _attempts)
        {
            if (attempt is null) continue;
            attempt.Cancel("창 종료");
            attempt.Changed -= OnAttemptChanged;
        }
        _disposed = true;
    }

    private bool IsRunning(int index)
        => _attempts[index]?.Phase == GameLaunchPhase.Running || _gameStarter.IsSlotRunning(index);

    private void OnGameStarterChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(GameStarter.ActiveClients)) return;
        if (_dispatcher.HasThreadAccess) { if (!_disposed) Refresh(); }
        else _dispatcher.TryEnqueue(() => FatalErrorHandler.Current.RunCallback(
            () => { if (!_disposed) Refresh(); }, "GameLaunchCoordinator.GameStarterChanged"));
    }

    private void OnBrowserChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WebViewManager.IsMaintenanceInProgress) && _browser.IsMaintenanceInProgress)
            foreach (var attempt in _attempts) attempt?.Cancel("브라우저 데이터 정리");
        if (e.PropertyName is not (nameof(WebViewManager.TryingLogin) or nameof(WebViewManager.TryingLogout)
            or nameof(WebViewManager.IsMaintenanceInProgress) or nameof(WebViewManager.IsPreparingAccountSession))) return;
        if (_dispatcher.HasThreadAccess) { if (!_disposed) Refresh(); }
        else _dispatcher.TryEnqueue(() => FatalErrorHandler.Current.RunCallback(
            () => { if (!_disposed) Refresh(); }, "GameLaunchCoordinator.BrowserChanged"));
    }
}
