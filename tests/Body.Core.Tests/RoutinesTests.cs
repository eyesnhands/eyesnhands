using Body.Core;

namespace Body.Tests;

/// <summary>BL-7.1 — the guide's header, the blanks and <c>--fill</c> (D-137), as plain rules.</summary>
public class RoutineRulesTests
{
    internal const string MonthEnd = """
        ---
        name: month-end
        title: Month-end timesheet and invoice
        description: Fill the timesheet app, make the Northwind invoice, save its PDF, draft the email to Accounts
        blanks: month (the month to do, such as Dec 2026)
        ---
        # Month-end

        **What it is for:** the monthly timesheet and invoice.
        """;

    [Fact]
    public void The_header_gives_the_title_the_description_and_the_blanks()
    {
        var g = RoutineRules.ReadGuide(MonthEnd, "month-end");
        Assert.Null(g.Problem);
        Assert.Equal("Month-end timesheet and invoice", g.Title);
        Assert.StartsWith("Fill the timesheet app", g.Description);
        var b = Assert.Single(g.Blanks);
        Assert.Equal("month", b.Name);
        Assert.Equal("the month to do, such as Dec 2026", b.Hint);
    }

    [Fact]
    public void A_guide_with_no_header_has_no_blanks_and_takes_its_title_from_its_heading_or_folder()
    {
        var g = RoutineRules.ReadGuide("# Inbox triage\n\nSort the morning email.", "inbox-triage");
        Assert.Equal("Inbox triage", g.Title);
        Assert.Empty(g.Blanks);
        Assert.Null(g.Problem);
        Assert.Equal("pcn-check", RoutineRules.ReadGuide("Just steps.", "pcn-check").Title);
        Assert.Equal("Quoted: title", RoutineRules.ReadGuide("---\ntitle: \"Quoted: title\"\n---\n", "x").Title);
    }

    [Fact]
    public void Several_blanks_are_parted_by_semicolons_outside_brackets()
    {
        var b = RoutineRules.ParseBlanks("month (the month; such as Dec 2026); client (Northwind or Contoso); week", out var p);
        Assert.Null(p);
        Assert.Equal(["month", "client", "week"], b.Select(x => x.Name));
        Assert.Equal("the month; such as Dec 2026", b[0].Hint);
        Assert.Null(b[2].Hint);
        Assert.Empty(RoutineRules.ParseBlanks("none", out _));
    }

    [Theory]
    [InlineData("month (a); month (b)", "named twice")]
    [InlineData("the month to do", "is not a name")]
    [InlineData("9month", "is not a name")]
    public void A_bad_blanks_line_is_a_problem(string line, string says)
    {
        var g = RoutineRules.ReadGuide($"---\nblanks: {line}\n---\n# X", "x");
        Assert.Contains(says, g.Problem);
        Assert.Empty(g.Blanks);
    }

    [Fact]
    public void Fill_reads_name_value_pairs()
    {
        var f = RoutineRules.ParseFill("month=Dec 2026; Client = Northwind Europe", out var p)!;
        Assert.Null(p);
        Assert.Equal("Dec 2026", f["month"]);
        Assert.Equal("Northwind Europe", f["client"]);
        Assert.Equal("month=Dec 2026, client=Northwind Europe", RoutineRules.Describe(f));
    }

    [Theory]
    [InlineData("Dec 2026", "not one")]
    [InlineData("month=", "is empty")]
    [InlineData("month=a; month=b", "given twice")]
    [InlineData("the month=Dec", "not the name of a blank")]
    [InlineData(" ; ", "is empty")]
    public void A_bad_fill_is_refused(string text, string says)
    {
        Assert.Null(RoutineRules.ParseFill(text, out var p));
        Assert.Contains(says, p);
    }

