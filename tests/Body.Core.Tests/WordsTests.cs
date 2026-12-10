using System.Text.Json.Nodes;
using Body.Core;

namespace Body.Tests;

public class WordsRulesTests
{
    private static readonly DateTime T = new(2026, 11, 21, 10, 40, 0);
    private static TranscriptLine W(int second, string who, string words, string app = "ms-teams") =>
        new(T.AddSeconds(second), T.AddSeconds(second + 3), who, app, words);

    [Fact]
    public void The_word_list_reads_one_name_per_line_without_its_note()
    {
        var names = WordsRules.Parse(
        [
            "# Words",
            "",
            "The names and terms the owner uses, one per line.",
            "- Fabrikam — the supplier the owner orders parts from",
            "PCN - a penalty charge notice",
            "* Contoso",
            "fabrikam — said twice",
        ]);
        Assert.Equal(["The names and terms the owner uses, one per line.", "Fabrikam", "PCN", "Contoso"], names);
    }

    [Fact]
    public void The_hint_is_the_names_joined_and_kept_short()
    {
        Assert.Equal("Fabrikam, PCN, Contoso", WordsRules.Prompt(["Fabrikam", "PCN", "Contoso"]));
        Assert.True(WordsRules.Prompt(Enumerable.Range(0, 500).Select(i => $"Name{i}").ToList()).Length <= 800);
    }

    [Fact]
    public void Words_are_counted_against_what_is_left_of_the_limit()
    {
        var lines = new List<TranscriptLine> { W(0, "them", "one two three"), W(5, "me", "four five"), W(9, "them", "six seven eight nine") };
        var (handed, words) = WordsRules.Within(lines, 5);
        Assert.Equal(2, handed.Count);
        Assert.Equal(5, words);
        Assert.Empty(WordsRules.Within(lines, 0).Lines);
    }

    [Fact]
    public void The_log_comes_with_its_words_merged_in_by_time()
    {
        var log = new List<LogLine>
        {
            new(T.AddSeconds(-2), LogLine.MicOn, new JsonObject { ["app"] = "ms-teams" }),
            new(T.AddSeconds(30), LogLine.Focus, new JsonObject { ["app"] = "outlook", ["title"] = "New message" }),
            new(T.AddSeconds(44), LogLine.Click, new JsonObject { ["button"] = "left", ["x"] = 1, ["y"] = 1, ["words"] = "Attach file" }),
        };
        var text = WordsRules.Merge(log, [W(5, "them", "Can you send me the invoice for October?"), W(9, "me", "Yes, I'll do it now.")]);
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("10:39:58  mic-on   ms-teams", lines[0]);
        Assert.Equal("10:40:05  them     ms-teams   Can you send me the invoice for October?", lines[1]);
        Assert.Equal("10:40:09  me       ms-teams   Yes, I'll do it now.", lines[2]);
        Assert.Equal("10:40:30  focus    outlook — New message", lines[3]);
        Assert.Equal("10:40:44  click    outlook — \"Attach file\"", lines[4]);
    }

    [Fact]
    public void Each_call_gets_a_line_with_the_words_said_by_each_side()
    {
        var calls = WordsRules.Calls([W(0, "them", "a b c"), W(10, "me", "d e"), W(400, "them", "later call"), W(5, "them", "video words", "chrome")]);
        Assert.Equal(3, calls.Count);
        var first = calls.First(c => c.App == "ms-teams");
        Assert.Equal(2, first.MeWords);
        Assert.Equal(3, first.ThemWords);
        var text = WordsRules.TimelineWithCalls([new LogLine(T, LogLine.Focus, new JsonObject { ["app"] = "outlook", ["title"] = "Inbox" })], [W(0, "them", "a b c"), W(10, "me", "d e")], T.AddMinutes(1));
        Assert.Contains("speech in ms-teams | me 2 words, them 3 words", text);
        Assert.Contains("outlook — Inbox", text);
    }
}

