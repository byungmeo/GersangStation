global using GameLaunchValidator = GersangStation.Shared.GameLaunch.GameLaunchValidator;
global using GameLaunchFailure = GersangStation.Shared.GameLaunch.GameLaunchFailure;
global using GameClientState = GersangStation.Shared.GameLaunch.GameClientState;
global using GameLaunchPhase = GersangStation.Shared.GameLaunch.GameLaunchPhase;
global using GameClientActivitySnapshot = GersangStation.Shared.GameLaunch.GameClientActivitySnapshot<Core.Models.GameServer>;
global using GameClientSlot = GersangStation.Shared.GameLaunch.GameClientSlot<Core.Models.GameServer>;
global using GameLaunchBlock = GersangStation.Shared.GameLaunch.GameLaunchBlock;
using LaunchSession = GersangStation.Shared.GameLaunch.GameSessionManager<Core.Models.GameServer>.LaunchSession;
using GersangStation.Shared.GameLaunch;
using Core;
using static GersangStation.Shared.GameLaunch.GameProcesses;
using Core.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GersangStation.Services;

public sealed record GameStartPayload(string Id, string Password, string? AccountId)
{
    public string ToLauncherArguments()
        => AccountId is not null
            ? $"{Id}\t{Password}\t{AccountId}"
            : $"{Id}\t{Password}";
}

/// <summary>
/// 외부 런처 실행과 Gersang.exe 추적을 전담합니다.
/// </summary>
public sealed partial class GameStarter : IDisposable, INotifyPropertyChanged
{
    private const string LauncherExecutableName = "Run.exe";
    private static readonly TimeSpan DiscoveryGracePeriod = TimeSpan.FromSeconds(5);

    private readonly object _syncRoot = new();
    private readonly CancellationTokenSource _disposeCts = new();
    private readonly Task _backgroundMonitorTask;
    private readonly GameSessionManager<GameServer> _sessions = new();
    private readonly HashSet<nint> _knownDialogWindows = [];

    public event PropertyChangedEventHandler? PropertyChanged;
    internal event EventHandler<GameClientActivitySnapshot>? StationClientStarted;

    public GameStarter()
    {
        _sessions.Changed += NotifySessionsChanged;
        _sessions.StationClientStarted += client => StationClientStarted?.Invoke(this, client);
        _backgroundMonitorTask = Task.Run(() => BackgroundMonitorLoopAsync(_disposeCts.Token));
    }

    public IReadOnlyList<GameClientActivitySnapshot> ActiveClients => _sessions.ActiveClients;
    internal IReadOnlyList<GameClientActivitySnapshot> WindowClients => _sessions.WindowClients;
    public int ActiveClientCount => _sessions.ActiveClientCount;
    public int RunningClientCount => _sessions.RunningClientCount;
    internal GameLaunchFailure CheckLaunch(int index, string account) => _sessions.CheckLaunch(index, account);
    public GameClientState GetClientState(GameServer server, int clientIndex, string? accountId)
        => _sessions.GetClientState(server, clientIndex);
    public TimeSpan? GetRetryCooldownRemaining(GameServer server, int clientIndex)
        => _sessions.GetRetryCooldownRemaining(server, clientIndex);
    public void StartRetryCooldown(GameServer server, int clientIndex, TimeSpan duration, string reason)
        => _sessions.StartRetryCooldown(server, clientIndex, duration, reason);
    public bool TryBeginStart(GameServer server, int clientIndex, string clientInstallPath, string? accountId,
        GameLaunchAttempt? attempt = null)
        => _sessions.TryBeginStart(server, clientIndex, clientInstallPath, accountId, attempt);
    public void CancelStart(GameServer server, int clientIndex, string reason, GameLaunchAttempt? attempt = null)
        => _sessions.CancelStart(server, clientIndex, reason, attempt);

    /// <summary>
    /// WebView에서 받은 payload로 외부 런처를 실행하고, 이후 시작된 Gersang.exe를 현재 세션에 연결합니다.
    /// </summary>
    public async Task<bool> StartAsync(
        GameServer server,
        int clientIndex,
        string clientInstallPath,
        string selectedAccountId,
        GameStartPayload payload,
        CancellationToken cancellationToken = default,
        GameLaunchAttempt? attempt = null)
    {
        if (clientIndex < 0 || clientIndex >= MaxConcurrentGames)
            return false;

        string accountId = selectedAccountId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(accountId))
            return false;

        if (attempt is null && !TryBeginStart(server, clientIndex, clientInstallPath, accountId))
            return false;

        string launcherPath = Path.Combine(clientInstallPath, LauncherExecutableName);
        if (!File.Exists(launcherPath))
        {
            Debug.WriteLine($"[GameStarter] Run.exe를 찾을 수 없습니다. path:{launcherPath}");
            CancelStart(server, clientIndex, "Run.exe 파일 없음", attempt);
            return false;
        }

