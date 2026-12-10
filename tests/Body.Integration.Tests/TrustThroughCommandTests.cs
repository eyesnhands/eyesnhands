using System.Text.Json.Nodes;

namespace Body.Integration;

/// <summary>BL-4.1 and BL-4.2 through the real command: job agree, confirm and end; job reset, job runs; the refused reasons.</summary>
[Collection("host")]
public class TrustThroughCommandTests(HostFixture host)
{
    private static JsonObject J(string output) => JsonNode.Parse(output.Trim())!.AsObject();

    private const string Agreement = """
        # Order check

        **What it is:** Check yesterday's orders against the supplier's confirmations.
        **When:** once, at 14:00
        **Alone it may:**
        - send: the confirmation email when every line matches
        **Always parks:** anything that does not match
        **Limits:** 40 looks and 10 minutes a run
        """;

    private async Task<JsonObject> Answered(Func<(int Exit, string Out, string Err, long Ms)> call, string say, Func<string, bool>? which = null)
    {
        var pending = Task.Run(call);
        for (var i = 0; i < 1000 && !(host.Rig.Ui.Showing is { } q && (which?.Invoke(q.Words) ?? true)) && !pending.IsCompleted; i++) await Task.Delay(10);
        if (!pending.IsCompleted) host.Rig.Engine.OwnerSaid(say);
        return J((await pending).Out);
    }

    [Fact]
    public async Task Handing_over_running_with_stops_and_stepping_back()
    {
        var dir = Path.Combine(host.Rig.Work.Root, "notebook", "jobs", "order-check");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "guide.md"), "# Order check");
        File.WriteAllText(Path.Combine(dir, "agreement.md"), Agreement);
        try
        {
            var agree = await Answered(() => host.Run("job", "agree", "order-check"), "yes");
            Assert.Equal("interaction", agree["trust"]!.ToString());

            Assert.Equal(0, host.Run("begin", "--mode", "interaction", "--job", "order-check").Exit);
            var stop = await Answered(() => host.Run("confirm", "--kind", "send", "--step", "Send the order confirmation"), "yes");
            Assert.Equal("yes", stop["answer"]!.ToString());
            var end = await Answered(() => host.Run("end", "--result", "done"), "yes", w => w == "Did it do this the way you would?");
            Assert.True(end["clean"]!.GetValue<bool>());
            Assert.Equal(1, end["cleanRuns"]!.GetValue<int>());
            Assert.Equal("interaction", end["trust"]!.ToString());
            Assert.False(end["promoted"]!.GetValue<bool>());

            var runs = J(host.Run("job", "runs", "order-check").Out);
            Assert.Equal(1, runs["runs"]!.GetValue<int>());
            Assert.Contains("send=yes by owner", File.ReadAllText(runs["file"]!.ToString()));

            var reset = J(host.Run("job", "reset", "order-check", "--why", "the owner corrected the tone").Out);
            Assert.Equal(0, reset["cleanRuns"]!.GetValue<int>());

            var refused = host.Run("begin", "--mode", "autonomous", "--job", "order-check");
            Assert.Equal(1, refused.Exit);
            Assert.Equal("not-earned", J(refused.Out)["reason"]!.ToString());
        }
        finally
        {
            host.Run("end", "--result", "failed");
            host.Rig.Store.State.Jobs.Remove("order-check");
            Directory.Delete(dir, true);
        }
    }
}
