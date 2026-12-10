using Body.Core;

namespace Body.Tests;

public class ArgsTests
{
    [Fact]
    public void Reads_verb_positionals_and_options()
    {
        var a = ParsedArgs.Parse(["begin", "--mode", "action", "--task", "Write a poem"]);
        Assert.Null(a.Error);
        Assert.Equal("begin", a.Verb);
        Assert.Equal("action", a.Opt("mode"));
        Assert.Equal("Write a poem", a.Opt("task"));
    }

    [Fact]
    public void Flags_take_no_value_and_equals_form_works()
    {
        var a = ParsedArgs.Parse(["notify", "hello", "--waiting", "--x=1"]);
        Assert.True(a.Has("waiting"));
        Assert.Null(a.Opt("waiting"));
        Assert.Equal("1", a.Opt("x"));
        Assert.Equal(["hello"], a.Positionals);
    }

    [Fact]
    public void Double_dash_ends_the_options()
    {
        var a = ParsedArgs.Parse(["type", "--", "--not-an-option"]);
        Assert.Equal(["--not-an-option"], a.Positionals);
    }

    [Theory]
    [InlineData(new[] { "end", "--result" }, "--result needs a value")]
    [InlineData(new[] { "end", "--result", "done", "--result", "failed" }, "--result given twice")]
    public void Misuse_is_an_error(string[] argv, string error) => Assert.Equal(error, ParsedArgs.Parse(argv).Error);

    [Fact]
    public void No_verb_is_an_error() => Assert.NotNull(ParsedArgs.Parse([]).Error);
}

public class PointTests
{
    [Theory]
    [InlineData("L42:613,208", "L42", 613, 208)]
    [InlineData("l7:0,0", "L7", 0, 0)]
    [InlineData(" L1:5,-1 ", "L1", 5, -1)]
    public void Parses_points(string text, string look, int x, int y)
    {
        Assert.True(PointRef.TryParse(text, out var p, out _));
        Assert.Equal(look, p.Look);
        Assert.Equal(x, p.X);
        Assert.Equal(y, p.Y);
    }

    [Fact]
    public void Here_is_the_pointer() => Assert.True(PointRef.TryParse("here", out var p, out _) && p.IsHere);

    [Theory]
    [InlineData("613,208")]
    [InlineData("L42")]
    [InlineData("L42:613")]
    [InlineData("X1:1,2")]
    [InlineData("")]
    public void Rejects_what_is_not_a_point(string text) => Assert.False(PointRef.TryParse(text, out _, out _));
}

public class LookRulesTests
{
    [Theory]
    [InlineData(1280, 536, 920)]
    [InlineData(28, 28, 1)]
    [InlineData(29, 28, 2)]
    [InlineData(960, 720, 35 * 26)]
    public void Token_cost_is_tiles_of_28(int w, int h, int tokens) => Assert.Equal(tokens, LookRules.Tokens(w, h));

    [Fact]
    public void A_map_of_both_screens_fits_its_cap_and_keeps_its_shape()
    {
        var size = LookRules.FitFor(Names.Map, new RectI(0, 0, 4480, 1440));
        Assert.True(LookRules.Tokens(size.Width, size.Height) <= LookRules.MapMaxTokens);
        Assert.InRange((double)size.Width / size.Height, 4480 / 1440.0 - 0.05, 4480 / 1440.0 + 0.05);
    }

    [Fact]
    public void A_wide_window_fits_the_window_cap()
    {
        var size = LookRules.FitFor(Names.Window, new RectI(0, 0, 2560, 1392));
        Assert.True(size.Width <= LookRules.WindowMaxWidth);
        Assert.True(LookRules.Tokens(size.Width, size.Height) <= LookRules.WindowMaxTokens);
    }

    [Fact]
    public void A_small_window_is_never_enlarged()
    {
        var size = LookRules.FitFor(Names.Window, new RectI(10, 10, 400, 300));
        Assert.Equal(new SizeI(400, 300), size);
    }

    [Fact]
    public void A_close_look_is_true_size() => Assert.Equal(new SizeI(960, 720), LookRules.FitFor(Names.Close, new RectI(0, 0, 960, 720)));

    private static LookRecord Look(RectI region, int w, int h, params WindowInfo[] windows) => new()
    {
        Id = "L1", RunId = "R-1", Kind = Names.Window, File = "x.png", Region = region, Width = w, Height = h,
        LayoutVersion = 1, Epoch = 0, Windows = windows, TakenAt = DateTime.Now,
    };

    [Fact]
    public void A_point_lands_on_the_150_percent_screen()
    {
        // A window of 2560×1440 real pixels on the 150% main screen, shown at 1280×720: a shrink of 2.
        var look = Look(new RectI(0, 0, 2560, 1440), 1280, 720);
        Assert.Equal(new PointI(1225, 417), look.ToScreen(612, 208));
    }

