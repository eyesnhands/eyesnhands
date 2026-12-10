using System.Text.Json.Nodes;
using Body.Core;

namespace Body.Tests;

public class NeverRecordTests
{
    private static WindowInfo W(string app, string title) => new(1, app, title, new RectI(0, 0, 800, 600));

    [Fact]
    public void The_list_starts_with_password_managers_banking_and_private_windows()
    {
        var list = BodySettings.DefaultNeverRecord;
        Assert.True(NeverRecord.Matches(W("1password", "1Password"), list));
        Assert.True(NeverRecord.Matches(W("bitwarden", "Vault"), list));
        Assert.True(NeverRecord.Matches(W("chrome", "My Bank — Log in - Google Chrome"), list));
        Assert.True(NeverRecord.Matches(W("msedge", "Online Banking - Profile 1 - Microsoft Edge"), list));
        Assert.True(NeverRecord.Matches(W("msedge", "New tab - [InPrivate] - Microsoft Edge"), list));
        Assert.True(NeverRecord.Matches(W("firefox", "Mozilla Firefox Private Browsing"), list));
        Assert.False(NeverRecord.Matches(W("chrome", "Bankruptcy law explained - Google Chrome"), list));
        Assert.False(NeverRecord.Matches(W("outlook", "Inbox - Outlook"), list));
    }

    [Theory]
    [InlineData("app:KeePass.exe", "app:keepass")]
    [InlineData("title:\"Tax Return\"", "title:tax return")]
    public void Entries_are_kept_in_one_form(string raw, string normal) => Assert.Equal(normal, NeverRecord.Normalise(raw));

    [Theory]
    [InlineData("app:")]
    [InlineData("bank")]
    [InlineData("site:bank.com")]
    public void Bad_entries_are_refused(string raw) => Assert.False(NeverRecord.IsValidEntry(raw));
}

public class WatcherTests
{
    private readonly List<LogLine> _lines = [];
    private readonly List<PictureRequest> _pictures = [];
    private readonly Watcher _w;
    private DateTime _t = new(2026, 11, 21, 9, 0, 0);
    private static readonly WindowInfo Outlook = new(10, "outlook", "Inbox - Outlook", new RectI(100, 100, 1600, 900));
    private static readonly WindowInfo Vault = new(11, "1password", "1Password", new RectI(200, 200, 800, 600));
    private static readonly WindowInfo Light = new(12, "eyesnhands-host", "", new RectI(0, 0, 300, 40), IsBody: true);

    public WatcherTests()
    {
        _w = new Watcher(_lines.Add, _pictures.Add);
        _w.SetNeverRecord(w => NeverRecord.Matches(w, BodySettings.DefaultNeverRecord));
        _w.SetActive(true, _t);
    }

    private DateTime At(double seconds) => _t = _t.AddSeconds(seconds);
    private string[] Kinds => _lines.Select(l => l.Kind).ToArray();

    private void Type(string text, Mods mods = Mods.None)
    {
        foreach (var c in text)
        {
            var vk = char.ToUpperInvariant(c);
            _w.Key(vk, true, mods, At(0.1));
            _w.Key(vk, false, mods, At(0.02));
        }
    }

    [Fact]
    public void A_window_coming_to_the_front_is_a_focus_line_and_a_picture_after_it_settles()
    {
        _w.Foreground(Outlook, At(1));
        Assert.Equal(["focus"], Kinds);
        Assert.Equal("outlook", _lines[0].Get("app"));
        Assert.Equal("Inbox - Outlook", _lines[0].Get("title"));
        _w.Tick(At(0.2));
        Assert.Empty(_pictures);
        _w.Tick(At(0.4));
        Assert.Single(_pictures);
        Assert.Equal(Outlook.Rect, _pictures[0].Rect);
    }

