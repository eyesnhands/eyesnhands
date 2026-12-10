using System.Globalization;
using System.Text;
using Body.Core;

namespace Body.Host.Ui;

/// <summary>
/// U9 — *Words heard*: today's lines as they are written, the days still kept, and *Save this day*.
/// It takes real input only (INV-1): the listener drops anything a program sends at it, so Claude can
/// neither read the words through it nor save them. It is never in a picture (INV-20).
/// </summary>
internal sealed class WordsWindow : Form
{
    private readonly BodyEngine _engine;
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None, HorizontalScrollbar = true };
    private readonly Label _day = new() { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Width = 150, Dock = DockStyle.Left };
    private readonly Button _back = new() { Text = "‹", Width = 32, Dock = DockStyle.Left, FlatStyle = FlatStyle.Flat };
    private readonly Button _next = new() { Text = "›", Width = 32, Dock = DockStyle.Left, FlatStyle = FlatStyle.Flat };
    private readonly Button _save = new() { Text = "Save this day", Width = 120, Dock = DockStyle.Right, FlatStyle = FlatStyle.Flat };
    private readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 24, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0) };
    private readonly System.Windows.Forms.Timer _statusTimer = new() { Interval = 1000 };
    private DateTime _shown = DateTime.Today;
    private bool _follow = true;

    public WordsWindow(BodyEngine engine)
    {
        _engine = engine;
        Text = "Words heard";
        Width = 760;
        Height = 480;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        BackColor = Theme.Back;
        ForeColor = Theme.Fore;
        Font = Theme.UiFont(10f);
        _list.BackColor = Theme.Back;
        _list.ForeColor = Theme.Fore;
        _list.Font = new Font("Consolas", 10f);

        var bar = new Panel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(8, 4, 8, 4) };
        bar.Controls.Add(_next);
        bar.Controls.Add(_day);
        bar.Controls.Add(_back);
        bar.Controls.Add(_save);
        Controls.Add(_list);
        Controls.Add(_status);
        Controls.Add(bar);

        _back.Click += (_, _) => Step(-1);
        _next.Click += (_, _) => Step(+1);
        _save.Click += (_, _) => SaveDay();
        _list.MouseWheel += (_, _) => _follow = IsAtBottom();
        _list.SelectedIndexChanged += (_, _) => _follow = IsAtBottom();
        _statusTimer.Tick += (_, _) => ShowStatus();
        _engine.TranscriptAdded += OnLine;
        Load(_shown);
        _statusTimer.Start();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.SetWindowDisplayAffinity(Handle, Native.WDA_EXCLUDEFROMCAPTURE);
    }

    /// <summary>The days still kept (R-39), oldest first.</summary>
    private List<DateTime> Days() => _engine.TranscriptDays().Append(DateTime.Today).Distinct().OrderBy(d => d).ToList();

    private void Step(int by)
    {
        var days = Days();
        var i = days.IndexOf(_shown.Date);
        if (i < 0) i = days.Count - 1;
        var next = Math.Clamp(i + by, 0, days.Count - 1);
        Load(days[next]);
    }

    private void Load(DateTime day)
    {
        _shown = day.Date;
        _day.Text = day.ToString("ddd d MMM", CultureInfo.CurrentCulture);
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var l in _engine.TranscriptOf(day)) _list.Items.Add(Show(l));
        _list.EndUpdate();
        _follow = true;
        ScrollToEnd();
        var days = Days();
        _back.Enabled = days.IndexOf(_shown) > 0;
        _next.Enabled = days.IndexOf(_shown) < days.Count - 1;
    }

    /// <summary>The line as U9 shows it; <c>unclear</c> lines say so in words, not only in colour.</summary>
    internal static string Show(TranscriptLine l) =>
        $"{l.At:HH:mm:ss}  {l.Who,-4} · {l.App,-10}  {(l.Unclear ? "unclear: " : "")}{l.Words}";

    private void OnLine(TranscriptLine line)
    {
        if (IsDisposed) return;
        try
        {
            BeginInvoke(() =>
            {
                if (line.At.Date != _shown) return;
                _list.Items.Add(Show(line));
                if (_follow) ScrollToEnd();
            });
        }
        catch (InvalidOperationException) { }
    }

    private bool IsAtBottom()
    {
        var visible = Math.Max(1, _list.ClientSize.Height / Math.Max(1, _list.ItemHeight));
        return _list.TopIndex + visible >= _list.Items.Count;
    }

    private void ScrollToEnd()
    {
        if (_list.Items.Count > 0) _list.TopIndex = Math.Max(0, _list.Items.Count - 1);
    }

    private void ShowStatus()
    {
        var light = _engine.CurrentLight();
        _status.Text = light.Detail is { } d && d.StartsWith("hearing", StringComparison.Ordinal) ? "● " + d : "";
    }

    /// <summary>Save this day: the lines of the day shown, to a text file where the owner chooses.</summary>
    private void SaveDay()
    {
        using var dlg = new SaveFileDialog
        {
            FileName = $"Words heard {_shown:yyyy-MM-dd}.txt",
            Filter = "Text|*.txt",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var sb = new StringBuilder($"Words heard — {_shown:dddd d MMMM yyyy}\r\n\r\n");
        foreach (var l in _engine.TranscriptOf(_shown)) sb.Append(Show(l)).Append("\r\n");
        File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _engine.TranscriptAdded -= OnLine;
        _statusTimer.Dispose();
        base.OnFormClosed(e);
    }
}
