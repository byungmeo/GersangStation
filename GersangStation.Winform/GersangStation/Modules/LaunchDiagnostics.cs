using GersangStation.Shared.GameLaunch;
using System.Diagnostics;
using System.Text;
using Server = GersangStation.Form1.Server;

namespace GersangStation.Modules;

internal static class LaunchDiagnostics {
    internal static void LogLimit(GameLaunchFailure reason, string stage, Server server, int slot,
        HashSet<int> ids, GameSessionManager<Server>.SessionDiagnostic[] sessions) {
        var log = new StringBuilder();
        log.AppendLine($"최대 동시 실행 개수 초과 (제한 {GameProcesses.MaxConcurrentGames}개)");
        log.AppendLine($"차단 사유   = {reason}");
        log.AppendLine($"검사 단계   = {stage}");
        log.AppendLine($"요청 서버   = {server}");
        log.AppendLine($"요청 클라   = {slot}");
        log.AppendLine($"프로세스 수 = {ids.Count}");
        log.AppendLine($"세션 수     = {sessions.Length} (분리된 세션 {sessions.Count(s => s.Detached)}개)");
        log.AppendLine();
        log.AppendLine("[실행 중인 프로세스]");
        foreach (int pid in ids.Order()) {
            log.Append($"  PID={pid,-6}");
            try {
                string? path = GameProcessPaths.TryGetExecutablePath(pid, out var started);
                log.Append($"  {path ?? "경로 확인 불가"}");
                using var process = Process.GetProcessById(pid);
                started ??= GameProcesses.TryGetProcessStartTime(process);
                log.Append($"  시작={started?.ToString("O") ?? "확인 불가"}  HWND=0x{process.MainWindowHandle:X}");
            } catch (Exception ex) {
                log.Append($"  조회 실패 ({ex.GetType().Name}, 0x{ex.HResult:X8})");
            }
            log.AppendLine();
        }
        if (ids.Count == 0) log.AppendLine("  없음");
        log.AppendLine();
        log.AppendLine("[관리 중인 세션]");
        foreach (var s in sessions)
            log.AppendLine($"  {s.ClientIndex + 1}클라  {s.Server,-5}  {s.State,-8}  PID={s.GameProcessId?.ToString() ?? "-",-6}  Detached={s.Detached}");
        if (sessions.Length == 0) log.AppendLine("  없음");
        Logger.Warn(LogArea.GameLaunch, log.ToString());
    }
}
