using GersangStation.Modules;
using System.ComponentModel;

namespace GersangStation;

public partial class Form1 {
    private void InitializeWindowSwitch(GameMonitor monitor) {
        var toggle = materialCheckbox_extension_windowSwitch;
        var button = materialButton_extension_windowSwitch;
        WindowSwitchController controller;
        try {
            controller = new WindowSwitchController(Handle, monitor);
        } catch (Exception ex) {
            Logger.Error(LogArea.WindowSwitch, "창 전환 설정 불러오기 실패", ex);
            toggle.VisibleChanged += ShowLoadError;
            if (toggle.Visible) ShowLoadError(null, EventArgs.Empty);
            return;
        }

        FormClosed += (_, _) => controller.Dispose();
        controller.Failed += diagnostic => {
            RefreshControls();
            string message = diagnostic.Exception switch {
                Win32Exception { NativeErrorCode: 1409 } => "이미 사용 중인 단축키입니다. 창 전환 설정에서 단축키를 변경해 주세요.",
                Win32Exception native => $"창 전환 단축키를 적용하지 못했습니다. (Windows 오류 {native.NativeErrorCode})",
                _ => "창 전환 중 오류가 발생했습니다."
            };
            CenteredMessageBox.Show(ActiveForm ?? this, message, "창 전환", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        };
        RefreshControls();
        toggle.Enabled = true;
        toggle.CheckedChanged += (_, _) => {
            if (toggle.Checked == controller.Options.IsEnabled) return;
            try {
                controller.Save(controller.Options with { IsEnabled = toggle.Checked });
            } catch (Exception ex) {
                Logger.Error(LogArea.WindowSwitch, "창 전환 사용 여부 변경 실패", ex);
                RefreshControls();
                CenteredMessageBox.Show(this, "창 전환 설정을 저장하지 못했습니다.", "설정 오류",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            RefreshControls();
        };

        button.Click += (_, _) => {
            if (!controller.Options.IsEnabled) return;
            using var dialog = new Form_WindowSwitch(controller);
            ModalOverlay.ShowDialog(this, dialog);
        };

        void RefreshControls() {
            toggle.Checked = controller.Options.IsEnabled;
            button.Enabled = controller.Options.IsEnabled;
        }

        void ShowLoadError(object? sender, EventArgs e) {
            if (!toggle.Visible) return;
            toggle.VisibleChanged -= ShowLoadError;
            toolTip1.Show("저장된 창 전환 설정을 불러오지 못했습니다.", button, 0, button.Height, 5000);
        }
    }
}
