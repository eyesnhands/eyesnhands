using System.Drawing.Drawing2D;
using Body.Core;

namespace Body.Host.Ui;

/// <summary>
/// U3 (and U4, U5, U6) — the on-screen question. It never takes the keyboard, sits at the lower right
/// of the screen in use so the window behind it can be read, and is answered only by the owner's real
/// keys or a real click on its buttons (INV-1): the buttons are hot zones of the listener.
/// </summary>
internal sealed class QuestionForm : OverlayForm
{
    private QuestionView _q = new("eyesNhands asks", null, "", "Yes", "No", false);
    private Rectangle _yes, _no;

    protected override bool ClickThrough => false;

    public QuestionForm()
    {
        BackColor = Theme.Back;
    }

    /// <summary>The buttons in screen pixels, for the listener.</summary>
    public (Rectangle Yes, Rectangle No) ButtonsOnScreen =>
        Visible ? (new Rectangle(Left + _yes.X, Top + _yes.Y, _yes.Width, _yes.Height), new Rectangle(Left + _no.X, Top + _no.Y, _no.Width, _no.Height)) : (Rectangle.Empty, Rectangle.Empty);

    public void ShowQuestion(QuestionView q, Rectangle screenWork)
    {
        _q = q;
        BackColor = Theme.Back;
        var pad = (int)(18 * K);
        var width = (int)((q.Rows is null ? 470 : 600) * K);
        using var g = CreateGraphics();
        using var title = Theme.UiFont(10.5f, FontStyle.Bold);
        using var body = Theme.UiFont(10.5f);
        var inner = width - 2 * pad;
        var y = pad;
        y += TextRenderer.MeasureText(g, q.Title, title).Height + (int)(12 * K);
        if (q.Rows is { } rows)
        {
            foreach (var (_, value) in rows)
                y += Math.Max(TextRenderer.MeasureText(g, value, body, new Size(inner - (int)(120 * K), 0), TextFormatFlags.WordBreak).Height, (int)(20 * K)) + (int)(6 * K);
            y += (int)(8 * K);
        }
        y += TextRenderer.MeasureText(g, q.Words, body, new Size(inner, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + (int)(18 * K);
        var bh = (int)(32 * K);
        var bw = (inner - (int)(16 * K)) / 2;
        _yes = new Rectangle(pad, y, bw, bh);
        _no = new Rectangle(width - pad - bw, y, bw, bh);
        y += bh + pad;
        Size = new Size(width, y);
        ShapeRounded((int)(10 * K));
        Location = new Point(screenWork.Right - Width - (int)(24 * K), screenWork.Bottom - Height - (int)(24 * K));
        Invalidate();
        if (!Visible) Show();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var pad = (int)(18 * K);
        using (var edge = new Pen(_q.Pay ? Theme.StopRed : Theme.Amber, 2f * K))
        using (var path = Rounded(new Rectangle(1, 1, Width - 3, Height - 3), (int)(10 * K)))
            g.DrawPath(edge, path);

        using var title = Theme.UiFont(10.5f, FontStyle.Bold);
        using var body = Theme.UiFont(10.5f);
        using var label = Theme.UiFont(10.5f, FontStyle.Bold);
        var y = pad;
        TextRenderer.DrawText(g, _q.Title, title, new Point(pad, y), Theme.Fore, TextFormatFlags.NoPrefix);
        if (_q.Label is { } l)
        {
            var size = TextRenderer.MeasureText(g, l, label);
            TextRenderer.DrawText(g, l, label, new Point(Width - pad - size.Width, y), _q.Pay ? Theme.StopRed : Theme.Amber, TextFormatFlags.NoPrefix);
        }
        y += TextRenderer.MeasureText(g, _q.Title, title).Height + (int)(12 * K);
        var inner = Width - 2 * pad;
        if (_q.Rows is { } rows)
        {
            var nameW = (int)(120 * K);
            foreach (var (name, value) in rows)
            {
                TextRenderer.DrawText(g, name, body, new Rectangle(pad, y, nameW, (int)(200 * K)), Theme.Subtle, TextFormatFlags.NoPrefix);
                var h = TextRenderer.MeasureText(g, value, body, new Size(inner - nameW, 0), TextFormatFlags.WordBreak).Height;
                TextRenderer.DrawText(g, value, body, new Rectangle(pad + nameW, y, inner - nameW, h), Theme.Fore, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                y += Math.Max(h, (int)(20 * K)) + (int)(6 * K);
            }
            y += (int)(8 * K);
        }
        var wordsH = TextRenderer.MeasureText(g, _q.Words, body, new Size(inner, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        TextRenderer.DrawText(g, _q.Words, body, new Rectangle(pad, y, inner, wordsH), Theme.Fore, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        DrawButton(g, _yes, _q.YesText, primary: true);
        DrawButton(g, _no, _q.NoText, primary: false);
    }

    private void DrawButton(Graphics g, Rectangle r, string text, bool primary)
    {
        using var path = Rounded(r, (int)(6 * K));
        using (var fill = new SolidBrush(primary ? Color.FromArgb(40, Theme.Green) : Color.FromArgb(30, Theme.Grey))) g.FillPath(fill, path);
        using (var pen = new Pen(primary ? Theme.Green : Theme.Grey, 1.5f * K)) g.DrawPath(pen, path);
        using var font = Theme.UiFont(10f);
        TextRenderer.DrawText(g, text, font, r, Theme.Fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}
