using System.Runtime.InteropServices;

namespace GersangStation.Shared.GameWindows.Switching;

/// <summary>Routes the configured slots and shortcuts to one selected window switcher.</summary>
public sealed class GameWindowSwitchController : IDisposable
{
    private const int ProbeId = 0x4801;
    private const uint RootOwner = 3;
    private readonly nint _host;
    private readonly WindowHotkeySwitcher _native;
    private readonly AttachedInputWindowSwitcher _attached;
    private readonly Dictionary<GameWindowSwitchTarget, int> _desired = [];
    private CancellationTokenSource _requests = new();
    private IReadOnlyList<WindowSwitchBinding> _bindings = [];
    private WindowSwitchClient[] _clients = [];
    private GameWindowSwitchTarget[] _targets = [];
    private GameWindowSwitchMethod _method;
    private bool _enabled, _gameOnly, _suspended, _probeRegistered, _excludeMinimized;
    private int _excludedClientsMask;
    private long _nextScan, _nextNativeUpdate;
    private int? _currentSlot;
    private nint _foreground;
    private int _configurationVersion, _nativeConfigurationVersion;
    private int? _nativeTargetSlot;

    public GameWindowSwitchController(nint host, IProgress<WindowSwitchDiagnostic>? errors = null)
    {
        _host = host;
        _native = new WindowHotkeySwitcher(errors);
        _attached = new AttachedInputWindowSwitcher(host, OnRawHotkey, errors);
    }

    public bool NeedsTick => CanMonitor || _native.HasRegistrations;

    public bool IsHostForeground => _host == GameWindowSwitchNative.GetForegroundWindow();

    public void Configure(GameWindowSwitchMethod method, bool gameOnly, IReadOnlyList<WindowSwitchBinding> bindings,
        bool excludeMinimized = false, int excludedClientsMask = 0)
    {
        if (_method == method && _gameOnly == gameOnly && _bindings.SequenceEqual(bindings) &&
            _excludeMinimized == excludeMinimized && _excludedClientsMask == excludedClientsMask)
            return;
        _method = method;
        _gameOnly = gameOnly;
        _bindings = bindings;
        _excludeMinimized = excludeMinimized;
        _excludedClientsMask = excludedClientsMask;
        Reset();
    }

    public void SetEnabled(bool enabled)
    {
        if (_enabled == enabled)
            return;
        _enabled = enabled;
        if (!enabled)
            _currentSlot = null;
        Reset();
    }

    public void SetSuspended(bool suspended)
    {
        if (_suspended == suspended)
            return;
        _suspended = suspended;
        Reset();
    }

    public void SetClients(IEnumerable<WindowSwitchClient> clients)
    {
        WindowSwitchClient[] updated = clients.OrderBy(client => client.ClientIndex).ToArray();
        if (_clients.SequenceEqual(updated))
            return;
        _clients = updated;
        if (!_clients.Any(item => item.ClientIndex == _currentSlot))
            _currentSlot = null;
        Reset();
    }

    private void Reset()
    {
        _requests.Cancel();
        _requests.Dispose();
        _requests = new CancellationTokenSource();
        _native.Configure();
        _configurationVersion++;
        _nextScan = _nextNativeUpdate = 0;

        if (!CanMonitor || _method == GameWindowSwitchMethod.WindowHotkey)
            _attached.Stop();
        Tick();
    }

    private bool CanMonitor => _enabled && !_suspended && _clients.Length > 0;

    /// <summary>Called by the host's UI-thread timer.</summary>
    public void Tick()
    {
        long now = Environment.TickCount64;
        if (!CanMonitor || _method == GameWindowSwitchMethod.AttachedInput)
        {
            _desired.Clear();
            if (now >= _nextNativeUpdate)
            {
                bool released = _native.Synchronize(_desired);
                if (CanMonitor && released)
                    _attached.Start();
                _nextNativeUpdate = now + 250;
            }
            if (!CanMonitor)
                return;
        }
        if (now >= _nextScan)
        {
            _nextScan = now + 250;
            _targets = _clients.Select(client =>
            {
                GameWindow.TryGetGersangMainWindow(client.ProcessId, includeMinimized: true, out nint window);
                return new GameWindowSwitchTarget(client.ClientIndex, client.ProcessId, window);
            }).Where(target => target.Window != 0).ToArray();
        }

        nint foreground = GameWindowSwitchNative.GetForegroundWindow();
        int? foregroundSlot = IdentifySlot(foreground);
        if (foregroundSlot.HasValue)
            _currentSlot = foregroundSlot;
        if (_method != GameWindowSwitchMethod.WindowHotkey)
            return;
        bool changed = foreground != _foreground;
        _foreground = foreground;
        if (!changed && now < _nextNativeUpdate)
            return;

        _nextNativeUpdate = now + 250;
        _desired.Clear();
        if (!_gameOnly || foregroundSlot.HasValue)
        {
            if (_bindings.Count == 1 && _bindings[0].ClientIndex == null)
            {
                WindowSwitchHotkey hotkey = _bindings[0].Hotkey;
                GameWindowSwitchTarget? target = SelectCycleTarget(foregroundSlot);
                // Holding a key across the focus change should not activate a second slot.
                if (_configurationVersion == _nativeConfigurationVersion && WindowSwitchHotkey.IsKeyDown(hotkey.Key))
                {
                    if (_nativeTargetSlot != target?.Slot)
                        _nextNativeUpdate = now + 15;
                    target = _nativeTargetSlot is int slot && FindTarget(slot) is { } bound && IsCycleCandidate(bound)
                        ? bound : null;
                }

                _nativeTargetSlot = target?.Slot;
                if (target is { Window: not 0 } recipient)
                    _desired.Add(recipient, GameWindowSwitchNative.Encode(hotkey));
            }
            else
            {
                foreach (WindowSwitchBinding binding in _bindings)
                    if (binding.ClientIndex is int slot && FindTarget(slot) is { } target)
                        _desired.Add(target, GameWindowSwitchNative.Encode(binding.Hotkey));
            }
        }
        else
        {
            _nativeTargetSlot = null;
        }

        _nativeConfigurationVersion = _configurationVersion;
        _native.Synchronize(_desired);
    }

