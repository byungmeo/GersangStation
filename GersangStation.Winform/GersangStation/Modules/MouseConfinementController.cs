using GersangStation.Shared.MouseConfinement;

namespace GersangStation.Modules;

/// <summary>Applies game slot changes on the WinForms message loop.</summary>
internal sealed class MouseConfinementController : IDisposable {
    private readonly GameMonitor monitor;
    private readonly SynchronizationContext ui;
    private readonly MouseConfinementService engine;
    internal MouseConfinementSettings Settings { get; private set; }
    internal event Action? MonitoringStopped;
    private bool disposed;

    internal MouseConfinementController(GameMonitor monitor) {
        this.monitor = monitor;
        ui = SynchronizationContext.Current ?? throw new InvalidOperationException("UI 스레드에서 초기화해야 합니다.");
        engine = new MouseConfinementService(new Progress<MouseConfinementDiagnostic>(OnDiagnostic));
        ApplySettings(ConfigManager.GetMouseConfinementSettings());
        monitor.Changed += OnClientsChanged;
    }

    internal void SaveSettings(MouseConfinementSettings value) {
        ObjectDisposedException.ThrowIf(disposed, this);
        var previous = Settings;
        value = value.Normalize();
        if (value == previous) return;

        try {
            ApplySettings(value);
            ConfigManager.SetMouseConfinementSettings(value);
        } catch {
            ApplySettings(previous);
            throw;
        }
    }

    private void ApplySettings(MouseConfinementSettings value) {
        engine.UpdateTargets(value, monitor.WindowClients);
        if (value.IsEnabled != Settings.IsEnabled) engine.SetEnabled(value.IsEnabled);
        Settings = value;
    }

    private void OnClientsChanged() {
        if (!engine.IsEnabled) return;
        if (SynchronizationContext.Current == ui) RefreshTargets();
        else ui.Post(_ => RefreshTargets(), null);
    }

    private void RefreshTargets() {
        if (!disposed && engine.IsEnabled) engine.UpdateTargets(Settings, monitor.WindowClients);
    }

    private void OnDiagnostic(MouseConfinementDiagnostic diagnostic) {
        Logger.Error(LogArea.MouseConfinement, $"마우스 가두기 작업 실패 ({diagnostic.Operation})", diagnostic.Exception);
        if (!diagnostic.MonitoringStopped || disposed || engine.IsEnabled || !Settings.IsEnabled) return;
        Settings = Settings with { IsEnabled = false };
        engine.SetEnabled(false);
        try { ConfigManager.SetMouseConfinementSettings(Settings); }
        catch (Exception ex) { Logger.Error(LogArea.MouseConfinement, "마우스 가두기 비활성화 설정 저장 실패", ex); }
        MonitoringStopped?.Invoke();
    }

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        monitor.Changed -= OnClientsChanged;
        engine.Dispose();
    }
}
