using System.Text.Json.Nodes;
using Body.Core;

namespace Body.Tests;

public class EchoRuleTests
{
    private static readonly DateTime T = new(2026, 11, 21, 10, 41, 5);
    private static TranscriptLine Them(string words, double startSeconds = 0) => new(T.AddSeconds(startSeconds), T.AddSeconds(startSeconds + 3), "them", "ms-teams", words);
    private static TranscriptLine Me(string words, double startSeconds = 0) => new(T.AddSeconds(startSeconds), T.AddSeconds(startSeconds + 3), "me", "ms-teams", words);

    [Fact]
    public void A_me_line_that_repeats_a_them_line_from_the_same_moment_is_an_echo()
    {
        Assert.True(EchoRule.IsEcho(Me("can you send me the invoice for october", 0.3), [Them("Can you send me the invoice for October?")]));
        Assert.True(EchoRule.IsEcho(Me("send me the invoice for", 0.5), [Them("Can you send me the invoice for October?")]));
    }

    [Fact]
    public void The_owners_own_answer_is_not_an_echo()
    {
        Assert.False(EchoRule.IsEcho(Me("Yes, I'll do it now.", 3.5), [Them("Can you send me the invoice for October?")]));
    }

    [Fact]
    public void The_same_words_at_another_time_are_not_an_echo()
    {
        Assert.False(EchoRule.IsEcho(Me("can you send me the invoice for october", 30), [Them("Can you send me the invoice for October?")]));
    }

    [Theory]
    [InlineData("a b c d", "a b c d", 1.0)]
    [InlineData("a b c d", "a x c d", 0.75)]
    [InlineData("a b", "c d", 0.0)]
    public void Similarity_is_the_share_of_words_in_order(string a, string b, double expected) => Assert.Equal(expected, EchoRule.Similarity(a, b), 2);
}

