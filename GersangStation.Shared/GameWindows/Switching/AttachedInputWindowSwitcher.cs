using System.ComponentModel;
using System.Runtime.InteropServices;

namespace GersangStation.Shared.GameWindows.Switching;

/// <summary>Detects shortcuts with Raw Input and activates the selected window through the foreground input queue.</summary>
internal sealed class AttachedInputWindowSwitcher : IDisposable
{
    private const uint WmInput = 0xFF, WmNcDestroy = 0x82;
    private const uint RawInputSink = 0x100, RawInputRemove = 1;
    private const uint SubclassId = 0x47534154;

    private readonly nint _host;
    private readonly Action<WindowSwitchHotkey> _detected;
    private readonly IProgress<WindowSwitchDiagnostic>? _errors;
    private readonly SubclassProc _windowProc;
    private readonly HashSet<(nint Device, int Key)> _held = [];
    private GCHandle _lifetime;
    private bool _registered, _startFailed;
    private int _busy;

    internal AttachedInputWindowSwitcher(nint host, Action<WindowSwitchHotkey> detected,
        IProgress<WindowSwitchDiagnostic>? errors)
    {
        _host = host;
        _detected = detected;
        _errors = errors;
        _windowProc = ProcessMessage;
    }

    internal void Start()
    {
        if (_registered || _startFailed)
            return;
        if (!_lifetime.IsAllocated)
        {
            if (!SetWindowSubclass(_host, _windowProc, SubclassId, 0))
            {
                _startFailed = true;
                Report("SubscribeRawInput", Marshal.GetLastPInvokeError());
                return;
            }
            _lifetime = GCHandle.Alloc(this);
        }

        _held.Clear();
        _registered = RegisterKeyboard(RawInputSink, _host);
        if (!_registered)
        {
            _startFailed = true;
            Report("RegisterRawInputDevices", Marshal.GetLastPInvokeError());
        }
    }

    internal void Stop()
    {
        if (_registered && !RegisterKeyboard(RawInputRemove, 0))
            Report("UnregisterRawInputDevices", Marshal.GetLastPInvokeError());

        _registered = false;
        _startFailed = false;
        _held.Clear();
    }

    public void Dispose()
    {
        Stop();
        if (_lifetime.IsAllocated && RemoveWindowSubclass(_host, _windowProc, SubclassId))
            _lifetime.Free();
    }

    internal void Activate(nint source, GameWindowSwitchTarget target, CancellationToken cancellation)
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        // Joining input queues can block behind a hung game. Never join from the app's UI thread.
        var worker = new Thread(() =>
        {
            try { ActivateOnWorker(source, target, cancellation); }
            catch (Exception ex) { _errors?.Report(new WindowSwitchDiagnostic("AttachActivation", ex)); }
            finally { Volatile.Write(ref _busy, 0); }
        }) { IsBackground = true, Name = "Game window activation" };

