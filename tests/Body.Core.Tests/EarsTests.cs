using System.Text.Json.Nodes;
using Body.Core;

namespace Body.Tests;

public class EarsRulesTests
{
    private static readonly BodySettings S = BodySettings.Defaults;
    private static HostState Learning() => new() { LearnOn = true };

    [Fact]
    public void The_ears_hear_while_watching_with_the_ears_on()
    {
        Assert.Equal(HearFor.Learning, EarsRules.Mode(Learning(), S, false));
        Assert.Equal(HearFor.Nothing, EarsRules.Mode(new HostState { LearnOn = true, WatchPausedByKey = true }, S, false));
        Assert.Equal(HearFor.Nothing, EarsRules.Mode(Learning(), S with { Ears = "off" }, false));
        Assert.Equal(HearFor.Nothing, EarsRules.Mode(new HostState { LearnOn = true, Stopped = true }, S, false));
        Assert.Equal(HearFor.Nothing, EarsRules.Mode(Learning(), S, fault: true));
        Assert.Equal(HearFor.Nothing, EarsRules.Mode(new HostState(), S, false));
        Assert.Equal(HearFor.Run, EarsRules.Mode(new HostState { LearnOn = true, Run = new RunState() }, S, false));
    }

    [Fact]
    public void The_status_word_of_the_ears()
    {
        Assert.Equal("on", EarsRules.Status(Learning(), S, null));
        Assert.Equal("paused", EarsRules.Status(new HostState { LearnOn = true, WatchPausedByKey = true }, S, null));
        Assert.Equal("run", EarsRules.Status(new HostState { Run = new RunState() }, S, null));
        Assert.Equal("suspended", EarsRules.Status(new HostState { LearnOn = true, Away = new AwayState() }, S, null));
        Assert.Equal("off", EarsRules.Status(new HostState(), S, null));
        Assert.Equal("off", EarsRules.Status(Learning(), S with { Ears = "off" }, null));
        Assert.Equal("fault", EarsRules.Status(Learning(), S, EarsRules.NoModel));
    }

    private static readonly AudioApp Teams = new(10, "ms-teams");
    private static readonly AudioApp Spotify = new(11, "spotify");
    private static readonly AudioApp Vault = new(12, "1password");

    [Fact]
    public void Learning_hears_every_app_but_a_listed_one_and_the_mic_only_during_a_call()
    {
        var s = EarsRules.Sources(HearFor.Learning, S, [Teams, Spotify], [], micPresent: true);
        Assert.Equal([Teams], s.Apps);
        Assert.False(s.Mic);
        var call = EarsRules.Sources(HearFor.Learning, S, [Teams], [Teams], micPresent: true);
        Assert.True(call.Mic);
        Assert.True(EarsRules.Sources(HearFor.Learning, S with { EarsMic = "always" }, [], [], true).Mic);
    }

    [Fact]
    public void The_mic_is_not_heard_while_a_listed_app_has_it()
    {
        Assert.False(EarsRules.Sources(HearFor.Learning, S, [], [Teams, Vault], true).Mic);
        Assert.False(EarsRules.Sources(HearFor.Learning, S with { EarsMic = "always" }, [], [], micPresent: false).Mic);
    }

    private static readonly AudioApp TeamsMic = new(13, "ms-teams");
    private static readonly AudioApp Chrome = new(14, "chrome");
    private static readonly AudioApp Ide = new(15, "antigravity ide");

    [Fact]
    public void A_call_is_heard_through_the_whole_pc_and_its_lines_name_the_call()
    {
        var s = EarsRules.Sources(HearFor.Learning, S, [Teams], [TeamsMic], micPresent: true);
        Assert.Equal(new EarsCall("ms-teams", "ms-teams"), s.Call);
        Assert.Empty(s.Apps); // not one by one as well: each line once
        Assert.True(s.Mic);
        // Another app plays at the same time: the whole PC's sound cannot tell them apart (E52).
        Assert.Equal(new EarsCall("ms-teams", "mixed"), EarsRules.Sources(HearFor.Learning, S, [Teams, Chrome], [TeamsMic], true).Call);
    }