    [Fact]
    public void Every_blank_must_be_filled_and_nothing_else()
    {
        var g = RoutineRules.ReadGuide(MonthEnd, "month-end");
        Assert.Null(RoutineRules.CheckFill("month-end", g, new Dictionary<string, string> { ["month"] = "Dec 2026" }));
        var missing = RoutineRules.CheckFill("month-end", g, null)!;
        Assert.Contains("--fill \"month=…\"", missing);
        Assert.Contains("such as Dec 2026", missing);
        Assert.Contains("no blank 'week'", RoutineRules.CheckFill("month-end", g, new Dictionary<string, string> { ["month"] = "Dec", ["week"] = "1" }));
        var none = RoutineRules.ReadGuide("# Inbox triage", "inbox-triage");
        Assert.Null(RoutineRules.CheckFill("inbox-triage", none, null));
        Assert.Contains("has no blanks", RoutineRules.CheckFill("inbox-triage", none, new Dictionary<string, string> { ["month"] = "Dec" }));
    }

    [Fact]
    public void The_light_and_the_window_name_the_routine_and_its_blanks()
    {
        var f = new Dictionary<string, string> { ["month"] = "Dec 2026" };
        Assert.Equal("month-end · Dec 2026", RoutineRules.LightWords("month-end", f));
        Assert.Equal("month-end", RoutineRules.LightWords("month-end", null));
        Assert.Equal("Run month-end for <month>", RoutineRules.AskWords("month-end", [new RoutineBlank("month", null)]));
        Assert.Equal("Run inbox-triage", RoutineRules.AskWords("inbox-triage", []));
    }
}

