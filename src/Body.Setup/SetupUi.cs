using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Body.Setup;

internal enum Row { Body, Claude, Ears }
internal enum RowState { Waiting, Working, Done, Failed, Skipped }

/// <summary>What the install and uninstall flows show: the setup window (U10), or plain lines for a script.</summary>
internal interface ISetupUi
{
    void Show(Row row, RowState state, string? text = null);
    void Fetching(long done, long total);
    void Detail(string line);
    void Finish(bool ok, IReadOnlyList<string> lines);
    /// <summary>Uninstall's question (E36): delete the recordings, transcripts included? No unless the owner says yes.</summary>
    bool AskDeleteRecordings();
    /// <summary>Called when the owner presses Cancel (or closes the window) while the flow runs.</summary>
    Action? OnCancel { set; }
}

/// <summary>The words of U10, its rows and outcomes (05 §12).</summary>
internal static class SetupWords
{
    public const string Title = "Setting up eyesNhands";
    public const string RemovingTitle = "Removing eyesNhands";
    public const string BodyRow = "The body";
    public const string ClaudeRow = "Claude Code: the skill, its hooks and the allow rule";
    public const string EarsRow = "The ears: fetching the speech model";
    public const string EarsTesting = "The ears: a short speed test, to pick the model for this PC";
    public const string EarsSub = "Then a short speed test, to pick the model for this PC";
    public const string BodyRemoveRow = "The body, its sign-in task and the speech model";
    public const string FixedLine = "Nothing is watched or heard until you turn Learn on.";

    public const string Ready = "Ready. In Claude Code, type: You have control of my PC: …";
    public const string Smaller = "This PC keeps up better with the smaller speech model, so the ears use that one.";
    public const string TooSlow = "This PC is too slow for the ears to keep up, so they are off. You can still turn them on.";
    public const string NotFetched = "The eyes and hands are ready. The ears could not fetch the speech model; run this installer again to try once more.";
    public const string Cancelled = "The eyes and hands are ready. The ears were not set up; run this installer again to fetch the speech model.";
    public const string TypeHint = "In Claude Code, type: You have control of my PC: …";
    public const string Declined = "The admin prompt was declined. Nothing was installed.";
    public const string DeclinedRemove = "The admin prompt was declined. Nothing was removed.";
    public static string ClaudeFailed(string why) => $"Claude Code's part could not be set up: {why.TrimEnd().TrimEnd('.')}. The body and the ears are in place; run this installer again to finish.";
    public const string DeleteRecordingsQuestion = "Delete the recordings too? They are the activity log, the pictures and the transcripts of what the PC heard.\n\nThe notebook is kept either way.";
}

/// <summary>Plain lines, for a script or a test (<c>--quiet</c>).</summary>
internal sealed class ConsoleUi(TextWriter output, bool canAsk) : ISetupUi
{
    private readonly Dictionary<Row, (RowState, string?)> _shown = [];
    private int _lastTenth = -1;

    public Action? OnCancel { set { } }

    public void Show(Row row, RowState state, string? text = null)
    {
        if (_shown.TryGetValue(row, out var was) && was == (state, text)) return;
        _shown[row] = (state, text);
        var mark = state switch { RowState.Done => "✓", RowState.Failed => "✗", RowState.Skipped => "–", RowState.Working => "●", _ => " " };
        if (state != RowState.Waiting) output.WriteLine($"  {mark} {text ?? DefaultText(row)}");
        output.Flush();
    }

    internal static string DefaultText(Row row) => row switch
    {
        Row.Body => SetupWords.BodyRow,
        Row.Claude => SetupWords.ClaudeRow,
        _ => SetupWords.EarsRow,
    };

    public void Fetching(long done, long total)
    {
        var tenth = total > 0 ? (int)(done * 10 / total) : 0;
        if (tenth == _lastTenth) return;
        _lastTenth = tenth;
        output.WriteLine($"    {done / 1_000_000} / {total / 1_000_000} MB");
        output.Flush();
    }

    public void Detail(string line)
    {
        output.WriteLine("    " + line);
        output.Flush();
    }

    public void Finish(bool ok, IReadOnlyList<string> lines)
    {
        foreach (var l in lines) output.WriteLine(l);
        output.Flush();
    }

    public bool AskDeleteRecordings()
    {
        if (!canAsk) return false;
        output.Write("Delete the recordings too (the activity log, pictures and transcripts)? [y/N] ");
        output.Flush();
        var answer = Console.ReadLine();
        return answer is not null && answer.Trim().StartsWith("y", StringComparison.OrdinalIgnoreCase);
    }

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int processId);

    /// <summary>A windowed program started from a terminal writes its lines there.</summary>
    public static void UseParentConsole()
    {
        if (!Console.IsOutputRedirected) AttachConsole(-1);
    }
}