    [Fact]
    public void A_point_lands_on_the_100_percent_screen_to_the_right()
    {
        // The 1920×1080 screen starts at x = 2560. A close look is true size: one picture pixel is one real pixel.
        var look = Look(new RectI(2560 + 100, 50, 960, 720), 960, 720);
        Assert.Equal(new PointI(2560 + 100 + 613, 50 + 208), look.ToScreen(613, 208));
    }

    [Fact]
    public void Screen_to_picture_round_trips_and_outside_is_null()
    {
        var look = Look(new RectI(100, 100, 2000, 1000), 1000, 500);
        Assert.Equal((300, 200), look.ToPicture(look.ToScreen(300, 200)));
        Assert.Null(look.ToPicture(new PointI(50, 50)));
        Assert.False(look.InPicture(1000, 10));
        Assert.True(look.InPicture(999, 499));
    }

    [Fact]
    public void A_look_is_fresh_until_its_window_moves()
    {
        var w = new WindowInfo(7, "notepad", "N", new RectI(0, 0, 800, 600));
        var look = Look(new RectI(0, 0, 800, 600), 800, 600, w);
        var p = look.ToScreen(10, 10);
        Assert.Equal(Staleness.Fresh, LookRules.Check(look, p, 1, 0, _ => w.Rect));
        Assert.Equal(Staleness.WindowMoved, LookRules.Check(look, p, 1, 0, _ => w.Rect with { X = 5 }));
        Assert.Equal(Staleness.WindowClosed, LookRules.Check(look, p, 1, 0, _ => null));
    }

    [Fact]
    public void Screens_changing_or_giving_way_makes_every_look_stale()
    {
        var look = Look(new RectI(0, 0, 800, 600), 800, 600);
        var p = look.ToScreen(1, 1);
        Assert.Equal(Staleness.ScreensChanged, LookRules.Check(look, p, 2, 0, _ => null));
        Assert.Equal(Staleness.GaveWayOrRearmed, LookRules.Check(look, p, 1, 1, _ => null));
    }

    [Fact]
    public void A_point_over_the_desktop_has_no_window_to_go_stale()
    {
        var look = Look(new RectI(0, 0, 800, 600), 800, 600, new WindowInfo(7, "a", "b", new RectI(0, 0, 100, 100)));
        Assert.Equal(Staleness.Fresh, LookRules.Check(look, look.ToScreen(500, 500), 1, 0, _ => null));
    }

    [Fact]
    public void Screens_are_numbered_main_first_then_left_to_right()
    {
        var layout = ScreenLayout.Numbered(
        [
            (new RectI(-1920, 0, 1920, 1080), 100, false, "A"),
            (new RectI(0, 0, 2560, 1440), 150, true, "B"),
            (new RectI(2560, 0, 1920, 1080), 100, false, "C"),
        ]);
        Assert.Equal(["B", "A", "C"], layout.Screens.Select(s => s.DeviceName));
        Assert.Equal(new RectI(-1920, 0, 6400, 1440), layout.VirtualBounds);
    }

    [Fact]
    public void The_layout_fingerprint_changes_with_scaling()
    {
        var a = ScreenLayout.Numbered([(new RectI(0, 0, 2560, 1440), 150, true, "B")]);
        var b = ScreenLayout.Numbered([(new RectI(0, 0, 2560, 1440), 125, true, "B")]);
        Assert.NotEqual(a.Fingerprint, b.Fingerprint);
    }
}

public class ModeRulesTests
{
    [Fact]
    public void The_mode_follows_the_state()
    {
        var s = new HostState();
        Assert.Equal(Names.Ready, ModeRules.ModeOf(s));
        s.Run = new RunState { Mode = Names.Action };
        Assert.Equal(Names.Action, ModeRules.ModeOf(s));
        s.Stopped = true;
        Assert.Equal(Names.StoppedMode, ModeRules.ModeOf(s));
    }

    [Fact]
    public void One_run_at_a_time()
    {
        var s = new HostState { Run = new RunState { Id = "R-1" } };
        Assert.Equal(Status.Busy, ModeRules.CanBegin(s)!.Status);
        Assert.Null(ModeRules.CanBegin(new HostState()));
    }

    [Fact]
    public void Verbs_that_need_a_run_are_refused_without_one()
    {
        var a = ModeRules.NeedsRun(new HostState())!;
        Assert.Equal(Status.Refused, a.Status);
        Assert.Equal(Reason.NoRun, a.Json["reason"]!.ToString());
    }

    [Fact]
    public void The_run_watchdog_waits_fifteen_minutes()
    {
        var t0 = new DateTime(2026, 11, 21, 9, 0, 0);
        var run = new RunState { LastActivity = t0 };
        Assert.False(ModeRules.RunIsIdle(run, t0.AddMinutes(14).AddSeconds(59), false));
        Assert.True(ModeRules.RunIsIdle(run, t0.AddMinutes(15), false));
        Assert.False(ModeRules.RunIsIdle(run, t0.AddMinutes(40), commandInProgress: true));
    }