    [Fact]
    public void An_app_that_has_the_mic_but_plays_nothing_is_no_call()
    {
        // Dictation in the IDE while a video plays: the video is still heard as its own app.
        var s = EarsRules.Sources(HearFor.Learning, S, [Chrome], [Ide], true);
        Assert.Null(s.Call);
        Assert.Equal([Chrome], s.Apps);
        Assert.True(s.Mic);
    }

    [Fact]
    public void No_whole_pc_sound_while_a_listed_app_plays_or_has_the_mic()
    {
        var music = EarsRules.Sources(HearFor.Learning, S, [Teams, Spotify], [TeamsMic], true);
        Assert.Null(music.Call);
        Assert.Equal([Teams], music.Apps);
        Assert.Null(EarsRules.Sources(HearFor.Learning, S, [Teams], [TeamsMic, Vault], true).Call);
    }

    [Fact]
    public void A_run_hears_the_pcs_sound_only()
    {
        var s = EarsRules.Sources(HearFor.Run, S, [Teams], [Teams], true);
        Assert.False(s.Mic);
        Assert.Equal([Teams], s.Apps);
        Assert.Null(s.Call); // a call is heard while learning only (D-143)
        Assert.Equal(EarsSources.None, EarsRules.Sources(HearFor.Nothing, S, [Teams], [Teams], true));
    }

    private static TranscriptLine L(string who, string app = "ms-teams", string words = "hello there") =>
        new(new DateTime(2026, 11, 21, 10, 41, 5), new DateTime(2026, 11, 21, 10, 41, 7), who, app, words);

    [Fact]
    public void Each_line_goes_where_the_mode_says()
    {
        Assert.Equal(EarsRules.Destination.Transcript, EarsRules.Route(L("me"), HearFor.Learning, S));
        Assert.Equal(EarsRules.Destination.Transcript, EarsRules.Route(L("them"), HearFor.Learning, S));
        Assert.Equal(EarsRules.Destination.RunHearing, EarsRules.Route(L("them"), HearFor.Run, S));
        Assert.Equal(EarsRules.Destination.Nowhere, EarsRules.Route(L("me"), HearFor.Run, S));
        Assert.Equal(EarsRules.Destination.Nowhere, EarsRules.Route(L("them"), HearFor.Nothing, S));
        Assert.Equal(EarsRules.Destination.Nowhere, EarsRules.Route(L("them", "spotify"), HearFor.Learning, S));
    }

    [Theory]
    [InlineData("[Music]", true)]
    [InlineData("♪ ♪ ♪", true)]
    [InlineData("(upbeat music)", true)]
    [InlineData("...", true)]
    [InlineData("", true)]
    [InlineData("Can you send me the invoice?", false)]
    public void Music_noise_and_silence_make_no_line(string words, bool notSpeech) => Assert.Equal(notSpeech, EarsRules.IsNotSpeech(words));

    [Theory]
    [InlineData(4.32, 11.46, "large-v3-turbo-q5_0")]
    [InlineData(1.6, 3.2, "small-q5_1")]
    [InlineData(null, 3.2, "small-q5_1")]
    [InlineData(0.68, 0.9, "off")]
    [InlineData(null, null, "off")]
    public void Setup_keeps_the_model_this_pc_keeps_up_with(double? large, double? small, string choice) =>
        Assert.Equal(choice, ModelCheck.Choose(large, small));

    [Fact]
    public void A_model_is_loaded_only_when_its_fingerprint_matches()
    {
        var f = Path.Combine(Path.GetTempPath(), $"model-{Guid.NewGuid():N}.bin");
        File.WriteAllText(f, "not really a model");
        try
        {
            var sha = ModelCheck.Sha256Of(f);
            Assert.True(ModelCheck.Matches(f, sha));
            Assert.True(ModelCheck.Matches(f, sha.ToUpperInvariant()));
            File.AppendAllText(f, "!");
            Assert.False(ModelCheck.Matches(f, sha));
            Assert.False(ModelCheck.Matches(f + ".missing", sha));
        }
        finally { File.Delete(f); }
    }

