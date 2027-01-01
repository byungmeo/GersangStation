using GersangStation.Modules;
using GersangStation.Shared.GameWindows.Switching;
using MaterialSkin.Controls;

namespace GersangStation;

internal sealed class Form_WindowSwitchHotkey : MaterialForm {
    private readonly WindowSwitchHotkeyCapture capture = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
    private readonly Label pressed;
    private readonly Label candidate;
    private readonly Label error;
    private readonly MaterialButton save;

    internal Form_WindowSwitchHotkey(WindowSwitchController controller, int? slot) {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormStyle = FormStyles.ActionBar_40;
        Text = slot is int index ? $"{index + 1}번 클라이언트 단축키 변경" : "창 전환 단축키 변경";
        ClientSize = new Size(460, 340);
        Sizable = MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;

        AddLabel("Ctrl, Alt, Shift 중 하나 이상과 다른 키 하나를 함께 누르세요.", 22, 76, 416, 28);
        AddLabel("입력 중인 키", 22, 111, 118, 36);
        pressed = AddLabel("없음", 144, 111, 294, 36);
        AddLabel("저장할 단축키", 22, 153, 118, 36);
        candidate = AddLabel("없음", 144, 153, 294, 36);
        candidate.Font = new Font(Font, FontStyle.Bold);
        AddLabel("Alt + 1, Alt + 2는 퀵슬롯, Ctrl + `부터 Ctrl + =까지는\n전투 중 부대 지정에 사용되어 게임 조작과 겹칠 수 있습니다.", 22, 193, 416, 42);
        error = AddLabel("", 22, 236, 416, 41);
        error.ForeColor = Color.Firebrick;
        save = new MaterialButton { Text = "저장", AutoSize = false, Enabled = false, Bounds = new(266, 285, 80, 36) };
        var cancel = new MaterialButton {
            Text = "취소", AutoSize = false, Bounds = new(358, 285, 80, 36),
            Type = MaterialButton.MaterialButtonType.Outlined, DialogResult = DialogResult.Cancel
        };
        Controls.Add(save);
        Controls.Add(cancel);
        CancelButton = cancel;
        save.Click += (_, _) => {
            if (capture.Candidate is not { } hotkey) return;
            try {
                if (controller.SaveHotkey(slot, hotkey) is string message) error.Text = message;
                else DialogResult = DialogResult.OK;
            } catch (Exception ex) {
                Logger.Error(LogArea.WindowSwitch, "창 전환 단축키 저장 실패", ex);
                error.Text = "창 전환 단축키를 저장하지 못했습니다.";
            }
        };
        timer.Tick += (_, _) => ReadKeys();
        Shown += (_, _) => timer.Start();
        FormClosed += (_, _) => timer.Stop();
        Disposed += (_, _) => timer.Dispose();
        ResumeLayout(true);
    }

    // Supported keys include arrows and Alt combinations handled by WinForms before KeyDown.
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
        if (!WindowSwitchHotkey.IsSupportedKey((int)(keyData & Keys.KeyCode)))
            return base.ProcessCmdKey(ref msg, keyData);
        ReadKeys();
        return true;
    }

    private void ReadKeys() {
        // The nested dialog has its own HWND, separate from the main form hosting the switcher.
        if (!capture.Read(Handle)) return;
        pressed.Text = capture.Pressed;
        if (!capture.HasNewCombination) return;
        candidate.Text = capture.Candidate?.ToString() ?? "없음";
        save.Enabled = capture.Candidate.HasValue;
        error.Text = capture.Error ?? "";
    }

    private Label AddLabel(string text, int x, int y, int width, int height) {
        var label = new Label {
            Text = text, TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent,
            ForeColor = Color.FromArgb(55, 71, 79), Bounds = new(x, y, width, height)
        };
        Controls.Add(label);
        return label;
    }
}
