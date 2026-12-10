using System.Diagnostics;
using System.Globalization;
using System.Text;
using Body.Core;

namespace Body.Host.Ui;

/// <summary>
/// U11 — *Routines*: each routine the notebook has a guide for, with its blanks, its trust in plain words, its
/// runs and its steps. Read-only: it changes no trust and starts no run (the brain is Claude Code). Its buttons
/// act only on the owner's real clicks and keys (INV-1), and it is never in a picture (INV-20).
/// </summary>
internal sealed class RoutinesWindow : Form
{
    private readonly BodyEngine _engine;
    private readonly Func<bool> _real;
    private readonly ListView _list = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false,
        HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.None,
    };
    private readonly TextBox _detail = new()
    {
        Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
        WordWrap = true,
    };
    private readonly Button _copy = new() { Text = "Copy the words for Claude", AutoSize = true, FlatStyle = FlatStyle.Flat };
    private readonly Button _edit = new() { Text = "Edit the steps", AutoSize = true, FlatStyle = FlatStyle.Flat };
    private readonly Button _folder = new() { Text = "Open its folder", AutoSize = true, FlatStyle = FlatStyle.Flat };
    private readonly Label _said = new() { AutoSize = true };
    private readonly SplitContainer _split = new() { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
    private IReadOnlyList<RoutineView> _routines = [];

    public RoutinesWindow(BodyEngine engine, Func<bool> lastPressWasReal)
    {
        _engine = engine;
        _real = lastPressWasReal;
        Text = "Routines";
        // Sizes are in pixels at 100 %; S() scales them to the screen's setting (this PC runs at 150 %).
        Size = new Size(S(940), S(620));
        MinimumSize = new Size(S(640), S(420));
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        BackColor = Theme.Back;
        ForeColor = Theme.Fore;
        Font = Theme.UiFont(10f);
        foreach (var c in new Control[] { _list, _detail }) { c.BackColor = Theme.Back; c.ForeColor = Theme.Fore; }
        foreach (var b in new[] { _copy, _edit, _folder })
        {
            b.FlatAppearance.BorderColor = Theme.Edge;
            b.Margin = new Padding(0, 0, S(8), 0);
            b.Padding = new Padding(S(8), S(2), S(8), S(2));
        }
        _said.ForeColor = Theme.Subtle;
        _said.Margin = new Padding(S(6), S(6), 0, 0);

        _list.Columns.Add("Routine");
        _list.Columns.Add("Last run");
        _list.Columns.Add("Runs", -2, HorizontalAlignment.Right);

        _split.SplitterWidth = S(5);
        _split.BackColor = Theme.Edge;
        _split.Panel1.BackColor = Theme.Back;
        _split.Panel2.BackColor = Theme.Back;
        _split.Panel1.Padding = new Padding(S(8), S(6), S(4), S(6));
        _split.Panel2.Padding = new Padding(S(10), S(6), S(8), S(6));
        _split.Panel1.Controls.Add(_list);
        _split.Panel2.Controls.Add(_detail);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = S(48), Padding = new Padding(S(8), S(8), S(8), S(6)), WrapContents = false };
        bar.Controls.AddRange([_copy, _edit, _folder, _said]);

        var top = new Label
        {
            Dock = DockStyle.Top, Height = S(34), Padding = new Padding(S(10), S(8), 0, 0), ForeColor = Theme.Subtle,
            Text = "Your routines. To add one, after a task say in Claude Code: “Save this as a routine called …”.",
        };

        Controls.Add(_split);
        Controls.Add(bar);
        Controls.Add(top);

        _list.SelectedIndexChanged += (_, _) => ShowSelected();
        _copy.Click += (_, _) => Act(CopyWords);
        _edit.Click += (_, _) => Act(r => Open(r.GuideFile));
        _folder.Click += (_, _) => Act(r => Open(r.GuideFile is { } g ? Path.GetDirectoryName(g) : null));
        Activated += (_, _) => Reload();
        Shown += (_, _) => { if (_list.Items.Count > 0) _list.Items[0].Selected = true; };
        Reload();
    }

    private int S(int pixelsAt100) => LogicalToDeviceUnits(pixelsAt100);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.SetWindowDisplayAffinity(Handle, Native.WDA_EXCLUDEFROMCAPTURE);
    }

    /// <summary>The list's width and its columns are set once the window has its real size.</summary>
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        _split.SplitterDistance = Math.Min(S(430), Math.Max(S(200), _split.Width / 2));
        _list.Resize += (_, _) => FitColumns();
        FitColumns();
    }

    private void FitColumns()
    {
        if (_list.Columns.Count < 3) return;
        var last = S(110);
        var runs = S(56);
        _list.Columns[1].Width = last;
        _list.Columns[2].Width = runs;
        _list.Columns[0].Width = Math.Max(S(120), _list.ClientSize.Width - last - runs - S(2));
    }

    private RoutineView? Selected =>
        _list.SelectedItems.Count == 1 && _list.SelectedItems[0].Tag is RoutineView r ? r : null;

    /// <summary>Reads the routines again (the notebook may have changed), keeping the one shown.</summary>
    private void Reload()
    {
        var keep = Selected?.Name;
        try { _routines = _engine.Routines(); }
        catch (Exception) { _routines = []; }
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var r in _routines)
        {
            var item = new ListViewItem(r.Title) { Tag = r };
            item.SubItems.Add(r.LastRun is { } last ? last.ToString("d MMM yyyy", CultureInfo.CurrentCulture) : "never");
            item.SubItems.Add(r.Runs.Count.ToString(CultureInfo.CurrentCulture));
            _list.Items.Add(item);
            if (r.Name == keep) item.Selected = true;
        }
        _list.EndUpdate();
        if (_routines.Count == 0)
        {
            _detail.Text = "No routines yet.\r\n\r\nDo a task with Claude Code, then say: “Save this as a routine called month-end.” "
                + "Next time, say “Run month-end for December” and it is done the same way.";
        }
        ShowSelected();
    }

    private void ShowSelected()
    {
        var r = Selected;
        foreach (var b in new[] { _copy, _edit, _folder }) b.Enabled = r is not null;
        _edit.Enabled = r?.GuideFile is not null;
        _folder.Enabled = r?.GuideFile is not null;
        if (r is null) return;
        _detail.Text = Describe(r).Replace("\n", "\r\n");
        _said.Text = "";
    }

    /// <summary>The routine in plain words (U11).</summary>
    internal static string Describe(RoutineView r)
    {
        var sb = new StringBuilder();
        sb.Append(r.Title).Append('\n');
        sb.Append(r.Name).Append(r.Description is { } d ? " — " + d : "").Append("\n\n");
        if (r.Problem is { } p) sb.Append("The guide's header has a problem: ").Append(p).Append("\n\n");
        sb.Append("Ask Claude:  ").Append(RoutineRules.AskWords(r.Name, r.Blanks)).Append('\n');
        if (r.Blanks.Count > 0)
        {
            sb.Append("Blanks:  ");
            sb.Append(string.Join("; ", r.Blanks.Select(b => b.Hint is null ? b.Name : $"{b.Name} — {b.Hint}"))).Append('\n');
        }
        sb.Append("Trust:  ").Append(TrustWords(r.Trust, r.CleanRuns)).Append("\n\n");
        sb.Append("Runs, newest first\n");
        if (r.Runs.Count == 0) sb.Append("  none yet\n");
        foreach (var run in r.Runs.Take(24))
        {
            // The mode is named only when it is not the usual one, a routine the owner asked for (Action).
            sb.Append("  ").Append(run.Began.ToString("ddd d MMM yyyy HH:mm", CultureInfo.CurrentCulture));
            if (run.Mode != Names.Action) sb.Append(" · ").Append(run.Mode);
            if (run.Filled is { } f) sb.Append(" · ").Append(f);
            sb.Append(" · ").Append(run.Result);
            if (run.Clean is { } c) sb.Append(c ? ", clean" : ", not clean");
            sb.Append(" · ").Append(run.Minutes).Append(" min, ").Append(run.Looks).Append(" looks\n");
        }
        if (r.Runs.Count > 24) sb.Append("  … and ").Append(r.Runs.Count - 24).Append(" older\n");
        sb.Append('\n').Append("Steps\n");
        sb.Append(StepsOf(r.GuideFile));
        return sb.ToString();
    }

    internal static string TrustWords(string trust, int cleanRuns) => trust switch
    {
        Names.Interaction => $"handed over: it asks before each step that matters ({cleanRuns} of {TrustRules.CleanRunsToEarn} clean runs in a row)",
        Names.Earned => "earned: it may do this alone while you are away",
        _ => "it runs when you ask; not handed over",
    };

    /// <summary>The guide without its header: the steps as Claude wrote them.</summary>
    private static string StepsOf(string? guideFile)
    {
        if (guideFile is null) return "(no guide in the notebook)";
        try
        {
            var lines = File.ReadAllText(guideFile, Encoding.UTF8).Replace("\r\n", "\n").Split('\n');
            var from = 0;
            if (lines.Length > 0 && lines[0].Trim() == "---")
            {
                var end = Array.FindIndex(lines, 1, l => l.Trim() == "---");
                if (end > 0) from = end + 1;
            }
            return string.Join("\n", lines.Skip(from)).Trim();
        }
        catch (Exception) { return "(the guide could not be read)"; }
    }

    /// <summary>A button acts only on the owner's own click or key (INV-1).</summary>
    private void Act(Action<RoutineView> act)
    {
        if (!_real()) return;
        if (Selected is { } r) act(r);
    }

    private void CopyWords(RoutineView r)
    {
        var words = RoutineRules.AskWords(r.Name, r.Blanks);
        try
        {
            Clipboard.SetText(words);
            _said.Text = "Copied: " + words;
        }
        catch (Exception) { _said.Text = "The clipboard is busy; try again."; }
    }

    /// <summary>Opened through Explorer, so the file or folder opens as the owner, not with the host's admin rights.</summary>
    private void Open(string? path)
    {
        if (path is null) return;
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true }); }
        catch (Exception) { _said.Text = "It could not be opened."; }
    }
}