    [Fact]
    public void Typing_is_counts_only_never_letters()
    {
        _w.Foreground(Outlook, At(1));
        Type("secret");
        _w.Tick(At(3));
        var typing = _lines.Single(l => l.Kind == LogLine.Typing);
        Assert.Equal(6, typing.Int("keys"));
        var json = string.Join("\n", _lines.Select(l => l.ToJson()));
        foreach (var c in "secrt") Assert.DoesNotContain($"\"{c}\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["focus", "typing"], Kinds);
    }

    [Fact]
    public void A_held_key_repeating_is_one_key()
    {
        _w.Foreground(Outlook, At(1));
        _w.Key('A', true, Mods.None, At(0.1));
        _w.Key('A', true, Mods.None, At(0.05));
        _w.Key('A', true, Mods.None, At(0.05));
        _w.Key('A', false, Mods.None, At(0.05));
        _w.Tick(At(3));
        Assert.Equal(1, _lines.Single(l => l.Kind == LogLine.Typing).Int("keys"));
    }

    [Fact]
    public void Shortcuts_and_function_keys_keep_their_keys()
    {
        _w.Foreground(Outlook, At(1));
        _w.Key('S', true, Mods.Ctrl, At(0.1));
        _w.Key('S', false, Mods.Ctrl, At(0.1));
        _w.Key(0x74, true, Mods.None, At(0.1)); // F5
        Assert.Equal(["focus", "shortcut", "shortcut"], Kinds);
        Assert.Equal("Ctrl+S", _lines[1].Get("keys"));
        Assert.Equal("F5", _lines[2].Get("keys"));
    }

    [Fact]
    public void AltGr_is_typing_not_a_shortcut()
    {
        _w.Foreground(Outlook, At(1));
        _w.Key(KeyChord.VkRMenu, true, Mods.Ctrl | Mods.Alt, At(0.1));
        _w.Key('E', true, Mods.Ctrl | Mods.Alt, At(0.1)); // AltGr+E: é on many layouts
        _w.Key('E', false, Mods.Ctrl | Mods.Alt, At(0.1));
        _w.Key(KeyChord.VkRMenu, false, Mods.None, At(0.1));
        _w.Tick(At(3));
        Assert.Equal(["focus", "typing"], Kinds);
    }

    [Fact]
    public void A_never_record_window_gives_one_skipped_line_and_nothing_else()
    {
        _w.Foreground(Vault, At(1));
        Type("hunter2");
        _w.Click("left", new PointI(300, 300), At(0.5));
        _w.Wheel(-120, false, At(0.5));
        _w.Tick(At(3));
        _w.Tick(At(90));
        Assert.Equal(["skipped"], Kinds);
        Assert.Empty(_lines[0].Fields);
        Assert.Empty(_pictures);
    }

    [Fact]
    public void The_bodys_own_windows_are_never_recorded()
    {
        _w.Foreground(Light, At(1));
        Type("x");
        _w.Tick(At(70));
        Assert.Empty(_lines);
        Assert.Empty(_pictures);
    }

    [Fact]
    public void A_click_gives_its_place_in_the_window_and_a_picture_at_most_every_five_seconds()
    {
        _w.Foreground(Outlook, At(1));
        _w.Tick(At(1)); // the focus picture
        var place = _w.Click("left", new PointI(612, 208), At(1));
        Assert.Equal(("left", 512, 108), place);
        _w.ClickWords(_t, place!.Value.Button, place.Value.X, place.Value.Y, "Reply");
        Assert.Equal("Reply", _lines.Last().Get("words"));
        _w.Tick(At(1));
        Assert.Equal(2, _pictures.Count);
        _w.Click("left", new PointI(612, 208), At(1));
        _w.Tick(At(1));
        Assert.Equal(2, _pictures.Count);
    }

    [Fact]
    public void Scroll_bursts_are_one_line_each()
    {
        _w.Foreground(Outlook, At(1));
        _w.Wheel(-120, false, At(0.1));
        _w.Wheel(-120, false, At(0.1));
        _w.Wheel(-240, false, At(0.1));
        _w.Tick(At(2));
        var s = _lines.Single(l => l.Kind == LogLine.Scroll);
        Assert.Equal(-4, s.Int("notches"));
    }

    [Fact]
    public void Five_minutes_with_no_input_is_idle_and_input_again_is_back()
    {
        _w.Foreground(Outlook, At(1));
        _w.Tick(At(1));
        var before = _pictures.Count;
        _w.Tick(At(5 * 60));
        Assert.Contains(LogLine.Idle, Kinds);
        _w.Tick(At(5 * 60));
        Assert.Equal(before, _pictures.Count); // none while idle
        _w.Moved(At(1));
        Assert.Equal(LogLine.Back, Kinds.Last());
    }

    [Fact]
    public void At_least_a_picture_a_minute_while_the_owner_is_active()
    {
        _w.Foreground(Outlook, At(1));
        _w.Tick(At(1));
        for (var i = 0; i < 180; i++) { _w.Moved(At(1)); _w.Tick(_t); }
        Assert.InRange(_pictures.Count, 3, 5);
    }

    [Fact]
    public void Nothing_is_recorded_while_watching_is_not_on()
    {
        _w.SetActive(false, At(1));
        _w.Foreground(Outlook, At(1));
        Type("abc");
        _w.Click("left", new PointI(500, 500), At(1));
        _w.Tick(At(70));
        Assert.Empty(_lines);
        Assert.Empty(_pictures);
    }

    [Fact]
    public void Turning_off_writes_the_typing_already_done()
    {
        _w.Foreground(Outlook, At(1));
        Type("ab");
        _w.SetActive(false, At(0.5));
        Assert.Equal(2, _lines.Single(l => l.Kind == LogLine.Typing).Int("keys"));
    }

    [Fact]
    public void Lines_round_trip_as_json()
    {
        var l = new LogLine(new DateTime(2026, 11, 21, 10, 41, 30, 123), LogLine.Click, new JsonObject { ["button"] = "left", ["x"] = 5, ["y"] = 6, ["words"] = "Attach file" });
        var back = LogLine.Parse(l.ToJson())!;
        Assert.Equal(l.At, back.At);
        Assert.Equal("click", back.Kind);
        Assert.Equal("Attach file", back.Get("words"));
    }
}

public class TimelineTests
{
    private static LogLine L(string time, string kind, JsonObject? f = null) =>
        new(DateTime.Parse("2026-11-21T" + time, System.Globalization.CultureInfo.InvariantCulture), kind, f ?? []);

