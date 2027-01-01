using GersangStation.Shared.GameWindows.Switching;

namespace GersangStation.Modules;

/// <summary>Owns the shared switcher and its timer on the main form's message loop.</summary>
internal sealed class WindowSwitchController : IDisposable, IProgress<WindowSwitchDiagnostic> {
    private readonly GameMonitor monitor;
    private readonly WindowsFormsSynchronizationContext ui;
    private readonly GameWindowSwitchController engine;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 20 };
    private bool disposed;
    internal WindowSwitchOptions Options { get; private set; }
    internal event Action<WindowSwitchDiagnostic>? Failed;

    internal WindowSwitchController(nint host, GameMonitor monitor) {
        this.monitor = monitor;
        ui = SynchronizationContext.Current as WindowsFormsSynchronizationContext ?? new WindowsFormsSynchronizationContext();
        Options = ConfigManager.GetWindowSwitchOptions();
        engine = new GameWindowSwitchController(host, this);
        timer.Tick += OnTick;
        monitor.Changed += OnClientsChanged;
        try {
            Apply(Options);
        } catch {
            Dispose();
            throw;
        }
    }

    internal void Save(WindowSwitchOptions next) {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (next == Options) return;
        if (!next.IsValid()) throw new ArgumentOutOfRangeException(nameof(next));
        try {
            Apply(next);
            ConfigManager.SetWindowSwitchOptions(next);
            Options = next;
        } catch {
            Apply(Options);
            throw;
        }
    }

    private void Apply(WindowSwitchOptions options) {
        var settings = options.Settings;
        engine.Configure(options.Method, settings.GameForegroundOnly, settings.GetBindings(),
            settings.ExcludeMinimized, settings.ExcludedClientsMask);
        RefreshClients();
        engine.SetEnabled(options.IsEnabled);
        timer.Enabled = engine.NeedsTick;
    }

    internal void SetCaptureActive(bool active) {
        if (disposed) return;
        engine.SetSuspended(active);
        timer.Enabled = engine.NeedsTick;
    }

    internal string? SaveHotkey(int? slot, WindowSwitchHotkey hotkey) {
        var settings = Options.Settings.WithHotkey(slot, hotkey);
        if (!settings.IsValid()) return "다른 클라이언트에 이미 지정된 단축키입니다.";
        if (!engine.TryCheckHotkey(hotkey, out int error))
            return error == 1409 ? $"‘{hotkey}’은(는) Windows 또는 다른 앱에서 사용 중입니다."
                : $"‘{hotkey}’ 조합을 등록할 수 없습니다. (Windows 오류 {error})";
        Save(Options with { Settings = settings });
        return null;
    }

    private void OnClientsChanged() {
        // Session discovery can notify from a worker while the session lock is held.
        ui.Post(_ => {
            if (disposed || !Options.IsEnabled) return;
            try { RefreshClients(); }
            catch (Exception ex) { OnDiagnostic(new("RefreshClients", ex)); }
        }, null);
    }

    private void RefreshClients() {
        engine.SetClients(monitor.WindowClients.Select(client =>
            new WindowSwitchClient(client.ClientIndex, client.GameProcessId!.Value)));
        timer.Enabled = engine.NeedsTick;
    }

    private void OnTick(object? sender, EventArgs args) {
        try { engine.Tick(); }
        catch (Exception ex) {
            engine.SetEnabled(false);
            Options = Options with { IsEnabled = false };
            OnDiagnostic(new("Update", ex));
        }
        timer.Enabled = engine.NeedsTick;
    }

    void IProgress<WindowSwitchDiagnostic>.Report(WindowSwitchDiagnostic diagnostic) =>
        ui.Post(_ => OnDiagnostic(diagnostic), null);

    private void OnDiagnostic(WindowSwitchDiagnostic diagnostic) {
        if (disposed) return;
        Logger.Error(LogArea.WindowSwitch, $"창 전환 작업 실패 ({diagnostic.Operation})", diagnostic.Exception);
        if (diagnostic.NotifyUser) Failed?.Invoke(diagnostic);
    }

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        monitor.Changed -= OnClientsChanged;
        timer.Dispose();
        engine.Dispose();
    }
}
