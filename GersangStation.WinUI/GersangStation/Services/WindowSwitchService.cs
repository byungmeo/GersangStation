using GersangStation.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using WinRT.Interop;

namespace GersangStation.Services;

/// <summary>
/// Activates running game windows in client order when the user presses Alt+backtick.
/// </summary>
public sealed partial class WindowSwitchService : IDisposable
{
    private const uint WmHotkey = 0x0312;
    private const uint WmSysCommand = 0x0112;
    private const int ScHotkey = 0xF150;
    private const int HotkeyId = 1;
    private const uint SubclassId = 0x47535753;
    private const uint ModAlt = 0x0001;
    private const uint ModNoRepeat = 0x4000;
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;
    private const int VkOem3 = 0xC0;
    private const uint GaRootOwner = 3;
    private const uint GwOwner = 4;
    private const int HotkeyMessageWaitMilliseconds = 40;
    private const int LateHotkeyMessageWindowMilliseconds = 250;
    private const int ActivationTimeoutMilliseconds = 250;
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(5);

    private readonly nint _windowHandle;
    private readonly DispatcherQueue _dispatcherQueue;
    private readonly DispatcherQueueTimer _monitorTimer;
    private readonly SubclassProc _subclassProc;
    private readonly GameStarter _gameStarter;
    private SwitchClientTarget[] _activeClients = [];
    private bool _isEnabled;
    private bool _isDisposed;
    private bool _isSubclassInstalled;
    private bool _isHotkeyRegistered;
    private bool _wasCycleKeyDown;
    private nint _lastForegroundWindow;
    private int? _currentClientIndex;
    private PendingHotkey? _pendingPolledHotkey;
    private int? _lastPolledHotkeyTime;
    private PendingActivation? _pendingActivation;

    public WindowSwitchService(Window window, GameStarter gameStarter, bool isEnabled)
    {
        ArgumentNullException.ThrowIfNull(window);
        _gameStarter = gameStarter ?? throw new ArgumentNullException(nameof(gameStarter));
        _windowHandle = WindowNative.GetWindowHandle(window);
        _dispatcherQueue = window.DispatcherQueue;
        _subclassProc = WindowSubclassProc;
        _monitorTimer = _dispatcherQueue.CreateTimer();
        _monitorTimer.Interval = PollInterval;
        _monitorTimer.IsRepeating = true;
        _monitorTimer.Tick += OnMonitorTick;
        _gameStarter.PropertyChanged += OnGameStarterPropertyChanged;
        SetEnabled(isEnabled);
    }

    public void SetEnabled(bool isEnabled)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        bool effectiveEnabled = isEnabled && App.IsRunningAsAdministrator;
        if (_isEnabled == effectiveEnabled)
            return;

        _isEnabled = effectiveEnabled;
        if (effectiveEnabled)
            RefreshClients();
        else
            StopMonitoring();
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        _gameStarter.PropertyChanged -= OnGameStarterPropertyChanged;
        StopMonitoring();
        _monitorTimer.Tick -= OnMonitorTick;

