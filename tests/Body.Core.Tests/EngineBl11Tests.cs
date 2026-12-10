using Body.Core;

namespace Body.Tests;

/// <summary>BL-1.1 — first look: status, runs, looks and their limit, the run watchdog, stale looks.</summary>
public class EngineBl11Tests
{
    [Fact]
    public void Status_answers_ready_armed_and_both_screens()
    {
        using var r = new Rig();
        var a = r.Do("status");
        Assert.Equal("ok", a.Status);
        Assert.Equal("ready", r.S(a, "mode"));
        Assert.Equal("true", r.S(a, "armed"));
        var screens = a.Json["screens"]!.AsArray();
        Assert.Equal(2, screens.Count);
        Assert.Equal(2560, (int)screens[0]!["width"]!);
        Assert.Equal(150, (int)screens[0]!["scale"]!);
        Assert.True((bool)screens[0]!["main"]!);
        Assert.Equal(100, (int)screens[1]!["scale"]!);
        Assert.Equal("1.0.0", r.S(a, "host"));
        Assert.False(string.IsNullOrEmpty(r.S(a, "notebook")));
    }

    [Fact]
    public void Begin_opens_an_action_run_and_the_light_shows_it()
    {
        using var r = new Rig();
        var a = r.Do("begin", "--mode", "action", "--task", "Tell me what is on my screens");
        Assert.Equal("ok", a.Status);
        Assert.StartsWith("R-20261121-", r.S(a, "run"));
        Assert.Equal("action", r.S(a, "mode"));
        Assert.Equal("80", r.S(a, "looksLimit"));
        Assert.Equal(LightState.Action, r.Ui.Last!.State);
        Assert.Equal("0/80", r.Ui.Last.Counter);
        Assert.Equal("action", r.S(r.Do("status"), "mode"));
    }

