using Body.Core;

namespace Body.Tests;

public class GiveWayRuleTests
{
    private static Signals Running() => new() { RunOpen = true, GiveWayPixels = 30 };

    [Fact]
    public void A_key_click_or_wheel_during_a_run_gives_way_at_once()
    {
        Assert.True(GiveWayRule.OnPress(Running()));
        Assert.False(GiveWayRule.OnPress(new Signals()));
        Assert.False(GiveWayRule.OnPress(new Signals { RunOpen = true, RunPaused = true }));
        Assert.False(GiveWayRule.OnPress(new Signals { RunOpen = true, QuestionShowing = true }));
        Assert.False(GiveWayRule.OnPress(new Signals { RunOpen = true, Stopped = true }));
    }

    [Fact]
    public void A_nudge_does_not_but_a_move_of_more_than_the_setting_does()
    {
        var s = Running();
        var r = new GiveWayRule();
        Assert.False(r.OnMove(s, 500, 500, 0));
        Assert.False(r.OnMove(s, 510, 505, 20));
        Assert.False(r.OnMove(s, 520, 510, 40));
        Assert.True(r.OnMove(s, 532, 515, 60));
    }

    [Fact]
    public void Separate_small_bumps_never_add_up()
    {
        var s = Running();
        var r = new GiveWayRule();
        var x = 500;
        for (var t = 0; t < 10_000; t += 1000)
        {
            Assert.False(r.OnMove(s, x, 500, t));
            x += 20; // 20 px each time, a second apart: each a new burst
            Assert.False(r.OnMove(s, x, 500, t + 10));
        }
    }

    [Fact]
    public void Outside_a_run_moving_the_mouse_is_nothing()
    {
        var r = new GiveWayRule();
        Assert.False(r.OnMove(new Signals { GiveWayPixels = 30 }, 0, 0, 0));
        Assert.False(r.OnMove(new Signals { GiveWayPixels = 30 }, 900, 900, 10));
    }
}

public class FindRulesTests
{
    private static TextLine Line(int x, int y, string text)
    {
        var r = new FakeReader();
        r.Add(x, y, text);
        return r.Lines[0];
    }

    [Fact]
    public void Save_finds_save_and_save_as_top_to_bottom()
    {
        var m = FindRules.Match([Line(100, 92, "Save as"), Line(100, 64, "Save"), Line(100, 120, "Close")], "Save");
        Assert.Equal(["Save", "Save as"], m.Select(x => x.Text));
        Assert.Equal(new PointI(120, 72), m[0].Center);
    }

    [Fact]
    public void A_code_the_text_reader_split_where_it_dropped_a_hyphen_is_still_found()
    {
        // C-8: at 9 point and 100 % the reader gives "INV-20431" back as two words.
        var m = FindRules.Match([Line(0, 0, "Paid INV 20431 Bluebell")], "INV-20431");
        Assert.Single(m);
        Assert.Equal("Paid INV 20431 Bluebell", m[0].Text);
        Assert.Single(FindRules.Match([Line(0, 0, "Page Layout")], "PageLayout"));
        Assert.Empty(FindRules.Match([Line(0, 0, "INV 20432")], "INV-20431"));
        Assert.Empty(FindRules.Match([Line(0, 0, "INV 204")], "INV-20431"));
    }

    [Fact]
    public void An_amount_read_with_letters_for_its_digits_is_still_found()
    {
        // C-8: "£1,245.00" comes back as "El,245.DO" at 100 % and "f1,245.OO" at 150 %.
        Assert.Single(FindRules.Match([Line(0, 0, "Bluebell El,245.DO Paid")], "£1,245.00"));
        Assert.Single(FindRules.Match([Line(0, 0, "Bluebell f1,245.OO Paid")], "£1,245.00"));
        Assert.Empty(FindRules.Match([Line(0, 0, "Bluebell El,246.DO Paid")], "£1,245.00"));
        // Words without digits are never read as numbers.
        Assert.Empty(FindRules.Match([Line(0, 0, "Old Logistics")], "01d"));
    }

    [Fact]
    public void Case_and_punctuation_do_not_matter_and_phrases_match_in_order()
    {
        var m = FindRules.Match([Line(0, 0, "File  Edit  View"), Line(0, 40, "Save changes?")], "save CHANGES");
        Assert.Single(m);
        Assert.Equal("Save changes?", m[0].Text);
        Assert.Empty(FindRules.Match([Line(0, 0, "changes save")], "save changes"));
    }

