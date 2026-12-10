using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json.Nodes;
using Body.Core;
using Body.Host;
using Body.Tests;

namespace Body.Integration;

/// <summary>
/// A real body host channel (the pipe server) carrying a real engine on stand-in edges, and the real
/// body command run as its own process, as Claude Code runs it.
/// </summary>
public sealed class HostFixture : IDisposable
{
    public Rig Rig { get; }
    public string Root { get; }
    public string PipeName { get; }
    private readonly PipeServer _server;

    public HostFixture()
    {
        Root = Path.Combine(Path.GetTempPath(), "eyesnhands-it", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        Rig = new Rig();
        var sid = WindowsIdentity.GetCurrent().User!.Value;
        PipeName = Places.PipeName(sid, Path.GetFullPath(Root));
        _server = new PipeServer(PipeName, sid, Rig.Engine.HandleAsync, Rig.Log);
        _server.Start();
    }

    public static string BodyExe
    {
        get
        {
            var here = AppContext.BaseDirectory;
            var local = Path.Combine(here, "body.exe");
            if (File.Exists(local)) return local;
            var dir = new DirectoryInfo(here);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "claude-body.sln"))) dir = dir.Parent;
            var config = here.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}") ? "Release" : "Debug";
            return Path.Combine(dir!.FullName, "src", "Body.Cli", "bin", config, "net10.0-windows", "body.exe");
        }
    }

    /// <summary>Runs the body command with the given arguments; the developer root points it at this fixture's channel.</summary>
    public (int Exit, string Out, string Err, long Ms) RunWith(string? root, string? stdin, params string[] args)
    {
        var psi = new ProcessStartInfo(BodyExe)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            RedirectStandardInput = stdin is not null, CreateNoWindow = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        psi.Environment[Places.RootEnv] = root ?? Root;
        var sw = Stopwatch.StartNew();
        using var p = Process.Start(psi)!;
        if (stdin is not null) { p.StandardInput.Write(stdin); p.StandardInput.Close(); }
        var output = p.StandardOutput.ReadToEnd();
        var err = p.StandardError.ReadToEnd();
        p.WaitForExit(30_000);
        return (p.ExitCode, output, err, sw.ElapsedMilliseconds);
    }

    public (int Exit, string Out, string Err, long Ms) Run(params string[] args) => RunWith(null, null, args);

    public void Dispose()
    {
        _server.Dispose();
        Rig.Dispose();
        try { Directory.Delete(Root, true); } catch (IOException) { }
    }
}

[CollectionDefinition("host", DisableParallelization = true)]
public class HostCollection : ICollectionFixture<HostFixture>;

[Collection("host")]
public class ChannelTests(HostFixture host)
{
    private static JsonObject OneLine(string output)
    {
        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Single(lines);
        var o = JsonNode.Parse(lines[0]) as JsonObject;
        Assert.NotNull(o);
        Assert.True(o!.ContainsKey("status"));
        return o;
    }

    [Fact]
    public void Status_comes_back_as_one_line_of_json_with_exit_code_0()
    {
        var (exit, output, _, _) = host.Run("status");
        var o = OneLine(output);
        Assert.Equal("ok", o["status"]!.ToString());
        Assert.Equal(0, exit);
        Assert.Equal(2, o["screens"]!.AsArray().Count);
    }

    [Fact]
    public void Every_verb_answers_one_line_with_a_status_and_exit_code_0_only_on_ok()
    {
        string[][] calls =
        [
            ["status"], ["host", "start"], ["look"], ["find", "Save"], ["hear"], ["move", "L1:1,1"], ["click", "L1:1,1"],
            ["drag", "L1:1,1", "L1:2,2"], ["scroll", "L1:1,1", "down"], ["type", "hi"], ["press", "enter"],
            ["confirm", "--kind", "send", "--step", "x"], ["wait"], ["notify", "hello"], ["learn", "start"], ["learn", "stop"],
            ["study", "begin"], ["study", "end"], ["job", "list"], ["away", "stop"], ["end", "--result", "done"], ["frobnicate"],
        ];
        foreach (var call in calls)
        {
            var (exit, output, _, _) = host.Run(call);
            var o = OneLine(output);
            var ok = o["status"]!.ToString() == "ok";
            Assert.True(ok ? exit == 0 : exit == 1, $"{string.Join(' ', call)} → {output} exit {exit}");
        }
    }