        GameClientSlot slot = new(server, clientIndex);
        LaunchSession? launchSession = _sessions.GetSession(slot, accountId);
        if (launchSession is null || !ReferenceEquals(launchSession.Attempt, attempt))
            return false;
        using CancellationTokenRegistration cancellationRegistration = cancellationToken.CanBeCanceled
            ? cancellationToken.Register(() => CancelStart(server, clientIndex, "상위 작업 취소", attempt))
            : default;

        using Process launcherProcess = new();
        launcherProcess.StartInfo.FileName = launcherPath;
        launcherProcess.StartInfo.Arguments = payload.ToLauncherArguments();
        launcherProcess.StartInfo.WorkingDirectory = clientInstallPath;
        launcherProcess.StartInfo.UseShellExecute = true;
        launcherProcess.StartInfo.Verb = "runas";

        try
        {
            var (existingGameProcessIds, block) = GameLaunchValidator.InspectProcesses(clientInstallPath);
            if (block != GameLaunchBlock.None)
            {
                if (attempt is not null)
                    attempt.ProcessBlock = block;
                _sessions.RemoveSession(launchSession, "게임 프로세스 사전 확인으로 실행 중단");
                return false;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (!_sessions.BeginHandoff(launchSession, DateTimeOffset.Now)) return false;
            if (!launcherProcess.Start())
            {
                Debug.WriteLine("[GameStarter] Run.exe 시작에 실패했습니다.");
                _sessions.RemoveSession(launchSession, "Run.exe 시작 실패");
                return false;
            }

            _sessions.UpdateSessionAfterLauncherStart(
                launchSession,
                TryGetProcessStartTime(launcherProcess) ?? DateTimeOffset.Now,
                launcherProcess.Id);

            Debug.WriteLine(
                $"[GameStarter] Run.exe 시작. server:{server}, clientIndex:{clientIndex}, pid:{launcherProcess.Id}, account:{accountId}");

            await DiscoverGameProcessForSessionAsync(launchSession, existingGameProcessIds);
            return launchSession.State == GameClientState.Running && !launchSession.Detached;
        }
        catch (OperationCanceledException)
        {
            Debug.WriteLine(
                $"[GameStarter] 게임 시작 추적 취소. server:{server}, clientIndex:{clientIndex}, account:{accountId}");
            _sessions.RemoveSession(launchSession, "게임 시작 추적 취소");
            return false;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[GameStarter] Run.exe 실행 중 예외가 발생했습니다. {ex}");
            _sessions.RemoveSession(launchSession, "Run.exe 실행 예외");
            return false;
        }
    }

    /// <summary>
    /// 추적 중인 작업과 백그라운드 모니터링을 정리합니다.
    /// </summary>
    public void Dispose()
    {
        _disposeCts.Cancel();

        _sessions.Dispose();

        try
        {
            _backgroundMonitorTask.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _disposeCts.Dispose();
        }
    }

