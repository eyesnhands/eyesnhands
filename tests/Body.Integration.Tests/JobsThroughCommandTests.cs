using System.Text.Json.Nodes;

namespace Body.Integration;

/// <summary>BL-2.3 — the job list and job drop contract, through the real command.</summary>
[Collection("host")]
public class JobsThroughCommandTests(HostFixture host)
{
    [Fact]
    public void Job_list_and_job_drop()
    {
        var dir = Path.Combine(host.Rig.Work.Root, "notebook", "jobs", "pcn-check");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "guide.md"), "# PCN check");
        try
        {
            var list = host.Run("job", "list");
            Assert.Equal(0, list.Exit);
            var jobs = JsonNode.Parse(list.Out.Trim())!["jobs"]!.AsArray();
            var j = jobs.Single(x => x!["job"]!.ToString() == "pcn-check")!;
            foreach (var field in new[] { "trust", "cleanRuns", "agreed", "schedule", "lastRun" }) Assert.True(j.AsObject().ContainsKey(field), field);
            Assert.Equal("seen", j["trust"]!.ToString());

            var drop = host.Run("job", "drop", "pcn-check");
            Assert.Equal(0, drop.Exit);
            Assert.Equal("seen", JsonNode.Parse(drop.Out.Trim())!["trust"]!.ToString());

            var missing = host.Run("job", "drop", "no-such-job");
            Assert.Equal(1, missing.Exit);
            Assert.Equal("bad-request", JsonNode.Parse(missing.Out.Trim())!["status"]!.ToString());
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