    [Fact]
    public void A_run_through_the_command()
    {
        try
        {
            var begin = OneLine(host.Run("begin", "--mode", "action", "--task", "Tell me what is on my screens").Out);
            Assert.True(begin["status"]!.ToString() == "ok", begin.ToJsonString());
            var second = host.Run("begin", "--mode", "action", "--task", "a second session");
            Assert.True(OneLine(second.Out)["status"]!.ToString() == "busy", second.Out);
            Assert.Equal(1, second.Exit);
            var lookRun = host.Run("look", "map");
            var look = OneLine(lookRun.Out);
            Assert.True(look["kind"]?.ToString() == "map", lookRun.Out);
            Assert.True(File.Exists(look["file"]!.ToString()));
        }
        finally
        {
            var end = host.Run("end", "--result", "done");
            Assert.True(end.Exit == 0, end.Out);
        }
        var refused = host.Run("look");
        Assert.Equal("refused", OneLine(refused.Out)["status"]!.ToString());
        Assert.Equal("no-run", OneLine(refused.Out)["reason"]!.ToString());
        Assert.Equal(1, refused.Exit);
    }

    [Fact]
    public void With_no_host_the_answer_is_no_host_at_once()
    {
        var nowhere = Path.Combine(Path.GetTempPath(), "eyesnhands-nohost-" + Guid.NewGuid().ToString("N"));
        var (exit, output, _, ms) = host.RunWith(nowhere, null, "look", "map");
        Assert.Equal("no-host", OneLine(output)["status"]!.ToString());
        Assert.Equal(1, exit);
        Assert.True(ms < 2500, $"took {ms} ms");
    }

    [Fact]
    public void No_arguments_prints_usage_and_a_bad_request()
    {
        var (exit, output, err, _) = host.Run();
        Assert.Equal("bad-request", OneLine(output)["status"]!.ToString());
        Assert.Equal(1, exit);
        Assert.Contains("body <verb>", err);
    }

    [Fact]
    public void The_session_start_hook_adds_the_mode_to_the_context()
    {
        var (exit, output, _, _) = host.RunWith(null, """{"session_id":"abc","hook_event_name":"SessionStart","source":"startup"}""", "hook", "session-start");
        Assert.Equal(0, exit);
        var o = JsonNode.Parse(output.Trim())!.AsObject();
        Assert.Equal("SessionStart", o["hookSpecificOutput"]!["hookEventName"]!.ToString());
        Assert.Contains("mode ready", o["hookSpecificOutput"]!["additionalContext"]!.ToString());
    }

    [Fact]
    public void The_session_start_hook_never_fails_without_a_host()
    {
        var nowhere = Path.Combine(Path.GetTempPath(), "eyesnhands-nohost-" + Guid.NewGuid().ToString("N"));
        var (exit, output, _, _) = host.RunWith(nowhere, """{"session_id":"abc"}""", "hook", "session-start");
        Assert.Equal(0, exit);
        Assert.Contains("not running", output);
    }

    // ───────────── the channel refuses other Windows users (D-28) ─────────────

    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool ImpersonateAnonymousToken(IntPtr thread);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool RevertToSelf();
    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentThread();

    [Fact]
    public void The_channel_refuses_a_program_run_by_another_windows_user()
    {
        Exception? caught = null;
        var t = new Thread(() =>
        {
            Assert.True(ImpersonateAnonymousToken(GetCurrentThread()), "could not take the anonymous identity");
            try
            {
                using var pipe = new NamedPipeClientStream(".", host.PipeName, PipeDirection.InOut);
                pipe.Connect(2000);
            }
            catch (Exception ex) { caught = ex; }
            finally { RevertToSelf(); }
        });
        t.Start();
        t.Join();
        Assert.IsType<UnauthorizedAccessException>(caught);
    }

    [Fact]
    public void The_owner_can_open_the_channel()
    {
        using var pipe = new NamedPipeClientStream(".", host.PipeName, PipeDirection.InOut);
        pipe.Connect(2000);
        Assert.True(pipe.IsConnected);
    }
}

[Collection("host")]
public class ChannelStressTests(HostFixture host)
{
    [Fact]
    public void Many_calls_in_a_row_all_reach_the_host()
    {
        var bad = new List<string>();
        for (var i = 0; i < 30; i++)
        {
            var r = host.Run("status");
            if (!r.Out.Contains("\"ok\"")) bad.Add($"{i}: {r.Out.Trim()} {r.Err.Trim()}");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }
}