    [Fact]
    public void The_worker_starts_again_up_to_three_failures_an_hour()
    {
        Assert.True(EarsWorkerRules.StartAgain(1));
        Assert.True(EarsWorkerRules.StartAgain(2));
        Assert.False(EarsWorkerRules.StartAgain(3));
    }

    [Fact]
    public void A_transcript_line_keeps_its_pinned_fields()
    {
        var l = new TranscriptLine(new DateTime(2026, 11, 21, 10, 41, 5), new DateTime(2026, 11, 21, 10, 41, 9), "them", "ms-teams", "Can you send me the invoice?", Unclear: true);
        var json = JsonNode.Parse(l.ToJson())!.AsObject();
        Assert.Equal(["at", "until", "who", "app", "words", "unclear"], json.Select(kv => kv.Key));
        Assert.Equal(l, TranscriptLine.Parse(l.ToJson()));
        Assert.Equal(6, l.WordCount);
        Assert.Equal("10:41:05  them · ms-teams   unclear: Can you send me the invoice?", l.Show());
    }
}

/// <summary>BL-3.1 — the ears through the engine: what it hears, where lines go, hear, status and the light.</summary>
public class EngineBl31Tests
{
    private static JsonObject Sessions(bool micPresent, params (int Pid, string App, bool Mic)[] apps) => new()
    {
        ["evt"] = "sessions",
        ["playing"] = new JsonArray(apps.Where(a => !a.Mic).Select(a => (JsonNode)new JsonObject { ["pid"] = a.Pid, ["app"] = a.App }).ToArray()),
        ["mic"] = new JsonArray(apps.Where(a => a.Mic).Select(a => (JsonNode)new JsonObject { ["pid"] = a.Pid, ["app"] = a.App }).ToArray()),
        ["micPresent"] = micPresent,
    };

    private static JsonObject Line(string who, string app, string words, int second = 5)
    {
        var l = new TranscriptLine(new DateTime(2026, 11, 21, 9, 30, second), new DateTime(2026, 11, 21, 9, 30, second + 2), who, app, words);
        var o = JsonNode.Parse(l.ToJson())!.AsObject();
        o["evt"] = "line";
        return o;
    }

    private static Rig Listening()
    {
        var r = new Rig();
        r.Engine.EarsReady();
        r.Do("learn", "start");
        return r;
    }

    [Fact]
    public void The_host_tells_the_worker_what_to_hear()
    {
        using var r = Listening();
        r.Engine.EarsEvent(Sessions(true, (10, "ms-teams", false), (11, "spotify", false)));
        var sources = r.Ears.LastSources!;
        Assert.False(sources["mic"]!.GetValue<bool>());
        Assert.Equal("[{\"pid\":10,\"app\":\"ms-teams\"}]", sources["apps"]!.ToJsonString());
        r.Engine.EarsEvent(Sessions(true, (10, "ms-teams", false), (20, "ms-teams", true)));
        Assert.True(r.Ears.LastSources!["mic"]!.GetValue<bool>());
    }

    [Fact]
    public void During_a_call_the_worker_hears_the_whole_pc_and_the_log_says_so()
    {
        using var r = Listening();
        r.Engine.EarsEvent(Sessions(true, (10, "ms-teams", false), (20, "ms-teams", true)));
        var during = r.Ears.LastSources!;
        Assert.Equal("{\"app\":\"ms-teams\",\"label\":\"ms-teams\"}", during["call"]!.ToJsonString());
        Assert.Equal("[]", during["apps"]!.ToJsonString());
        Assert.Contains(r.Log.Lines, l => l.Contains("ears: a call in ms-teams; hearing the whole PC's sound as ms-teams"));
        r.Engine.EarsEvent(Sessions(true, (10, "ms-teams", false)));
        var after = r.Ears.LastSources!;
        Assert.Null(after["call"]);
        Assert.Equal("[{\"pid\":10,\"app\":\"ms-teams\"}]", after["apps"]!.ToJsonString());
        Assert.Contains(r.Log.Lines, l => l.Contains("ears: no call; hearing apps one by one"));
    }

