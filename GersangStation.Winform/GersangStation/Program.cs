using GersangStation.Modules;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GersangStation;

internal static class Program {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string lpString);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    private static readonly IntPtr HWND_BROADCAST = new(0xffff);
    internal static readonly uint WM_SHOW_GERSANGSTATION =
        RegisterWindowMessage("GersangStation.ShowMainWindow");

    [STAThread]
    static void Main() {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Logger.Error(LogArea.App, "UI 스레드에서 처리되지 않은 예외 발생", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => {
            if(e.ExceptionObject is Exception ex) {
                Logger.Error(LogArea.App, "처리되지 않은 예외 발생", ex);
            } else {
                Logger.Error(LogArea.App, $"예외 객체가 아닌 오류 발생 ({e.ExceptionObject})");
            }
        };
        TaskScheduler.UnobservedTaskException += (_, e) => {
            Logger.Error(LogArea.App, "비동기 작업에서 처리되지 않은 예외 발생", e.Exception);
            e.SetObserved();
        };
        Logger.Info(LogArea.App, "프로그램 시작");

        Process current = Process.GetCurrentProcess();
        string currentProcessPath = current.MainModule?.FileName ?? Application.ExecutablePath;

        Process? other = null;
        foreach(var process in Process.GetProcessesByName("GersangStation")) {
            if(process.Id == current.Id) {
                continue;
            }

            if(IsSameLegacyProcess(process, current.Id, currentProcessPath)) {
                other = process;
                break;
            }
        }

        // 중복 실행인 경우 기존 프로세스에게 자신을 표시하라고 요청한다.
        if(other != null) {
            PostMessage(HWND_BROADCAST, WM_SHOW_GERSANGSTATION, IntPtr.Zero, IntPtr.Zero);
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        MiniUpdaterMaintenance.Start();

        Logger.Info(LogArea.App, "메인 폼 실행");
        Application.Run(new Form1());
    }

    private static bool IsSameLegacyProcess(Process process, int currentProcessId, string currentProcessPath) {
        try {
            if(process.Id == currentProcessId) {
                return true;
            }

            string? processPath = process.MainModule?.FileName;
            return string.Equals(processPath, currentProcessPath, StringComparison.OrdinalIgnoreCase);
        } catch(Exception ex) {
            Logger.Warn(LogArea.App, $"중복 실행 확인 중 프로세스 조회 실패 (PID={process.Id})", ex);
            return false;
        }
    }
}
