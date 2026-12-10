using Body.Core;

namespace Body.Tests;

public class EscCounterTests
{
    [Fact]
    public void Three_presses_within_a_second_and_a_half_stop()
    {
        var c = new EscCounter();
        Assert.False(c.OnEsc(true, 1000)); c.OnEsc(false, 1050);
        Assert.False(c.OnEsc(true, 1400)); c.OnEsc(false, 1450);
        Assert.True(c.OnEsc(true, 2400));
    }

    [Fact]
    public void Three_slow_presses_do_not()
    {
        var c = new EscCounter();
        c.OnEsc(true, 0); c.OnEsc(false, 50);
        c.OnEsc(true, 800); c.OnEsc(false, 850);
        Assert.False(c.OnEsc(true, 1600));
    }

    [Fact]
    public void A_held_key_repeating_is_one_press()
    {
        var c = new EscCounter();
        Assert.False(c.OnEsc(true, 0));
        Assert.False(c.OnEsc(true, 30));
        Assert.False(c.OnEsc(true, 60));
        Assert.False(c.OnEsc(true, 90));
    }

    [Fact]
    public void The_window_slides_so_any_three_in_time_count()
    {
        var c = new EscCounter();
        c.OnEsc(true, 0); c.OnEsc(false, 10);
        c.OnEsc(true, 2000); c.OnEsc(false, 2010);
        c.OnEsc(true, 2500); c.OnEsc(false, 2510);
        Assert.True(c.OnEsc(true, 3000));
    }

    [Fact]
    public void It_fires_once_then_starts_counting_again()
    {
        var c = new EscCounter();
        c.OnEsc(true, 0); c.OnEsc(false, 1);
        c.OnEsc(true, 100); c.OnEsc(false, 101);
        Assert.True(c.OnEsc(true, 200)); c.OnEsc(false, 201);
        Assert.False(c.OnEsc(true, 300));
    }
}

public class InputOriginTests
{
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    public void Only_unmarked_input_is_the_owners(bool injected, bool lowIl, bool real) => Assert.Equal(real, InputOrigin.IsReal(injected, lowIl));

    [Fact]
    public void The_hands_tag_carries_a_sequence_number()
    {
        var tag = InputOrigin.Tag(4321);
        Assert.True(InputOrigin.IsOurs(tag));
        Assert.Equal(4321, InputOrigin.SeqOf(tag));
        Assert.False(InputOrigin.IsOurs(0));
        Assert.False(InputOrigin.IsOurs(0x1234_0000));
    }
}

public class GlidePlanTests
{
    public static TheoryData<string> Speeds => new() { Names.Watch, Names.Normal, Names.Fast };

    private static readonly (PointI From, PointI To)[] Trips =
    [
        (new(10, 10), new(2500, 1400)),      // across the 2560-wide screen
        (new(2500, 700), new(4400, 1000)),   // onto the second screen
        (new(500, 500), new(503, 501)),      // a tiny nudge
        (new(1000, 300), new(1000, 1300)),   // straight down
        (new(4400, 900), new(100, 100)),     // all the way back
    ];

    [Theory]
    [MemberData(nameof(Speeds))]
    public void Every_path_is_many_small_steps_that_end_on_the_target(string speed)
    {
        var pace = Pace.Of(speed);
        foreach (var (from, to) in Trips)
        {
            for (var seed = 0; seed < 20; seed++)
            {
                var steps = GlidePlan.Plan(from, to, pace, new Random(seed));
                Assert.Equal(new GlideStep(to.X, to.Y, steps[^1].DelayMs), steps[^1]);
                Assert.True(GlidePlan.LongestStep(from, steps) <= pace.MaxStepPx, $"{speed} {from}->{to}: a step of {GlidePlan.LongestStep(from, steps):0} px");
                if (from.DistanceTo(to) > 50) Assert.True(steps.Count >= GlidePlan.MinSteps, $"{speed}: only {steps.Count} steps");
            }
        }
    }

    [Theory]
    [InlineData(Names.Watch, 1000)]
    [InlineData(Names.Normal, 330)]
    [InlineData(Names.Fast, 150)]
    public void A_move_across_the_screen_takes_about_the_paces_time(string speed, int ms)
    {
        var steps = GlidePlan.Plan(new PointI(0, 700), new PointI(2560, 700), Pace.Of(speed), new Random(1));
        var total = steps.Sum(s => s.DelayMs);
        Assert.InRange(total, ms * 0.7, ms * 1.4);
    }

