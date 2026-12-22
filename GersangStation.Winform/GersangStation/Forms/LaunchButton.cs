using GersangStation.Shared.GameLaunch;
using MaterialSkin.Controls;
using System.Drawing.Drawing2D;

namespace GersangStation;

internal sealed class LaunchButton : MaterialButton {
    private readonly System.Windows.Forms.Timer animation = new() { Interval = 40 };
    private Image? play;
    private LaunchButtonState state;

    public LaunchButton() {
        animation.Tick += (_, _) => Invalidate();
    }

    internal void Apply(LaunchButtonState next) {
        play ??= Icon;
        state = next;
        Enabled = next.Enabled;
        var icon = next.Busy || next.Running ? null : play;
        if (Icon != icon) Icon = icon;
        animation.Enabled = next.Busy;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        if (!state.Busy && !state.Running) return;
        float scale = DeviceDpi / 96f;
        float size = Math.Min(18 * scale, Math.Min(Width, Height) - 6 * scale);
        if (size <= 0) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(Color.FromArgb(75, 75, 75), 2 * scale) {
            StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
        };
        float x = (Width - size) / 2, y = (Height - size) / 2;
        if (state.Busy)
            g.DrawArc(pen, x, y, size, size, (Environment.TickCount64 % 1000) * 0.36f, 260);
        else
            g.DrawLines(pen, new PointF[] { new(x + size * .1f, y + size * .5f),
                new(x + size * .4f, y + size * .8f), new(x + size * .9f, y + size * .2f) });
    }

    protected override void Dispose(bool disposing) {
        if (disposing) animation.Dispose();
        base.Dispose(disposing);
    }
}