/// <summary>BL-7.1 — routines through the engine: an Action run of a job, its blanks, its record and its list entry.</summary>
public class EngineRoutineTests
{
    private static Rig WithRoutine(string guide = RoutineRulesTests.MonthEnd, Action<Rig>? before = null)
    {
        var r = new Rig(before);
        var dir = Path.Combine(r.Work.Root, "notebook", "jobs", "month-end");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "guide.md"), guide);
        return r;
    }

    [Fact]
    public void A_routine_runs_in_action_mode_with_its_blanks_filled()
    {
        using var r = WithRoutine();
        var begin = r.Do("begin", "--mode", "action", "--job", "month-end", "--fill", "month=Dec 2026");
        Assert.Equal("ok", begin.Status);
        Assert.Equal("month-end", r.S(begin, "job"));
        Assert.Equal("Dec 2026", begin.Json["filled"]!["month"]!.ToString());
        Assert.Equal("seen", r.S(begin, "trust"));
        Assert.Equal("80", r.S(begin, "looksLimit"));
        Assert.Equal("Action — month-end · Dec 2026", r.Ui.Last!.Text);
        Assert.Equal("Dec 2026", r.Do("status").Json["run"]!["filled"]!["month"]!.ToString());

        r.Clock.Advance(TimeSpan.FromMinutes(12));
        var end = r.Do("end", "--result", "done");
        Assert.Equal("ok", end.Status);
        Assert.False(end.Json.ContainsKey("clean"));
        Assert.Null(r.Ui.Showing);

        var record = System.Text.Json.Nodes.JsonNode.Parse(Assert.Single(r.Store.Runs))!;
        Assert.Equal("month-end", record["job"]!.ToString());
        Assert.Equal("Dec 2026", record["filled"]!["month"]!.ToString());
        Assert.Null(record["clean"]);

        var j = r.Do("job", "list").Json["jobs"]!.AsArray().Single()!;
        Assert.Equal("Month-end timesheet and invoice", j["title"]!.ToString());
        Assert.Equal(["month"], j["blanks"]!.AsArray().Select(x => x!.ToString()));
        Assert.Equal(1, (int)j["runs"]!);
        Assert.Equal("seen", j["trust"]!.ToString());
        Assert.Equal("2026-11-21T09:42", j["lastRun"]!.ToString());
        // A routine's run makes no trust record (INV-11): its last run comes from the run records.
        Assert.False(r.Store.State.Jobs.ContainsKey("month-end"));

        var runs = File.ReadAllText(r.S(r.Do("job", "runs", "month-end"), "file"));
        Assert.Contains(" · action · ", runs);
        Assert.Contains("done · — · for month=Dec 2026", runs);
    }

    [Fact]
    public void A_routine_will_not_begin_until_every_blank_is_filled()
    {
        using var r = WithRoutine();
        var missing = r.Do("begin", "--mode", "action", "--job", "month-end");
        Assert.Equal("bad-request", missing.Status);
        Assert.Contains("month=…", r.S(missing, "message"));
        Assert.Contains("no blank 'week'", r.S(r.Do("begin", "--mode", "action", "--job", "month-end", "--fill", "month=Dec 2026; week=1"), "message"));
        Assert.Contains("give --job", r.S(r.Do("begin", "--mode", "action", "--task", "x", "--fill", "month=Dec 2026"), "message"));
        Assert.Equal("bad-request", r.Do("begin", "--mode", "action", "--job", "month-end", "--fill", "Dec 2026").Status);
        // Nothing began.
        Assert.Equal("ready", r.Do("status").Json["mode"]!.ToString());
        Assert.Empty(r.Store.Runs);
    }

    [Fact]
    public void A_guide_with_a_bad_header_is_listed_with_its_problem_and_will_not_run()
    {
        using var r = WithRoutine("---\nblanks: the month to do\n---\n# Month-end");
        var j = r.Do("job", "list").Json["jobs"]!.AsArray().Single()!;
        Assert.Contains("is not a name", j["problem"]!.ToString());
        Assert.Contains("header problem", r.S(r.Do("begin", "--mode", "action", "--job", "month-end"), "message"));
    }

    [Fact]
    public void An_action_run_never_changes_the_trust_and_has_the_usual_look_limit()
    {
        using var r = WithRoutine(before: x => x.Store.State.Jobs["month-end"] = new JobTrust
        {
            Job = "month-end", Trust = Names.Interaction, CleanRuns = 2, Agreed = new DateTime(2026, 11, 20), Schedule = "once, at 14:00",
        });
        File.WriteAllText(Path.Combine(r.Work.Root, "notebook", "jobs", "month-end", "agreement.md"), AgreementRulesTests.InboxTriage);
        var begin = r.Do("begin", "--mode", "action", "--job", "month-end", "--fill", "month=Dec 2026");
        Assert.Equal("80", r.S(begin, "looksLimit"));
        var end = r.Do("end", "--result", "failed", "--note", "The invoicing app was down");
        Assert.False(end.Json.ContainsKey("cleanRuns"));
        var t = r.Store.State.Jobs["month-end"];
        Assert.Equal(Names.Interaction, t.Trust);
        Assert.Equal(2, t.CleanRuns);
    }

    [Fact]
    public void The_routines_window_lists_each_routine_with_its_runs_newest_first()
    {
        using var r = WithRoutine();
        r.Do("begin", "--mode", "action", "--job", "month-end", "--fill", "month=Nov 2026");
        r.Do("end", "--result", "done");
        r.Clock.Advance(TimeSpan.FromDays(30));
        r.Do("begin", "--mode", "action", "--job", "month-end", "--fill", "month=Dec 2026");
        r.Clock.Advance(TimeSpan.FromMinutes(20));
        r.Do("end", "--result", "parked", "--note", "waiting for the owner");
        var v = Assert.Single(r.Engine.Routines());
        Assert.Equal("month-end", v.Name);
        Assert.Equal("Month-end timesheet and invoice", v.Title);
        Assert.Equal("month", Assert.Single(v.Blanks).Name);
        Assert.Equal(2, v.Runs.Count);
        Assert.Equal("month=Dec 2026", v.Runs[0].Filled);
        Assert.Equal("parked", v.Runs[0].Result);
        Assert.Equal(20, v.Runs[0].Minutes);
        Assert.Null(v.Runs[0].Clean);
        Assert.EndsWith("guide.md", v.GuideFile);
        Assert.Equal(new DateTime(2026, 12, 21, 9, 50, 0), v.LastRun);
    }
}
