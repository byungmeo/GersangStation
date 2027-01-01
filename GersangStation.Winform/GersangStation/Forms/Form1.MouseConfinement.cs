using GersangStation.Modules;

namespace GersangStation;

public partial class Form1 {
    private void InitializeMouseConfinement(GameMonitor monitor) {
        var controller = new MouseConfinementController(monitor);
        FormClosed += (_, _) => controller.Dispose();

        var toggle = materialCheckbox_extension_mouseConfinement;
        var button = materialButton_extension_mouseConfinement;
        controller.MonitoringStopped += RefreshControls;
        RefreshControls();
        toggle.Enabled = true;
        toggle.CheckedChanged += (_, _) => {
            if (toggle.Checked == controller.Settings.IsEnabled) return;
            try {
                controller.SaveSettings(controller.Settings with { IsEnabled = toggle.Checked });
            } catch (Exception ex) {
                Logger.Error(LogArea.MouseConfinement, "마우스 가두기 사용 여부 변경 실패", ex);
                RefreshControls();
                CenteredMessageBox.Show(this, "마우스 가두기 설정을 변경하지 못했습니다.", "설정 오류",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            RefreshControls();
        };

        button.Click += (_, _) => {
            if (!controller.Settings.IsEnabled) return;
            using var dialog = new Form_MouseConfinement(controller);
            ModalOverlay.ShowDialog(this, dialog);
        };

        void RefreshControls() {
            toggle.Checked = controller.Settings.IsEnabled;
            button.Enabled = controller.Settings.IsEnabled;
        }
    }
}
