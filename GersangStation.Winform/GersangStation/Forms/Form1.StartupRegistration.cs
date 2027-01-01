using GersangStation.Modules;

namespace GersangStation;

public partial class Form1 {
    private string? startupSource;
    private bool startupStateKnown;
    private bool startupBusy;

    private async void RefreshStartupRegistration(object? sender, EventArgs e) {
        if(!IsDisposed && materialButton_setting_startup.Visible && !startupBusy) {
            await UpdateStartupRegistrationAsync(change: false);
        }
    }

    private async void materialButton_setting_startup_Click(object? sender, EventArgs e) {
        if(!startupBusy) await UpdateStartupRegistrationAsync(change: startupStateKnown, showMessage: true);
    }

    private async Task UpdateStartupRegistrationAsync(bool change, bool showMessage = false) {
        startupBusy = true;
        materialButton_setting_startup.Enabled = false;
        string? previousSource = startupSource;
        string action = !change ? "확인" : previousSource == null ? "등록" : "해제";
        try {
            if(!change) {
                startupSource = await Task.Run(StartupRegistrationService.GetRegistrationSource);
            } else if(previousSource == null) {
                string executablePath = Application.ExecutablePath;
                startupSource = await Task.Run(() => StartupRegistrationService.Register(executablePath));
            } else {
                await Task.Run(() => StartupRegistrationService.Unregister(previousSource));
                startupSource = null;
            }
            if(IsDisposed) return;
            startupStateKnown = true;
            materialButton_setting_startup.Text = startupSource == null ? "시작 프로그램 등록" : "시작 프로그램 해제";
            if(change) {
                CenteredMessageBox.Show(this, $"Windows 로그인 시 자동 실행을 {action}했습니다.",
                    $"시작 프로그램 {action} 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        } catch(Exception ex) {
            startupStateKnown = false;
            Logger.Error(LogArea.Startup, $"시작 프로그램 {action} 실패", ex);
            if(IsDisposed) return;
            materialButton_setting_startup.Text = "시작 프로그램 확인";
            if(showMessage) {
                CenteredMessageBox.Show(this, ex.Message, $"시작 프로그램 {action} 실패", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        } finally {
            startupBusy = false;
            if(!IsDisposed) materialButton_setting_startup.Enabled = true;
        }
    }
}
