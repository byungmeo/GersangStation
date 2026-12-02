using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GersangStation.Shared.Input;

/// <summary>A running client slot and its game process.</summary>
public readonly record struct WindowSwitchClient(int ClientIndex, int ProcessId);

/// <summary>A shortcut for one client slot, or a cycling shortcut when ClientIndex is null.</summary>
public readonly record struct WindowSwitchBinding(WindowSwitchHotkey Hotkey, int? ClientIndex = null);

public sealed record WindowSwitchDiagnostic(string Operation, Exception Exception);

/// <summary>Registers shortcuts and activates game windows on the thread that owns the supplied host window.</summary>
public sealed class WindowSwitchService : IDisposable
{
    private const uint WmHotkey = 0x0312;
    private const uint WmTimer = 0x0113;
    private const uint WmNcDestroy = 0x0082;
    private const uint WmSysCommand = 0x0112;
    private const int ScHotkey = 0xF150;
    private const int FirstHotkeyId = 0x4700;
    private const int ProbeHotkeyId = 0x4800;
    private const int ErrorHotkeyNotRegistered = 1419;
    private const uint ModNoRepeat = 0x4000;
    private const uint SubclassId = 0x47535753;
    private const uint TimerId = SubclassId;
    private const uint GaRootOwner = 3;
    private const uint GwOwner = 4;
    private const int HotkeyMessageWaitMilliseconds = 40;
    private const int LateHotkeyMessageWindowMilliseconds = 250;
    private const int ActivationTimeoutMilliseconds = 250;
    private const int PollIntervalMilliseconds = 10;

    private readonly nint _window;
    private readonly uint _ownerThread;
    private readonly IProgress<WindowSwitchDiagnostic>? _diagnostics;
    private readonly SubclassProc _subclassProc;
    private GCHandle _subclassLifetime;
    private readonly Dictionary<int, HotkeyState> _hotkeys = [];
    private readonly HashSet<int> _nativeHotkeyIds = [];
    private WindowSwitchBinding[] _bindings = [];
    private WindowSwitchBinding[] _eligibleBindings = [];
    private WindowSwitchClient[] _clients = [];
    private bool _enabled;
    private bool _suspended;
    private bool _gameForegroundOnly;
    private bool _needsGameKeySample;
    private bool _timerRunning;
    private bool _disposed;
    private nint _lastForegroundWindow;
    private int? _currentClientIndex;
    private PendingActivation? _pendingActivation;

    public WindowSwitchService(nint window, IProgress<WindowSwitchDiagnostic>? diagnostics = null)
    {
        _ownerThread = GetCurrentThreadId();
        if (window == 0 || GetWindowThreadProcessId(window, out _) != _ownerThread)
            throw new ArgumentException("The host window must belong to the calling thread.", nameof(window));

        _window = window;
        _diagnostics = diagnostics;
        _subclassProc = WindowSubclassProc;
    }

    public bool IsHostForeground => GetStableForegroundWindow() == _window;

    public void SetEnabled(bool enabled)
    {
        CheckAccess();
        if (_enabled == enabled)
            return;

        _enabled = enabled;
        if (!enabled)
        {
            _lastForegroundWindow = 0;
            _currentClientIndex = null;
        }

        UpdateMonitoring();
    }

    /// <summary>Releases global shortcuts while the host is editing them.</summary>
    public void SetSuspended(bool suspended)
    {
        CheckAccess();
        if (_suspended == suspended)
            return;

        _suspended = suspended;
        UpdateMonitoring();
    }

    /// <summary>Uses local key-state polling only while a tracked game window is in the foreground.</summary>
    public void SetGameForegroundOnly(bool enabled)
    {
        CheckAccess();
        if (_gameForegroundOnly == enabled)
            return;

        _gameForegroundOnly = enabled;
        UpdateMonitoring(force: true);
    }

