using MaterialSkin.Controls;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GersangStation.Modules;

internal sealed class ModalOverlay : Control {
    private const int WS_EX_LAYERED = 0x00080000;
    private const uint LWA_ALPHA = 0x02;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetLayeredWindowAttributes(nint hwnd, uint colorKey, byte alpha, uint flags);

    private ModalOverlay() {
        TabStop = false;
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Black;
    }

    protected override CreateParams CreateParams {
        get {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= WS_EX_LAYERED;
            return parameters;
        }
    }

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        if (!SetLayeredWindowAttributes(Handle, 0, 128, LWA_ALPHA)) {
            Trace.WriteLine($"Modal overlay failed: {Marshal.GetLastWin32Error()}");
            Hide();
        }
    }

    private static ModalOverlay Attach(Control owner) {
        // DockStyle.Fill은 MaterialForm의 제목 표시줄 패딩을 제외합니다.
        ModalOverlay overlay = new() { Bounds = owner.ClientRectangle };
        owner.Controls.Add(overlay);
        overlay.BringToFront();

        void ResizeOverlay(object? sender, EventArgs e) => overlay.Bounds = owner.ClientRectangle;
        owner.ClientSizeChanged += ResizeOverlay;
        overlay.Disposed += (_, _) => owner.ClientSizeChanged -= ResizeOverlay;
        return overlay;
    }

    public static DialogResult ShowDialog(Form owner, Form dialog) {
        if (dialog.StartPosition == FormStartPosition.CenterParent &&
            (!owner.Visible || owner.WindowState == FormWindowState.Minimized))
            dialog.StartPosition = FormStartPosition.CenterScreen;

        using ModalOverlay overlay = Attach(owner);

        // 메뉴 창의 투명 영역까지 덮으면 본문이 두 번 어두워지므로 메뉴 컨트롤에만 붙입니다.
        MaterialDrawer? drawer = owner is MaterialForm { DrawerTabControl: { } tabs }
            ? Application.OpenForms.OfType<MaterialDrawerForm>()
                .SelectMany(form => form.Controls.OfType<MaterialDrawer>())
                .FirstOrDefault(control => control.BaseTabControl == tabs)
            : null;
        using ModalOverlay? drawerOverlay = drawer is null ? null : Attach(drawer);
        return dialog.ShowDialog(owner);
    }
}
