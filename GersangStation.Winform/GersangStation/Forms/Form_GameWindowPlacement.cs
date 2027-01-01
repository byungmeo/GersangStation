using GersangStation.Modules;
using GersangStation.Shared.GameWindows;
using MaterialSkin.Controls;
using System.ComponentModel;

namespace GersangStation;

internal sealed class Form_GameWindowPlacement : MaterialForm {
    private readonly GameWindowPlacementController controller;
    private readonly Form station;
    private readonly MaterialCheckbox moveOnLaunch = new();
    private readonly ClientSlotSelector clients = new();
    private readonly Label[] positions = new Label[3];
    private readonly Label status;
    private bool restoring;

    internal Form_GameWindowPlacement(GameWindowPlacementController controller, Form station) {
        this.controller = controller;
        this.station = station;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormStyle = FormStyles.ActionBar_40;
        Text = "창 위치 저장";
        ClientSize = new Size(472, 422);
        Sizable = MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;

        moveOnLaunch.Text = "게임 실행 시 자동 이동";
        moveOnLaunch.AutoSize = true;
        moveOnLaunch.Location = new Point(13, 79);
        Controls.Add(moveOnLaunch);
        clients.SetBounds(230, 80, 220, 34);
        clients.AccessibleName = "자동으로 이동할 클라이언트";
        Controls.Add(clients);
        AddLabel("스테이션에서 실행한 게임 창을 저장한 위치로 이동합니다.", 22, 120, 428, 24);
        AddDivider(156);

        var toolTip = new ToolTip();
        Disposed += (_, _) => toolTip.Dispose();
        for (int i = 0; i < positions.Length; i++) {
            int slot = i;
            int y = 174 + i * 62;
            string title = $"{slot + 1}번 클라이언트";
            AddLabel(title, 22, y, 161, 20, true);
            positions[slot] = AddLabel("", 22, y + 21, 161, 20);
            positions[slot].AccessibleName = $"{title} 저장 좌표";
            AddButton("저장", title, 193, y, 73, () => SavePosition(slot));
            AddButton("이동", title, 276, y, 73, () => MoveClientWindow(slot, false));
            var recover = AddButton("위치 복구", title, 359, y, 91, () => MoveClientWindow(slot, true));
            recover.Type = MaterialButton.MaterialButtonType.Outlined;
            toolTip.SetToolTip(recover, "스테이션 창 위치로 이동하고 저장 좌표를 (0, 0)으로 초기화합니다.");
        }

        AddDivider(355);
        status = AddLabel("", 22, 364, 428, 48);
        status.AccessibleName = "창 위치 저장 결과";
        Restore();
        moveOnLaunch.CheckedChanged += OptionsChanged;
        clients.SelectionChanged += OptionsChanged;
        ResumeLayout();
    }

    private void Restore() {
        restoring = true;
        try {
            var settings = controller.Settings;
            moveOnLaunch.Checked = settings.MoveOnLaunch;
            clients.SelectedMask = settings.AutoMoveClients;
            RefreshPositions();
            ShowHint();
        } finally { restoring = false; }
    }

    private void RefreshPositions() {
        for (int i = 0; i < positions.Length; i++)
            positions[i].Text = Format(controller.Settings.GetPosition(i));
    }

    private void OptionsChanged(object? sender, EventArgs e) {
        if (restoring) return;
        try {
            controller.SaveSettings(controller.Settings with {
                MoveOnLaunch = moveOnLaunch.Checked,
                AutoMoveClients = clients.SelectedMask
            });
            ShowHint();
        } catch (Exception ex) {
            Restore();
            ReportError("Options", ex);
        }
    }

    private void SavePosition(int slot) {
        try {
            var position = controller.SavePosition(slot);
            RefreshPositions();
            ShowResult($"{slot + 1}번 창 위치를 저장했습니다. {Format(position)}");
        } catch (Exception ex) {
            ReportError($"Save (slot {slot + 1})", ex);
        }
    }

    private void MoveClientWindow(int slot, bool recover) {
        try {
            var position = controller.MoveWindow(slot, recover, station.Handle);
            if (position is not WindowPosition target) {
                if (recover) ShowResult($"{slot + 1}번 클라이언트의 저장 좌표를 (0, 0)으로 초기화했습니다.");
                else ShowResult($"{slot + 1}번 클라이언트가 실행 중이 아닙니다.", error: true);
                return;
            }
            ShowResult(recover
                ? $"{slot + 1}번 창을 스테이션 위치 {Format(target)}로 이동하도록 요청했습니다.\n저장 좌표를 (0, 0)으로 초기화했습니다."
                : $"{slot + 1}번 창을 저장한 위치 {Format(target)}로 이동하도록 요청했습니다.");
        } catch (Exception ex) {
            ReportError($"Move (slot {slot + 1})", ex);
        } finally {
            // Recovery may have saved (0, 0) before a window lookup or move failed.
            RefreshPositions();
        }
    }

    private void ReportError(string operation, Exception ex) {
        Logger.Error(LogArea.WindowPlacement, $"창 배치 작업 실패 ({operation})", ex);
        ShowResult(ex switch {
            Win32Exception native => $"{native.Message} (Windows 오류 {native.NativeErrorCode})",
            InvalidOperationException => ex.Message,
            _ => "창 위치 설정을 저장하지 못했습니다."
        }, error: true);
    }

    private void ShowHint() {
        status.ForeColor = Color.FromArgb(84, 103, 114);
        status.Text = "위치 복구를 누르면 게임 창이 스테이션 창 위치로 이동합니다.\n저장 좌표는 게임 실행 여부와 관계없이 (0, 0)으로 초기화됩니다.";
    }

    private void ShowResult(string text, bool error = false) {
        status.ForeColor = error ? Color.Firebrick : Color.Teal;
        status.Text = text;
    }

    private static string Format(WindowPosition position) => $"({position.X}, {position.Y})";

    private MaterialButton AddButton(string text, string title, int x, int y, int width, Action clicked) {
        var button = new MaterialButton {
            Text = text, AccessibleName = $"{title} {text}", AutoSize = false,
            Bounds = new Rectangle(x, y + 2, width, 36)
        };
        button.Click += (_, _) => clicked();
        Controls.Add(button);
        return button;
    }

    private Label AddLabel(string text, int x, int y, int width, int height, bool heading = false) {
        var label = new Label {
            Text = text, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
            Bounds = new Rectangle(x, y, width, height),
            ForeColor = heading ? Color.FromArgb(38, 50, 56) : Color.FromArgb(84, 103, 114)
        };
        if (heading) label.Font = new Font(Font, FontStyle.Bold);
        Controls.Add(label);
        return label;
    }

    private void AddDivider(int y) => AddLabel("", 22, y, 428, 1).BackColor = Color.FromArgb(216, 223, 227);
}
