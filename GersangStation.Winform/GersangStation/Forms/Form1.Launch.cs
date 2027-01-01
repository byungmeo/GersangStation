using GersangStation.Modules;
using GersangStation.Shared.GameLaunch;

namespace GersangStation;

public partial class Form1 {
    private GameMonitor? gameMonitor;
    private CancellationTokenSource? launchCancellation;
    private int pendingSlot;

    private void InitializeGameMonitor() {
        gameMonitor = new(browserLifetime.Token, TryRefreshLaunchButtons);
        gameMonitor.LoadPaths();
        InitializeMouseConfinement(gameMonitor);
        InitializeWindowSwitch(gameMonitor);
        InitializeGameWindowPlacement(gameMonitor);
        RefreshLaunchButtons();
        _ = gameMonitor.MonitorAsync();
    }

    private (string? Id, string? Provider) SelectedMember(int slot) {
        var combo = slot == 1 ? materialComboBox_account_1 : slot == 2 ? materialComboBox_account_2 : materialComboBox_account_3;
        int index = combo.SelectedIndex - 1;
        if (index < 0) return (null, null);
        if (index < accountStore.Items.Count) return (accountStore.Items[index].Id, null);
        return (socialMembers.GetValueOrDefault(combo.Text), combo.Text);
    }

    private void RefreshLaunchButtons() => gameMonitor?.RefreshButtons();

    private bool TryRefreshLaunchButtons() {
        if (gameMonitor == null || loadingAccounts || browserLifetime.IsCancellationRequested) return false;
        Update(1, button_start_1, toolStripMenuItem_start_1);
        Update(2, button_start_2, toolStripMenuItem_start_2);
        Update(3, button_start_3, toolStripMenuItem_start_3);
        return true;

        void Update(int slot, LaunchButton button, ToolStripMenuItem menu) {
            bool running = gameMonitor.IsRunning(slot);
            var state = LaunchButtonState.Resolve(pendingSlot == slot, running, !accountBusy);
            string tip = state.ToolTip;
            button.Apply(state);
            button.AccessibleName = $"{slot}번 클라이언트 {tip}";
            toolTip1.SetToolTip(button, tip);
            menu.Enabled = state.Enabled;
            menu.Text = state.Busy || running ? state.ToolTip : "게임시작";
        }
    }

    private async Task<bool> ValidateLaunchAsync(Server server, int slot, string path, string? id,
        string? provider, CancellationToken token) {
        string stage = "BeforePatch";
        HashSet<int> baseline = [];
        async Task<GameLaunchBlock> InspectAsync() {
            var result = await gameMonitor!.InspectAsync(server, slot, path, stage, token);
            baseline = result.Baseline;
            return result.Block;
        }

        var result = await GameLaunchValidator.ValidateAsync(
            manualPaths: true, () => Task.FromResult(ValidateInstallation(server, slot, path)),
            provider != null || !string.IsNullOrWhiteSpace(id),
            () => provider != null || !string.IsNullOrWhiteSpace(ConfigManager.GetPassword(id!)),
            async () => {
                bool ready = await CheckPatchAsync(server, path, token);
                stage = "AfterPatch";
                return ready;
            },
            InspectAsync, () => gameMonitor!.CheckLaunch(server, slot, id, baseline), token);

        if (result == GameLaunchFailure.None) return true;
        string? message = result switch {
            GameLaunchFailure.AccountMissing => "계정을 먼저 선택해주세요.",
            GameLaunchFailure.Credentials => "비밀번호를 다시 설정해주세요.",
            GameLaunchFailure.PathAlreadyRunning => "해당 경로의 거상이 이미 실행 중입니다.",
            GameLaunchFailure.ProcessLimit or GameLaunchFailure.SessionLimit => "거상은 최대 3개까지 실행할 수 있습니다.",
            GameLaunchFailure.AccountAlreadyRunning => "동일한 계정으로 다른 클라이언트를 동시에 실행할 수 없습니다.",
            GameLaunchFailure.LaunchInProgress => "이미 게임 실행을 시도하고 있습니다. 잠시만 기다려주세요.",
            _ => null
        };
        if (message != null) CenteredMessageBox.Show(this, message, "게임 실행 불가", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private bool ValidateInstallation(Server server, int slot, string path) {
        if (string.IsNullOrWhiteSpace(path)) {
            if (CenteredMessageBox.Show(this, "클라이언트 경로가 지정되어 있지 않습니다.\n설정 창으로 이동하시겠습니까?",
                "경로 미지정", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) == DialogResult.OK)
                OpenClientSettingDialog();
            return false;
        }
        if (!Path.IsPathFullyQualified(path)) throw new InvalidOperationException("클라이언트의 전체 설치 경로를 지정해주세요.");
        if (!ClientCreator.IsValidPath(this, path, slot == 1, server)) return false;
        if (slot == 1) return true;
        string key = GameMonitor.PathKey(server);
        string[] paths = [ConfigManager.GetConfig(key + 1), ConfigManager.GetConfig(key + 2), ConfigManager.GetConfig(key + 3)];
        if (GameLaunchValidator.FindDuplicateInstallSlot(paths, slot - 1) is int duplicate)
            throw new InvalidOperationException($"{slot}클라가 {duplicate + 1}클라와 같은 설치 경로를 사용합니다.");
        return true;
    }

    private async Task<bool> CheckPatchAsync(Server server, string path, CancellationToken token) {
        string version = VersionChecker.GetCurrentVersion(this, path);
        if (version.Length == 0) return false;
        if (!int.TryParse(version, out int current) || current <= 0)
            throw new InvalidOperationException("게임 버전을 확인할 수 없습니다. 설치 경로를 확인해주세요.");

        string folder = server == Server.Main ? "Gersang_Server" : server == Server.Test ? "Test_Server" : "RnD_Server";
        int latest;
        try {
            latest = await VersionChecker.GetLatestVersionAsync(
                $"https://akgersang.xdn.kinxcdn.com/Gersang/Patch/{folder}/Client_Patch_File/Online/vsn.dat.gsz", token);
        } catch (Exception ex) when (!token.IsCancellationRequested) {
            Logger.Warn(LogArea.Patch, $"최신 게임 버전 확인 실패 ({ex.GetType().Name})");
            return CenteredMessageBox.Show(this, "최신 게임 버전을 확인하지 못했습니다. 실행을 계속하시겠습니까?",
                "게임 버전 확인 실패", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }
        token.ThrowIfCancellationRequested();
        if (!GameLaunchValidator.RequiresPatch(current, latest)) return true;

        if (bool.Parse(ConfigManager.GetConfig("is_auto_update")) ||
            CenteredMessageBox.Show(this, $"거상 패치가 필요합니다. (v{current} → v{latest})\n패치 화면을 여시겠습니까?",
                "거상 패치", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes) {
            BeginInvoke(() => Form_Patcher.Open(this, server, latest));
        }
        return false;
    }
}