/// <summary>BL-3.3 — studying with words, and the word list.</summary>
public class EngineBl33Tests
{
    private static Rig WithACall(int wordsLimit = 40000)
    {
        var r = new Rig(x => x.Store.Settings = $$"""{ "wordsPerStudy": {{wordsLimit}} }""");
        var t = new DateTime(2026, 11, 21, 10, 40, 0);
        r.Recordings.Append(new LogLine(t.AddSeconds(-2), LogLine.MicOn, new JsonObject { ["app"] = "ms-teams" }));
        r.Recordings.Append(new LogLine(t.AddSeconds(30), LogLine.Focus, new JsonObject { ["app"] = "outlook", ["title"] = "New message" }));
        r.Recordings.AppendTranscript(new TranscriptLine(t.AddSeconds(5), t.AddSeconds(8), "them", "ms-teams", "Can you send me the invoice for October?"));
        r.Recordings.AppendTranscript(new TranscriptLine(t.AddSeconds(9), t.AddSeconds(11), "me", "ms-teams", "Yes, I'll do it now."));
        return r;
    }

    [Fact]
    public void Study_begin_counts_the_words_said_and_the_timeline_shows_the_call()
    {
        using var r = WithACall();
        var a = r.Do("study", "begin");
        Assert.Equal("13", r.S(a, "words"));
        Assert.Equal("40000", r.S(a, "wordsLimit"));
        Assert.Contains("speech in ms-teams | me 5 words, them 8 words", File.ReadAllText(r.S(a, "timeline")));
    }

    [Fact]
    public void Detail_merges_the_words_and_counts_them()
    {
        using var r = WithACall();
        r.Do("study", "begin");
        var a = r.Do("study", "detail", "--from", "2026-11-21T10:39", "--to", "2026-11-21T10:42");
        Assert.Equal("13", r.S(a, "wordsGiven"));
        Assert.Equal("39987", r.S(a, "wordsLeft"));
        var text = File.ReadAllText(r.S(a, "log"));
        Assert.Contains("them     ms-teams   Can you send me the invoice for October?", text);
        Assert.Equal("13", r.S(r.Do("study", "end"), "wordsUsed"));
    }

    [Fact]
    public void At_the_words_limit_the_log_comes_without_its_words()
    {
        using var r = WithACall(wordsLimit: 10);
        r.Do("study", "begin");
        var first = r.Do("study", "detail", "--from", "2026-11-21T10:39", "--to", "2026-11-21T10:42");
        Assert.Equal("8", r.S(first, "wordsGiven"));
        Assert.Equal("2", r.S(first, "wordsLeft"));
        var second = r.Do("study", "detail", "--from", "2026-11-21T10:39", "--to", "2026-11-21T10:42");
        Assert.Equal("0", r.S(second, "wordsGiven"));
        var text = File.ReadAllText(r.S(second, "log"));
        Assert.DoesNotContain("invoice", text);
        Assert.Contains("focus", text);
    }

    [Fact]
    public void No_words_leaves_them_out_and_counts_nothing()
    {
        using var r = WithACall();
        r.Do("study", "begin");
        var a = r.Do("study", "detail", "--from", "2026-11-21T10:39", "--to", "2026-11-21T10:42", "--no-words");
        Assert.Equal("0", r.S(a, "wordsGiven"));
        Assert.DoesNotContain("invoice", File.ReadAllText(r.S(a, "log")));
        Assert.Equal("0", r.S(r.Do("study", "end"), "wordsUsed"));
    }

    [Fact]
    public void Learn_words_hands_the_list_to_the_ears()
    {
        using var r = new Rig();
        var file = Path.Combine(r.Work.Root, "words.md");
        File.WriteAllText(file, "# Words\n\n- Fabrikam — the parts supplier\n- PCN — a penalty charge notice\n");
        var a = r.Engine.HandleAsync(["learn", "words", "--set", "words.md"], new ClientInfo(1, r.Work.Root)).GetAwaiter().GetResult();
        Assert.Equal("ok", a.Status);
        Assert.Equal("2", r.S(a, "words"));
        var prompt = r.Ears.Sent.Last(c => c["cmd"]!.ToString() == "prompt");
        Assert.Equal("Fabrikam, PCN", prompt["prompt"]!.ToString());
        Assert.Equal("Fabrikam, PCN", r.Engine.WordListPrompt());
        Assert.Equal("bad-request", r.Do("learn", "words", "--set", "missing.md").Status);
    }
}
