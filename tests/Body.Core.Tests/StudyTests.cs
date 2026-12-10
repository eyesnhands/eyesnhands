using System.Text.Json.Nodes;
using Body.Core;

namespace Body.Tests;

public class StudyRulesTests
{
    private static readonly DateTime T = new(2026, 11, 21, 10, 41, 0);

    [Fact]
    public void The_full_log_of_a_stretch_reads_as_02_shows_it()
    {
        var text = StudyRules.Detail(
        [
            new LogLine(T.AddSeconds(30), LogLine.Focus, new JsonObject { ["app"] = "outlook", ["title"] = "New message" }),
            new LogLine(T.AddSeconds(44), LogLine.Click, new JsonObject { ["button"] = "left", ["x"] = 10, ["y"] = 20, ["words"] = "Attach file" }),
            new LogLine(T.AddSeconds(50), LogLine.Typing, new JsonObject { ["keys"] = 40, ["ms"] = 9400 }),
            new LogLine(T.AddSeconds(60), LogLine.Shortcut, new JsonObject { ["keys"] = "Ctrl+Enter" }),
            new LogLine(T.AddSeconds(70), LogLine.Scroll, new JsonObject { ["notches"] = -3 }),
        ]);
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("10:41:30  focus    outlook — New message", lines[0]);
        Assert.Equal("10:41:44  click    outlook — \"Attach file\"", lines[1]);
        Assert.Equal("10:41:50  typing   40 keys in 9 s", lines[2]);
        Assert.Equal("10:42:00  shortcut Ctrl+Enter", lines[3]);
        Assert.Equal("10:42:10  scroll   down 3", lines[4]);
    }

    [Fact]
    public void The_nearest_picture_prefers_the_one_just_before()
    {
        var pictures = new List<(DateTime, string)> { (T.AddSeconds(-50), "a"), (T.AddSeconds(20), "b"), (T.AddMinutes(5), "c") };
        Assert.Equal("a", StudyRules.Nearest(pictures, T)!.Value.File);
        Assert.Equal("b", StudyRules.Nearest(pictures, T.AddSeconds(19))!.Value.File);
        Assert.Null(StudyRules.Nearest([], T));
    }

    [Fact]
    public void A_study_picture_is_shrunk_like_a_window_look()
    {
        var size = StudyRules.ShrinkFor(new SizeI(1920, 1200));
        Assert.True(size.Width <= LookRules.WindowMaxWidth);
        Assert.True(LookRules.Tokens(size.Width, size.Height) <= LookRules.WindowMaxTokens);
        Assert.Equal(new SizeI(600, 400), StudyRules.ShrinkFor(new SizeI(600, 400)));
    }
}

/// <summary>BL-2.2 — study sessions: the full log of a stretch, pictures within the limit.</summary>
public class EngineBl22Tests
{
    private static Rig WithRecordings(int picturesLimit = 40)
    {
        var r = new Rig(x => x.Store.Settings = $$"""{ "picturesPerStudy": {{picturesLimit}} }""");
        var day = new DateTime(2026, 11, 21);
        r.Recordings.Append(new LogLine(day.AddHours(9), LogLine.Focus, new JsonObject { ["app"] = "outlook", ["title"] = "Inbox" }));
        r.Recordings.Append(new LogLine(day.AddHours(9).AddMinutes(2), LogLine.Click, new JsonObject { ["button"] = "left", ["x"] = 1, ["y"] = 2, ["words"] = "Archive" }));
        r.Recordings.Append(new LogLine(day.AddHours(11), LogLine.Focus, new JsonObject { ["app"] = "excel", ["title"] = "Book1" }));
        for (var i = 0; i < 5; i++) r.Recordings.PictureList.Add((day.AddHours(9).AddMinutes(i), $@"C:\rec\p{i}.jpg"));
        return r;
    }

    [Fact]
    public void Detail_gives_the_full_log_of_a_stretch_only()
    {
        using var r = WithRecordings();
        r.Do("study", "begin");
        var a = r.Do("study", "detail", "--from", "2026-11-21T08:59", "--to", "2026-11-21T09:30");
        Assert.Equal("ok", a.Status);
        Assert.Equal("2", r.S(a, "lines"));
        var text = File.ReadAllText(r.S(a, "log"));
        Assert.Contains("\"Archive\"", text);
        Assert.DoesNotContain("excel", text);
    }

    [Fact]
    public void Detail_and_picture_need_an_open_study_session()
    {
        using var r = WithRecordings();
        Assert.Equal("refused", r.Do("study", "detail", "--from", "2026-11-21T09:00", "--to", "2026-11-21T10:00").Status);
        Assert.Equal("refused", r.Do("study", "picture", "--at", "2026-11-21T09:01").Status);
    }

    [Fact]
    public void Each_picture_counts_and_the_limit_hands_out_no_more()
    {
        using var r = WithRecordings(picturesLimit: 2);
        r.Do("study", "begin");
        var first = r.Do("study", "picture", "--at", "2026-11-21T09:01");
        Assert.Equal("ok", first.Status);
        Assert.Equal("1", r.S(first, "picturesUsed"));
        Assert.Equal("2", r.S(first, "picturesLimit"));
        Assert.Equal("2026-11-21T09:01:00", r.S(first, "at"));
        Assert.True(File.Exists(r.S(first, "file")));
        Assert.Equal("ok", r.Do("study", "picture", "--at", "2026-11-21T09:03").Status);
        var third = r.Do("study", "picture", "--at", "2026-11-21T09:04");
        Assert.Equal("limit-reached", third.Status);
        Assert.Equal(2, r.Recordings.Shrunk.Count);
        Assert.Equal("2", r.S(r.Do("study", "end"), "picturesUsed"));
    }

    [Fact]
    public void No_picture_near_the_time_is_not_found_and_not_counted()
    {
        using var r = WithRecordings();
        r.Do("study", "begin");
        Assert.Equal("not-found", r.Do("study", "picture", "--at", "2026-11-21T15:00").Status);
        Assert.Equal("0", r.S(r.Do("study", "end"), "picturesUsed"));
    }

    [Fact]
    public void A_study_picture_is_shrunk_for_viewing()
    {
        using var r = WithRecordings();
        r.Recordings.PictureSizeOf = new SizeI(1920, 1200);
        r.Do("study", "begin");
        var a = r.Do("study", "picture", "--at", "2026-11-21T09:02");
        Assert.True((int)a.Json["tokens"]! <= LookRules.WindowMaxTokens);
        Assert.Equal(StudyRules.ShrinkFor(new SizeI(1920, 1200)), r.Recordings.Shrunk[0].Size);
    }
}