    /// <summary>Sets one cycling binding or a set of individual client bindings.</summary>
    public void SetBindings(IEnumerable<WindowSwitchBinding> bindings)
    {
        CheckAccess();
        ArgumentNullException.ThrowIfNull(bindings);
        WindowSwitchBinding[] updated = bindings.ToArray();
        if (updated.Length > ProbeHotkeyId - FirstHotkeyId ||
            updated.Any(binding => !binding.Hotkey.IsValid || binding.ClientIndex < 0) ||
            updated.Select(binding => binding.Hotkey).Distinct().Count() != updated.Length ||
            updated.Select(binding => binding.ClientIndex).Distinct().Count() != updated.Length ||
            (updated.Length > 1 && updated.Any(binding => binding.ClientIndex is null)))
        {
            throw new ArgumentException("Bindings must specify one cycling shortcut or distinct shortcuts for individual clients.", nameof(bindings));
        }

        _bindings = updated;
        UpdateMonitoring();
    }

    /// <summary>Updates the current clients using their configured slot numbers, regardless of launch order.</summary>
    public void SetClients(IEnumerable<WindowSwitchClient> clients)
    {
        CheckAccess();
        ArgumentNullException.ThrowIfNull(clients);
        _clients = clients
            .Where(client => client.ClientIndex >= 0 && client.ProcessId > 0)
            .DistinctBy(client => client.ClientIndex)
            .OrderBy(client => client.ClientIndex)
            .ToArray();

        if (_pendingActivation is { } pending && !_clients.Contains(pending.Client))
            _pendingActivation = null;
        if (!_clients.Any(client => client.ClientIndex == _currentClientIndex))
            _currentClientIndex = null;

        // A slot can be reused by a new process without changing its binding.
        TrackForeground(GetStableForegroundWindow());
        UpdateMonitoring();
    }

    /// <summary>Checks whether Windows will accept a shortcut. Does not retain the registration.</summary>
    public bool TryCheckHotkey(WindowSwitchHotkey hotkey, out int errorCode)
    {
        CheckAccess();
        if (!hotkey.IsValid)
            throw new ArgumentException("Invalid window switch shortcut.", nameof(hotkey));

        errorCode = 0;
        if (!_gameForegroundOnly && _hotkeys.Values.Any(state => state.Binding.Hotkey == hotkey))
            return true;

        if (_nativeHotkeyIds.Contains(ProbeHotkeyId) && !TryUnregisterHotkey(ProbeHotkeyId, out errorCode))
            return false;

        return TryRegisterHotkey(ProbeHotkeyId, hotkey, out errorCode) &&
            TryUnregisterHotkey(ProbeHotkeyId, out errorCode);
    }

    public void Dispose()
    {
        VerifyThread();
        if (_disposed)
            return;

        _disposed = true;
        ResetMonitoring();
        if (_subclassLifetime.IsAllocated &&
            RemoveWindowSubclass(_window, _subclassProc, SubclassId))
        {
            _subclassLifetime.Free();
        }
    }

    private void UpdateMonitoring(bool force = false)
    {
        WindowSwitchBinding[] eligible = _enabled && !_suspended
            ? _bindings.Where(binding => binding.ClientIndex is int clientIndex
                ? _clients.Any(client => client.ClientIndex == clientIndex)
                : _clients.Length >= 2).ToArray()
            : [];

        if (!force && eligible.SequenceEqual(_eligibleBindings))
            return;

        ResetMonitoring();
        _eligibleBindings = eligible;
        if (eligible.Length == 0 || !EnsureSubclass())
            return;

        for (int index = 0; index < eligible.Length; index++)
        {
            int id = FirstHotkeyId + index;
            WindowSwitchBinding binding = eligible[index];
            if (!_gameForegroundOnly && !TryRegisterHotkey(id, binding.Hotkey, out int errorCode))
            {
                Report("RegisterHotKey", new Win32Exception(errorCode, $"Could not register {binding.Hotkey} (Win32 {errorCode})."));
                continue;
            }

            bool isKeyDown = !_gameForegroundOnly && WindowSwitchHotkey.IsKeyDown(binding.Hotkey.Key);
            _hotkeys.Add(id, new HotkeyState(binding, isKeyDown));
        }

        if (_hotkeys.Count == 0)
            return;

        _timerRunning = SetTimer(_window, TimerId, PollIntervalMilliseconds, 0) != 0;
        if (!_timerRunning)
            Report("SetTimer", new Win32Exception(Marshal.GetLastPInvokeError()));
    }