        if (_isSubclassInstalled)
            RemoveWindowSubclass(_windowHandle, _subclassProc, SubclassId);
    }

    private void OnGameStarterPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GameStarter.ActiveClients))
        {
            _dispatcherQueue.TryEnqueue(() =>
                _ = SafeExecution.RunHandledAsync(RefreshClients, "WindowSwitchService.RefreshClients"));
        }
    }

    private void RefreshClients()
    {
        if (!_isEnabled || _isDisposed)
            return;

        _activeClients = _gameStarter.ActiveClients
            .Where(snapshot => snapshot.State == GameClientState.Running && snapshot.GameProcessId.HasValue)
            .GroupBy(snapshot => snapshot.ClientIndex)
            .Select(group => new SwitchClientTarget(group.Key, group.First().GameProcessId!.Value))
            .OrderBy(target => target.ClientIndex)
            .ToArray();

        if (_activeClients.Length < 2)
        {
            StopMonitoring();
            return;
        }

        if (_pendingActivation is { } pending && !_activeClients.Contains(pending.Target))
            _pendingActivation = null;

        if (!_isHotkeyRegistered)
            StartMonitoring();
    }

    private void StartMonitoring()
    {
        if (!_isSubclassInstalled)
        {
            _isSubclassInstalled = SetWindowSubclass(_windowHandle, _subclassProc, SubclassId, 0);
            if (!_isSubclassInstalled)
            {
                ReportHotkeyError("창 전환 단축키 메시지를 받을 수 없습니다.", "WindowSwitchService.SetWindowSubclass");
                return;
            }
        }

        _isHotkeyRegistered = RegisterHotKey(_windowHandle, HotkeyId, ModAlt | ModNoRepeat, VkOem3);
        if (!_isHotkeyRegistered)
        {
            ReportHotkeyError("창 전환 단축키(Alt + 백틱)를 등록할 수 없습니다.", "WindowSwitchService.RegisterHotKey");
            return;
        }

        Debug.WriteLine("WindowSwitchService: Alt+backtick registered.");
        _wasCycleKeyDown = IsKeyDown(VkOem3);
        _monitorTimer.Start();
    }

    private void StopMonitoring()
    {
        _monitorTimer.Stop();
        if (_isHotkeyRegistered)
        {
            if (!UnregisterHotKey(_windowHandle, HotkeyId) && IsWindow(_windowHandle))
                ReportHotkeyError("창 전환 단축키 등록을 해제할 수 없습니다.", "WindowSwitchService.UnregisterHotKey");

            _isHotkeyRegistered = false;
        }

        _pendingPolledHotkey = null;
        _lastPolledHotkeyTime = null;
        _pendingActivation = null;
        _currentClientIndex = null;
        _lastForegroundWindow = IntPtr.Zero;
    }

    private static void ReportHotkeyError(string message, string context)
    {
        var error = new Win32Exception(Marshal.GetLastWin32Error());
        _ = App.ExceptionHandler.ShowRecoverableAsync(new InvalidOperationException(message, error), context);
    }

    private nint WindowSubclassProc(nint hwnd, uint message, nint wParam, nint lParam, nuint subclassId, nint refData)
    {
        if (message == WmHotkey && wParam == HotkeyId)
        {
            try
            {
                if (_isHotkeyRegistered && !_isDisposed)
                    OnRegisteredHotkey();
            }
            catch (Exception ex)
            {
                _ = App.ExceptionHandler.ShowRecoverableAsync(ex, "WindowSwitchService.WmHotkey");
            }

            return IntPtr.Zero;
        }

        return DefSubclassProc(hwnd, message, wParam, lParam);
    }

    private void OnRegisteredHotkey()
    {
        Debug.WriteLine("WindowSwitchService: WM_HOTKEY received.");
        // A delayed WM_HOTKEY for an already handled press must not advance a second slot.
        if (_lastPolledHotkeyTime is int polledAt &&
            unchecked((uint)(polledAt - GetMessageTime())) <= LateHotkeyMessageWindowMilliseconds)
        {
            return;
        }

        _pendingPolledHotkey = null;
        _wasCycleKeyDown = IsKeyDown(VkOem3);
        CycleToNextClient();
    }

    private void CycleToNextClient(nint? expectedForegroundWindow = null)
    {
        RefreshClients();
        if (!_isHotkeyRegistered)
            return;

        nint foregroundWindow = GetStableForegroundWindow();
        if (expectedForegroundWindow.HasValue && foregroundWindow != expectedForegroundWindow.Value)
            return;

        TrackForegroundWindow(foregroundWindow);

        int current = Array.FindIndex(_activeClients, target => target.ClientIndex == _currentClientIndex);
        SwitchClientTarget next = _activeClients[(current + 1) % _activeClients.Length];
        if (!TryGetTopLevelWindow(next.ProcessId, out nint windowHandle))
            return;

        _pendingActivation = null;
        if (!RequestForegroundWindow(foregroundWindow, windowHandle))
        {
            Debug.WriteLine("WindowSwitchService: could not request foreground activation.");
            return;
        }

        // An activation request can complete after the call returns.
        _pendingActivation = new PendingActivation(
            next, windowHandle, foregroundWindow, Environment.TickCount64 + ActivationTimeoutMilliseconds);
        ObserveActivation(GetStableForegroundWindow());
    }

    private bool RequestForegroundWindow(nint foregroundWindow, nint targetWindow)
    {
        if (SetForegroundWindow(targetWindow))
            return true;

        if (!ResolveClientIndex(foregroundWindow).HasValue || GetStableForegroundWindow() != foregroundWindow)
            return false;

        // Default processing of SC_HOTKEY activates the window in lParam. The active game's
        // window can process the command when Windows denies our direct foreground request.
        bool posted = PostMessageW(foregroundWindow, WmSysCommand, ScHotkey, targetWindow);
        Debug.WriteLine($"WindowSwitchService: SC_HOTKEY posted to the foreground game: {posted}.");
        return posted;
    }

    private void OnMonitorTick(DispatcherQueueTimer sender, object args)
        => _ = SafeExecution.RunHandledAsync(PollWindowSwitchState, "WindowSwitchService.PollWindowSwitchState");

    private void PollWindowSwitchState()
    {
        if (!_isHotkeyRegistered)
            return;

        nint foregroundWindow = GetStableForegroundWindow();
        TrackForegroundWindow(foregroundWindow);
        ObserveActivation(foregroundWindow);
        PollHotkey(foregroundWindow);
    }

    private void PollHotkey(nint foregroundWindow)
    {
        bool isCycleKeyDown = IsKeyDown(VkOem3);
        bool pressed = isCycleKeyDown && !_wasCycleKeyDown;
        _wasCycleKeyDown = isCycleKeyDown;
        if (pressed && IsAltOnlyDown() && ResolveClientIndex(foregroundWindow).HasValue)
        {
            _pendingPolledHotkey = new PendingHotkey(
                foregroundWindow, Environment.TickCount64 + HotkeyMessageWaitMilliseconds);
        }

        if (_pendingPolledHotkey is not { } pending)
            return;

        if (foregroundWindow != pending.SourceWindow)
        {
            _pendingPolledHotkey = null;
            return;
        }

        if (Environment.TickCount64 < pending.Deadline)
            return;

        _pendingPolledHotkey = null;
        _lastPolledHotkeyTime = Environment.TickCount;
        Debug.WriteLine("WindowSwitchService: Alt+backtick detected by polling while a game was in the foreground.");
        CycleToNextClient(pending.SourceWindow);
    }

    private void TrackForegroundWindow(nint foregroundWindow)
    {
        if (foregroundWindow == _lastForegroundWindow)
            return;

        _lastForegroundWindow = foregroundWindow;
        _currentClientIndex = ResolveClientIndex(foregroundWindow) ?? _currentClientIndex;
    }

    private void ObserveActivation(nint foregroundWindow)
    {
        if (_pendingActivation is not { } pending)
            return;

        if (foregroundWindow == pending.WindowHandle)
        {
            _pendingActivation = null;
            _currentClientIndex = pending.Target.ClientIndex;
            _lastForegroundWindow = foregroundWindow;
            Debug.WriteLine("WindowSwitchService: target is the foreground window.");
            return;
        }

        if (foregroundWindow != IntPtr.Zero && foregroundWindow != pending.SourceWindow)
        {
            _pendingActivation = null;
            return;
        }

        if (Environment.TickCount64 < pending.Deadline)
            return;

        _pendingActivation = null;
        Debug.WriteLine("WindowSwitchService: target did not become the foreground window.");
    }

    private int? ResolveClientIndex(nint windowHandle)
    {
        if (windowHandle == IntPtr.Zero || GetWindowThreadProcessId(windowHandle, out int processId) == 0)
            return null;

        foreach (SwitchClientTarget target in _activeClients)
        {
            if (target.ProcessId == processId)
                return target.ClientIndex;
        }

        return null;
    }

    private static bool IsKeyDown(int virtualKey)
        => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    private static bool IsAltOnlyDown()
        => IsKeyDown(VkMenu) && !IsKeyDown(VkShift) && !IsKeyDown(VkControl) &&
           !IsKeyDown(VkLWin) && !IsKeyDown(VkRWin);

    private static bool TryGetTopLevelWindow(int processId, out nint windowHandle)
    {
        nint resolvedWindowHandle = IntPtr.Zero;

        EnumWindows((hwnd, _) =>
        {
            if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd) || IsIconic(hwnd))
                return true;

            if (GetWindow(hwnd, GwOwner) != IntPtr.Zero)
                return true;

            GetWindowThreadProcessId(hwnd, out int windowProcessId);
            if (windowProcessId != processId)
                return true;

            resolvedWindowHandle = hwnd;
            return false;
        }, IntPtr.Zero);

        windowHandle = resolvedWindowHandle;
        return windowHandle != IntPtr.Zero;
    }

    private static nint GetStableForegroundWindow()
        => TryGetStableWindowHandle(GetForegroundWindow(), out nint stableWindowHandle)
            ? stableWindowHandle
            : IntPtr.Zero;

    private static bool TryGetStableWindowHandle(nint windowHandle, out nint stableWindowHandle)
    {
        stableWindowHandle = IntPtr.Zero;

        if (windowHandle == IntPtr.Zero || !IsWindow(windowHandle))
            return false;

        nint rootOwnerWindow = GetAncestor(windowHandle, GaRootOwner);
        if (rootOwnerWindow != IntPtr.Zero)
            windowHandle = rootOwnerWindow;

        if (!IsWindow(windowHandle) || !IsWindowVisible(windowHandle) || IsIconic(windowHandle))
            return false;

        stableWindowHandle = windowHandle;
        return true;
    }

    private readonly record struct SwitchClientTarget(int ClientIndex, int ProcessId);

    private readonly record struct PendingHotkey(nint SourceWindow, long Deadline);

    private readonly record struct PendingActivation(
        SwitchClientTarget Target, nint WindowHandle, nint SourceWindow, long Deadline);

    private delegate nint SubclassProc(nint hwnd, uint message, nint wParam, nint lParam, nuint subclassId, nint refData);

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint hwnd, SubclassProc callback, nuint subclassId, nint refData);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint hwnd, SubclassProc callback, nuint subclassId);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint hwnd, int id);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessageW(nint hwnd, uint message, nint wParam, nint lParam);

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern int GetMessageTime();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out int lpdwProcessId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hWnd, uint uCmd);

    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint hWnd, uint gaFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint hWnd);
}
