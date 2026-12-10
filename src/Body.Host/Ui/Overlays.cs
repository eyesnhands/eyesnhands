using System.Drawing.Drawing2D;
using Body.Core;

namespace Body.Host.Ui;

/// <summary>
/// A small window that is always on top, never takes the keyboard, never shows in Alt+Tab, and is
/// left out of every picture (05 §1, INV-20).
/// </summary>
internal class OverlayForm : Form
{
    private const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
    protected virtual bool ClickThrough => true;

    public OverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Back;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST;
            if (ClickThrough) cp.ExStyle |= Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.SetWindowDisplayAffinity(Handle, Native.WDA_EXCLUDEFROMCAPTURE);
        if (ClickThrough) SetLayeredAlpha(240);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

    protected void SetLayeredAlpha(byte alpha)
    {
        if (IsHandleCreated) SetLayeredWindowAttributes(Handle, 0, alpha, 0x2);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_MOUSEACTIVATE) { m.Result = MA_NOACTIVATE; return; }
        base.WndProc(ref m);
    }

    protected float K => DeviceDpi / 96f;

    protected static GraphicsPath Rounded(Rectangle r, int radius)
    {
        var p = new GraphicsPath();
        var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    protected void ShapeRounded(int radius)
    {
        using var path = Rounded(new Rectangle(0, 0, Width, Height), radius);
        Region = new Region(path);
    }

    /// <summary>The working area of the main screen, in real pixels.</summary>
    protected static Rectangle MainWorkArea => Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
}

/// <summary>U1 — the status light: a small pill at the top centre of the main screen.</summary>
internal sealed class LightForm : OverlayForm
{
    private LightView _view = new(LightState.Ready, "Ready");
    private readonly System.Windows.Forms.Timer _shrink = new() { Interval = 10_000 };
    private readonly System.Windows.Forms.Timer _pulse = new() { Interval = 600 };
    private bool _pulseOn;
    private Point? _ownerPlace;

    public LightForm()
    {
        _shrink.Tick += (_, _) => { _shrink.Stop(); if (_view.State == LightState.Ready) Hide(); };
        _pulse.Tick += (_, _) => { _pulseOn = !_pulseOn; SetLayeredAlpha(_pulseOn ? (byte)255 : (byte)170); };
        Size = new Size(200, 32);
    }

    public LightView View => _view;

    /// <summary>The handle at the left end of the pill, in screen pixels: a real click there opens the menu (U8).</summary>
    public Rectangle HandleRect => Visible ? new Rectangle(Left, Top, (int)(30 * K), Height) : Rectangle.Empty;

    public Rectangle PillRect => Visible ? Bounds : Rectangle.Empty;

    public void ShowView(LightView view)
    {
        _view = view;
        BackColor = view.State == LightState.Stopped ? Theme.StopRed : Theme.Back;
        Relayout();
        Invalidate();
        if (view.State == LightState.Waiting) _pulse.Start(); else { _pulse.Stop(); SetLayeredAlpha(240); }
        if (!Visible) Show();
        _shrink.Stop();
        if (view.State == LightState.Ready) _shrink.Start();
    }

    /// <summary>The owner dragged the pill: keep it there (U1).</summary>
    public void MoveTo(Point topLeft)
    {
        _ownerPlace = topLeft;
        Location = topLeft;
    }