    [Fact]
    public void One_line_per_stretch_with_its_counts()
    {
        var text = Timeline.Build(
        [
            L("09:00:00", "focus", new() { ["app"] = "outlook", ["title"] = "Inbox - Outlook" }),
            L("09:00:10", "click", new() { ["button"] = "left", ["x"] = 1, ["y"] = 1, ["words"] = "Reply" }),
            L("09:00:20", "typing", new() { ["keys"] = 40, ["ms"] = 9000 }),
            L("09:00:40", "shortcut", new() { ["keys"] = "Ctrl+Enter" }),
            L("09:01:00", "click", new() { ["button"] = "left", ["x"] = 1, ["y"] = 1, ["words"] = "Reply" }),
            L("09:05:00", "skipped"),
            L("09:07:00", "focus", new() { ["app"] = "chrome", ["title"] = "Fabrikam" }),
            L("09:08:00", "paused"),
            L("09:18:00", "resumed"),
        ]);
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("## 2026-11-21 (Sat)", lines[0]);
        Assert.Contains("09:00:00", lines[1]);
        Assert.Contains("5m", lines[1]);
        Assert.Contains("outlook — Inbox - Outlook", lines[1]);
        Assert.Contains("clicks 2", lines[1]);
        Assert.Contains("keys 40", lines[1]);
        Assert.Contains("Ctrl+Enter", lines[1]);
        Assert.Contains("\"Reply\"×2", lines[1]);
        Assert.Contains("skipped", lines[2]);
        Assert.DoesNotContain("1Password", text);
        Assert.Contains("chrome — Fabrikam", lines[3]);
        Assert.Contains("paused", lines[4]);
        Assert.Contains("10m", lines[4]);
    }
}

public class TrimRulesTests
{
    private static readonly DateTime Today = new(2026, 11, 30);
    private static RecordingFile Pic(int daysAgo, int minute, long bytes) => new($"p{daysAgo}-{minute}", Today.AddDays(-daysAgo), Today.AddDays(-daysAgo).AddMinutes(minute), bytes, true, false);
    private static RecordingFile Log(int daysAgo, long bytes) => new($"l{daysAgo}", Today.AddDays(-daysAgo), Today.AddDays(-daysAgo), bytes, false, false);
    private static RecordingFile Words(int daysAgo) => new($"t{daysAgo}", Today.AddDays(-daysAgo), Today.AddDays(-daysAgo), 10, false, true);

    [Fact]
    public void Logs_and_pictures_go_after_their_days_transcripts_after_theirs()
    {
        var del = TrimRules.ToDelete([Log(14, 10), Log(13, 10), Pic(20, 1, 10), Words(30), Words(90)], Today, 14, 90, long.MaxValue);
        Assert.Equal(["l14", "p20-1", "t90"], del.Select(f => f.Path).OrderBy(p => p));
    }

