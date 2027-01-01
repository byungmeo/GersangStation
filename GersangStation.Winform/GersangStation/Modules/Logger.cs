using System.Diagnostics;
using System.Text;

namespace GersangStation.Modules;

internal enum LogArea {
    App, WebView2, Manifest, Startup, Login, GameLaunch, GameMonitor, Patch,
    WindowPlacement, WindowSwitch, MouseConfinement
}

internal static class Logger {
    private static readonly Lock WriteLock = new();
    private static readonly string LogDirectory = Path.Combine(Application.StartupPath, "log");
    private static readonly string LogFile = Path.Combine(LogDirectory,
        $"LOG_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}_{Environment.ProcessId}.txt");

    internal static void Debug(LogArea area, string message) => Write("DEBUG", area, message);
    internal static void Info(LogArea area, string message) => Write("INFO", area, message);
    internal static void Warn(LogArea area, string message, Exception? ex = null) => Write("WARN", area, message, ex);
    internal static void Error(LogArea area, string message, Exception? ex = null) => Write("ERROR", area, message, ex);

    private static void Write(string level, LogArea area, string message, Exception? ex = null) {
        try {
            var text = ex == null ? message : $"{message}{Environment.NewLine}{ex}";
            using var lines = new StringReader(text);
            var entry = new StringBuilder($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level,-5}] [{area}] {lines.ReadLine()}");
            while (lines.ReadLine() is string line) {
                entry.AppendLine();
                if (line.Length > 0) entry.Append("    ").Append(line);
            }
            if (ex != null || text.Contains('\n')) entry.AppendLine();

            lock (WriteLock) {
                Directory.CreateDirectory(LogDirectory);
                File.AppendAllText(LogFile, entry.AppendLine().ToString(), Encoding.UTF8);
            }
        } catch (Exception e) {
            Trace.WriteLine(e.Message);
        }
    }
}
