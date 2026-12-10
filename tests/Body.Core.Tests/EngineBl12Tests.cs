using Body.Core;

namespace Body.Tests;

/// <summary>BL-1.2 — hands with a kill switch: the hands verbs, Stopped, re-arm, the freeze, the listener check.</summary>
public class EngineBl12Tests
{
    private static (Rig Rig, string Look) RunWithLook(Action<Rig>? before = null)
    {
        var r = new Rig(before);
        r.Do("begin", "--mode", "action", "--task", "write a poem");
        var look = r.Do("look");
        return (r, r.S(look, "look"));
    }

    [Fact]
    public void A_click_glides_there_rests_then_presses_and_lets_go()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        r.Desktop.PointerAt = new PointI(3000, 1300);
        var a = r.Do("click", $"{look}:100,100");
        Assert.Equal("ok", a.Status);
        Assert.True(r.Hands.Moves.Count >= GlidePlan.MinSteps, "the pointer must travel in many steps");
        var target = r.Hands.Moves[^1];
        Assert.Equal(target, r.Desktop.PointerAt);
        var downAt = r.Hands.Events.IndexOf("Left down");
        Assert.True(downAt > 0 && r.Hands.Events.Take(downAt).All(e => e.StartsWith("move")), "every move comes before the press");
        Assert.Equal("Left up", r.Hands.Events[^1]);
        Assert.Empty(r.Hands.ButtonsDown);
        Assert.True(r.Hands.RingShows >= 1);
        Assert.False(r.Hands.RingShown);
        Assert.True(File.Exists(r.S(a, "peek")));
        Assert.Equal("Untitled - Notepad", r.S(a, "window"));
        Assert.StartsWith(look + ":", r.S(a, "pointer"));
    }

    [Fact]
    public void The_point_lands_where_the_look_says()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        var la = r.Do("look");
        var look = r.S(la, "look");
        int w = (int)la.Json["width"]!, h = (int)la.Json["height"]!;
        // The 1600×900 Notepad at (400,200), shrunk to w×h: the middle of the picture is the middle of the window.
        r.Do("move", $"{look}:{w / 2},{h / 2}");
        var p = r.Desktop.PointerAt;
        Assert.InRange(p.X, 400 + 800 - 2, 400 + 800 + 2);
        Assert.InRange(p.Y, 200 + 450 - 2, 200 + 450 + 2);
    }

    [Fact]
    public void Move_is_a_hover_that_presses_nothing()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        Assert.Equal("ok", r.Do("move", $"{look}:50,50").Status);
        Assert.All(r.Hands.Events, e => Assert.StartsWith("move", e));
        Assert.Equal(r.Hands.Moves[^1], r.Desktop.PointerAt);
    }

    [Fact]
    public void Right_double_and_with_ctrl()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        Assert.Equal("ok", r.Do("click", $"{look}:10,10", "--button", "right", "--times", "2", "--with", "ctrl").Status);
        var presses = r.Hands.Events.Where(e => !e.StartsWith("move")).ToList();
        Assert.Equal(["key A2 down", "Right down", "Right up", "Right down", "Right up", "key A2 up"], presses);
    }

    [Fact]
    public void A_drag_presses_at_the_first_point_and_lets_go_at_the_second()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        r.Do("drag", $"{look}:10,10", $"{look}:600,400");
        var down = r.Hands.Events.IndexOf("Left down");
        var up = r.Hands.Events.IndexOf("Left up");
        Assert.True(down > 0 && up > down);
        Assert.True(r.Hands.Events.Skip(down).Take(up - down).Count(e => e.StartsWith("move")) >= GlidePlan.MinSteps);
    }

    [Fact]
    public void A_drag_through_many_points_holds_the_button_and_passes_through_each_in_order()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        string[] points = [$"{look}:100,100", $"{look}:300,120", $"{look}:320,300", $"{look}:120,280"];
        // Where each point is on the screen: a move lands exactly there.
        var screen = points.Select(p => { r.Do("move", p); return r.Desktop.PointerAt; }).ToList();
        r.Hands.Events.Clear();
        r.Hands.Moves.Clear();

        Assert.Equal("ok", r.Do(["drag", .. points]).Status);
        var down = r.Hands.Events.IndexOf("Left down");
        var up = r.Hands.Events.IndexOf("Left up");
        Assert.True(down > 0 && up > down);
        Assert.Equal(1, r.Hands.Events.Count(e => e == "Left down"));
        Assert.Equal($"move {screen[0]}", r.Hands.Events[down - 1]);
        // While held, the pointer reaches every point, in order, and ends on the last.
        var held = r.Hands.Events.Skip(down + 1).Take(up - down - 1).Select(e => e[5..]).ToList();
        var at = 0;
        foreach (var p in screen.Skip(1)) { at = held.IndexOf(p.ToString(), at); Assert.True(at >= 0, $"the path never reached {p}"); }
        Assert.Equal(screen[^1].ToString(), held[^1]);
        Assert.Empty(r.Hands.ButtonsDown);
    }

    [Fact]
    public void A_traced_path_runs_straight_between_its_points_in_small_steps()
    {
        PointI[] points = [new(100, 100), new(400, 100), new(400, 340), new(100, 100)];
        foreach (var pace in new[] { Pace.Watch, Pace.Normal, Pace.Fast })
        {
            var steps = PathPlan.Plan(points, pace);
            var prev = points[0];
            var leg = 1;
            foreach (var s in steps)
            {
                var here = new PointI(s.X, s.Y);
                Assert.True(prev.DistanceTo(here) <= PathPlan.StepPx(pace) + 1.5, $"a step of {prev.DistanceTo(here):0.0} px");
                // Each step lies on the straight line of its leg (within rounding).
                var (a, b) = (points[leg - 1], points[leg]);
                var cross = Math.Abs((b.X - a.X) * (here.Y - a.Y) - (b.Y - a.Y) * (here.X - a.X)) / a.DistanceTo(b);
                Assert.True(cross <= 1.0, $"{here} is {cross:0.0} px off the line {a}–{b}");
                if (here == points[leg] && leg < points.Length - 1) leg++;
                prev = here;
            }
            Assert.Equal(points[^1], new PointI(steps[^1].X, steps[^1].Y));
        }
    }

    [Fact]
    public void A_drag_needs_two_points_and_takes_no_more_than_the_limit_and_one_stale_point_sends_nothing()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        Assert.Equal("bad-request", r.Do("drag", $"{look}:10,10").Status);
        Assert.Equal("bad-request", r.Do(["drag", .. Enumerable.Range(0, PathPlan.MaxPoints + 1).Select(i => $"{look}:{10 + i % 300},20")]).Status);
        r.Desktop.MoveWindow(1001, new RectI(420, 200, 1600, 900));
        Assert.Equal("stale-look", r.Do("drag", $"{look}:10,10", $"{look}:50,50", $"{look}:90,10").Status);
        Assert.Empty(r.Hands.Events);
    }

    [Theory]
    [InlineData("down", "wheel v -120")]
    [InlineData("up", "wheel v 120")]
    [InlineData("right", "wheel h 120")]
    public void Scroll_glides_there_then_turns_the_wheel(string direction, string notch)
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        r.Do("scroll", $"{look}:300,300", direction, "--notches", "4");
        Assert.Equal(4, r.Hands.Events.Count(e => e == notch));
        Assert.StartsWith("move", r.Hands.Events[0]);
    }

    [Fact]
    public void Type_goes_key_by_key()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        Assert.Equal("ok", r.Do("type", "Hi").Status);
        Assert.Equal(["key A0 down", "key 48 down", "key 48 up", "key A0 up", "key 49 down", "key 49 up"], r.Hands.Events);
    }

    [Fact]
    public void Type_stops_when_the_window_in_front_changes()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        r.Hands.AfterEvent = n => { if (n == 6) r.Desktop.ForegroundId = 1002; };
        var a = r.Do("type", "hello");
        Assert.Equal("focus-changed", a.Status);
        Assert.Equal("3", r.S(a, "typed"));
        Assert.Empty(r.Hands.KeysDown);
    }

    [Fact]
    public void Press_holds_the_modifiers_around_the_key()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        r.Do("press", "ctrl+s");
        Assert.Equal(["key A2 down", "key 53 down", "key 53 up", "key A2 up"], r.Hands.Events);
        Assert.Equal("bad-request", r.Do("press", "ctrl+banana").Status);
    }

    [Fact]
    public void A_key_that_closes_its_window_names_that_window_not_the_one_that_came_forward()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        // Alt+F4 closes Notepad; Explorer comes forward before the answer is made.
        r.Hands.AfterEvent = n => { if (n == 2) r.Desktop.ForegroundId = 1002; };
        var a = r.Do("press", "alt+f4");
        Assert.Equal("ok", a.Status);
        Assert.Equal("Untitled - Notepad", r.S(a, "window"));
    }

    [Fact]
    public void A_point_in_a_look_whose_window_moved_is_stale_and_clicks_nothing()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        r.Desktop.MoveWindow(1001, new RectI(420, 200, 1600, 900));
        Assert.Equal("stale-look", r.Do("click", $"{look}:10,10").Status);
        Assert.Empty(r.Hands.Events);
    }

    [Fact]
    public void A_point_outside_its_picture_or_a_missing_look_is_a_bad_request_and_clicks_nothing()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        Assert.Equal("bad-request", r.Do("click", $"{look}:5000,10").Status);
        Assert.Equal("bad-request", r.Do("click", "L999:1,1").Status);
        Assert.Equal("bad-request", r.Do("click", "1,1").Status);
        Assert.Empty(r.Hands.Events);
    }

    [Fact]
    public void The_hands_work_only_inside_a_run()
    {
        using var r = new Rig();
        var a = r.Do("click", "L1:1,1");
        Assert.Equal("refused", a.Status);
        Assert.Equal("no-run", r.S(a, "reason"));
        Assert.Empty(r.Hands.Events);
    }

    [Theory]
    [InlineData(Names.Watch, 1000)]
    [InlineData(Names.Fast, 150)]
    public void The_speed_sets_the_pace(string speed, int acrossMs)
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        r.Desktop.PointerAt = new PointI(0, 700);
        r.Desktop.MoveWindow(1001, new RectI(0, 0, 2560, 1400));
        look = r.S(r.Do("look"), "look");
        var before = r.Clock.Slept;
        var a = r.Do("move", $"{look}:1000,260", "--speed", speed);
        Assert.True(a.IsOk, a.ToLine());
        var took = r.Clock.Slept - before;
        Assert.InRange(took, acrossMs * 0.5, acrossMs * 1.6);
    }

    // ───────────── the kill switch ─────────────

    private static void PressEscThreeTimes(Rig r)
    {
        r.Signals.StopNow = true; // the listener sets this inside its hook
        r.Engine.KillSwitch();
    }

    [Fact]
    public void Esc_three_times_mid_move_stops_before_the_next_event_and_lets_go()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        r.Desktop.PointerAt = new PointI(3000, 1300);
        var eventsAtStop = 0;
        r.Hands.AfterEvent = n => { if (n == 5) { PressEscThreeTimes(r); eventsAtStop = n; } };
        var a = r.Do("click", $"{look}:10,10");
        Assert.Equal("stopped", a.Status);
        Assert.Equal(eventsAtStop, r.Hands.Events.Count);
        Assert.DoesNotContain("Left down", r.Hands.Events);
        Assert.True(r.Hands.Releases >= 1);
        Assert.Empty(r.Hands.KeysDown);
        Assert.Empty(r.Hands.ButtonsDown);
    }

    [Fact]
    public void Stopped_refuses_every_verb_but_status_and_shows_on_the_light()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        PressEscThreeTimes(r);
        foreach (var call in new[] { new[] { "look" }, ["click", $"{look}:1,1"], ["type", "x"], ["begin", "--mode", "action", "--task", "t"], ["end", "--result", "done"], ["learn", "start"], ["notify", "hi"] })
            Assert.Equal("stopped", r.Do(call).Status);
        var s = r.Do("status");
        Assert.Equal("ok", s.Status);
        Assert.Equal("stopped", r.S(s, "mode"));
        Assert.Equal("false", r.S(s, "armed"));
        Assert.Equal(LightState.Stopped, r.Ui.Last!.State);
        Assert.Equal("STOPPED — Ctrl+Alt+R to re-arm", r.Ui.Last.Text);
        Assert.Contains(r.Store.Runs, l => l.Contains("\"result\":\"stopped\""));
        Assert.Contains("Stopped. Nothing will act until you re-arm: Ctrl+Alt+R.", r.Ui.Notices);
    }

    [Fact]
    public void Stopped_is_saved_and_survives_a_restart_of_the_host()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        PressEscThreeTimes(r);
        r.Restart();
        Assert.Equal("stopped", r.S(r.Do("status"), "mode"));
        Assert.True(r.Signals.Stopped);
        Assert.Equal("stopped", r.Do("look").Status);
    }

    [Fact]
    public void Claude_cannot_re_arm_through_the_body()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        PressEscThreeTimes(r);
        foreach (var verb in new[] { "rearm", "re-arm", "arm" })
        {
            var a = r.Do(verb);
            Assert.Equal("refused", a.Status);
            Assert.Equal("owner-only", r.S(a, "reason"));
        }
        Assert.Equal("stopped", r.S(r.Do("status"), "mode"));
    }

    [Fact]
    public void The_owners_re_arm_brings_back_ready_and_nothing_restarts()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        PressEscThreeTimes(r);
        Assert.True(r.Engine.Rearm());
        var s = r.Do("status");
        Assert.Equal("ready", r.S(s, "mode"));
        Assert.Equal("true", r.S(s, "armed"));
        Assert.Equal("null", s.Json["run"]?.ToJsonString() ?? "null");
        Assert.Equal(LightState.Ready, r.Ui.Last!.State);
        Assert.Contains("Ready. Nothing restarts by itself.", r.Ui.Notices);
        Assert.False(r.Signals.StopNow);
        Assert.False(r.Signals.Stopped);
    }

    [Fact]
    public void A_re_arm_makes_earlier_looks_stale()
    {
        using var r = new Rig();
        r.Do("begin", "--mode", "action", "--task", "t");
        var look = r.S(r.Do("look"), "look");
        r.Signals.StopNow = true;
        r.Engine.KillSwitch();
        r.Engine.Rearm();
        r.Do("begin", "--mode", "action", "--task", "t2");
        // A new run starts a new book of looks; and any look from before the re-arm is gone or stale.
        Assert.Equal("bad-request", r.Do("click", $"{look}:1,1").Status);
    }

    [Fact]
    public void The_freeze_holds_the_session_that_had_control_and_lets_others_carry_on()
    {
        using var r = new Rig();
        Assert.Equal("false", r.S(r.Do("hook", "pretool", "s1", "body"), "freeze"));
        r.Do("begin", "--mode", "action", "--task", "t");
        r.Do("hook", "pretool", "s1", "body");
        PressEscThreeTimes(r);
        Assert.Equal("true", r.S(r.Do("hook", "pretool", "s1", "other"), "freeze"));
        Assert.Equal("false", r.S(r.Do("hook", "pretool", "s2", "other"), "freeze"));
        Assert.Contains("s1", r.Store.Public!.ControllingSessions);
        Assert.True(r.Store.Public.Stopped);
        r.Engine.Rearm();
        Assert.Equal("false", r.S(r.Do("hook", "pretool", "s1", "other"), "freeze"));
    }

    [Fact]
    public void The_session_that_began_the_run_has_control()
    {
        using var r = new Rig();
        r.Do("hook", "pretool", "s9", "body");
        r.Do("begin", "--mode", "action", "--task", "t");
        Assert.Contains("s9", r.Store.Public!.ControllingSessions);
    }

    // ───────────── the listener check (D-31, E8) ─────────────

    [Fact]
    public void An_event_the_listener_did_not_hear_stops_the_hands_and_a_failed_restore_means_stopped()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        r.Hands.Hear = false;
        r.Listener.RestoreAnswer = false;
        var a = r.Do("click", $"{look}:10,10");
        Assert.Equal("stopped", a.Status);
        Assert.Equal(1, r.Listener.Restores);
        var s = r.Do("status");
        Assert.Equal("stopped", r.S(s, "mode"));
        Assert.Equal(StopReasons.CannotHearKeyboard, r.S(s, "stoppedBy"));
        Assert.Contains("Cannot hear the keyboard", r.Ui.Last!.FullText);
    }

    [Fact]
    public void A_restored_listener_stops_the_action_but_not_the_body()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        r.Hands.Hear = false;
        var a = r.Do("click", $"{look}:10,10");
        Assert.Equal("stale-look", a.Status);
        Assert.Equal(1, r.Listener.Restores);
        Assert.Equal("action", r.S(r.Do("status"), "mode"));
    }

    [Fact]
    public void A_run_cannot_begin_when_the_listener_cannot_hear()
    {
        using var r = new Rig();
        r.Listener.ProbeAnswer = false;
        r.Listener.RestoreAnswer = false;
        Assert.Equal("stopped", r.Do("begin", "--mode", "action", "--task", "t").Status);
        Assert.Equal("stopped", r.S(r.Do("status"), "mode"));
    }

    [Fact]
    public void The_minute_check_restores_once_then_stops_if_it_still_misses_input()
    {
        using var r = new Rig();
        r.Engine.MinuteCheck(10_000, 10_000, false);  // first reading
        r.Engine.MinuteCheck(70_000, 10_000, false);  // Windows saw input, the listener did not
        Assert.Equal(1, r.Listener.Restores);
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
        r.Engine.MinuteCheck(130_000, 10_000, false); // still deaf
        Assert.Equal("stopped", r.S(r.Do("status"), "mode"));
    }

    [Fact]
    public void Unlocking_the_pc_is_one_burst_and_never_stops_it()
    {
        using var r = new Rig();
        r.Engine.MinuteCheck(10_000, 10_000, false);
        r.Engine.MinuteCheck(70_000, 10_000, false);  // the password typed on Windows' secure screen
        r.Engine.MinuteCheck(70_000, 10_000, false);  // then nothing more
        r.Engine.MinuteCheck(150_000, 149_000, false); // the owner works: the listener hears it
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
    }

    [Fact]
    public void While_locked_the_minute_check_never_stops_it()
    {
        using var r = new Rig();
        r.Engine.MinuteCheck(10_000, 10_000, true);
        r.Engine.MinuteCheck(70_000, 10_000, true);
        r.Engine.MinuteCheck(130_000, 10_000, true);
        Assert.Equal(0, r.Listener.Restores);
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
    }

    [Fact]
    public void The_lock_screen_blocks_the_hands()
    {
        var (r, look) = RunWithLook();
        using var _ = r;
        r.Desktop.Locked = true;
        Assert.Equal("blocked", r.Do("click", $"{look}:10,10").Status);
        Assert.Empty(r.Hands.Events);
    }

    [Fact]
    public void The_log_never_holds_what_was_typed()
    {
        var (r, _) = RunWithLook();
        using var __ = r;
        r.Do("type", "secretpassphrase");
        Assert.DoesNotContain(r.Log.Lines, l => l.Contains("secretpassphrase"));
    }
}