    private bool EnsureSubclass()
    {
        if (_subclassLifetime.IsAllocated)
            return true;

        _subclassLifetime = GCHandle.Alloc(this);
        if (SetWindowSubclass(_window, _subclassProc, SubclassId, 0))
            return true;

        int errorCode = Marshal.GetLastPInvokeError();
        _subclassLifetime.Free();
        Report("SetWindowSubclass", new Win32Exception(errorCode));
        return false;
    }

    private bool TryRegisterHotkey(int id, WindowSwitchHotkey hotkey, out int errorCode)
    {
        if (_nativeHotkeyIds.Contains(id) && !TryUnregisterHotkey(id, out errorCode))
            return false;

        if (!RegisterHotKey(_window, id, (uint)hotkey.Modifiers | ModNoRepeat, (uint)hotkey.Key))
        {
            errorCode = Marshal.GetLastPInvokeError();
            return false;
        }

        _nativeHotkeyIds.Add(id);
        errorCode = 0;
        return true;
    }

    private bool TryUnregisterHotkey(int id, out int errorCode)
    {
        errorCode = UnregisterHotKey(_window, id) ? 0 : Marshal.GetLastPInvokeError();
        if (errorCode != 0 && errorCode != ErrorHotkeyNotRegistered)
            return false;

        _nativeHotkeyIds.Remove(id);
        errorCode = 0;
        return true;
    }

    private void ResetMonitoring()
    {
        if (_timerRunning)
        {
            KillTimer(_window, TimerId);
            _timerRunning = false;
        }

        _pendingActivation = null;
        _needsGameKeySample = _gameForegroundOnly;
        _eligibleBindings = [];
        _hotkeys.Clear();
        foreach (int id in _nativeHotkeyIds.ToArray())
        {
            if (!TryUnregisterHotkey(id, out int errorCode) && IsWindow(_window))
                Report("UnregisterHotKey", new Win32Exception(errorCode));
        }
    }

    private nint WindowSubclassProc(nint hwnd, uint message, nint wParam, nint lParam, nuint subclassId, nint refData)
    {
        try
        {
            if (message == WmNcDestroy)
            {
                _disposed = true;
                ResetMonitoring();
                RemoveWindowSubclass(hwnd, _subclassProc, SubclassId);
                if (_subclassLifetime.IsAllocated)
                    _subclassLifetime.Free();
            }
            else if (message == WmHotkey && !_gameForegroundOnly &&
                _hotkeys.TryGetValue((int)wParam, out HotkeyState? state))
            {
                OnRegisteredHotkey(state, unchecked((uint)lParam));
                return 0;
            }
            else if (message == WmTimer && wParam == TimerId && _timerRunning)
            {
                Poll();
                return 0;
            }
        }
        catch (Exception ex)
        {
            ResetMonitoring();
            Report("WindowCallback", ex);
        }

        return DefSubclassProc(hwnd, message, wParam, lParam);
    }

