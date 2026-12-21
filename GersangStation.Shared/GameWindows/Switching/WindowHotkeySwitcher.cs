using System.ComponentModel;

namespace GersangStation.Shared.GameWindows.Switching;

/// <summary>Lets Windows deliver the activation shortcut directly to the selected game window.</summary>
internal sealed class WindowHotkeySwitcher(IProgress<WindowSwitchDiagnostic>? errors)
{
    private const int Timeout = 1460;
    private const int GeneralFailure = 31;
    private const int FailureGraceMilliseconds = 1000;
    private readonly Dictionary<GameWindowSwitchTarget, int> _registered = [];
    private readonly HashSet<GameWindowSwitchTarget> _rollback = [];
    private readonly HashSet<(GameWindowSwitchTarget Target, int Key, string Operation, int Error)> _reported = [];
    private readonly Dictionary<(GameWindowSwitchTarget Target, int Key, string Operation), long> _failedSince = [];

    internal bool HasRegistrations => _registered.Count != 0;

    internal void Configure()
    {
        _reported.Clear();
        _failedSince.Clear();
    }

    internal bool Synchronize(Dictionary<GameWindowSwitchTarget, int> desired)
    {
        bool released = true;
        foreach (var (target, key) in _registered.ToArray())
        {
            if (!_rollback.Contains(target) && desired.TryGetValue(target, out int expected) && key == expected)
                continue;
            if (Release(target, key))
            {
                _registered.Remove(target);
                _rollback.Remove(target);
                _reported.RemoveWhere(entry => entry.Target == target);
            }
            else
            {
                released = false;
            }
        }

        foreach (var (target, key) in desired)
        {
            if (!_registered.ContainsKey(target) && !_registered.ContainsValue(key) && target.Exists)
                Register(target, key);
        }

        foreach (var failure in _failedSince.Keys.ToArray())
            if (!_registered.ContainsKey(failure.Target) && !desired.ContainsKey(failure.Target))
                _failedSince.Remove(failure);

        return released;
    }

    private void Register(GameWindowSwitchTarget target, int key)
    {
        if (!GameWindowSwitchNative.Read(target.Window, out nint previous, out int error))
        {
            ReportMessageFailure(target, key, "ReadWindowHotkey", error);
            return;
        }
        _failedSince.Remove((target, key, "ReadWindowHotkey"));
        if (!target.Exists)
            return;
        if (previous != 0)
        {
            Report(target, key, "WindowHotkeyAlreadyAssigned", GameWindowSwitchNative.HotkeyConflict);
            return;
        }
        if (!GameWindowSwitchNative.Write(target.Window, key, out nint result, out error))
        {
            ReportMessageFailure(target, key, "SetWindowHotkey", error);
            return;
        }
        _failedSince.Remove((target, key, "SetWindowHotkey"));
        if (!target.Exists)
            return;

        if (result == 1)
        {
            _registered[target] = key;
            _reported.RemoveWhere(entry => entry.Target == target);
        }
        else if (result == 2)
        {
            // Windows installs the duplicate before returning 2. Roll it back.
            if (!Release(target, key))
            {
                _registered[target] = key;
                _rollback.Add(target);
            }
            Report(target, key, "WindowHotkeyConflict", GameWindowSwitchNative.HotkeyConflict);
        }
        else
        {
            Report(target, key, "SetWindowHotkey", 87);
        }
    }

    private bool Release(GameWindowSwitchTarget target, int key)
    {
        if (!target.Exists)
            return true;
        if (!GameWindowSwitchNative.Read(target.Window, out nint current, out int error))
        {
            ReportMessageFailure(target, key, "ReadWindowHotkeyBeforeClear", error);
            return !target.Exists;
        }
        _failedSince.Remove((target, key, "ReadWindowHotkeyBeforeClear"));
        if (current != key || !target.Exists)
            return true;

        if (!GameWindowSwitchNative.Write(target.Window, 0, out nint result, out error))
        {
            ReportMessageFailure(target, key, "ClearWindowHotkey", error);
            return !target.Exists;
        }
        _failedSince.Remove((target, key, "ClearWindowHotkey"));
        if (result is 1 or 2 || !target.Exists)
            return true;

        Report(target, key, "ClearWindowHotkey", GeneralFailure, notifyUser: false);
        return false;
    }

    private void ReportMessageFailure(GameWindowSwitchTarget target, int key, string operation, int error)
    {
        if (!target.Exists)
            return;
        if (error is 0 or Timeout)
        {
            // The window can still have a valid HWND while the game is shutting down.
            // Retry through the existing synchronization loop before reporting a slow response.
            var failure = (target, key, operation);
            long now = Environment.TickCount64;
            if (_failedSince.TryAdd(failure, now) || now - _failedSince[failure] < FailureGraceMilliseconds)
                return;
        }
        Report(target, key, operation, error == 0 ? GeneralFailure : error, notifyUser: false);
    }

    private void Report(GameWindowSwitchTarget target, int key, string operation, int error, bool notifyUser = true)
    {
        if (errors != null && _reported.Add((target, key, operation, error)))
        {
            var exception = new Win32Exception(error,
                $"Window shortcut operation failed for client {target.Slot + 1} (Windows error {error}).");
            errors.Report(new WindowSwitchDiagnostic(operation, exception) { NotifyUser = notifyUser });
        }
    }
}
