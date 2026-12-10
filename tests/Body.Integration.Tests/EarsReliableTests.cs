using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Body.Core;
using Body.Host;
using Body.Tests;

namespace Body.Integration;

/// <summary>BL-3.2 — the worker keeps up or says so; it is started again; after three failures in an hour it stays off.</summary>
public class EarsReliableTests
{
    [Fact]
    public void Beyond_the_waiting_limit_the_oldest_speech_is_dropped_and_said_so()
    {
        var psi = new ProcessStartInfo(EarsWorkerTests.EarsExe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
        foreach (var a in new[] { "--engine", "slow-fake", "--from-wav", EarsWorkerTests.Sample }) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        p.BeginErrorReadLine();
        p.StandardInput.WriteLine("{\"cmd\":\"load\",\"model\":\"unused\",\"maxWaitingSeconds\":2}");
        p.StandardInput.Flush();
        var events = new List<JsonObject>();
        var reader = Task.Run(() =>
        {
            string? line;
            while ((line = p.StandardOutput.ReadLine()) is not null)
            {
                if (JsonNode.Parse(line) is JsonObject o) lock (events) events.Add(o);
                if (line.Contains("\"missed\"")) return;
            }
        });
        reader.Wait(TimeSpan.FromSeconds(30));
        p.StandardInput.Close();
        p.WaitForExit(10_000);
        var missed = events.FirstOrDefault(e => e["evt"]?.ToString() == "missed");
        Assert.NotNull(missed);
        Assert.True(missed!["seconds"]!.GetValue<int>() >= 1);
    }

    [Fact]
    public void A_failing_worker_is_started_again_and_after_three_failures_in_an_hour_the_ears_stay_off()
    {
        using var rig = new Rig();
        rig.Do("learn", "start");
        var models = Path.Combine(rig.Work.Root, "models");
        Directory.CreateDirectory(models);
        var model = Path.Combine(models, "ggml-test.bin");
        File.WriteAllText(model, "stand-in model");
        File.WriteAllText(Path.Combine(models, "model.json"), new JsonObject { ["name"] = "test", ["file"] = "ggml-test.bin", ["sha256"] = ModelCheck.Sha256Of(model) }.ToJsonString());
        // A worker that fails at once: its speed test is given nothing to test.
        Environment.SetEnvironmentVariable("EYESNHANDS_EARS_ARGS", "--speed-test|nothing|nothing");
        try
        {
            using var ears = new EarsHost(rig.Engine, rig.Log, Path.GetDirectoryName(EarsWorkerTests.EarsExe)!, models, () => null);
            ears.Start();
            var until = DateTime.UtcNow.AddSeconds(30);
            while (!rig.Log.Lines.Any(l => l.Contains("three failures in an hour")) && DateTime.UtcNow < until) Thread.Sleep(100);
        }
        finally
        {
            Environment.SetEnvironmentVariable("EYESNHANDS_EARS_ARGS", null);
        }
        Assert.Equal(3, rig.Log.Lines.Count(l => l.Contains("ears: the worker stopped")));
        var s = rig.Do("status");
        Assert.Equal("fault", rig.S(s, "ears"));
        Assert.Equal("down", rig.S(s, "earsWhy"));
        Assert.Contains("Ears off after three failures. Turn them on again from the menu.", rig.Ui.Notices);
    }

    [Fact]
    public void Forget_removes_the_transcript_lines_of_the_stretch()
    {
        var dir = Path.Combine(Path.GetTempPath(), "eyesnhands-forget-" + Guid.NewGuid().ToString("N"));
        try
        {
            var rec = new RecordingStore(dir);
            var t = new DateTime(2026, 11, 21, 10, 41, 0);
            rec.AppendTranscript(new TranscriptLine(t, t.AddSeconds(3), "them", "ms-teams", "first"));
            rec.AppendTranscript(new TranscriptLine(t.AddMinutes(30), t.AddMinutes(30).AddSeconds(3), "me", "ms-teams", "second"));
            Assert.Equal(1, rec.ForgetTranscript(t.AddSeconds(-10), t.AddMinutes(5)));
            Assert.Equal(["second"], rec.ReadTranscript(t.Date, t.Date.AddDays(1)).Select(l => l.Words));
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }
}
