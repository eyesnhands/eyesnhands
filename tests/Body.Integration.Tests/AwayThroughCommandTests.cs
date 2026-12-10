using System.Diagnostics;
using System.Security.Principal;
using System.Text.Json.Nodes;
using Body.Core;
using Body.Host;
using Body.Tests;

namespace Body.Integration;

/// <summary>BL-5.1 and BL-5.2 — away start, wait, stop and report through the real command; wait returns each ended value.</summary>
public sealed class AwayThroughCommandTests : IDisposable
{
    private const string Agreement = """
        # Inbox triage

        **What it is:** Sort the morning email.
        **When:** Every 30 minutes while you are away
        **Alone it may:**
        - send: replies about delivery times
        **Always parks:** refunds
        **Limits:** 40 looks and 10 minutes a run
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "eyesnhands-away-" + Guid.NewGuid().ToString("N"));
    private readonly Rig _rig;
    private readonly PipeServer _server;

    public AwayThroughCommandTests()
    {
        Directory.CreateDirectory(_root);
        _rig = new Rig(x => x.Store.State.Jobs["inbox-triage"] = new JobTrust
        {
            Job = "inbox-triage", Trust = Names.Earned, CleanRuns = 3, Agreed = x.Clock.Now,
            Schedule = "Every 30 minutes while you are away", Fingerprint = AgreementRules.Fingerprint(Agreement),
        });
        var dir = Path.Combine(_rig.Work.Root, "notebook", "jobs", "inbox-triage");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "guide.md"), "# guide");
        File.WriteAllText(Path.Combine(dir, "agreement.md"), Agreement);
        var sid = WindowsIdentity.GetCurrent().User!.Value;
        _server = new PipeServer(Places.PipeName(sid, Path.GetFullPath(_root)), sid, _rig.Engine.HandleAsync, _rig.Log);
        _server.Start();
    }

    public void Dispose()
    {
        _server.Dispose();
        _rig.Dispose();
        try { Directory.Delete(_root, true); } catch (IOException) { }
    }

    private JsonObject Run(params string[] args)
    {
        var psi = new ProcessStartInfo(HostFixture.BodyExe) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        psi.Environment[Places.RootEnv] = _root;
        using var p = Process.Start(psi)!;
        var output = p.StandardOutput.ReadToEnd();
        p.WaitForExit(60_000);
        return JsonNode.Parse(output.Trim())!.AsObject();
    }

    private async Task<JsonObject> Answered(string say, params string[] args)
    {
        var pending = Task.Run(() => Run(args));
        for (var i = 0; i < 1000 && _rig.Ui.Showing is null && !pending.IsCompleted; i++) await Task.Delay(10);
        if (!pending.IsCompleted) _rig.Engine.OwnerSaid(say);
        return await pending;
    }

    [Fact]
    public async Task Start_wait_run_report_and_each_way_it_ends()
    {
        // Started with the owner's real yes; the wait gives the due job.
        var start = await Answered("yes", "away", "start", "--until", "16:00", "--looks", "50");
        Assert.Equal("yes", start["answer"]!.ToString());
        Assert.Equal("inbox-triage", Run("away", "wait")["due"]!.ToString());
        Assert.Equal("ok", Run("begin", "--mode", "autonomous", "--job", "inbox-triage")["status"]!.ToString());
        Assert.Equal("agreement", Run("confirm", "--kind", "send", "--step", "Reply about Friday's delivery")["by"]!.ToString());
        Assert.Equal("park", Run("confirm", "--kind", "pay", "--step", "Pay the courier")["answer"]!.ToString());
        Assert.Equal("ok", Run("end", "--result", "done")["status"]!.ToString());

        // owner-back
        Assert.Equal("owner-back", Run("away", "stop")["ended"]!.ToString());
        Assert.Equal("owner-back", Run("away", "wait")["ended"]!.ToString());
        var report = Run("away", "report");
        Assert.Contains("Pay the courier", File.ReadAllText(report["file"]!.ToString()));

        // until
        await Answered("yes", "away", "start", "--until", "10:00");
        _rig.Clock.Advance(TimeSpan.FromHours(1));
        _rig.Engine.Tick();
        Assert.Equal("until", Run("away", "wait")["ended"]!.ToString());

        // blocked
        _rig.Clock.Advance(TimeSpan.FromMinutes(1));
        await Answered("yes", "away", "start", "--until", "23:00");
        _rig.Engine.SessionLocked();
        Assert.Equal("blocked", Run("away", "wait")["ended"]!.ToString());

        // no-claude: a job came due and nobody asked for it for 15 minutes
        await Answered("yes", "away", "start", "--until", "23:00");
        Assert.Equal("inbox-triage", Run("away", "wait")["due"]!.ToString());
        _rig.Clock.Advance(TimeSpan.FromMinutes(16));
        _rig.Engine.Tick();
        Assert.Equal("no-claude", Run("away", "wait")["ended"]!.ToString());

        // limit
        await Answered("yes", "away", "start", "--until", "23:00", "--looks", "1");
        Run("begin", "--mode", "autonomous", "--job", "inbox-triage");
        Run("look");
        Assert.Equal("limit", Run("away", "wait")["ended"]!.ToString());

        // stopped
        await Answered("yes", "away", "start", "--until", "23:00");
        _rig.Signals.StopNow = true;
        _rig.Engine.KillSwitch();
        Assert.Equal("stopped", _rig.Store.State.AwayHistory.Last().EndedWhy);
        _rig.Engine.Rearm();
    }
}
