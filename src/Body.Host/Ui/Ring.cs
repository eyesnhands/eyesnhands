using System.Drawing.Drawing2D;

namespace Body.Host.Ui;

/// <summary>U2 — a thin ring around the pointer while the hands move it, so the owner can follow (D-9).</summary>
internal sealed class RingForm : OverlayForm
{
    private const int SizePx = 46;
    private static readonly Color Key = Color.FromArgb(255, 0, 255);

    public RingForm()
    {
        BackColor = Key;
        TransparencyKey = Key;
        Size = new Size(SizePx, SizePx);
    }

    protected override bool ClickThrough => true;

    public void Follow(Point screenPoint)
    {
        var s = (int)(SizePx * K);
        if (Size.Width != s) Size = new Size(s, s);
        Location = new Point(screenPoint.X - s / 2, screenPoint.Y - s / 2);
        if (!Visible) Show();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.None; // a hard edge, so the transparency key stays exact
        var w = Math.Max(2f, 3f * K);
        using var pen = new Pen(Theme.Green, w);
        var inset = (int)Math.Ceiling(w);
        g.DrawEllipse(pen, inset, inset, Width - 2 * inset - 1, Height - 2 * inset - 1);
    }
}
