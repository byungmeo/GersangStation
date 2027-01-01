using GersangStation.Modules;
using GersangStation.Shared.GameWindows.Switching;
using MaterialSkin.Controls;

namespace GersangStation;

internal sealed class Form_WindowSwitch : MaterialForm {
    private readonly WindowSwitchController controller;
    private readonly ComboBox mode = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox method = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly MaterialCheckbox gameOnly = new() { Text = "게임 창에서만 단축키 사용" };
    private readonly MaterialCheckbox minimized = new() { Text = "최소화된 게임 창 제외" };
    private readonly ClientSlotSelector excluded = new();
    private readonly Panel cycle = new();
    private readonly Panel direct = new();
    private readonly Label cycleKey;
    private readonly Label[] directKeys = new Label[3];
    private readonly Label status;
    private bool restoring;

    internal Form_WindowSwitch(WindowSwitchController controller) {
        this.controller = controller;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormStyle = FormStyles.ActionBar_40;
        Text = "창 전환";
        ClientSize = new Size(480, 446);
        Sizable = MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;

        AddLabel(this, "창 전환 모드", 22, 77, 160, 32, true);
        mode.AccessibleName = "창 전환 모드";
        mode.Items.AddRange(["1-key 모드 (순환 전환)", "3-key 모드 (개별 전환)"]);
        mode.SetBounds(222, 82, 236, 26);
        Controls.Add(mode);
        gameOnly.Location = new Point(13, 113);
        gameOnly.AutoSize = true;
        Controls.Add(gameOnly);
        AddDivider(159);

        cycle.Bounds = direct.Bounds = new Rectangle(22, 168, 436, 156);
        Controls.Add(cycle);
        Controls.Add(direct);
        cycleKey = AddShortcut(cycle, "순환 단축키", null, 5);
        minimized.Location = new Point(-9, 55);
        minimized.AutoSize = true;
        cycle.Controls.Add(minimized);
        AddLabel(cycle, "제외 클라이언트", 0, 106, 185, 20, true);
        AddLabel(cycle, "최대 2개 선택", 0, 126, 185, 21);
        excluded.AccessibleName = "창 전환 제외 클라이언트";
        excluded.SetBounds(200, 110, 236, 34);
        cycle.Controls.Add(excluded);
        for (int i = 0; i < directKeys.Length; i++)
            directKeys[i] = AddShortcut(direct, $"{i + 1}번 클라이언트", i, 5 + i * 52);

        AddDivider(330);
        AddLabel(this, "전환 방식", 22, 343, 160, 32, true);
        method.AccessibleName = "현재 모드의 전환 방식";
        method.SetBounds(222, 348, 236, 26);
        Controls.Add(method);
        status = AddLabel(this, "", 22, 383, 436, 48);
        Restore();
        mode.SelectedIndexChanged += OptionsChanged;
        gameOnly.CheckedChanged += OptionsChanged;
        minimized.CheckedChanged += OptionsChanged;
        excluded.SelectionChanged += OptionsChanged;
        method.SelectedIndexChanged += OptionsChanged;
        ResumeLayout(true);
    }

    private void Restore() {
        restoring = true;
        try {
            var options = controller.Options;
            var s = options.Settings;
            mode.SelectedIndex = (int)s.Mode;
            gameOnly.Checked = s.GameForegroundOnly;
            minimized.Checked = s.ExcludeMinimized;
            excluded.SelectedMask = s.ExcludedClientsMask;
            cycle.Visible = s.Mode == WindowSwitchMode.Cycle;
            direct.Visible = s.Mode == WindowSwitchMode.Direct;
            cycleKey.Text = s.CycleHotkey.ToString();
            directKeys[0].Text = s.Client1Hotkey.ToString();
            directKeys[1].Text = s.Client2Hotkey.ToString();
            directKeys[2].Text = s.Client3Hotkey.ToString();

            var defaultMethod = WindowSwitchSettings.GetDefaultMethod(s.Mode);
            method.Items.Clear();
            method.Items.Add(defaultMethod == GameWindowSwitchMethod.WindowHotkey ? "WM_SETHOTKEY (기본)" : "WM_SETHOTKEY");
            method.Items.Add(defaultMethod == GameWindowSwitchMethod.AttachedInput ? "AttachThreadInput (기본)" : "AttachThreadInput");
            method.SelectedIndex = (int)options.Method;
            status.ForeColor = Color.FromArgb(84, 103, 114);
            status.Text = s.Mode == WindowSwitchMode.Cycle
                ? "단축키를 누를 때마다 실행 중인 게임 창을 번호 순서대로 전환합니다."
                : "각 단축키로 해당 클라이언트의 게임 창으로 바로 전환합니다.";
        } finally { restoring = false; }
    }

    private void OptionsChanged(object? sender, EventArgs args) {
        if (restoring) return;
        if (!WindowSwitchSettings.IsValidExcludedClientsMask(excluded.SelectedMask)) {
            Restore();
            ShowError("창 전환에서 제외할 클라이언트는 최대 2개까지 선택할 수 있습니다.");
            return;
        }
        var options = controller.Options;
        var settings = options.Settings with {
            Mode = (WindowSwitchMode)mode.SelectedIndex,
            GameForegroundOnly = gameOnly.Checked,
            ExcludeMinimized = minimized.Checked,
            ExcludedClientsMask = excluded.SelectedMask
        };
        if (sender == method) {
            var selected = (GameWindowSwitchMethod)method.SelectedIndex;
            options = settings.Mode == WindowSwitchMode.Cycle
                ? options with { CycleMethod = selected } : options with { DirectMethod = selected };
        }
        try {
            controller.Save(options with { Settings = settings });
        } catch (Exception ex) {
            Logger.Error(LogArea.WindowSwitch, "창 전환 설정 변경 실패", ex);
            Restore();
            ShowError("창 전환 설정을 저장하지 못했습니다.");
            return;
        }
        Restore();
    }

    private void ShowError(string message) {
        status.ForeColor = Color.Firebrick;
        status.Text = message;
    }

    private Label AddShortcut(Panel panel, string title, int? slot, int y) {
        AddLabel(panel, title, 0, y, 114, 36, true);
        var key = AddLabel(panel, "", 116, y, 238, 36);
        key.AccessibleName = slot.HasValue ? title + " 단축키" : title;
        var button = new MaterialButton {
            Text = "변경", AccessibleName = title + " 변경", AutoSize = false,
            Bounds = new Rectangle(360, y, 76, 36)
        };
        button.Click += (_, _) => {
            using var dialog = new Form_WindowSwitchHotkey(controller, slot);
            try {
                controller.SetCaptureActive(true);
                ModalOverlay.ShowDialog(this, dialog);
            } finally {
                controller.SetCaptureActive(false);
                Restore();
            }
        };
        panel.Controls.Add(button);
        return key;
    }

    private static Label AddLabel(Control parent, string text, int x, int y, int width, int height, bool heading = false) {
        var label = new Label {
            Text = text, TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent,
            Bounds = new Rectangle(x, y, width, height),
            ForeColor = heading ? Color.FromArgb(38, 50, 56) : Color.FromArgb(84, 103, 114)
        };
        if (heading) label.Font = new Font(parent.Font, FontStyle.Bold);
        parent.Controls.Add(label);
        return label;
    }

    private void AddDivider(int y) => AddLabel(this, "", 22, y, 436, 1).BackColor = Color.FromArgb(216, 223, 227);
}