        try { worker.Start(); }
        catch
        {
            Volatile.Write(ref _busy, 0);
            throw;
        }
    }

    private void ActivateOnWorker(nint source, GameWindowSwitchTarget target, CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested || source == 0 || !target.Exists ||
            GameWindowSwitchNative.GetForegroundWindow() != source)
            return;

        // Create a message queue before attaching to the foreground thread.
        PeekMessageW(out _, 0, 0, 0, 0);
        uint caller = GetCurrentThreadId();
        uint foreground = GameWindow.GetWindowThreadProcessId(source, out _);
        if (foreground == 0 || !AttachThreadInput(caller, foreground, true))
        {
            if (foreground != 0)
                Report("AttachThreadInput", Marshal.GetLastPInvokeError());
            return;
        }

        try
        {
            if (cancellation.IsCancellationRequested || !target.Exists || GameWindowSwitchNative.GetForegroundWindow() != source)
                return;
            if (GameWindow.IsIconic(target.Window))
                ShowWindowAsync(target.Window, 9);
            BringWindowToTop(target.Window);
            SetForegroundWindow(target.Window);
            // SetForegroundWindow assigns the target's foreground queue. SetFocus on a window in
            // another queue may fail even though the target has already received keyboard focus.
        }
        finally
        {
            if (!AttachThreadInput(caller, foreground, false))
                Report("DetachThreadInput", Marshal.GetLastPInvokeError());
        }
    }

    private nint ProcessMessage(nint hwnd, uint message, nint wParam, nint lParam, nuint id, nint data)
    {
        try
        {
            if (message == WmInput && _registered)
                ReadRawInput(lParam);
            else if (message == WmNcDestroy)
                Dispose();
        }
        catch (Exception ex)
        {
            _errors?.Report(new WindowSwitchDiagnostic("RawInputCallback", ex));
        }
        return DefSubclassProc(hwnd, message, wParam, lParam);
    }

    private void ReadRawInput(nint message)
    {
        uint size = (uint)Marshal.SizeOf<RawInput>();
        if (GetRawInputData(message, 0x10000003, out var input, ref size, (uint)Marshal.SizeOf<RawHeader>()) == uint.MaxValue ||
            input.Header.Type != 1)
            return;

        bool extended = (input.Flags & 2) != 0;
        int code = input.VirtualKey switch
        {
            0x12 => extended ? 0xA5 : 0xA4,
            0x11 => extended ? 0xA3 : 0xA2,
            0x10 => input.MakeCode == 0x36 ? 0xA1 : 0xA0,
            _ => input.VirtualKey
        };
        bool modifier = code is >= 0xA0 and <= 0xA5 or 0x5B or 0x5C;
        if (!modifier && !WindowSwitchHotkey.IsSupportedKey(code))
            return;

        var key = (input.Header.Device, code);
        if ((input.Flags & 1) != 0)
        {
            _held.Remove(key);
            return;
        }

        if (!_held.Add(key) || modifier)
            return;

        WindowSwitchModifiers modifiers = WindowSwitchModifiers.None;
        foreach (var pressed in _held)
        {
            modifiers |= pressed.Key switch
            {
                0xA0 or 0xA1 => WindowSwitchModifiers.Shift,
                0xA2 or 0xA3 => WindowSwitchModifiers.Control,
                0xA4 or 0xA5 => WindowSwitchModifiers.Alt,
                0x5B or 0x5C => WindowSwitchModifiers.Windows,
                _ => WindowSwitchModifiers.None
            };
        }
        if (modifiers != WindowSwitchModifiers.None)
            _detected(new WindowSwitchHotkey(modifiers, code));
    }

    private void Report(string operation, int error)
        => _errors?.Report(new WindowSwitchDiagnostic(operation, new Win32Exception(error)));

    private static bool RegisterKeyboard(uint flags, nint window)
    {
        var device = new RawDevice { UsagePage = 1, Usage = 6, Flags = flags, Target = window };
        return RegisterRawInputDevices(in device, 1, (uint)Marshal.SizeOf<RawDevice>());
    }

    private delegate nint SubclassProc(nint hwnd, uint message, nint wParam, nint lParam, nuint id, nint data);

    [StructLayout(LayoutKind.Sequential)]
    private struct RawDevice
    {
        public ushort UsagePage, Usage;
        public uint Flags;
        public nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawHeader
    {
        public uint Type, Size;
        public nint Device, WParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInput
    {
        public RawHeader Header;
        public ushort MakeCode, Flags, Reserved, VirtualKey;
        public uint Message, ExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public nint Window;
        public uint Message;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public int X, Y;
        public uint Private;
    }

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool SetWindowSubclass(nint hwnd, SubclassProc callback, nuint id, nint data);

    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(nint hwnd, SubclassProc callback, nuint id);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(in RawDevice device, uint count, uint size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(nint input, uint command, out RawInput data, ref uint size, uint headerSize);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool PeekMessageW(out Msg message, nint hwnd, uint first, uint last, uint remove);

    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AttachThreadInput(uint caller, uint other, bool attach);

    [DllImport("user32.dll")] private static extern bool BringWindowToTop(nint window);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
}
