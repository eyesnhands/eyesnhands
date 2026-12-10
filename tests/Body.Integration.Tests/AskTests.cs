using System.Text.Json.Nodes;

namespace Body.Integration;

/// <summary>BL-1.3 through the real command: confirm waits and ignores what is not the owner; wait reports the owner's choice.</summary>
[Collection("host")]
public class AskTests(HostFixture host)
{
    private static JsonObject J(string output) => JsonNode.Parse(output.Trim())!.AsObject();

    [Fact]
    public async Task Confirm_waits_for_the_owner_and_wait_reports_carry_on_or_end()
    {
        try
        {
            Assert.Equal(0, host.Run("begin", "--mode", "action", "--task", "ask test").Exit);

            // Nobody answers: no-answer, exit code 1, the question still showing.
            var silent = host.Run("confirm", "--kind", "pay", "--step", "Buy the test item", "--wait", "1");
            Assert.Equal("no-answer", J(silent.Out)["status"]!.ToString());
            Assert.Equal(1, silent.Exit);
            Assert.NotNull(host.Rig.Ui.Showing);

            // The same call again, answered by the owner's real keys while the command waits.
            var answered = Task.Run(() => host.Run("confirm", "--kind", "pay", "--step", "Buy the test item", "--wait", "20"));
            await Task.Delay(1500);
            host.Rig.Engine.OwnerSaid("no");
            var a = J((await answered).Out);
            Assert.Equal("no", a["answer"]!.ToString());
            Assert.Equal("owner", a["by"]!.ToString());

            // Giving way, then carrying on.
            host.Rig.Signals.GiveWayNow = true;
            host.Rig.Engine.GiveWay();
            var waiting = Task.Run(() => host.Run("wait"));
            await Task.Delay(1500);
            host.Rig.Engine.OwnerSaid("yes");
            var w = await waiting;
            Assert.Equal(0, w.Exit);
            Assert.Equal("true", J(w.Out)["resumed"]!.ToString());

            // Giving way, then ending.
            host.Rig.Signals.GiveWayNow = true;
            host.Rig.Engine.GiveWay();
            var ending = Task.Run(() => host.Run("wait"));
            await Task.Delay(1500);
            host.Rig.Engine.OwnerSaid("no");
            var e = J((await ending).Out);
            Assert.Equal("false", e["resumed"]!.ToString());
            Assert.Equal("owner", e["ended"]!.ToString());
        }
        finally
        {
            host.Run("end", "--result", "done");
        }
    }
}