    [Fact]
    public void Mic_on_and_mic_off_name_the_app()
    {
        using var r = Listening();
        r.Engine.EarsEvent(Sessions(true, (20, "ms-teams", true)));
        r.Engine.EarsEvent(Sessions(true));
        var kinds = r.Recordings.Lines.Where(l => l.Kind is "mic-on" or "mic-off").ToList();
        Assert.Equal(["mic-on", "mic-off"], kinds.Select(l => l.Kind));
        Assert.All(kinds, l => Assert.Equal("ms-teams", l.Get("app")));
    }

    [Fact]
    public void While_watching_each_line_goes_to_the_transcript()
    {
        using var r = Listening();
        r.Engine.EarsEvent(Line("them", "ms-teams", "Can you send me the invoice for October?"));
        r.Engine.EarsEvent(Line("me", "ms-teams", "Yes, I'll do it now.", 9));
        // A me line waits a moment for a them line it might echo (BL-3.2), well inside the 5 seconds of R-35.
        r.Clock.Advance(BodyEngine.HoldMe);
        r.Engine.EarsTick();
        Assert.Equal(2, r.Recordings.Transcript.Count);
        Assert.Equal("me", r.Recordings.Transcript[1].Who);
    }

    [Fact]
    public void Paused_stopped_and_listed_apps_record_nothing()
    {
        using var r = Listening();
        r.Engine.PauseKey();
        r.Engine.EarsEvent(Line("them", "ms-teams", "paused words"));
        r.Engine.PauseKey();
        r.Engine.EarsEvent(Line("them", "spotify", "a song"));
        r.Engine.EarsEvent(Line("them", "ms-teams", "[Music]"));
        Assert.Empty(r.Recordings.Transcript);
        r.Signals.StopNow = true;
        r.Engine.KillSwitch();
        Assert.Contains(r.Ears.Sent, c => c["cmd"]!.ToString() == "drop");
        r.Engine.EarsEvent(Line("them", "ms-teams", "after the kill switch"));
        Assert.Empty(r.Recordings.Transcript);
        Assert.Equal("[]", r.Ears.LastSources!["apps"]!.ToJsonString());
    }

    [Fact]
    public void A_run_hears_the_pcs_sound_for_the_run_only_and_hear_hands_it_over()
    {
        using var r = Listening();
        r.Engine.EarsEvent(Sessions(true, (10, "voicemail", false), (20, "ms-teams", true)));
        r.Do("begin", "--mode", "action", "--task", "play the voicemail");
        Assert.False(r.Ears.LastSources!["mic"]!.GetValue<bool>()); // learning is suspended; the mic is not heard in a run
        r.Engine.EarsEvent(Line("them", "voicemail", "Hi, it's Sam, please call me back about Friday."));
        r.Engine.EarsEvent(Line("me", "ms-teams", "the owner talking in the room", 9));
        Assert.Empty(r.Recordings.Transcript);
        var a = r.Do("hear");
        Assert.Equal("ok", a.Status);
        Assert.Equal("1", r.S(a, "lines"));
        var text = File.ReadAllText(r.S(a, "file"));
        Assert.Contains("please call me back about Friday", text);
        Assert.DoesNotContain("the owner talking", text);
        r.Do("end", "--result", "done");
        Assert.False(File.Exists(r.S(a, "file")));
        r.Do("begin", "--mode", "action", "--task", "another");
        Assert.Equal("0", r.S(r.Do("hear"), "lines"));
    }

