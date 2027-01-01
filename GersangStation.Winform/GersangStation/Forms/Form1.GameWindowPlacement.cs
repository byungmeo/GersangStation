using GersangStation.Modules;

namespace GersangStation;

public partial class Form1 {
    private void InitializeGameWindowPlacement(GameMonitor monitor) {
        var toggle = materialCheckbox_extension_windowPlacement;
        var button = materialButton_extension_windowPlacement;
        GameWindowPlacementController controller;
        try {
            controller = new GameWindowPlacementController(monitor);
        } catch (Exception ex) {
            Logger.Error(LogArea.WindowPlacement, "창 배치 설정 불러오기 실패", ex);
            toggle.VisibleChanged += ShowLoadError;
            if (toggle.Visible) ShowLoadError(null, EventArgs.Empty);
            return;
        }
        FormClosed += (_, _) => controller.Dispose();
        RefreshControls();
        toggle.Enabled = true;
        toggle.CheckedChanged += (_, _) => {
            if (toggle.Checked == controller.Settings.IsEnabled) return;
            try {
                controller.SaveSettings(controller.Settings with { IsEnabled = toggle.Checked });
            } catch (Exception ex) {
                Logger.Error(LogArea.WindowPlacement, "창 배치 사용 여부 변경 실패", ex);
                RefreshControls();
                CenteredMessageBox.Show(this, "창 위치 설정을 저장하지 못했습니다.", "설정 오류",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            RefreshControls();
        };

        button.Click += (_, _) => {
            if (!controller.Settings.IsEnabled) return;
            using var dialog = new Form_GameWindowPlacement(controller, this);
            ModalOverlay.ShowDialog(this, dialog);
        };

        void RefreshControls() {
            toggle.Checked = controller.Settings.IsEnabled;
            button.Enabled = controller.Settings.IsEnabled;
        }

        void ShowLoadError(object? sender, EventArgs e) {
            if (!toggle.Visible) return;
            toggle.VisibleChanged -= ShowLoadError;
            toolTip1.Show("저장된 창 위치 설정을 불러오지 못했습니다.", button, 0, button.Height, 5000);
        }
    }
}
