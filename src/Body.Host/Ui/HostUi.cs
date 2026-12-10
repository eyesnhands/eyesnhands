using System.Drawing.Drawing2D;
using Body.Core;

namespace Body.Host.Ui;

/// <summary>One entry of the light's menu (U8). <see cref="Visible"/> is asked each time the menu opens.</summary>
internal sealed record MenuEntry(string Text, Action Act, Func<bool>? Visible = null, Func<bool>? Enabled = null);

/// <summary>
/// Everything the owner sees, on the UI thread: the status light, the notices, the icon by the clock
/// and its menu. Engine calls arrive on other threads and are posted here.
/// </summary>
internal sealed class HostUi : ApplicationContext, IOwnerUi
{
    private readonly UiThreadRef _ui;
    private LightForm _light = null!;
    private NoticeForm _notice = null!;
    private RingForm _ring = null!;
    private QuestionForm _question = null!;
    private NotifyIcon _tray = null!;

    /// <summary>
    /// Called on the UI thread whenever the body's controls move, appear or go: the light's handle and
    /// the question's buttons, in screen pixels, for the listener's hot zones (INV-1).
    /// </summary>
    public Action<IReadOnlyList<(Rectangle Rect, string Id)>>? ZonesChanged { get; set; }

    private void PushZones()
    {
        var zones = new List<(Rectangle, string)>();
        if (_light.HandleRect is { IsEmpty: false } h) zones.Add((h, "light-handle"));
        if (_question.Visible)
        {
            var (yes, no) = _question.ButtonsOnScreen;
            zones.Add((yes, "card-yes"));
            zones.Add((no, "card-no"));
        }
        ZonesChanged?.Invoke(zones);
    }
    private readonly Func<IReadOnlyList<MenuEntry>> _menu;

    /// <summary>Asked before a menu entry acts: was the click that chose it a real one (INV-1)? Set by the listener.</summary>
    public Func<bool> LastClickWasReal { get; set; } = () => true;

    public HostUi(UiThreadRef ui, Func<IReadOnlyList<MenuEntry>> menu)
    {
        _ui = ui;
        _menu = menu;
    }

    /// <summary>Builds the windows. Runs on the UI thread.</summary>
    public HostUi Build()
    {
        _light = new LightForm();
        _notice = new NoticeForm();
        _ring = new RingForm();
        _question = new QuestionForm();
        _light.CreateControl();
        _notice.CreateControl();
        _ = _light.Handle;
        _ = _notice.Handle;
        _ = _ring.Handle;
        _ = _question.Handle;
        _light.LocationChanged += (_, _) => PushZones();
        _light.SizeChanged += (_, _) => PushZones();
        _light.VisibleChanged += (_, _) => PushZones();
        _question.LocationChanged += (_, _) => PushZones();
        _question.SizeChanged += (_, _) => PushZones();
        _question.VisibleChanged += (_, _) => PushZones();
        _tray = new NotifyIcon { Text = "eyesNhands — Ready", Visible = true, Icon = DotIcon(Theme.Grey, hollow: false) };
        _tray.MouseUp += (_, e) =>
        {
            if (e.Button is MouseButtons.Left or MouseButtons.Right) ShowMenuAtPointer();
        };
        return this;
    }

    public Rectangle HandleRect => _ui.Thread.Invoke(() => _light.HandleRect);
    public Rectangle PillRect => _ui.Thread.Invoke(() => _light.PillRect);

    // ───────────── IOwnerUi ─────────────

    public void ShowLight(LightView view) => _ui.Thread.Post(() =>
    {
        _light.ShowView(view);
        var hollow = view.State == LightState.LearnPaused;
        var old = _tray.Icon;
        _tray.Icon = DotIcon(Theme.DotOf(view.State), hollow);
        old?.Dispose();
        var tip = "eyesNhands — " + view.FullText + (view.Counter is null ? "" : "  " + view.Counter);
        _tray.Text = tip.Length > 120 ? tip[..120] : tip;
    });

    public void Notice(string text, bool persistent = false) =>
        _ui.Thread.Post(() => _notice.ShowNotice(text, persistent, _light.Visible ? _light.Bounds : Rectangle.Empty));

    public void ClearNotice() => _ui.Thread.Post(() => _notice.Clear());