    /// <summary>
    /// 런처/게임 프로세스 생존 여부와 대화상자를 주기적으로 확인합니다.
    /// </summary>
    private async Task BackgroundMonitorLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                _sessions.RefreshSessions();
                await _sessions.DiscoverExternalGamesAsync(() => AppDataManager.ServerInstallPathsVersion,
                    LoadConfiguredGamePathsAsync, cancellationToken).ConfigureAwait(false);
                _sessions.RefreshRetryCooldowns();
                LogDialogWindows();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[GameStarter] 백그라운드 모니터링 중 예외가 발생했습니다. {ex}");
            }

            await Task.Delay(MonitorInterval, cancellationToken);
        }
    }

    /// <summary>
    /// 외부 런처가 새로 띄운 Gersang.exe를 찾아 현재 세션의 실행 상태로 승격합니다.
    /// </summary>
    private async Task DiscoverGameProcessForSessionAsync(LaunchSession session, HashSet<int> existingGameProcessIds)
    {
        bool discoveredGame = false;
        DateTimeOffset? launcherExitedAt = null;

        while (true)
        {
            session.Token.ThrowIfCancellationRequested();

            discoveredGame |= _sessions.TryAttachGameProcess(session, existingGameProcessIds);

            if (!session.LauncherProcessId.HasValue || !IsProcessAlive(session.LauncherProcessId.Value))
            {
                if (launcherExitedAt is null)
                {
                    launcherExitedAt = DateTimeOffset.Now;
                    Debug.WriteLine(
                        $"[GameStarter] Run.exe 종료. server:{session.Slot.Server}, clientIndex:{session.Slot.ClientIndex}, launcherPid:{session.LauncherProcessId?.ToString() ?? "unknown"}");
                    _sessions.ClearLauncherProcess(session);
                }
            }

            if (session.State == GameClientState.Running)
                return;

            if (launcherExitedAt is not null && DateTimeOffset.Now - launcherExitedAt.Value >= DiscoveryGracePeriod)
                break;

            await Task.Delay(MonitorInterval, session.Token);
        }

        if (!discoveredGame)
        {
            _sessions.RemoveSession(session, "Gersang.exe 시작 감지 실패");
        }
    }

    /// <summary>
    /// 실행 버튼과 창 제어 서비스에 세션 변경을 알립니다.
    /// </summary>
    private void NotifySessionsChanged()
    {
        OnPropertyChanged(nameof(ActiveClients));
        OnPropertyChanged(nameof(WindowClients));
        OnPropertyChanged(nameof(ActiveClientCount));
        OnPropertyChanged(nameof(RunningClientCount));
    }

    private void LogDialogWindows()
    {
        HashSet<int> targetProcessIds;
        lock (_syncRoot)
        {
            targetProcessIds = ActiveClients
                .SelectMany(session => new[] { session.LauncherProcessId, session.GameProcessId })
                .Where(processId => processId.HasValue)
                .Select(processId => processId!.Value)
                .ToHashSet();

            if (targetProcessIds.Count == 0)
            {
                _knownDialogWindows.Clear();
                return;
            }
        }

        List<DialogWindowSnapshot> visibleDialogs = [];
        EnumWindows((hwnd, _) =>
        {
            if (!TryCreateDialogWindowSnapshot(hwnd, targetProcessIds, out DialogWindowSnapshot? snapshot))
                return true;

            visibleDialogs.Add(snapshot!);
            return true;
        }, IntPtr.Zero);

        HashSet<nint> currentDialogWindows = [.. visibleDialogs.Select(dialog => dialog.Handle)];
        List<DialogWindowSnapshot> newDialogs;

        lock (_syncRoot)
        {
            newDialogs = [.. visibleDialogs.Where(dialog => !_knownDialogWindows.Contains(dialog.Handle))];
            _knownDialogWindows.Clear();
            foreach (nint hwnd in currentDialogWindows)
            {
                _knownDialogWindows.Add(hwnd);
            }
        }

        foreach (DialogWindowSnapshot dialog in newDialogs)
        {
            Debug.WriteLine(dialog.ToDebugString());
        }
    }

    private static bool TryCreateDialogWindowSnapshot(
        nint hwnd,
        HashSet<int> targetProcessIds,
        out DialogWindowSnapshot? snapshot)
    {
        snapshot = null;

        if (!IsWindowVisible(hwnd))
            return false;

        _ = GetWindowThreadProcessId(hwnd, out int processId);
        if (!targetProcessIds.Contains(processId))
            return false;

        string className = GetClassNameSafe(hwnd);
        if (!string.Equals(className, "#32770", StringComparison.Ordinal) && GetWindow(hwnd, GW_OWNER) == IntPtr.Zero)
            return false;

        string title = GetWindowTextSafe(hwnd);
        List<string> lines = GetChildWindowTexts(hwnd);
        if (string.IsNullOrWhiteSpace(title) && lines.Count == 0)
            return false;

        snapshot = new DialogWindowSnapshot(hwnd, processId, className, title, lines);
        return true;
    }

    private static List<string> GetChildWindowTexts(nint parentHwnd)
    {
        List<string> lines = [];
        EnumChildWindows(parentHwnd, (childHwnd, _) =>
        {
            string text = GetWindowTextSafe(childHwnd);
            if (string.IsNullOrWhiteSpace(text))
                return true;

            string className = GetClassNameSafe(childHwnd);
            lines.Add($"{className}:{text}");
            return true;
        }, IntPtr.Zero);
        return lines;
    }

    private void OnPropertyChanged(string propertyName)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private sealed record DialogWindowSnapshot(
        nint Handle,
        int ProcessId,
        string ClassName,
        string Title,
        IReadOnlyList<string> Lines)
    {
        public string ToDebugString()
        {
            string title = string.IsNullOrWhiteSpace(Title) ? "<empty>" : Title;
            string content = Lines.Count == 0 ? "<empty>" : string.Join(" | ", Lines);
            return $"[GameStarter] 대화상자 감지. pid:{ProcessId}, hwnd:0x{Handle.ToInt64():X}, class:{ClassName}, title:{title}, content:{content}";
        }
    }

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    private const uint GW_OWNER = 4;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumChildWindows(nint hWndParent, EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out int lpdwProcessId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(nint hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hWnd, uint uCmd);

    private static string GetWindowTextSafe(nint hwnd)
    {
        int length = GetWindowTextLength(hwnd);
        if (length <= 0)
            return string.Empty;

        StringBuilder builder = new(length + 1);
        _ = GetWindowText(hwnd, builder, builder.Capacity);
        return builder.ToString().Trim();
    }

    private static string GetClassNameSafe(nint hwnd)
    {
        StringBuilder builder = new(256);
        _ = GetClassName(hwnd, builder, builder.Capacity);
        return builder.ToString().Trim();
    }
}