    [Fact]
    public void Over_the_disk_limit_the_oldest_pictures_go_first()
    {
        var files = new List<RecordingFile> { Log(3, 100), Pic(3, 5, 400), Pic(2, 1, 400), Pic(1, 1, 400), Log(0, 100) };
        var del = TrimRules.ToDelete(files, Today, 14, 90, 900);
        Assert.Equal(["p3-5", "p2-1"], del.Select(f => f.Path));
    }

    [Fact]
    public void Running_it_twice_changes_nothing_more()
    {
        var files = new List<RecordingFile> { Log(20, 10), Pic(1, 1, 10) };
        var first = TrimRules.ToDelete(files, Today, 14, 90, 1000);
        var left = files.Except(first).ToList();
        Assert.Empty(TrimRules.ToDelete(left, Today, 14, 90, 1000));
    }
}

/// <summary>BL-2.1 — watching, through the engine.</summary>
public class EngineBl21Tests
{
    [Fact]
    public void Learn_start_and_stop_turn_watching_on_and_off_and_the_light_shows_it()
    {
        using var r = new Rig();
        var a = r.Do("learn", "start");
        Assert.Equal("on", r.S(a, "watching"));
        Assert.Equal("learn", r.S(r.Do("status"), "mode"));
        Assert.Equal("Learn — watching", r.Ui.Last!.Text);
        Assert.True(r.Signals.WatchingOn);
        Assert.Equal("off", r.S(r.Do("learn", "stop"), "watching"));
        Assert.False(r.Signals.WatchingOn);
    }

    [Fact]
    public void Watching_stays_on_across_a_restart()
    {
        using var r = new Rig();
        r.Do("learn", "start");
        r.Restart();
        Assert.Equal("on", r.S(r.Do("status"), "watching"));
    }

    [Fact]
    public void A_run_suspends_watching_and_it_is_on_again_after()
    {
        using var r = new Rig();
        r.Do("learn", "start");
        r.Do("begin", "--mode", "action", "--task", "t");
        Assert.Equal("suspended", r.S(r.Do("status"), "watching"));
        Assert.False(r.Signals.WatchingOn);
        r.Do("end", "--result", "done");
        Assert.Equal("on", r.S(r.Do("status"), "watching"));
        Assert.Equal("learn", r.S(r.Do("status"), "mode"));
    }

    [Fact]
    public void The_pause_key_pauses_and_only_the_owner_can_un_pause()
    {
        using var r = new Rig();
        r.Do("learn", "start");
        r.Engine.PauseKey();
        Assert.Equal("paused", r.S(r.Do("status"), "watching"));
        Assert.Equal("Learn — paused", r.Ui.Last!.Text);
        Assert.Contains(r.Recordings.Lines, l => l.Kind == LogLine.Paused);
        var a = r.Do("learn", "start");
        Assert.Equal("refused", a.Status);
        Assert.Equal("owner-only", r.S(a, "reason"));
        r.Do("learn", "stop");
        Assert.Equal("refused", r.Do("learn", "start").Status);
        r.Engine.PauseKey();
        Assert.Contains(r.Recordings.Lines, l => l.Kind == LogLine.Resumed);
        Assert.Equal("ok", r.Do("learn", "start").Status);
    }

    [Fact]
    public void Paused_stays_paused_across_a_restart()
    {
        using var r = new Rig();
        r.Do("learn", "start");
        r.Engine.PauseKey();
        r.Restart();
        Assert.Equal("paused", r.S(r.Do("status"), "watching"));
    }

    [Fact]
    public void Stopped_turns_watching_off_and_nothing_restarts()
    {
        using var r = new Rig();
        r.Do("learn", "start");
        r.Signals.StopNow = true;
        r.Engine.KillSwitch();
        r.Engine.Rearm();
        Assert.Equal("off", r.S(r.Do("status"), "watching"));
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
    }