    [Fact]
    public void Whole_words_first_then_inside_words()
    {
        Assert.Equal(["Saved"], FindRules.Match([Line(0, 0, "Saved")], "save").Select(x => x.Text));
        Assert.Equal(["Save"], FindRules.Match([Line(0, 0, "Saved"), Line(0, 30, "Save")], "save").Select(x => x.Text));
    }

    [Fact]
    public void Nothing_to_find_finds_nothing() => Assert.Empty(FindRules.Match([Line(0, 0, "a")], " ?! "));
}

/// <summary>BL-1.3 — it gives way, aims at words, and asks when stuck.</summary>
public class EngineBl13Tests
{
    private static (Rig Rig, string Look) RunWithLook()
    {
        var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        return (r, r.S(r.Do("look"), "look"));
    }

    private static void OwnerTouches(Rig r)
    {
        r.Signals.GiveWayNow = true; // the listener sets this inside its hook
        r.Engine.GiveWay();
    }

    [Fact]
    public void Touching_the_mouse_mid_move_gives_way_the_hands_let_go_and_the_run_pauses()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        r.Desktop.PointerAt = new PointI(3000, 1300);
        r.Hands.AfterEvent = n => { if (n == 4) OwnerTouches(r); };
        var a = r.Do("click", $"{look}:10,10");
        Assert.Equal("gave-way", a.Status);
        Assert.Equal(4, r.Hands.Events.Count);
        Assert.Empty(r.Hands.ButtonsDown);
        var s = r.Do("status");
        Assert.Equal("true", r.S(s, "paused"));
        Assert.Equal(LightState.GaveWay, r.Ui.Last!.State);
        Assert.Equal("Paused — you have the mouse", r.Ui.Last.Text);
        Assert.Contains("Paused — you have the mouse. Ctrl+Alt+Y to carry on, Ctrl+Alt+N to end.", r.Ui.Notices);
        Assert.Equal("gave-way", r.Do("type", "x").Status);
    }

    [Fact]
    public async Task Carrying_on_resumes_and_every_earlier_look_is_stale()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        OwnerTouches(r);
        var wait = r.DoAsync("wait");
        await Task.Delay(50);
        Assert.False(wait.IsCompleted);
        r.Engine.OwnerSaid("yes");
        var a = await wait;
        Assert.Equal("ok", a.Status);
        Assert.Equal("true", r.S(a, "resumed"));
        Assert.Equal("false", r.S(r.Do("status"), "paused"));
        Assert.Equal("stale-look", r.Do("click", $"{look}:10,10").Status);
        var fresh = r.S(r.Do("look"), "look");
        Assert.Equal("ok", r.Do("click", $"{fresh}:10,10").Status);
    }

    [Fact]
    public async Task Ctrl_alt_n_ends_the_run()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        OwnerTouches(r);
        var wait = r.DoAsync("wait");
        r.Engine.OwnerSaid("no");
        var a = await wait;
        Assert.Equal("false", r.S(a, "resumed"));
        Assert.Equal("owner", r.S(a, "ended"));
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
        Assert.Contains(r.Store.Runs, l => l.Contains("\"result\":\"parked\"") && l.Contains("\"gaveWay\":1"));
    }

    [Fact]
    public void Waiting_too_long_is_no_answer_and_the_run_stays_paused()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        OwnerTouches(r);
        Assert.Equal("no-answer", r.Do("wait", "--wait", "1").Status);
        Assert.Equal("true", r.S(r.Do("status"), "paused"));
    }

    [Fact]
    public async Task Confirm_shows_the_question_and_only_the_owner_answers()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        var pending = r.DoAsync("confirm", "--kind", "send", "--step", "Send this reply to Sam about the delivery date");
        await Task.Delay(50);
        Assert.False(pending.IsCompleted);
        var q = r.Ui.Showing!;
        Assert.Equal("eyesNhands asks", q.Title);
        Assert.Equal("SEND", q.Label);
        Assert.Equal("Send this reply to Sam about the delivery date?", q.Words);
        Assert.Equal(LightState.Waiting, r.Ui.Last!.State);
        Assert.True(r.Signals.QuestionShowing);
        r.Engine.OwnerSaid("yes");
        var a = await pending;
        Assert.Equal("yes", r.S(a, "answer"));
        Assert.Equal("owner", r.S(a, "by"));
        Assert.Null(r.Ui.Showing);
        Assert.False(r.Signals.QuestionShowing);
    }

    [Fact]
    public async Task A_pay_step_shows_PAY()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        var pending = r.DoAsync("confirm", "--kind", "pay", "--step", "Buy the test item for £1");
        await Task.Delay(50);
        Assert.Equal("PAY", r.Ui.Showing!.Label);
        Assert.True(r.Ui.Showing.Pay);
        r.Engine.OwnerSaid("no");
        Assert.Equal("no", r.S(await pending, "answer"));
    }

    [Fact]
    public async Task Silence_is_never_a_yes_and_the_same_call_waits_on_the_same_question()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        var first = r.Do("confirm", "--kind", "delete", "--step", "Delete old.txt", "--wait", "1");
        Assert.Equal("no-answer", first.Status);
        Assert.NotNull(r.Ui.Showing);
        var again = r.DoAsync("confirm", "--kind", "delete", "--step", "Delete old.txt");
        await Task.Delay(50);
        Assert.Single(r.Ui.Questions);
        r.Engine.OwnerSaid("yes");
        Assert.Equal("yes", r.S(await again, "answer"));
        r.Do("end", "--result", "done");
        Assert.Contains(r.Store.Runs, l => l.Contains("\"kind\":\"delete\"") && l.Contains("\"answer\":\"yes\"") && l.Contains("\"by\":\"owner\""));
    }

    [Fact]
    public async Task Esc_three_times_while_a_question_shows_is_stopped_and_not_an_answer()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        var pending = r.DoAsync("confirm", "--kind", "send", "--step", "Send it");
        await Task.Delay(50);
        r.Signals.StopNow = true;
        r.Engine.KillSwitch();
        Assert.Equal("stopped", (await pending).Status);
        Assert.Null(r.Ui.Showing);
        Assert.Contains(r.Store.Runs, l => l.Contains("\"kind\":\"send\"") && l.Contains("\"answer\":null"));
    }

    [Fact]
    public void Confirm_needs_a_run_and_a_known_kind()
    {
        using var r = new Rig();
        Assert.Equal("refused", r.Do("confirm", "--kind", "send", "--step", "x").Status);
        r.Do("begin", "--mode", "action", "--task", "t");
        Assert.Equal("bad-request", r.Do("confirm", "--kind", "buy", "--step", "x").Status);
        Assert.Equal("bad-request", r.Do("confirm", "--kind", "pay").Status);
    }

    [Fact]
    public void Notify_shows_a_notice_and_waiting_lasts_until_the_next_command()
    {
        using var r = new Rig();
        Assert.Equal("ok", r.Do("notify", "Waiting for you — see Claude Code", "--waiting").Status);
        Assert.Contains("Waiting for you — see Claude Code", r.Ui.Notices);
        Assert.Equal(LightState.Waiting, r.Ui.Last!.State);
        Assert.Equal("Waiting for you", r.Ui.Last.Text);
        r.Do("begin", "--mode", "action", "--task", "t");
        Assert.Equal(LightState.Action, r.Ui.Last!.State);
    }

    [Fact]
    public void Find_gives_the_point_of_each_match_in_the_look_and_is_not_a_look()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        r.Reader.Add(500, 250, "Save");
        r.Reader.Add(500, 280, "Save as");
        var a = r.Do("find", "Save");
        Assert.Equal("ok", a.Status);
        var matches = a.Json["matches"]!.AsArray();
        Assert.Equal(2, matches.Count);
        Assert.Equal("Save", matches[0]!["text"]!.ToString());
        Assert.StartsWith(look + ":", matches[0]!["point"]!.ToString());
        Assert.Equal(1, (int)r.Do("status").Json["run"]!["looksUsed"]!);
        // The point really is on the word.
        Assert.Equal("ok", r.Do("move", matches[0]!["point"]!.ToString()).Status);
        Assert.InRange(r.Desktop.PointerAt.X, 500, 540);
        Assert.InRange(r.Desktop.PointerAt.Y, 250, 266);
    }

    [Fact]
    public void Find_with_no_match_is_not_found()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        r.Reader.Add(500, 250, "Open");
        Assert.Equal("not-found", r.Do("find", "Save").Status);
    }

    [Fact]
    public void Find_in_a_look_whose_window_moved_is_stale()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        r.Desktop.MoveWindow(1001, new RectI(0, 0, 800, 600));
        Assert.Equal("stale-look", r.Do("find", "Save", "--in", look).Status);
    }

    [Fact]
    public void Find_needs_a_look_first()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        Assert.Equal("bad-request", r.Do("find", "Save").Status);
    }
}