    private void OnRegisteredHotkey(HotkeyState state, uint keyData)
    {
        WindowSwitchHotkey hotkey = state.Binding.Hotkey;
        int messageTime = GetMessageTime();
        if ((int)(keyData >> 16) != hotkey.Key || (keyData & 0xF) != (uint)hotkey.Modifiers ||
            unchecked(messageTime - state.RegisteredAt) < 0 ||
            (state.LastPolledTime is int polledAt &&
                unchecked((uint)(polledAt - messageTime)) <= LateHotkeyMessageWindowMilliseconds))
        {
            return;
        }

        state.PolledPress = null;
        bool isKeyDown = WindowSwitchHotkey.IsKeyDown(hotkey.Key);
        foreach (HotkeyState sameKey in _hotkeys.Values.Where(item => item.Binding.Hotkey.Key == hotkey.Key))
            sameKey.WasKeyDown = isKeyDown;

        SwitchWindow(state.Binding, GetStableForegroundWindow());
    }

    private void Poll()
    {
        nint foreground = GetStableForegroundWindow();
        TrackForeground(foreground);
        ObserveActivation(foreground);

        bool isGameForeground = ResolveClientIndex(foreground).HasValue;
        if (_gameForegroundOnly && !isGameForeground)
        {
            // Sample held keys on return without treating them as new presses.
            _needsGameKeySample = true;
            return;
        }

        WindowSwitchModifiers modifiers = isGameForeground ? WindowSwitchHotkey.ReadModifiers() : WindowSwitchModifiers.None;
        long now = Environment.TickCount64;
        foreach (HotkeyState state in _hotkeys.Values)
        {
            WindowSwitchHotkey hotkey = state.Binding.Hotkey;
            bool isKeyDown = WindowSwitchHotkey.IsKeyDown(hotkey.Key);
            if (!_needsGameKeySample && isKeyDown && !state.WasKeyDown &&
                isGameForeground && modifiers == hotkey.Modifiers)
            {
                int wait = _gameForegroundOnly ? 0 : HotkeyMessageWaitMilliseconds;
                state.PolledPress = new PolledPress(foreground, now + wait);
            }

            state.WasKeyDown = isKeyDown;
            if (state.PolledPress is not { } pending)
                continue;

            if (!isGameForeground || foreground != pending.Window)
            {
                state.PolledPress = null;
                continue;
            }

            if (now < pending.Deadline)
                continue;

            state.PolledPress = null;
            if (GetStableForegroundWindow() != foreground)
                continue;

            state.LastPolledTime = Environment.TickCount;
            SwitchWindow(state.Binding, foreground);
        }
        _needsGameKeySample = false;
    }

    private void SwitchWindow(WindowSwitchBinding binding, nint foreground)
    {
        TrackForeground(foreground);
        if (!TryGetTarget(binding, foreground, out WindowSwitchClient client, out nint target))
            return;

        _pendingActivation = null;
        if (target == foreground || !RequestForegroundWindow(foreground, target))
            return;

        // Requests between different input queues can complete after the native call returns.
        _pendingActivation = new PendingActivation(
            client, target, foreground, Environment.TickCount64 + ActivationTimeoutMilliseconds);
        ObserveActivation(GetStableForegroundWindow());
    }

    private bool TryGetTarget(WindowSwitchBinding binding, nint foreground, out WindowSwitchClient client, out nint window)
    {
        if (binding.ClientIndex is int clientIndex)
        {
            client = Array.Find(_clients, candidate => candidate.ClientIndex == clientIndex);
            return TryGetTopLevelWindow(client.ProcessId, out window);
        }

        int current = Array.FindIndex(_clients, candidate => candidate.ClientIndex == _currentClientIndex);
        for (int offset = 1; offset <= _clients.Length; offset++)
        {
            client = _clients[(current + offset) % _clients.Length];
            if (TryGetTopLevelWindow(client.ProcessId, out window) && window != foreground)
                return true;
        }

        client = default;
        window = 0;
        return false;
    }

