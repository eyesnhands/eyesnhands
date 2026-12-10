using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Body.Core;
using Body.Host;
using Body.Tests;

namespace Body.Integration;

/// <summary>BL-3.1 — the ears worker and the host over their channel (03 §12): lines arrive; the worker starts and stops with the host.</summary>
public class EarsWorkerTests
{
    private static string RepoRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "claude-body.sln"))) dir = dir.Parent;
            return dir!.FullName;
        }
    }

    private static string Config => AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}") ? "Release" : "Debug";
    internal static string EarsExe => Path.Combine(RepoRoot, "src", "Body.Ears", "bin", Config, "net10.0-windows", "eyesnhands-ears.exe");
    internal static string Sample => Path.Combine(RepoRoot, "src", "Body.Ears", "sample", "sample-speech.wav");
    internal const string TinyModel = @"C:\tmp\ebody-models\ggml-tiny.bin";

    private static Process Start(params string[] args)
    {
        var psi = new ProcessStartInfo(EarsExe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
        foreach (var a in args) psi.ArgumentList.Add(a);
        var p = Process.Start(psi)!;
        p.BeginErrorReadLine();
        return p;
    }

    private static List<JsonObject> ReadUntil(Process p, Func<JsonObject, bool> done, TimeSpan timeout)
    {
        var events = new List<JsonObject>();
        var reader = Task.Run(() =>
        {
            string? line;
            while ((line = p.StandardOutput.ReadLine()) is not null)
            {
                if (JsonNode.Parse(line) is not JsonObject o) continue;
                lock (events) events.Add(o);
                if (done(o)) return;
            }
        });
        reader.Wait(timeout);
        lock (events) return events.ToList();
    }

    [Fact]
    public void Lines_come_back_over_the_channel_with_the_engine_stand_in()
    {
        using var p = Start("--engine", "fake", "--from-wav", Sample);
        p.StandardInput.WriteLine("{\"cmd\":\"load\",\"model\":\"unused\"}");
        p.StandardInput.Flush();
        var events = ReadUntil(p, e => e["evt"]?.ToString() == "line", TimeSpan.FromSeconds(30));
        Assert.Equal("ready", events[0]["evt"]!.ToString());
        Assert.Contains(events, e => e["evt"]!.ToString() == "speech");
        var line = events.Last(e => e["evt"]!.ToString() == "line");
        var t = TranscriptLine.FromJson(line)!;
        Assert.Equal("them", t.Who);
        Assert.Equal("test-player", t.App);
        Assert.StartsWith("fake words 1", t.Words);
        Assert.True(t.Until > t.At);
        p.StandardInput.Close();
        Assert.True(p.WaitForExit(10_000), "the worker leaves when the host closes the channel");
    }

    [Fact]
    public void The_real_engine_writes_the_words_of_the_sample()
    {
        if (!File.Exists(TinyModel)) return; // the developer's model cache; the speed test of setup covers installed PCs
        using var p = Start("--from-wav", Sample);
        p.StandardInput.WriteLine(new JsonObject { ["cmd"] = "load", ["model"] = TinyModel, ["language"] = "auto" }.ToJsonString());
        p.StandardInput.Flush();
        var events = ReadUntil(p, e => e["evt"]?.ToString() == "line" && e["words"]!.ToString().Contains("accounts", StringComparison.OrdinalIgnoreCase), TimeSpan.FromSeconds(90));
        var words = string.Join(" ", events.Where(e => e["evt"]!.ToString() == "line").Select(e => e["words"]!.ToString()));
        Assert.Contains("invoice", words, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("October", words, StringComparison.OrdinalIgnoreCase);
        p.StandardInput.Close();
        p.WaitForExit(10_000);
    }

    private static void Send(Process p, JsonObject cmd)
    {
        p.StandardInput.WriteLine(cmd.ToJsonString());
        p.StandardInput.Flush();
    }

    private static JsonObject App(int pid, string app) => new() { ["pid"] = pid, ["app"] = app };

    [Fact]
    public void The_microphone_opens_on_this_pc()
    {
        // D-144: the microphone failed to open on every PC (Build() where BuildAsync() was needed).
        using var p = Start("--engine", "fake");
        Send(p, new JsonObject { ["cmd"] = "load", ["model"] = "unused" });
        var first = ReadUntil(p, e => e["evt"]?.ToString() == "sessions", TimeSpan.FromSeconds(15));
        var sessions = first.LastOrDefault(e => e["evt"]?.ToString() == "sessions");
        if (sessions?["micPresent"]?.GetValue<bool>() != true) { p.Kill(); return; } // a PC with no microphone
        Send(p, new JsonObject { ["cmd"] = "sources", ["mic"] = true, ["apps"] = new JsonArray() });
        var events = ReadUntil(p, e => e["evt"]?.ToString() == "error", TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(events, e => e["evt"]?.ToString() == "error");
        p.StandardInput.Close();
        p.WaitForExit(10_000);
    }

    /// <summary>
    /// D-143, on real sound devices: a call's sound is silent to hearing app by app, and is heard through
    /// the whole PC's sound. It plays the sample aloud, so it runs only with EYESNHANDS_SOUND_TESTS=1.
    /// </summary>
    [Fact]
    public void A_calls_sound_is_heard_through_the_whole_pc_and_not_app_by_app()
    {
        if (Environment.GetEnvironmentVariable("EYESNHANDS_SOUND_TESTS") != "1") return;
        using var player = Start("--play-as-call", Sample, "25");
        var playing = ReadUntil(player, e => e["evt"]?.ToString() == "playing", TimeSpan.FromSeconds(10));
        var pid = playing.Single(e => e["evt"]?.ToString() == "playing")["pid"]!.GetValue<int>();
        try
        {
            using var ears = Start("--engine", "fake");
            var events = new List<JsonObject>();
            var reader = Task.Run(() =>
            {
                string? text;
                while ((text = ears.StandardOutput.ReadLine()) is not null)
                    if (JsonNode.Parse(text) is JsonObject o) lock (events) events.Add(o);
            });
            List<TranscriptLine> Lines() { lock (events) return events.Where(e => e["evt"]?.ToString() == "line").Select(e => TranscriptLine.FromJson(e)!).ToList(); }

            Send(ears, new JsonObject { ["cmd"] = "load", ["model"] = "unused" });
            Send(ears, new JsonObject { ["cmd"] = "sources", ["mic"] = false, ["apps"] = new JsonArray(App(pid, "eyesnhands-ears")) });
            Thread.Sleep(6000);
            Assert.Empty(Lines()); // what Windows does with a call's stream heard on its own

            Send(ears, new JsonObject
            {
                ["cmd"] = "sources", ["mic"] = false, ["apps"] = new JsonArray(),
                ["call"] = new JsonObject { ["app"] = "eyesnhands-ears", ["label"] = "test-call" },
            });
            var until = DateTime.UtcNow.AddSeconds(15);
            while (Lines().Count == 0 && DateTime.UtcNow < until) Thread.Sleep(100);
            var line = Assert.Single(Lines().Take(1));
            Assert.Equal("them", line.Who);
            Assert.Equal("test-call", line.App);
            ears.StandardInput.Close();
            ears.WaitForExit(10_000);
            reader.Wait(5_000);
        }
        finally
        {
            if (!player.HasExited) player.Kill();
        }
    }

    [Fact]
    public void The_worker_writes_no_sound_to_disk()
    {
        var before = Directory.GetFiles(Path.GetTempPath(), "*.wav", SearchOption.TopDirectoryOnly).Length;
        using var p = Start("--engine", "fake", "--from-wav", Sample);
        p.StandardInput.WriteLine("{\"cmd\":\"load\",\"model\":\"unused\"}");
        p.StandardInput.Flush();
        ReadUntil(p, e => e["evt"]?.ToString() == "line", TimeSpan.FromSeconds(30));
        p.StandardInput.Close();
        p.WaitForExit(10_000);
        Assert.Equal(before, Directory.GetFiles(Path.GetTempPath(), "*.wav", SearchOption.TopDirectoryOnly).Length);
        var workerDir = Path.GetDirectoryName(EarsExe)!;
        Assert.Empty(Directory.GetFiles(workerDir, "*.wav"));
    }

    [Fact]
    public void A_model_that_fails_its_fingerprint_is_never_loaded()
    {
        using var rig = new Rig();
        var models = Path.Combine(rig.Work.Root, "models");
        Directory.CreateDirectory(models);
        File.WriteAllText(Path.Combine(models, "ggml-test.bin"), "a model that was changed");
        File.WriteAllText(Path.Combine(models, "model.json"), new JsonObject { ["name"] = "test", ["file"] = "ggml-test.bin", ["sha256"] = new string('0', 64) }.ToJsonString());
        using var ears = new EarsHost(rig.Engine, rig.Log, Path.GetDirectoryName(EarsExe)!, models, () => null);
        ears.Start();
        var s = rig.Do("status");
        Assert.Equal("fault", rig.S(s, "ears"));
        Assert.Equal("no-model", rig.S(s, "earsWhy"));
        Assert.Contains(rig.Log.Lines, l => l.Contains("does not match its fingerprint"));
    }

    [Fact]
    public void The_host_starts_the_worker_and_its_lines_reach_the_transcript()
    {
        using var rig = new Rig();
        rig.Do("learn", "start");
        var models = Path.Combine(rig.Work.Root, "models");
        Directory.CreateDirectory(models);
        var model = Path.Combine(models, "ggml-test.bin");
        File.WriteAllText(model, "stand-in model");
        File.WriteAllText(Path.Combine(models, "model.json"), new JsonObject { ["name"] = "test", ["file"] = "ggml-test.bin", ["sha256"] = ModelCheck.Sha256Of(model) }.ToJsonString());
        Environment.SetEnvironmentVariable("EYESNHANDS_EARS_ARGS", $"--engine|fake|--from-wav|{Sample}");
        try
        {
            using var ears = new EarsHost(rig.Engine, rig.Log, Path.GetDirectoryName(EarsExe)!, models, () => null);
            ears.Start();
            var until = DateTime.UtcNow.AddSeconds(30);
            while (rig.Recordings.Transcript.Count == 0 && DateTime.UtcNow < until) Thread.Sleep(100);
            Assert.NotEmpty(rig.Recordings.Transcript);
            Assert.Equal("on", rig.S(rig.Do("status"), "ears"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("EYESNHANDS_EARS_ARGS", null);
        }
        Assert.DoesNotContain(rig.Log.Lines, l => l.Contains("fake words"));
    }
}
