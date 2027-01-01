using GersangStation.Modules;
using GersangStation.Shared.MouseConfinement;
using MaterialSkin.Controls;
using System.Drawing.Drawing2D;

namespace GersangStation;

internal sealed class Form_MouseConfinement : MaterialForm {
    private readonly MouseConfinementController controller;
    private readonly ClientSlotSelector clients = new();
    private readonly NumericUpDown left, top, right, bottom;
    private readonly BoundsPreview preview = new();
    private bool restoring;

    internal Form_MouseConfinement(MouseConfinementController controller) {
        this.controller = controller;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormStyle = FormStyles.ActionBar_40;
        Text = "마우스 가두기";
        ClientSize = new Size(456, 464);
        Sizable = MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;

        var alt = AddLabel("Alt", 22, 80, 40, 26, true);
        alt.TextAlign = ContentAlignment.MiddleCenter;
        alt.BackColor = Color.FromArgb(231, 237, 240);
        AddLabel("키를 누르는 동안 마우스 가두기가 해제됩니다.", 68, 80, 366, 26);
        AddLabel("적용 클라이언트", 20, 124, 160, 34, true);
        clients.SetBounds(213, 124, 220, 34);
        clients.AccessibleName = "마우스 가두기 적용 클라이언트";
        Controls.Add(clients);
        AddLabel("", 22, 176, 412, 1).BackColor = Color.FromArgb(216, 223, 227);
        AddLabel("가두기 영역 조정", 20, 188, 260, 28, true);
        AddLabel("음수는 안쪽으로 좁히고, 양수는 바깥쪽으로 넓힙니다.", 20, 216, 416, 23);

        top = AddOffset("위쪽", 186, 249);
        left = AddOffset("왼쪽", 31, 319);
        right = AddOffset("오른쪽", 339, 319);
        bottom = AddOffset("아래쪽", 186, 389);
        preview.SetBounds(146, 276, 164, 108);
        Controls.Add(preview);

        var reset = new LinkLabel {
            Text = "기본값 복원", TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent, LinkColor = Color.Teal, LinkBehavior = LinkBehavior.HoverUnderline,
            AccessibleName = "가두기 영역 기본값 복원", Bounds = new Rectangle(20, 421, 100, 28)
        };
        Controls.Add(reset);
        var hint = AddLabel($"기본값은 네 방향 모두 −{MouseConfinementOffsets.DefaultOffset}px", 196, 421, 238, 28);
        hint.TextAlign = ContentAlignment.MiddleRight;
        Restore();
        clients.SelectionChanged += (_, _) => {
            if (!restoring) Save(controller.Settings with { Clients = clients.SelectedMask });
        };
        foreach (var input in new[] { left, top, right, bottom })
            input.ValueChanged += OffsetChanged;
        reset.LinkClicked += (_, _) => {
            Save(controller.Settings with { Offsets = MouseConfinementOffsets.Default });
            Restore();
        };
        controller.MonitoringStopped += Close;
        Disposed += (_, _) => controller.MonitoringStopped -= Close;
        ResumeLayout();
    }

    private Label AddLabel(string text, int x, int y, int width, int height, bool heading = false) {
        var label = new Label {
            Text = text, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, Bounds = new Rectangle(x, y, width, height),
            ForeColor = heading ? Color.FromArgb(38, 50, 56) : Color.FromArgb(84, 103, 114)
        };
        if (heading) label.Font = new Font(Font, FontStyle.Bold);
        Controls.Add(label);
        return label;
    }

    private NumericUpDown AddOffset(string edge, int x, int y) {
        var input = new NumericUpDown {
            Minimum = MouseConfinementOffsets.Minimum, Maximum = MouseConfinementOffsets.Maximum,
            TextAlign = HorizontalAlignment.Center, AccessibleName = $"가두기 {edge} 조정 (px)",
            Location = new Point(x, y), Width = 62
        };
        Controls.Add(input);
        AddLabel("px", x + 65, y, 25, input.Height);
        return input;
    }

    private void Restore() {
        restoring = true;
        try {
            var settings = controller.Settings;
            clients.SelectedMask = settings.Clients;
            var expansion = settings.Offsets.ReverseSigns();
            left.Value = expansion.Left;
            top.Value = expansion.Top;
            right.Value = expansion.Right;
            bottom.Value = expansion.Bottom;
            preview.ShowOffsets(settings.Offsets);
        } finally { restoring = false; }
    }

    private void OffsetChanged(object? sender, EventArgs e) {
        if (restoring) return;
        var expansion = new MouseConfinementOffsets((int)left.Value, (int)top.Value, (int)right.Value, (int)bottom.Value);
        Save(controller.Settings with { Offsets = expansion.ReverseSigns() });
        preview.ShowOffsets(controller.Settings.Offsets);
    }

    private void Save(MouseConfinementSettings settings) {
        try { controller.SaveSettings(settings); }
        catch (Exception ex) {
            Logger.Error(LogArea.MouseConfinement, "마우스 가두기 설정 저장 실패", ex);
            Restore();
            CenteredMessageBox.Show(this, "설정을 저장하지 못해 이전 값으로 되돌렸습니다.", "저장 오류",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private sealed class BoundsPreview : Panel {
        private MouseConfinementOffsets offsets;

        public BoundsPreview() {
            DoubleBuffered = true;
            BackColor = Color.FromArgb(246, 248, 249);
            AccessibleName = "마우스 가두기 영역 미리보기";
        }

        public void ShowOffsets(MouseConfinementOffsets value) {
            offsets = value;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            float scale = Math.Min(Width / 74f, Height / 54f);
            var game = new RectangleF(Width / 2f - 25 * scale, Height / 2f - 15 * scale, 50 * scale, 30 * scale);
            var bounds = RectangleF.FromLTRB(game.Left + offsets.Left * scale, game.Top + offsets.Top * scale,
                game.Right - offsets.Right * scale, game.Bottom - offsets.Bottom * scale);
            using var fill = new SolidBrush(Color.FromArgb(25, Color.Teal));
            using var border = new Pen(Color.Teal, scale);
            using var outline = new Pen(Color.SlateGray, scale / 2) { DashStyle = DashStyle.Dash };
            e.Graphics.FillRectangle(fill, bounds);
            e.Graphics.DrawRectangle(outline, game);
            e.Graphics.DrawRectangle(border, bounds);
            const string caption = "가두기 영역";
            var size = TextRenderer.MeasureText(e.Graphics, caption, Font);
            if (size.Width < bounds.Width && size.Height < bounds.Height)
                TextRenderer.DrawText(e.Graphics, caption, Font, Rectangle.Round(bounds), Color.Teal,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