    [Fact]
    public void Hear_needs_a_run_and_working_ears()
    {
        using var r = new Rig();
        var a = r.Do("hear");
        Assert.Equal("refused", a.Status);
        Assert.Equal("no-run", r.S(a, "reason"));
        r.Do("begin", "--mode", "action", "--task", "t");
        var down = r.Do("hear");
        Assert.Equal("no-ears", down.Status);
        Assert.Equal("down", r.S(down, "why"));
        r.Engine.EarsFault(EarsRules.NoModel);
        Assert.Equal("no-model", r.S(r.Do("hear"), "why"));
    }

    [Fact]
    public void Hear_with_the_ears_turned_off_says_off()
    {
        using var r = new Rig();
        r.Engine.EarsReady();
        r.Do("learn", "ears", "off");
        r.Do("begin", "--mode", "action", "--task", "t");
        var a = r.Do("hear");
        Assert.Equal("no-ears", a.Status);
        Assert.Equal("off", r.S(a, "why"));
    }

    [Fact]
    public void Status_shows_the_ears_and_the_mic()
    {
        using var r = Listening();
        var s = r.Do("status");
        Assert.Equal("on", r.S(s, "ears"));
        Assert.Equal("calls", r.S(s, "mic"));
        r.Engine.EarsEvent(Sessions(micPresent: false));
        Assert.Equal("none", r.S(r.Do("status"), "mic"));
        r.Engine.EarsFault(EarsRules.NoModel);
        var f = r.Do("status");
        Assert.Equal("fault", r.S(f, "ears"));
        Assert.Equal("no-model", r.S(f, "earsWhy"));
        Assert.Contains("Ears off: the speech model is missing. Run the installer again.", r.Ui.Notices);
        Assert.Equal("learn", r.S(f, "mode"));
        Assert.Equal("on", r.S(f, "watching"));
    }

    [Fact]
    public void The_light_says_hearing_and_the_app_while_speech_becomes_words()
    {
        using var r = Listening();
        r.Engine.EarsEvent(new JsonObject { ["evt"] = "speech", ["who"] = "them", ["app"] = "ms-teams" });
        Assert.Equal("Learn — watching · hearing ms-teams", r.Ui.Last!.FullText);
        r.Clock.Advance(TimeSpan.FromSeconds(4));
        r.Engine.EarsTick();
        Assert.Equal("Learn — watching", r.Ui.Last!.FullText);
    }

    [Fact]
    public void Learn_ears_turns_them_on_and_off()
    {
        using var r = Listening();
        Assert.Equal("off", r.S(r.Do("learn", "ears", "off"), "ears"));
        Assert.Equal("Learn — watching · ears off", r.Ui.Last!.FullText);
        Assert.Equal("on", r.S(r.Do("learn", "ears", "on"), "ears"));
    }

    [Fact]
    public void After_three_failures_the_ears_stay_off_until_turned_on_again()
    {
        using var r = Listening();
        r.Engine.EarsGaveUp();
        Assert.Equal("fault", r.S(r.Do("status"), "ears"));
        Assert.Contains("Ears off after three failures. Turn them on again from the menu.", r.Ui.Notices);
        r.Do("learn", "ears", "on");
        Assert.Contains(r.Ears.Sent, c => c["cmd"]!.ToString() == "restart");
    }

    [Fact]
    public void A_gap_while_the_worker_was_down_is_a_missed_line()
    {
        using var r = Listening();
        var t = r.Clock.Now;
        r.Engine.EarsGap(t, t.AddSeconds(40));
        var missed = Assert.Single(r.Recordings.Lines, l => l.Kind == "missed");
        Assert.Equal(40, missed.Int("seconds"));
    }

    [Fact]
    public void Forget_removes_the_words_of_the_stretch_too()
    {
        using var r = Listening();
        r.Engine.EarsEvent(Line("them", "ms-teams", "a line to forget"));
        var a = r.Do("learn", "forget", "--from", "2026-11-21T09:00", "--to", "2026-11-21T10:00");
        Assert.Equal("1", r.S(a, "transcriptLines"));
        Assert.Empty(r.Recordings.Transcript);
    }
}