    [Fact]
    public void It_slows_near_the_target()
    {
        var from = new PointI(0, 0);
        var steps = GlidePlan.Plan(from, new PointI(2000, 0), Pace.Watch, new Random(3));
        double Len(int i) => (i == 0 ? from : new PointI(steps[i - 1].X, steps[i - 1].Y)).DistanceTo(new PointI(steps[i].X, steps[i].Y));
        var middle = Len(steps.Count / 2);
        var nearEnd = Len(steps.Count - 2);
        Assert.True(nearEnd < middle / 3, $"near the end {nearEnd:0.0} px, in the middle {middle:0.0} px");
    }

    [Fact]
    public void It_curves_slightly_off_the_straight_line()
    {
        var steps = GlidePlan.Plan(new PointI(0, 500), new PointI(2000, 500), Pace.Normal, new Random(5));
        var off = steps.Max(s => Math.Abs(s.Y - 500));
        Assert.InRange(off, 20, 2000 * 0.08);
    }

    [Fact]
    public void Minimum_jerk_starts_and_ends_still()
    {
        Assert.Equal(0, GlidePlan.MinimumJerk(0), 6);
        Assert.Equal(1, GlidePlan.MinimumJerk(1), 6);
        Assert.Equal(0.5, GlidePlan.MinimumJerk(0.5), 6);
    }
}

public class TypingPlanTests
{
    private static (int, Mods)? Us(char c) => c is >= 'a' and <= 'z' ? (char.ToUpperInvariant(c), Mods.None) : c is >= 'A' and <= 'Z' ? (c, Mods.Shift) : null;

    [Fact]
    public void Letters_use_their_keys_and_capitals_shift()
    {
        var plan = TypingPlan.Plan("aB", Us);
        Assert.Equal(new KeyStroke('A', 'a', Mods.None), plan[0]);
        Assert.Equal(new KeyStroke('B', 'B', Mods.Shift), plan[1]);
    }

    [Fact]
    public void Lines_and_tabs_are_enter_and_tab()
    {
        var plan = TypingPlan.Plan("a\r\nb\tc\n", Us);
        Assert.Equal([0x41, 0x0D, 0x42, 0x09, 0x43, 0x0D], plan.Select(k => k.Vk));
    }

    [Fact]
    public void A_character_the_layout_lacks_is_typed_as_itself()
    {
        var plan = TypingPlan.Plan("é", Us);
        Assert.True(plan[0].IsUnicode);
        Assert.Equal('é', plan[0].Unicode);
    }

    [Theory]
    [InlineData(Names.Watch, 8)]
    [InlineData(Names.Normal, 20)]
    [InlineData(Names.Fast, 60)]
    public void Typing_goes_at_about_the_paces_keys_a_second(string speed, int perSecond)
    {
        var r = new Random(2);
        var avg = Enumerable.Range(0, 400).Average(_ => TypingPlan.DelayMs(Pace.Of(speed), r));
        Assert.InRange(1000 / avg, perSecond * 0.8, perSecond * 1.25);
    }
}

public class ListenerHealthTests
{
    [Fact]
    public void Heard_in_time_is_healthy()
    {
        var h = new ListenerHealth();
        h.Sent(1, 0);
        h.Sent(2, 8);
        h.Heard(2);
        Assert.False(h.Stalled(5000));
        Assert.True(h.AllHeard);
    }

    [Fact]
    public void An_event_not_heard_for_long_is_a_stall_even_while_more_are_sent()
    {
        var h = new ListenerHealth();
        for (var i = 1; i <= 100; i++) { h.Sent(i, i * 8); h.Heard(i - 1); }
        Assert.False(h.Stalled(100 * 8 + 10));
        // From here the listener hears nothing, while the hands keep sending every 8 ms.
        for (var i = 101; i <= 300; i++) h.Sent(i, i * 8);
        Assert.False(h.Stalled(100 * 8 + 500));
        Assert.True(h.Stalled(100 * 8 + ListenerHealth.HearWithinMs + 1));
    }

    [Fact]
    public void Sequence_numbers_wrap()
    {
        var h = new ListenerHealth();
        h.Sent(0xFFFF, 0);
        h.Sent(1, 1);
        h.Heard(1);
        Assert.True(h.AllHeard);
    }

    [Fact]
    public void The_minute_check_sees_input_windows_had_and_the_listener_did_not()
    {
        Assert.True(ListenerHealth.MissedInput(100_000, 90_000));
        Assert.False(ListenerHealth.MissedInput(100_000, 99_000));
    }
}