/// <summary>BL-3.2 — the ears, reliably, through the engine.</summary>
public class EngineBl32Tests
{
    private static JsonObject Line(string who, string app, string words, int second)
    {
        var l = new TranscriptLine(new DateTime(2026, 11, 21, 9, 30, second), new DateTime(2026, 11, 21, 9, 30, second + 3), who, app, words);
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
    public void An_echo_that_arrives_first_is_held_and_dropped_when_its_them_line_comes()
    {
        using var r = Listening();
        r.Engine.EarsEvent(Line("me", "ms-teams", "can you send me the invoice for october", 6));
        Assert.Empty(r.Recordings.Transcript);
        r.Engine.EarsEvent(Line("them", "ms-teams", "Can you send me the invoice for October?", 5));
        r.Clock.Advance(TimeSpan.FromSeconds(3));
        r.Engine.EarsTick();
        var line = Assert.Single(r.Recordings.Transcript);
        Assert.Equal("them", line.Who);
    }

    [Fact]
    public void An_echo_that_arrives_after_its_them_line_is_dropped()
    {
        using var r = Listening();
        r.Engine.EarsEvent(Line("them", "ms-teams", "Can you send me the invoice for October?", 5));
        r.Engine.EarsEvent(Line("me", "ms-teams", "can you send me the invoice for october", 6));
        r.Clock.Advance(TimeSpan.FromSeconds(3));
        r.Engine.EarsTick();
        Assert.Single(r.Recordings.Transcript);
    }

    [Fact]
    public void The_owners_own_words_are_written_after_a_moment()
    {
        using var r = Listening();
        r.Engine.EarsEvent(Line("them", "ms-teams", "Can you send me the invoice for October?", 5));
        r.Engine.EarsEvent(Line("me", "ms-teams", "Yes, I'll do it now.", 9));
        Assert.Single(r.Recordings.Transcript);
        r.Clock.Advance(TimeSpan.FromSeconds(3));
        r.Engine.EarsTick();
        Assert.Equal(["them", "me"], r.Recordings.Transcript.Select(l => l.Who));
    }

    [Fact]
    public async Task The_never_hear_list_starts_with_music_players_and_removing_needs_the_owner()
    {
        using var r = Listening();
        var list = r.Do("learn", "never-hear", "--list").Json["neverHear"]!.AsArray().Select(n => n!.ToString()).ToList();
        Assert.Contains("app:spotify", list);
        r.Do("learn", "never-hear", "--add", "app:podcasts");
        r.Engine.EarsEvent(Line("them", "podcasts", "welcome to the show", 5));
        Assert.Empty(r.Recordings.Transcript);
        Assert.Equal("bad-request", r.Do("learn", "never-hear", "--add", "title:Radio").Status);
        var pending = r.DoAsync("learn", "never-hear", "--remove", "app:podcasts");
        await Task.Delay(50);
        r.Engine.OwnerSaid("no");
        var a = await pending;
        Assert.Equal("refused", a.Status);
        Assert.Equal("owner-only", r.S(a, "reason"));
    }

    [Fact]
    public void The_mic_is_not_heard_while_a_never_hear_app_has_it()
    {
        using var r = Listening();
        r.Engine.EarsEvent(new JsonObject
        {
            ["evt"] = "sessions",
            ["playing"] = new JsonArray(),
            ["mic"] = new JsonArray(new JsonObject { ["pid"] = 5, ["app"] = "spotify" }),
            ["micPresent"] = true,
        });
        Assert.False(r.Ears.LastSources!["mic"]!.GetValue<bool>());
    }

    [Fact]
    public void Falling_behind_writes_a_missed_line_and_the_notice_shows_at_most_once_an_hour()
    {
        using var r = Listening();
        r.Engine.EarsEvent(new JsonObject { ["evt"] = "missed", ["seconds"] = 125, ["at"] = "2026-11-21T09:31:00.000" });
        r.Engine.EarsEvent(new JsonObject { ["evt"] = "missed", ["seconds"] = 30, ["at"] = "2026-11-21T09:40:00.000" });
        Assert.Equal(2, r.Recordings.Lines.Count(l => l.Kind == "missed"));
        Assert.Equal(125, r.Recordings.Lines.First(l => l.Kind == "missed").Int("seconds"));
        Assert.Single(r.Ui.Notices, n => n.StartsWith("The ears fell behind"));
        Assert.Contains("The ears fell behind: 2 minutes were not written.", r.Ui.Notices);
        r.Clock.Advance(TimeSpan.FromHours(1));
        r.Engine.EarsEvent(new JsonObject { ["evt"] = "missed", ["seconds"] = 60, ["at"] = "2026-11-21T10:40:00.000" });
        Assert.Equal(2, r.Ui.Notices.Count(n => n.StartsWith("The ears fell behind")));
    }

    [Fact]
    public void A_device_change_gap_longer_than_a_few_seconds_is_missed()
    {
        using var r = Listening();
        r.Engine.EarsEvent(new JsonObject { ["evt"] = "gap", ["seconds"] = 2, ["at"] = "2026-11-21T09:31:00.000" });
        Assert.DoesNotContain(r.Recordings.Lines, l => l.Kind == "missed");
        r.Engine.EarsEvent(new JsonObject { ["evt"] = "gap", ["seconds"] = 9, ["at"] = "2026-11-21T09:32:00.000" });
        Assert.Single(r.Recordings.Lines, l => l.Kind == "missed");
    }

    [Fact]
    public void With_no_microphone_only_the_pcs_sound_is_heard_and_a_notice_shows_once()
    {
        using var r = Listening();
        var none = new JsonObject { ["evt"] = "sessions", ["playing"] = new JsonArray(new JsonObject { ["pid"] = 3, ["app"] = "chrome" }), ["mic"] = new JsonArray(), ["micPresent"] = false };
        r.Engine.EarsEvent(none);
        r.Engine.EarsEvent((JsonObject)none.DeepClone());
        Assert.Single(r.Ui.Notices, n => n == "No microphone: only the PC's sound is heard.");
        Assert.Equal("none", r.S(r.Do("status"), "mic"));
        Assert.False(r.Ears.LastSources!["mic"]!.GetValue<bool>());
        Assert.Single(r.Ears.LastSources!["apps"]!.AsArray());
    }

    [Fact]
    public void Earsmic_always_hears_the_microphone_outside_calls()
    {
        using var r = new Rig(x => x.Store.Settings = """{ "earsMic": "always" }""");
        r.Engine.EarsReady();
        r.Do("learn", "start");
        r.Engine.EarsEvent(new JsonObject { ["evt"] = "sessions", ["playing"] = new JsonArray(), ["mic"] = new JsonArray(), ["micPresent"] = true });
        Assert.True(r.Ears.LastSources!["mic"]!.GetValue<bool>());
        Assert.Equal("always", r.S(r.Do("status"), "mic"));
    }

    [Fact]
    public void A_line_from_the_whole_pc_says_mixed()
    {
        using var r = Listening();
        r.Engine.EarsEvent(Line("them", "mixed", "two apps talking at once", 5));
        Assert.Equal("mixed", Assert.Single(r.Recordings.Transcript).App);
    }
}
