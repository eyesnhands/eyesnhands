using Body.Core;

namespace Body.Tests;

/// <summary>BL-2.3 — the job list from the trust record and the notebook's guides; dropping a job.</summary>
public class EngineBl23Tests
{
    private static void Guide(Rig r, string job)
    {
        var dir = Path.Combine(r.Work.Root, "notebook", "jobs", job);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "guide.md"), "# " + job);
    }

    [Fact]
    public void A_job_with_a_guide_is_listed_as_seen()
    {
        using var r = new Rig();
        Assert.Empty(r.Do("job", "list").Json["jobs"]!.AsArray());
        Guide(r, "inbox-triage");
        var jobs = r.Do("job", "list").Json["jobs"]!.AsArray();
        var j = Assert.Single(jobs)!;
        Assert.Equal("inbox-triage", j["job"]!.ToString());
        Assert.Equal("seen", j["trust"]!.ToString());
        Assert.Equal(0, (int)j["cleanRuns"]!);
        Assert.Null(j["agreed"]);
        Assert.Null(j["schedule"]);
        Assert.Null(j["lastRun"]);
    }

    [Fact]
    public void The_list_answers_from_the_trust_record_not_from_the_notebook()
    {
        using var r = new Rig(x => x.Store.State.Jobs["order-check"] = new JobTrust
        {
            Job = "order-check", Trust = Names.Interaction, CleanRuns = 2, Agreed = new DateTime(2026, 11, 20), Schedule = "once, at 14:00",
        });
        Guide(r, "order-check");
        // Claude writing "earned" in the notebook changes nothing (INV-11).
        File.AppendAllText(Path.Combine(r.Work.Root, "notebook", "jobs", "order-check", "guide.md"), "\ntrust: earned\n");
        var j = r.Do("job", "list").Json["jobs"]!.AsArray()[0]!;
        Assert.Equal("interaction", j["trust"]!.ToString());
        Assert.Equal(2, (int)j["cleanRuns"]!);
        Assert.Equal("2026-11-20", j["agreed"]!.ToString());
        Assert.Equal("once, at 14:00", j["schedule"]!.ToString());
    }

    [Fact]
    public void Dropping_a_job_sets_it_back_to_seen_with_no_agreement()
    {
        using var r = new Rig(x => x.Store.State.Jobs["inbox-triage"] = new JobTrust
        {
            Job = "inbox-triage", Trust = Names.Earned, CleanRuns = 3, Agreed = new DateTime(2026, 11, 20), Fingerprint = "abc", Schedule = "every 30 minutes",
        });
        Guide(r, "inbox-triage");
        var a = r.Do("job", "drop", "inbox-triage");
        Assert.Equal("ok", a.Status);
        Assert.Equal("seen", r.S(a, "trust"));
        var j = r.Do("job", "list").Json["jobs"]!.AsArray()[0]!;
        Assert.Equal("seen", j["trust"]!.ToString());
        Assert.Null(j["agreed"]);
        Assert.Null(j["schedule"]);
        Assert.Equal(0, (int)j["cleanRuns"]!);
    }

    [Fact]
    public void Nothing_is_handed_over_by_default()
    {
        using var r = new Rig();
        Guide(r, "a-job");
        Guide(r, "b-job");
        Assert.All(r.Do("job", "list").Json["jobs"]!.AsArray(), j => Assert.Equal("seen", j!["trust"]!.ToString()));
    }

    [Theory]
    [InlineData("drop", "Not A Name")]
    [InlineData("drop", "no-such-job")]
    public void Bad_job_names_are_bad_requests(string verb, string job)
    {
        using var r = new Rig();
        Assert.Equal("bad-request", r.Do("job", verb, job).Status);
    }
}
