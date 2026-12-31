using System.Runtime.InteropServices;

namespace GersangStation;

internal static class CenteredMessageBox {
    private const int WH_CBT = 5, HCBT_ACTIVATE = 5, GW_OWNER = 4;
    private const uint SWP_NOSIZE = 1, SWP_NOZORDER = 4, SWP_NOACTIVATE = 16;

    public static DialogResult Show(Form? owner, string text, string caption = "",
        MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None) {
        if (owner is not { IsHandleCreated: true, IsDisposed: false, Disposing: false })
            return MessageBox.Show(text, caption, buttons, icon);
        if (owner.InvokeRequired)
            return owner.Invoke(() => Show(owner, text, caption, buttons, icon));
        if (!owner.Visible || owner.WindowState == FormWindowState.Minimized)
            return MessageBox.Show(owner, text, caption, buttons, icon);

        // Only intercept the first activation of this owner's dialog on the calling UI thread.
        nint parent = owner.Handle;
        Rectangle bounds = owner.Bounds;
        Rectangle area = Screen.FromControl(owner).WorkingArea;
        bool positioned = false;
        HookProc callback = (code, window, data) => {
            if (code == HCBT_ACTIVATE && !positioned && GetWindow(window, GW_OWNER) == parent &&
                GetWindowRect(window, out var rect)) {
                positioned = true;
                int x = Center(bounds.Left, bounds.Width, rect.Right - rect.Left, area.Left, area.Right);
                int y = Center(bounds.Top, bounds.Height, rect.Bottom - rect.Top, area.Top, area.Bottom);
                SetWindowPos(window, 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            }
            return CallNextHookEx(0, code, window, data);
        };

        nint hook = SetWindowsHookExW(WH_CBT, callback, 0, GetCurrentThreadId());
        try {
            return MessageBox.Show(owner, text, caption, buttons, icon);
        } finally {
            if (hook != 0) UnhookWindowsHookEx(hook);
            GC.KeepAlive(callback);
        }
    }

    private static int Center(int start, int length, int size, int min, int max) =>
        Math.Clamp(start + (length - size) / 2, min, Math.Max(min, max - size));

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect {
        public int Left, Top, Right, Bottom;
    }

    private delegate nint HookProc(int code, nint window, nint data);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")]
    private static extern nint SetWindowsHookExW(int id, HookProc callback, nint module, uint thread);
    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hook, int code, nint window, nint data);
    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint window, int command);
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