    private bool RequestForegroundWindow(nint foreground, nint target)
    {
        if (_gameForegroundOnly && (!ResolveClientIndex(foreground).HasValue || GetStableForegroundWindow() != foreground))
            return false;

        if (SetForegroundWindow(target))
            return true;

        if (!ResolveClientIndex(foreground).HasValue || GetStableForegroundWindow() != foreground)
            return false;

        // The active game's default window procedure can activate the window specified by SC_HOTKEY.
        return PostMessageW(foreground, WmSysCommand, ScHotkey, target);
    }

    private void TrackForeground(nint foreground)
    {
        if (foreground == _lastForegroundWindow)
            return;

        _lastForegroundWindow = foreground;
        _currentClientIndex = ResolveClientIndex(foreground) ?? _currentClientIndex;
    }

    private void ObserveActivation(nint foreground)
    {
        if (_pendingActivation is not { } pending)
            return;

        if (foreground == pending.TargetWindow)
        {
            _pendingActivation = null;
            _currentClientIndex = pending.Client.ClientIndex;
            _lastForegroundWindow = foreground;
        }
        else if ((foreground != 0 && foreground != pending.SourceWindow) || Environment.TickCount64 >= pending.Deadline)
        {
            _pendingActivation = null;
        }
    }

    private int? ResolveClientIndex(nint window)
    {
        if (window == 0 || GetWindowThreadProcessId(window, out int processId) == 0)
            return null;

        foreach (WindowSwitchClient client in _clients)
        {
            if (client.ProcessId == processId)
                return client.ClientIndex;
        }

        return null;
    }

    private static bool TryGetTopLevelWindow(int processId, out nint window)
    {
        nint result = 0;
        if (processId > 0)
        {
            EnumWindows((candidate, _) =>
            {
                if (!IsWindowVisible(candidate) || IsIconic(candidate) || GetWindow(candidate, GwOwner) != 0)
                    return true;

                GetWindowThreadProcessId(candidate, out int candidatePid);
                if (candidatePid != processId)
                    return true;

                result = candidate;
                return false;
            }, 0);
        }

        window = result;
        return window != 0;
    }

    private static nint GetStableForegroundWindow()
    {
        nint foreground = GetForegroundWindow();
        if (foreground == 0)
            return 0;

        nint root = GetAncestor(foreground, GaRootOwner);
        if (root != 0)
            foreground = root;

        return IsWindow(foreground) && IsWindowVisible(foreground) && !IsIconic(foreground)
            ? foreground
            : 0;
    }

    private void CheckAccess()
    {
        VerifyThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private void VerifyThread()
    {
        if (GetCurrentThreadId() != _ownerThread)
            throw new InvalidOperationException("Window switching must run on the host window's thread.");
    }

    private void Report(string operation, Exception exception)
    {
        try
        {
            _diagnostics?.Report(new WindowSwitchDiagnostic(operation, exception));
        }
        catch (Exception observerException)
        {
            Trace.TraceWarning("Window switch diagnostic failed: {0}", observerException);
        }
    }

    private sealed class HotkeyState(WindowSwitchBinding binding, bool isKeyDown)
    {
        public WindowSwitchBinding Binding { get; } = binding;
        public int RegisteredAt { get; } = Environment.TickCount;
        public bool WasKeyDown { get; set; } = isKeyDown;
        public PolledPress? PolledPress { get; set; }
        public int? LastPolledTime { get; set; }
    }

    private readonly record struct PolledPress(nint Window, long Deadline);
    private readonly record struct PendingActivation(WindowSwitchClient Client, nint TargetWindow, nint SourceWindow, long Deadline);

    private delegate nint SubclassProc(nint hwnd, uint message, nint wParam, nint lParam, nuint subclassId, nint refData);
    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint hwnd, SubclassProc callback, nuint subclassId, nint refData);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint hwnd, SubclassProc callback, nuint subclassId);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nuint SetTimer(nint hwnd, nuint id, uint interval, nint callback);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool KillTimer(nint hwnd, nuint id);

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

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern int GetMessageTime();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out int processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hwnd, uint command);

    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint hwnd, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint hwnd);
}
