using System.Drawing;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json.Nodes;
using Body.Core;
using Body.Host;

namespace Body.Integration;

/// <summary>BL-2.1 — the recordings in the private store, and the study hand-out through the command.</summary>
public class RecordingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "eyesnhands-rec-tests", Guid.NewGuid().ToString("N"));

    public RecordingsTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try
        {
            var sec = new DirectorySecurity();
            sec.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            foreach (var d in Directory.Exists(_dir) ? new[] { _dir } : []) new DirectoryInfo(d).SetAccessControl(sec);
            Directory.Delete(_dir, true);
        }
        catch (Exception) { }
    }

    [Fact]
    public void Claude_codes_user_cannot_read_the_private_store()
    {
        using var id = WindowsIdentity.GetCurrent();
        if (new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator))
            return; // run with admin rights, as the host is: this check is for programs without them (Claude Code)
        var store = Path.Combine(_dir, "private");
        Directory.CreateDirectory(Path.Combine(store, "recordings", "2026-11-21"));
        var log = Path.Combine(store, "recordings", "2026-11-21", "log.jsonl");
        File.WriteAllText(log, "{\"at\":\"2026-11-21T09:00:00.000\",\"kind\":\"focus\"}\n");
        StoreGuard.Private(store);
        Assert.Throws<UnauthorizedAccessException>(() => File.ReadAllText(log));
        Assert.Throws<UnauthorizedAccessException>(() => Directory.GetFiles(store));
        // Put it back so the test can tidy up.
        var sec = new DirectorySecurity();
        sec.AddAccessRule(new FileSystemAccessRule(id.User!, FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(store).SetAccessControl(sec);
    }

    [Fact]
    public void The_log_is_appended_read_back_and_forgotten_for_good()
    {
        var rec = new RecordingStore(_dir);
        var t = new DateTime(2026, 11, 21, 9, 0, 0);
        rec.Append(new LogLine(t, LogLine.Focus, new JsonObject { ["app"] = "outlook", ["title"] = "Inbox" }));
        rec.Append(new LogLine(t.AddMinutes(10), LogLine.Typing, new JsonObject { ["keys"] = 5, ["ms"] = 900 }));
        rec.Append(new LogLine(t.AddMinutes(40), LogLine.Idle, []));
        Assert.Equal([t.Date], rec.Days());
        Assert.Equal(3, rec.Read(t.Date, t.Date.AddDays(1)).Count);
        var (lines, _) = rec.Forget(t.AddMinutes(5), t.AddMinutes(20));
        Assert.Equal(1, lines);
        Assert.Equal(["focus", "idle"], rec.Read(t.Date, t.Date.AddDays(1)).Select(l => l.Kind));
        var raw = File.ReadAllText(Path.Combine(_dir, "recordings", "2026-11-21", "log.jsonl"));
        Assert.DoesNotContain("typing", raw);
    }

    [Fact]
    public void A_picture_that_shows_no_change_is_not_kept()
    {
        var rec = new RecordingStore(_dir);
        var t = new DateTime(2026, 11, 21, 9, 0, 0);
        using var a = new Bitmap(800, 600);
        using (var g = Graphics.FromImage(a)) { g.Clear(Color.White); g.FillRectangle(Brushes.Navy, 50, 50, 300, 200); }
        using var same = (Bitmap)a.Clone();
        using var other = new Bitmap(800, 600);
        using (var g = Graphics.FromImage(other)) { g.Clear(Color.White); g.FillRectangle(Brushes.DarkRed, 300, 200, 400, 300); }
        Assert.True(rec.SavePicture(t, a));
        Assert.False(rec.SavePicture(t.AddSeconds(30), same));
        Assert.True(rec.SavePicture(t.AddSeconds(60), other));
        Assert.Equal(2, rec.Pictures(t.Date, t.Date.AddDays(1)).Count);
        Assert.Equal(1, rec.Forget(t.AddSeconds(50), t.AddSeconds(70)).Pictures);
    }

    [Fact]
    public void The_trimmer_deletes_old_days_and_leaves_no_empty_folders()
    {
        var rec = new RecordingStore(_dir);
        var old = new DateTime(2026, 10, 1, 9, 0, 0);
        rec.Append(new LogLine(old, LogLine.Focus, new JsonObject { ["app"] = "a", ["title"] = "b" }));
        rec.Append(new LogLine(new DateTime(2026, 11, 21, 9, 0, 0), LogLine.Focus, new JsonObject { ["app"] = "a", ["title"] = "b" }));
        foreach (var f in TrimRules.ToDelete(rec.Files(), new DateTime(2026, 11, 21), 14, 90, long.MaxValue)) rec.Delete(f);
        Assert.Equal([new DateTime(2026, 11, 21)], rec.Days());
        Assert.False(Directory.Exists(Path.Combine(_dir, "recordings", "2026-10-01")));
    }

    [Fact]
    public void The_words_at_a_click_are_the_line_under_it()
    {
        var reader = new Body.Tests.FakeReader();
        reader.Add(100, 100, "Attach file");
        reader.Add(100, 300, "Send");
        Assert.Equal("Attach file", WatcherHost.WordsAt(reader.Lines, new PointI(120, 108)));
        Assert.Null(WatcherHost.WordsAt(reader.Lines, new PointI(700, 700)));
    }
}

[Collection("host")]
public class StudyThroughCommandTests(HostFixture host)
{
    [Fact]
    public void Study_begin_hands_over_the_timeline_file()
    {
        var day = host.Rig.Clock.Now.Date;
        host.Rig.Recordings.Append(new LogLine(day.AddHours(9), LogLine.Focus, new JsonObject { ["app"] = "excel", ["title"] = "Invoices.xlsx" }));
        host.Rig.Recordings.Append(new LogLine(day.AddHours(9).AddMinutes(1), LogLine.Shortcut, new JsonObject { ["keys"] = "Ctrl+S" }));
        try
        {
            var run = host.Run("study", "begin");
            var begin = JsonNode.Parse(run.Out.Trim())!.AsObject();
            Assert.True(begin["status"]!.ToString() == "ok", run.Out);
            var file = begin["timeline"]!.ToString();
            Assert.Contains("excel — Invoices.xlsx", File.ReadAllText(file));
            Assert.Contains("Ctrl+S", File.ReadAllText(file));
            Assert.Equal("busy", JsonNode.Parse(host.Run("begin", "--mode", "action", "--task", "x").Out.Trim())!["status"]!.ToString());
            var detail = JsonNode.Parse(host.Run("study", "detail", "--from", Times.Show(day.AddHours(8)), "--to", Times.Show(day.AddHours(10))).Out.Trim())!;
            Assert.Equal("ok", detail["status"]!.ToString());
            Assert.Contains("shortcut Ctrl+S", File.ReadAllText(detail["log"]!.ToString()));
            Assert.Equal("not-found", JsonNode.Parse(host.Run("study", "picture", "--at", Times.Show(day.AddHours(9))).Out.Trim())!["status"]!.ToString());
        }
        finally
        {
            Assert.Equal(0, host.Run("study", "end").Exit);
        }
    }
}