    [Fact]
    public async Task The_never_record_list_adds_freely_and_removes_only_on_the_owners_yes()
    {
        using var r = new Rig();
        var list = r.Do("learn", "never", "--list").Json["never"]!.AsArray();
        Assert.Contains(list, n => n!.ToString() == "title:bank");
        r.Do("learn", "never", "--add", "app:Signal.exe");
        Assert.Contains("app:signal", r.Store.Settings);

        var no = r.DoAsync("learn", "never", "--remove", "app:signal");
        await Task.Delay(50);
        Assert.Equal("SETTING", r.Ui.Showing!.Label);
        r.Engine.OwnerSaid("no");
        var refused = await no;
        Assert.Equal("refused", refused.Status);
        Assert.Equal("owner-only", r.S(refused, "reason"));
        Assert.Contains("app:signal", r.Store.Settings);

        var yes = r.DoAsync("learn", "never", "--remove", "app:signal");
        await Task.Delay(50);
        r.Engine.OwnerSaid("yes");
        Assert.Equal("ok", (await yes).Status);
        Assert.DoesNotContain("app:signal", r.Store.Settings);
    }

    [Fact]
    public void Forget_deletes_the_stretch_for_good()
    {
        using var r = new Rig();
        r.Recordings.Append(new LogLine(new DateTime(2026, 11, 21, 9, 10, 0), LogLine.Focus, new JsonObject { ["app"] = "a", ["title"] = "t" }));
        r.Recordings.Append(new LogLine(new DateTime(2026, 11, 21, 9, 50, 0), LogLine.Focus, new JsonObject { ["app"] = "b", ["title"] = "u" }));
        var a = r.Do("learn", "forget", "--from", "2026-11-21T09:00", "--to", "2026-11-21T09:30");
        Assert.Equal("ok", a.Status);
        Assert.Equal("1", r.S(a, "lines"));
        Assert.Single(r.Recordings.Lines);
        Assert.Equal("bad-request", r.Do("learn", "forget", "--from", "yesterday", "--to", "now").Status);
    }

    [Fact]
    public void Study_begin_hands_over_the_timeline_and_end_closes_it()
    {
        using var r = new Rig();
        r.Recordings.Append(new LogLine(new DateTime(2026, 11, 21, 9, 0, 0), LogLine.Focus, new JsonObject { ["app"] = "outlook", ["title"] = "Inbox" }));
        r.Recordings.Append(new LogLine(new DateTime(2026, 11, 21, 9, 3, 0), LogLine.Typing, new JsonObject { ["keys"] = 12, ["ms"] = 3000 }));
        var a = r.Do("study", "begin");
        Assert.Equal("ok", a.Status);
        Assert.StartsWith("S-20261121-", r.S(a, "study"));
        Assert.Equal("[\"2026-11-21\"]", a.Json["days"]!.ToJsonString());
        Assert.Equal("40", r.S(a, "picturesLimit"));
        var timeline = File.ReadAllText(r.S(a, "timeline"));
        Assert.Contains("outlook — Inbox", timeline);
        Assert.Contains("keys 12", timeline);
        Assert.Equal("busy", r.Do("begin", "--mode", "action", "--task", "t").Status);
        Assert.Equal("busy", r.Do("study", "begin").Status);
        var end = r.Do("study", "end");
        Assert.Equal("ok", end.Status);
        Assert.Equal("0", r.S(end, "picturesUsed"));
        Assert.False(File.Exists(r.S(a, "timeline")));
    }

    [Fact]
    public void Study_with_no_recordings_answers_ok_with_no_days()
    {
        using var r = new Rig();
        var a = r.Do("study", "begin", "--from", "2026-11-01", "--to", "2026-11-02");
        Assert.Equal("ok", a.Status);
        Assert.Equal("[]", a.Json["days"]!.ToJsonString());
    }

    [Fact]
    public void Study_begin_is_busy_while_a_run_is_open()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        Assert.Equal("busy", r.Do("study", "begin").Status);
    }

    [Fact]
    public void A_full_disk_trims_the_oldest_pictures_then_turns_watching_off_and_says_so()
    {
        using var r = new Rig();
        r.Do("learn", "start");
        r.Recordings.FileList.Add(new RecordingFile("old.jpg", new DateTime(2026, 11, 20), new DateTime(2026, 11, 20, 9, 0, 0), 100_000_000, true, false));
        Assert.True(r.Engine.RecordingFailed(afterTrim: false));
        Assert.Contains(r.Recordings.Deleted, f => f.Path == "old.jpg");
        Assert.False(r.Engine.RecordingFailed(afterTrim: true));
        Assert.Equal("off", r.S(r.Do("status"), "watching"));
        Assert.Equal(LightState.Fault, r.Ui.Last!.State);
        Assert.Equal("Watching is off: disk full", r.Ui.Last.Text);
        r.Do("learn", "start");
        Assert.Equal("Learn — watching", r.Ui.Last!.Text);
    }
}