    private void Relayout()
    {
        using var g = CreateGraphics();
        using var font = Theme.UiFont(10f, _view.State == LightState.Stopped ? FontStyle.Bold : FontStyle.Regular);
        using var small = Theme.UiFont(9f);
        var text = TextRenderer.MeasureText(g, _view.FullText, font);
        var counter = _view.Counter is null ? Size.Empty : TextRenderer.MeasureText(g, _view.Counter, small);
        var w = (int)(34 * K) + text.Width + (counter.IsEmpty ? 0 : counter.Width + (int)(16 * K)) + (int)(14 * K);
        var h = (int)(30 * K);
        Size = new Size(Math.Max(w, (int)(110 * K)), h);
        ShapeRounded(h / 2);
        var area = MainWorkArea;
        Location = _ownerPlace ?? new Point(area.Left + (area.Width - Width) / 2, area.Top + (int)(6 * K));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var stopped = _view.State == LightState.Stopped;
        var fore = stopped ? Color.White : Theme.Fore;
        var r = ClientRectangle;
        using (var edge = new Pen(_view.State is LightState.Fault or LightState.GaveWay ? Theme.DotOf(_view.State) : Theme.Edge, _view.State is LightState.Fault or LightState.GaveWay ? 2.5f * K : 1f))
        using (var path = Rounded(new Rectangle(0, 0, r.Width - 1, r.Height - 1), r.Height / 2))
            g.DrawPath(edge, path);

        // The dot (hollow while paused), or a square when stopped (U1 wireframe).
        var d = (int)(10 * K);
        var dotRect = new Rectangle((int)(12 * K), (r.Height - d) / 2, d, d);
        var dot = stopped ? Color.White : Theme.DotOf(_view.State);
        if (stopped) { using var b = new SolidBrush(dot); g.FillRectangle(b, dotRect); }
        else if (_view.State == LightState.LearnPaused) { using var p = new Pen(dot, 2f * K); g.DrawEllipse(p, dotRect); }
        else { using var b = new SolidBrush(dot); g.FillEllipse(b, dotRect); }

        using var font = Theme.UiFont(10f, stopped ? FontStyle.Bold : FontStyle.Regular);
        var textX = (int)(30 * K);
        TextRenderer.DrawText(g, _view.FullText, font, new Rectangle(textX, 0, r.Width - textX, r.Height), fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        if (_view.Counter is { } c)
        {
            using var small = Theme.UiFont(9f);
            TextRenderer.DrawText(g, c, small, new Rectangle(0, 0, r.Width - (int)(14 * K), r.Height), stopped ? fore : Theme.Subtle,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _shrink.Dispose(); _pulse.Dispose(); }
        base.Dispose(disposing);
    }
}

/// <summary>U7 — a short notice beside the status light. Gone after a few seconds unless it must stay.</summary>
internal sealed class NoticeForm : OverlayForm
{
    private string _text = "";
    private readonly System.Windows.Forms.Timer _hide = new() { Interval = 8_000 };

    public NoticeForm()
    {
        _hide.Tick += (_, _) => { _hide.Stop(); Hide(); };
    }

    public void ShowNotice(string text, bool persistent, Rectangle below)
    {
        _text = text;
        BackColor = Theme.Back;
        using (var g = CreateGraphics())
        using (var font = Theme.UiFont(9.5f))
        {
            var max = (int)(520 * K);
            var size = TextRenderer.MeasureText(g, text, font, new Size(max, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            Size = new Size(Math.Min(max, size.Width) + (int)(28 * K), size.Height + (int)(16 * K));
        }
        ShapeRounded((int)(8 * K));
        var area = MainWorkArea;
        var top = below.IsEmpty ? area.Top + (int)(6 * K) : below.Bottom + (int)(6 * K);
        var centre = below.IsEmpty ? area.Left + area.Width / 2 : below.Left + below.Width / 2;
        Location = new Point(Math.Clamp(centre - Width / 2, area.Left, area.Right - Width), top);
        Invalidate();
        if (!Visible) Show();
        _hide.Stop();
        if (!persistent) _hide.Start();
    }

    public void Clear() { _hide.Stop(); Hide(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var edge = new Pen(Theme.Edge))
        using (var path = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), (int)(8 * K)))
            g.DrawPath(edge, path);
        using var font = Theme.UiFont(9.5f);
        TextRenderer.DrawText(g, _text, font, new Rectangle((int)(14 * K), (int)(8 * K), Width - (int)(28 * K), Height - (int)(16 * K)),
            Theme.Fore, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _hide.Dispose();
        base.Dispose(disposing);
    }
}
