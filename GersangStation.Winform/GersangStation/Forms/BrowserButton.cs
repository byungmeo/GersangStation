using MaterialSkin.Controls;
using System.Drawing.Imaging;

namespace GersangStation;

// MaterialButton positions its icon at a fixed left inset even when there is no text.
internal sealed class BrowserButton : MaterialButton {
    private static readonly Image Preview = Properties.Resources.preview;
    private readonly ImageAttributes attributes = new();

    public BrowserButton() {
        attributes.SetColorMatrix(new ColorMatrix { Matrix33 = 0.7f });
    }

    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        int x = (ClientSize.Width - Preview.Width) / 2;
        int y = (ClientSize.Height - Preview.Height + 1) / 2;
        e.Graphics.DrawImage(Preview, new Rectangle(x, y, Preview.Width, Preview.Height),
            0, 0, Preview.Width, Preview.Height, GraphicsUnit.Pixel, attributes);
    }

    protected override void Dispose(bool disposing) {
        if (disposing) attributes.Dispose();
        base.Dispose(disposing);
    }
}