    public void ShowQuestion(QuestionView q) => _ui.Thread.Post(() =>
    {
        var fg = Native.GetForegroundWindow();
        var work = fg != IntPtr.Zero ? Screen.FromHandle(fg).WorkingArea : Screen.PrimaryScreen!.WorkingArea;
        _question.ShowQuestion(q, work);
        PushZones();
    });

    public void HideQuestion() => _ui.Thread.Post(() =>
    {
        _question.Hide();
        PushZones();
    });

    public BodyEngine? WordsSource { get; set; }
    private WordsWindow? _words;

    /// <summary>U9: opened only from the menu, by a real click. The listener guards it from sent input.</summary>
    public void ShowWords(Listener listener) => _ui.Thread.Post(() =>
    {
        if (WordsSource is null) return;
        if (_words is null || _words.IsDisposed)
        {
            _words = new WordsWindow(WordsSource);
            _words.FormClosed += (_, _) => listener.GuardWindow(IntPtr.Zero);
            _words.Show();
            listener.GuardWindow(_words.Handle);
        }
        _words.Activate();
    });

    private RoutinesWindow? _routines;

    /// <summary>
    /// U11: opened only from the menu, by a real click. It is read-only, and its buttons act only on the
    /// owner's real input, so it is not guarded like U9 and Claude's clicks elsewhere are never dropped.
    /// </summary>
    public void ShowRoutines(BodyEngine engine) => _ui.Thread.Post(() =>
    {
        if (_routines is null || _routines.IsDisposed)
        {
            _routines = new RoutinesWindow(engine, () => LastClickWasReal());
            _routines.Show();
        }
        if (_routines.WindowState == FormWindowState.Minimized) _routines.WindowState = FormWindowState.Normal;
        _routines.Activate();
    });

    /// <summary>U2: the ring follows the pointer while the hands move it.</summary>
    public void Ring(bool show, PointI at) => _ui.Thread.Post(() =>
    {
        if (show) _ring.Follow(new Point(at.X, at.Y));
        else _ring.Hide();
    });

    // ───────────── the menu (U8) ─────────────

    private ContextMenuStrip? _open;

    public void ShowMenuAtPointer() => _ui.Thread.Post(() =>
    {
        _open?.Close();
        var strip = new ContextMenuStrip { ShowImageMargin = false, Font = Theme.UiFont(9.5f) };
        foreach (var entry in _menu())
        {
            if (entry.Visible is { } v && !v()) continue;
            if (entry.Text == "-") { strip.Items.Add(new ToolStripSeparator()); continue; }
            var item = new ToolStripMenuItem(entry.Text) { Enabled = entry.Enabled?.Invoke() ?? true };
            item.Click += (_, _) =>
            {
                // Real input only: a click that a program sent never picks a menu entry (INV-1).
                if (!LastClickWasReal()) return;
                // The entry acts once the menu has finished closing: an entry that opens a window or a
                // question (Quit, Settings) takes the focus, which closes the menu mid-click.
                _ui.Thread.Post(entry.Act);
            };
            strip.Items.Add(item);
        }
        // Disposed only after the menu's own click handling is over; disposing it inside Closed broke
        // the click that closed it ("Cannot access a disposed object").
        strip.Closed += (_, _) => { if (_open == strip) _open = null; _ui.Thread.Post(strip.Dispose); };
        _open = strip;
        var p = Cursor.Position;
        strip.Show(p);
    });

    /// <summary>A coloured dot for the icon by the clock.</summary>
    private static Icon DotIcon(Color c, bool hollow)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            if (hollow) { using var p = new Pen(c, 5f); g.DrawEllipse(p, 5, 5, 22, 22); }
            else { using var b = new SolidBrush(c); g.FillEllipse(b, 3, 3, 26, 26); }
            using var rim = new Pen(Color.FromArgb(160, 0, 0, 0), 1.5f);
            g.DrawEllipse(rim, 3, 3, 26, 26);
        }
        var h = bmp.GetHicon();
        using var tmp = Icon.FromHandle(h);
        var icon = (Icon)tmp.Clone();
        DestroyIcon(h);
        return icon;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr h);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tray.Visible = false;
            _tray.Dispose();
            _light.Dispose();
            _notice.Dispose();
            _ring.Dispose();
            _question.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>Lets the UI reach its own thread object, which is created before the UI.</summary>
internal sealed class UiThreadRef
{
    public UiThread Thread { get; set; } = null!;
}