    private int? IdentifySlot(nint window)
    {
        if (window == 0)
            return null;

        nint owner = GameWindowSwitchNative.GetAncestor(window, RootOwner);
        // A launcher banner can share the process ID without being the main game window.
        foreach (var target in _targets)
            if ((target.Window == window || target.Window == owner) && target.Exists)
                return target.Slot;
        return null;
    }

    private GameWindowSwitchTarget? FindTarget(int slot)
    {
        foreach (var target in _targets)
            if (target.Slot == slot)
                return target;
        return null;
    }

    private GameWindowSwitchTarget? SelectCycleTarget(int? foregroundSlot)
    {
        if (_targets.Length < 2 && _excludedClientsMask == 0)
            return null;

        GameWindowSwitchTarget? first = null;
        foreach (var target in _targets)
        {
            if (target.Slot == foregroundSlot || !IsCycleCandidate(target))
                continue;
            first ??= target;
            if (!_currentSlot.HasValue || target.Slot > _currentSlot.Value)
                return target;
        }
        return first;
    }

    private bool IsCycleCandidate(GameWindowSwitchTarget target) =>
        (_excludedClientsMask & (1 << target.Slot)) == 0 &&
        (!_excludeMinimized || !GameWindow.IsIconic(target.Window));

    private void OnRawHotkey(WindowSwitchHotkey hotkey)
    {
        if (_method != GameWindowSwitchMethod.AttachedInput || !CanMonitor)
            return;
        nint foreground = GameWindowSwitchNative.GetForegroundWindow();
        int? sourceSlot = IdentifySlot(foreground);
        if (_gameOnly && !sourceSlot.HasValue)
            return;

        _currentSlot = sourceSlot ?? _currentSlot;
        foreach (var binding in _bindings)
        {
            if (binding.Hotkey != hotkey)
                continue;

            var selected = binding.ClientIndex is int slot ? FindTarget(slot) : SelectCycleTarget(sourceSlot);
            if (selected is { } target && sourceSlot != target.Slot && foreground != target.Window)
            {
                _attached.Activate(foreground, target, _requests.Token);
            }
            return;
        }
    }

    public bool TryCheckHotkey(WindowSwitchHotkey hotkey, out int error)
    {
        if (_probeRegistered && !RemoveProbe(out error))
            return false;
        if (!GameWindowSwitchNative.RegisterHotKey(_host, ProbeId, (uint)hotkey.Modifiers | 0x4000, (uint)hotkey.Key))
        {
            error = Marshal.GetLastPInvokeError();
            return false;
        }

        _probeRegistered = true;
        if (!RemoveProbe(out error) || _method != GameWindowSwitchMethod.WindowHotkey)
            return !_probeRegistered;

        if (!GameWindowSwitchNative.Read(_host, out nint old, out error))
            return false;
        if (old != 0)
            return true;
        if (!GameWindowSwitchNative.Write(_host, GameWindowSwitchNative.Encode(hotkey), out nint result, out error))
            return false;
        if (result is not (1 or 2))
        {
            error = 87;
            return false;
        }
        if (!GameWindowSwitchNative.Write(_host, 0, out _, out error))
            return false;
        error = result == 2 ? GameWindowSwitchNative.HotkeyConflict : 0;
        return error == 0;
    }

    private bool RemoveProbe(out int error)
    {
        error = GameWindowSwitchNative.UnregisterHotKey(_host, ProbeId) ? 0 : Marshal.GetLastPInvokeError();
        if (error != 0 && error != 1419)
            return false;
        _probeRegistered = false;
        error = 0;
        return true;
    }

    public void Dispose()
    {
        _requests.Cancel();
        _requests.Dispose();
        _desired.Clear();
        _native.Synchronize(_desired);
        _attached.Dispose();
        if (_probeRegistered)
            RemoveProbe(out _);
    }
}
