using System.Text.Json.Nodes;

namespace Body.Integration;

/// <summary>BL-7.1 through the real command: a routine's Action run with its blanks, its record, the job list's new fields.</summary>
[Collection("host")]
public class RoutinesThroughCommandTests(HostFixture host)
{
    private static JsonObject J(string output) => JsonNode.Parse(output.Trim())!.AsObject();

    private const string Guide = """
        ---
        name: invoice-run
        title: Monthly invoice
        description: Copy last month's invoice, change the month, save the PDF
        blanks: month (the month to do, such as Dec 2026)
        ---
        # Monthly invoice

        1. Copy last month's invoice.
        """;

    [Fact]
    public void A_routine_runs_with_its_blanks_and_is_listed_with_them()
    {
        var dir = Path.Combine(host.Rig.Work.Root, "notebook", "jobs", "invoice-run");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "guide.md"), Guide);
        try
        {
            var missing = host.Run("begin", "--mode", "action", "--job", "invoice-run");
            Assert.Equal(1, missing.Exit);
            Assert.Contains("month=", J(missing.Out)["message"]!.ToString());

            var begin = host.Run("begin", "--mode", "action", "--job", "invoice-run", "--fill", "month=Dec 2026");
            Assert.Equal(0, begin.Exit);
            Assert.Equal("Dec 2026", J(begin.Out)["filled"]!["month"]!.ToString());
            Assert.Equal("Dec 2026", J(host.Run("status").Out)["run"]!["filled"]!["month"]!.ToString());

            var end = J(host.Run("end", "--result", "done").Out);
            Assert.Equal("ok", end["status"]!.ToString());
            Assert.False(end.ContainsKey("clean"));

            var j = J(host.Run("job", "list").Out)["jobs"]!.AsArray().Single(x => x!["job"]!.ToString() == "invoice-run")!;
            Assert.Equal("Monthly invoice", j["title"]!.ToString());
            Assert.Equal("month", j["blanks"]!.AsArray().Single()!.ToString());
            Assert.Equal(1, j["runs"]!.GetValue<int>());
            Assert.Equal("seen", j["trust"]!.ToString());

            var runs = J(host.Run("job", "runs", "invoice-run").Out);
            Assert.Contains("for month=Dec 2026", File.ReadAllText(runs["file"]!.ToString()));
        }
        finally
        {
            host.Run("end", "--result", "failed");
            host.Rig.Store.State.Jobs.Remove("invoice-run");
            Directory.Delete(dir, true);
        }
    }
}