    [Fact]
    public void Run_ids_count_per_day()
    {
        var s = new HostState();
        var d = new DateTime(2026, 11, 21, 9, 0, 0);
        Assert.Equal("R-20261121-001", Ids.Run(d, s));
        Assert.Equal("R-20261121-002", Ids.Run(d, s));
        Assert.Equal("R-20261122-001", Ids.Run(d.AddDays(1), s));
    }
}

public class LightAndSettingsTests
{
    [Fact]
    public void The_task_in_a_few_words()
    {
        Assert.Equal("write a short poem in Notepad…", LightRules.FewWords("write a short poem in Notepad and save it to the Desktop"));
        Assert.Equal("tidy", LightRules.FewWords("tidy"));
    }

    [Fact]
    public void Action_shows_the_task_and_the_looks()
    {
        var s = new HostState { Run = new RunState { Mode = Names.Action, Task = "write a poem in Notepad", LooksUsed = 12, LooksLimit = 80 } };
        var v = LightRules.For(s, BodySettings.Defaults);
        Assert.Equal(LightState.Action, v.State);
        Assert.Equal("Action — write a poem in Notepad", v.Text);
        Assert.Equal("12/80", v.Counter);
    }

    [Fact]
    public void Ready_says_ready() => Assert.Equal("Ready", LightRules.For(new HostState(), BodySettings.Defaults).Text);

    [Fact]
    public void Defaults_match_the_contract()
    {
        var s = BodySettings.Defaults;
        Assert.Equal(80, s.LooksPerRun);
        Assert.Equal(400, s.LooksPerAway);
        Assert.Equal(40, s.PicturesPerStudy);
        Assert.Equal(14, s.KeepRecordingsDays);
        Assert.Equal(90, s.KeepTranscriptsDays);
        Assert.Equal(5, s.RecordingsDiskLimitGb);
        Assert.Equal(40000, s.WordsPerStudy);
        Assert.Equal("on", s.Ears);
        Assert.Equal("calls", s.EarsMic);
        Assert.Equal("auto", s.EarsLanguage);
        Assert.Equal(240, s.ConfirmWaitSeconds);
        Assert.Equal(30, s.GiveWayPixels);
        Assert.Equal("normal", s.Speed);
    }

    [Fact]
    public void Broken_settings_fall_back_and_say_why()
    {
        var s = BodySettings.FromJson("""{ "looksPerRun": -3, "speed": "warp", "giveWayPixels": 12 }""", out var problems);
        Assert.Equal(80, s.LooksPerRun);
        Assert.Equal("normal", s.Speed);
        Assert.Equal(12, s.GiveWayPixels);
        Assert.Equal(2, problems.Count);
    }

    [Fact]
    public void Settings_round_trip()
    {
        var s = BodySettings.Defaults with { LooksPerRun = 12, NeverRecord = ["app:x"] };
        var back = BodySettings.FromJson(s.ToJson(), out var problems);
        Assert.Empty(problems);
        Assert.Equal(12, back.LooksPerRun);
        Assert.Equal(["app:x"], back.NeverRecord);
    }

    [Fact]
    public void Answers_are_one_ascii_line()
    {
        var line = Answer.Ok().With("window", "Café — Notepad").ToLine();
        Assert.DoesNotContain('\n', line);
        Assert.All(line, c => Assert.True(c < 0x7F));
        Assert.Equal("Café — Notepad", Answer.Parse(line).Json["window"]!.ToString());
    }
}

public class KeyChordTests
{
    [Theory]
    [InlineData("enter", Mods.None, 0x0D)]
    [InlineData("ctrl+s", Mods.Ctrl, 0x53)]
    [InlineData("alt+tab", Mods.Alt, 0x09)]
    [InlineData("win", Mods.None, 0x5B)]
    [InlineData("ctrl+alt+y", Mods.Ctrl | Mods.Alt, 0x59)]
    [InlineData("ctrl+shift+esc", Mods.Ctrl | Mods.Shift, 0x1B)]
    [InlineData("F5", Mods.None, 0x74)]
    [InlineData("win+r", Mods.Win, 0x52)]
    [InlineData("ctrl++", Mods.Ctrl, 0xBB)]
    public void Parses_keys(string text, Mods mods, int vk)
    {
        Assert.True(KeyChord.TryParse(text, out var k));
        Assert.Equal(mods, k.Mods);
        Assert.Equal(vk, k.Vk);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ctrl+")]
    [InlineData("ctrl+ctrl+s")]
    [InlineData("hyper+s")]
    [InlineData("f25")]
    public void Rejects_bad_keys(string text) => Assert.False(KeyChord.TryParse(text, out _));

    [Fact]
    public void Shows_like_the_cards() => Assert.Equal("Ctrl+Alt+R", (KeyChord.TryParse("ctrl+alt+r", out var k) ? k : null)!.ToString());
}