    [Fact]
    public void A_second_begin_is_busy()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "one");
        var a = r.Do("begin", "--mode", "action", "--task", "two");
        Assert.Equal("busy", a.Status);
    }

    [Fact]
    public void Look_without_a_run_is_refused_no_run()
    {
        using var r = new Rig();
        var a = r.Do("look");
        Assert.Equal("refused", a.Status);
        Assert.Equal("no-run", r.S(a, "reason"));
    }

    [Fact]
    public void A_window_look_answers_every_field()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        var a = r.Do("look", "window");
        Assert.Equal("ok", a.Status);
        foreach (var key in new[] { "look", "kind", "file", "width", "height", "tokens", "covers", "pointer", "looksUsed", "looksLimit" })
            Assert.True(a.Json.ContainsKey(key), key);
        Assert.Equal("window", r.S(a, "kind"));
        Assert.Equal("notepad", a.Json["covers"]!["app"]!.ToString());
        Assert.Equal(1, (int)a.Json["covers"]!["screen"]!);
        Assert.True(File.Exists(r.S(a, "file")));
        Assert.Equal("1", r.S(a, "looksUsed"));
        // The window is 1600×900 real pixels; the picture keeps its shape within the caps.
        Assert.True((int)a.Json["width"]! <= LookRules.WindowMaxWidth);
        Assert.Equal(LookRules.Tokens((int)a.Json["width"]!, (int)a.Json["height"]!), (int)a.Json["tokens"]!);
        // The pointer (1000,500) is inside the window, so it is named in the look.
        Assert.StartsWith(r.S(a, "look") + ":", r.S(a, "pointer"));
    }

    [Fact]
    public void A_map_look_covers_both_screens()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        var a = r.Do("look", "map");
        Assert.Equal("ok", a.Status);
        Assert.Equal("[1,2]", a.Json["covers"]!["screens"]!.ToJsonString());
        Assert.Equal(new RectI(0, 0, 4480, 1440), r.Desktop.Snaps[^1].Region);
        Assert.True((int)a.Json["tokens"]! <= LookRules.MapMaxTokens);
    }

    [Fact]
    public void A_close_look_is_true_size_around_a_point()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        var w = r.Do("look", "window");
        var a = r.Do("look", "close", "--at", $"{r.S(w, "look")}:10,10");
        Assert.Equal("ok", a.Status);
        Assert.Equal("960", r.S(a, "width"));
        Assert.Equal("720", r.S(a, "height"));
        var snap = r.Desktop.Snaps[^1];
        Assert.Equal(new SizeI(960, 720), snap.Size);
        Assert.Equal(snap.Region.Width, snap.Size.Width);
    }

    [Fact]
    public void Close_at_a_point_outside_its_picture_is_a_bad_request()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        var w = r.Do("look");
        var a = r.Do("look", "close", "--at", $"{r.S(w, "look")}:99999,1");
        Assert.Equal("bad-request", a.Status);
        Assert.Equal("bad-request", r.Do("look", "close", "--at", "L999:1,1").Status);
    }

    [Fact]
    public void The_look_limit_gives_no_picture()
    {
        using var r = new Rig(x => x.Store.Settings = """{ "looksPerRun": 2 }""");
        r.Do("begin", "--mode", "action", "--task", "t");
        Assert.Equal("ok", r.Do("look").Status);
        Assert.Equal("ok", r.Do("look", "map").Status);
        var snaps = r.Desktop.Snaps.Count;
        var a = r.Do("look");
        Assert.Equal("limit-reached", a.Status);
        Assert.Equal(snaps, r.Desktop.Snaps.Count);
        Assert.Equal("2", r.S(a, "looksUsed"));
        Assert.Contains(r.Ui.Notices, n => n.StartsWith("Look limit reached"));
    }

    [Fact]
    public void End_gives_the_light_back_and_deletes_the_looks()
    {
        using var r = new Rig();
        var b = r.Do("begin", "--mode", "action", "--task", "t");
        var look = r.Do("look");
        var file = r.S(look, "file");
        Assert.True(File.Exists(file));
        var a = r.Do("end", "--result", "done");
        Assert.Equal("ok", a.Status);
        Assert.Equal(r.S(b, "run"), r.S(a, "run"));
        Assert.Equal("1", r.S(a, "looksUsed"));
        Assert.False(File.Exists(file));
        Assert.Equal(LightState.Ready, r.Ui.Last!.State);
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
        Assert.Contains(r.Store.Runs, l => l.Contains("\"result\":\"done\""));
    }

    [Fact]
    public void End_without_a_run_is_refused()
    {
        using var r = new Rig();
        Assert.Equal("refused", r.Do("end", "--result", "done").Status);
        Assert.Equal("bad-request", r.Do("end", "--result", "stopped").Status);
    }

    [Fact]
    public void A_run_with_no_command_for_fifteen_minutes_is_interrupted()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        r.Clock.Advance(TimeSpan.FromMinutes(14));
        r.Engine.Tick();
        Assert.Equal("action", r.S(r.Do("status"), "mode"));
        r.Clock.Advance(TimeSpan.FromMinutes(15));
        r.Engine.Tick();
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
        Assert.Equal(LightState.Ready, r.Ui.Last!.State);
        Assert.Contains(r.Store.Runs, l => l.Contains("\"result\":\"interrupted\""));
    }

    [Fact]
    public void Screens_changing_make_earlier_looks_stale()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        var w = r.Do("look");
        r.Desktop.Layout = ScreenLayout.Numbered([(new RectI(0, 0, 2560, 1440), 125, true, @"\\.\DISPLAY1")]);
        r.Engine.ScreensMayHaveChanged();
        var a = r.Do("look", "close", "--at", $"{r.S(w, "look")}:10,10");
        Assert.Equal("stale-look", a.Status);
        var screens = r.Do("status").Json["screens"]!.AsArray();
        Assert.Single(screens);
        Assert.Equal(125, (int)screens[0]!["scale"]!);
    }

    [Fact]
    public void A_moved_window_makes_its_look_stale()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        var w = r.Do("look");
        r.Desktop.MoveWindow(1001, new RectI(500, 200, 1600, 900));
        Assert.Equal("stale-look", r.Do("look", "close", "--at", $"{r.S(w, "look")}:10,10").Status);
    }

    [Fact]
    public void A_host_restart_with_a_run_open_marks_it_interrupted()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        r.Restart();
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
        Assert.Contains(r.Store.Runs, l => l.Contains("\"result\":\"interrupted\""));
        Assert.Contains("eyesNhands restarted.", r.Ui.Notices);
    }

    [Fact]
    public void The_lock_screen_blocks_a_look()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        r.Desktop.Locked = true;
        Assert.Equal("blocked", r.Do("look").Status);
    }

    [Fact]
    public void A_black_picture_is_marked_blank()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        r.Desktop.NextSnapBlank = true;
        var a = r.Do("look");
        Assert.Equal("ok", a.Status);
        Assert.Equal("true", r.S(a, "blank"));
    }

    [Theory]
    [InlineData("frobnicate")]
    [InlineData("begin --mode sideways --task x")]
    [InlineData("begin --mode action")]
    [InlineData("look sideways")]
    [InlineData("status now")]
    public void Misuse_is_a_bad_request_with_a_message(string line)
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        var a = r.Do(line.Split(' '));
        Assert.Equal("bad-request", a.Status);
        Assert.False(string.IsNullOrEmpty(r.S(a, "message")));
    }

    [Fact]
    public void The_log_holds_verbs_and_status_words_never_the_task()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "SECRET-WORDS-HERE");
        r.Do("look");
        Assert.DoesNotContain(r.Log.Lines, l => l.Contains("SECRET-WORDS-HERE"));
        Assert.DoesNotContain(r.Log.Lines, l => l.Contains("Untitled - Notepad"));
        Assert.Contains(r.Log.Lines, l => l.Contains("look ok"));
    }

    [Fact]
    public void The_session_start_hook_hears_the_mode_and_the_open_run()
    {
        using var r = new Rig();
        Assert.Contains("mode ready", r.S(r.Do("hook", "session-start", "s1"), "context"));
        r.Do("begin", "--mode", "action", "--task", "t");
        var ctx = r.S(r.Do("hook", "session-start", "s1"), "context");
        Assert.Contains("mode action", ctx);
        Assert.Contains("R-20261121-001", ctx);
    }
}