/// <summary>U10 — the installer's own window (05 §12). It shows what it is doing, then hands over to Claude Code.</summary>
internal sealed class SetupForm : Form, ISetupUi
{
    private static bool Dark
    {
        get
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
            }
            catch (Exception) { return false; }
        }
    }

    private readonly Color _back, _fore, _subtle;
    private static readonly Color Green = Color.FromArgb(47, 158, 68);
    private static readonly Color Red = Color.FromArgb(224, 49, 49);
    private static readonly Color Amber = Color.FromArgb(240, 140, 0);

    private readonly Dictionary<Row, (Label Mark, Label Text)> _rows = [];
    private readonly Label _progress;
    private readonly Label _earsSub;
    private readonly Label _outcome;
    private readonly Label _detail;
    private readonly Button _button;
    private bool _running = true;
    private bool _cancelling;
    private Action? _onCancel;

    Action? ISetupUi.OnCancel { set => _onCancel = value; }

    public SetupForm(bool removing)
    {
        var dark = Dark;
        _back = dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(250, 250, 250);
        _fore = dark ? Color.FromArgb(240, 240, 240) : Color.FromArgb(24, 24, 24);
        _subtle = dark ? Color.FromArgb(170, 170, 170) : Color.FromArgb(90, 90, 90);

        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        Text = removing ? "eyesNhands — remove" : "eyesNhands — setup";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(620, 330);
        BackColor = _back;
        ForeColor = _fore;
        Font = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point);

        Controls.Add(new Label
        {
            Text = removing ? SetupWords.RemovingTitle : SetupWords.Title, Location = new Point(24, 18), AutoSize = true,
            Font = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Point),
        });

        var y = 66;
        foreach (var row in removing ? new[] { Row.Body, Row.Claude } : [Row.Body, Row.Claude, Row.Ears])
        {
            var mark = new Label { Text = "○", Location = new Point(28, y), Size = new Size(24, 24), ForeColor = _subtle, Font = new Font("Segoe UI Symbol", 11f, FontStyle.Bold, GraphicsUnit.Point) };
            var text = new Label
            {
                Text = removing && row == Row.Body ? SetupWords.BodyRemoveRow : ConsoleUi.DefaultText(row),
                Location = new Point(56, y + 1), Size = new Size(400, 24), AutoEllipsis = true,
            };
            Controls.Add(mark);
            Controls.Add(text);
            _rows[row] = (mark, text);
            y += 30;
        }
        _progress = new Label { Location = new Point(440, 66 + 60 + 1), Size = new Size(156, 24), TextAlign = ContentAlignment.TopRight, ForeColor = _subtle };
        _earsSub = new Label { Text = removing ? "" : SetupWords.EarsSub, Location = new Point(56, 66 + 60 + 24), Size = new Size(520, 20), ForeColor = _subtle, Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point) };
        _outcome = new Label { Location = new Point(28, 182), Size = new Size(564, 64), Visible = false };
        _detail = new Label { Location = new Point(28, 248), Size = new Size(564, 34), ForeColor = _subtle, AutoEllipsis = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point) };
        Controls.Add(_progress);
        Controls.Add(_earsSub);
        Controls.Add(_outcome);
        Controls.Add(_detail);
        Controls.Add(new Label { Text = SetupWords.FixedLine, Location = new Point(28, 292), AutoSize = true, ForeColor = _subtle });
        _button = new Button { Text = "Cancel", Location = new Point(500, 286), Size = new Size(96, 30), FlatStyle = FlatStyle.System };
        _button.Click += (_, _) => CancelOrClose();
        Controls.Add(_button);
        CancelButton = _button;
    }

    private void CancelOrClose()
    {
        if (!_running) { Close(); return; }
        if (_cancelling) return;
        _cancelling = true;
        _button.Text = "Cancelling…";
        _button.Enabled = false;
        _onCancel?.Invoke();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Closing while it works means Cancel; the window stays until the work has stopped.
        if (_running && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            CancelOrClose();
        }
        base.OnFormClosing(e);
    }

    private void OnUi(Action a)
    {
        if (IsDisposed) return;
        try
        {
            if (InvokeRequired) BeginInvoke(a);
            else a();
        }
        catch (InvalidOperationException) { }
    }

    public void Show(Row row, RowState state, string? text = null) => OnUi(() =>
    {
        if (!_rows.TryGetValue(row, out var r)) return;
        (r.Mark.Text, r.Mark.ForeColor) = state switch
        {
            RowState.Done => ("✓", Green),
            RowState.Failed => ("✗", Red),
            RowState.Skipped => ("–", _subtle),
            RowState.Working => ("●", Amber),
            _ => ("○", _subtle),
        };
        if (text is not null) r.Text.Text = text;
        if (row == Row.Ears && state != RowState.Working) { _progress.Text = ""; _earsSub.Text = ""; }
    });

    public void Fetching(long done, long total) => OnUi(() => _progress.Text = $"{done / 1_000_000} / {total / 1_000_000} MB");

    public void Detail(string line) => OnUi(() => _detail.Text = line);

    public void Finish(bool ok, IReadOnlyList<string> lines) => OnUi(() =>
    {
        _running = false;
        _outcome.Text = string.Join(Environment.NewLine, lines);
        _outcome.ForeColor = ok ? _fore : Red;
        _outcome.Visible = true;
        _button.Text = "Close";
        _button.Enabled = true;
        _button.Focus();
    });

    public bool AskDeleteRecordings()
    {
        var answer = false;
        void Ask() => answer = MessageBox.Show(this, SetupWords.DeleteRecordingsQuestion, "eyesNhands — remove",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        if (InvokeRequired) Invoke(Ask);
        else Ask();
        return answer;
    }
}
