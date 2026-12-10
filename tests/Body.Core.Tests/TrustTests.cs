using Body.Core;

namespace Body.Tests;

public class AgreementRulesTests
{
    internal const string InboxTriage = """
        # Inbox triage

        **What it is:** Sort the morning email: archive newsletters, flag anything from a customer, draft replies.
        **When:** Every 30 minutes while you are away
        **Alone it may:**
        - send: replies about delivery times
        - delete: newsletters older than a week
        **Always parks:** refunds, complaints, anything about money
        **Limits:** 40 looks and 10 minutes a run
        """;

    [Fact]
    public void The_agreement_page_reads_into_the_card()
    {
        var a = AgreementRules.Parse(InboxTriage, out var problem)!;
        Assert.Null(problem);
        Assert.Equal("Inbox triage", a.Title);
        Assert.Equal("Every 30 minutes while you are away", a.When);
        Assert.Equal([("send", "replies about delivery times"), ("delete", "newsletters older than a week")], a.MayAlone);
        Assert.Equal(40, a.LooksLimit);
        Assert.Equal(10, a.MinutesLimit);
        var rows = AgreementRules.CardRows(a);
        Assert.Equal(["What it is", "When", "Alone it may", "Always parks", "Limits"], rows.Select(r => r.Name));
        Assert.Equal("40 looks and 10 minutes a run", rows[4].Value);
    }

    [Fact]
    public void Paying_is_never_in_an_agreement()
    {
        Assert.Null(AgreementRules.Parse(InboxTriage.Replace("- delete:", "- pay:"), out var problem));
        Assert.Contains("INV-10", problem);
    }

    [Fact]
    public void An_agreement_needs_what_it_is_and_when()
    {
        Assert.Null(AgreementRules.Parse("# X\n**When:** daily", out var p));
        Assert.NotNull(p);
    }

    [Fact]
    public void One_character_changes_the_fingerprint_but_line_endings_do_not()
    {
        var f = AgreementRules.Fingerprint(InboxTriage);
        Assert.Equal(f, AgreementRules.Fingerprint(InboxTriage.Replace("\n", "\r\n")));
        Assert.NotEqual(f, AgreementRules.Fingerprint(InboxTriage.Replace("40 looks", "41 looks")));
        Assert.NotEqual(f, AgreementRules.Fingerprint(InboxTriage + " "));
    }
}

public class TrustRulesTests
{
    private static StopRecord S(string answer, string by = "owner") => new() { Kind = "send", Words = "x", Answer = answer, By = by };

    [Fact]
    public void A_run_is_clean_only_when_every_stop_and_the_end_got_the_owners_yes()
    {
        Assert.True(TrustRules.IsClean("interaction", "j", [S("yes"), S("yes")], "yes"));
        Assert.True(TrustRules.IsClean("interaction", "j", [], "yes"));
        Assert.False(TrustRules.IsClean("interaction", "j", [S("yes"), S("no")], "yes"));
        Assert.False(TrustRules.IsClean("interaction", "j", [S("yes")], "no"));
        Assert.False(TrustRules.IsClean("interaction", "j", [S("yes")], null));
        Assert.False(TrustRules.IsClean("action", "j", [], "yes"));
        Assert.False(TrustRules.IsClean("interaction", null, [], "yes"));
        Assert.False(TrustRules.IsClean("interaction", "j", [S(null!)], "yes"));
    }

    [Fact]
    public void A_clean_run_adds_one_any_other_sets_zero_and_a_crash_leaves_it()
    {
        var t = new JobTrust { Trust = Names.Interaction, CleanRuns = 2 };
        TrustRules.AfterRun(t, true, Names.Done);
        Assert.Equal(3, t.CleanRuns);
        TrustRules.AfterRun(t, false, Names.Interrupted);
        Assert.Equal(3, t.CleanRuns);
        TrustRules.AfterRun(t, false, Names.Failed);
        Assert.Equal(0, t.CleanRuns);
    }

    [Fact]
    public void Three_clean_runs_bring_the_promotion_question()
    {
        Assert.False(TrustRules.AskPromotion(new JobTrust { Trust = Names.Interaction, CleanRuns = 2 }, true));
        Assert.True(TrustRules.AskPromotion(new JobTrust { Trust = Names.Interaction, CleanRuns = 3 }, true));
        Assert.True(TrustRules.AskPromotion(new JobTrust { Trust = Names.Interaction, CleanRuns = 4 }, true));
        Assert.False(TrustRules.AskPromotion(new JobTrust { Trust = Names.Interaction, CleanRuns = 4 }, false));
        Assert.False(TrustRules.AskPromotion(new JobTrust { Trust = Names.Earned, CleanRuns = 4 }, true));
    }

    [Fact]
    public void Stepping_back_is_interaction_with_zero()
    {
        var t = new JobTrust { Trust = Names.Earned, CleanRuns = 5 };
        TrustRules.StepBack(t);
        Assert.Equal(Names.Interaction, t.Trust);
        Assert.Equal(0, t.CleanRuns);
        var seen = new JobTrust { Trust = Names.Seen };
        TrustRules.StepBack(seen);
        Assert.Equal(Names.Seen, seen.Trust);
    }
}

/// <summary>BL-4.1 and BL-4.2 through the engine: handing over, Interaction runs with stops, earning, stepping back.</summary>
public class EngineTrustTests
{
    private static Rig WithJob(string agreement = AgreementRulesTests.InboxTriage)
    {
        var r = new Rig();
        var dir = Path.Combine(r.Work.Root, "notebook", "jobs", "inbox-triage");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "guide.md"), "# Inbox triage guide");
        File.WriteAllText(Path.Combine(dir, "agreement.md"), agreement);
        return r;
    }

    /// <summary>Waits until a question whose words pass the test is showing (or the task finished).</summary>
    private static async Task WaitFor(Rig r, Func<string, bool> words, Task? orDone = null)
    {
        for (var i = 0; i < 500; i++)
        {
            if (r.Ui.Showing is { } q && words(q.Words)) return;
            if (orDone is { IsCompleted: true }) return;
            await Task.Delay(10);
        }
        throw new TimeoutException("the question never showed");
    }

    private static async Task<Answer> Owner(Rig r, Task<Answer> pending, string say)
    {
        await WaitFor(r, _ => true, pending);
        if (!pending.IsCompleted) r.Engine.OwnerSaid(say);
        return await pending;
    }

    private static async Task Agree(Rig r) => await Owner(r, r.DoAsync("job", "agree", "inbox-triage"), "yes");

    /// <summary>One Interaction run of the job: each stop answered, then the end question, then the promotion question if asked.</summary>
    private static async Task<Answer> RunJob(Rig r, string[] stopAnswers, string endAnswer, string? promotionAnswer = null)
    {
        Assert.Equal("ok", r.Do("begin", "--mode", "interaction", "--job", "inbox-triage").Status);
        foreach (var say in stopAnswers)
            await Owner(r, r.DoAsync("confirm", "--kind", "send", "--step", $"Send reply {Guid.NewGuid():N}"), say);
        var end = r.DoAsync("end", "--result", "done");
        await WaitFor(r, w => w == "Did it do this the way you would?", end);
        r.Engine.OwnerSaid(endAnswer);
        if (promotionAnswer is not null)
        {
            await WaitFor(r, w => w.StartsWith("Let it do", StringComparison.Ordinal), end);
            if (!end.IsCompleted) r.Engine.OwnerSaid(promotionAnswer);
        }
        return await end;
    }

    [Fact]
    public async Task Job_agree_shows_the_agreement_and_a_real_yes_hands_it_over()
    {
        using var r = WithJob();
        var pending = r.DoAsync("job", "agree", "inbox-triage");
        for (var i = 0; i < 100 && r.Ui.Showing is null; i++) await Task.Delay(10);
        var card = r.Ui.Showing!;
        Assert.Equal("Hand over this job?", card.Title);
        Assert.Equal("Inbox triage", card.Label);
        Assert.Equal(5, card.Rows!.Count);
        r.Engine.OwnerSaid("yes");
        var a = await pending;
        Assert.Equal("yes", r.S(a, "answer"));
        Assert.Equal("interaction", r.S(a, "trust"));
        Assert.Equal("0", r.S(a, "cleanRuns"));
        var t = r.Store.State.Jobs["inbox-triage"];
        Assert.Equal(AgreementRules.Fingerprint(AgreementRulesTests.InboxTriage), t.Fingerprint);
        Assert.Equal("Every 30 minutes while you are away", t.Schedule);
    }

    [Fact]
    public async Task Not_now_changes_nothing()
    {
        using var r = WithJob();
        var a = await Owner(r, r.DoAsync("job", "agree", "inbox-triage"), "no");
        Assert.Equal("no", r.S(a, "answer"));
        Assert.Equal("seen", r.S(a, "trust"));
    }

    [Fact]
    public void An_agreement_that_pays_is_never_shown()
    {
        using var r = WithJob(AgreementRulesTests.InboxTriage.Replace("- delete:", "- pay:"));
        Assert.Equal("bad-request", r.Do("job", "agree", "inbox-triage").Status);
        Assert.Null(r.Ui.Showing);
    }

    [Fact]
    public async Task An_interaction_run_of_a_job_asks_at_the_end_and_counts_a_clean_run()
    {
        using var r = WithJob();
        await Agree(r);
        var begin = r.Do("begin", "--mode", "interaction", "--job", "inbox-triage");
        Assert.Equal("interaction", r.S(begin, "trust"));
        Assert.Equal("40", r.S(begin, "looksLimit"));
        Assert.Equal(LightState.Interaction, r.Ui.Last!.State);
        await Owner(r, r.DoAsync("confirm", "--kind", "send", "--step", "Send this reply to Sam about the delivery date"), "yes");
        var end = r.DoAsync("end", "--result", "done");
        for (var i = 0; i < 100 && r.Ui.Showing?.Words != "Did it do this the way you would?"; i++) await Task.Delay(10);
        Assert.Equal("Did it do this the way you would?", r.Ui.Showing!.Words);
        r.Engine.OwnerSaid("yes");
        var a = await end;
        Assert.Equal("true", r.S(a, "clean"));
        Assert.Equal("1", r.S(a, "cleanRuns"));
        Assert.Equal("interaction", r.S(a, "trust"));
        Assert.Equal("false", r.S(a, "promoted"));
        Assert.Contains(r.Store.Runs, l => l.Contains("\"clean\":true") && l.Contains("\"endAnswer\":\"yes\"") && l.Contains("\"kind\":\"send\""));
    }

    [Fact]
    public async Task A_no_at_a_stop_means_the_run_is_not_clean()
    {
        using var r = WithJob();
        await Agree(r);
        await RunJob(r, ["yes"], "yes");
        var a = await RunJob(r, ["yes", "no"], "yes");
        Assert.Equal("false", r.S(a, "clean"));
        Assert.Equal("0", r.S(a, "cleanRuns"));
    }

    [Fact]
    public async Task A_host_restart_before_the_end_question_leaves_the_count_as_it_was()
    {
        using var r = WithJob();
        await Agree(r);
        await RunJob(r, ["yes"], "yes");
        r.Do("begin", "--mode", "interaction", "--job", "inbox-triage");
        _ = r.DoAsync("end", "--result", "done");
        for (var i = 0; i < 100 && r.Ui.Showing is null; i++) await Task.Delay(10);
        r.Restart();
        Assert.Equal(1, r.Store.State.Jobs["inbox-triage"].CleanRuns);
        Assert.Contains(r.Store.Runs, l => l.Contains("\"result\":\"interrupted\""));
    }

    [Fact]
    public async Task Esc_three_times_at_the_end_question_is_stopped_and_not_an_answer()
    {
        using var r = WithJob();
        await Agree(r);
        r.Do("begin", "--mode", "interaction", "--job", "inbox-triage");
        var end = r.DoAsync("end", "--result", "done");
        for (var i = 0; i < 100 && r.Ui.Showing is null; i++) await Task.Delay(10);
        r.Signals.StopNow = true;
        r.Engine.KillSwitch();
        Assert.Equal("stopped", (await end).Status);
        Assert.Equal(0, r.Store.State.Jobs["inbox-triage"].CleanRuns);
    }

    [Fact]
    public async Task Paying_in_an_interaction_run_shows_PAY_and_only_the_owner_answers()
    {
        using var r = WithJob();
        await Agree(r);
        r.Do("begin", "--mode", "interaction", "--job", "inbox-triage");
        var pay = r.DoAsync("confirm", "--kind", "pay", "--step", "Pay the invoice of £40");
        for (var i = 0; i < 100 && r.Ui.Showing is null; i++) await Task.Delay(10);
        Assert.Equal("PAY", r.Ui.Showing!.Label);
        r.Engine.OwnerSaid("no");
        Assert.Equal("owner", r.S(await pay, "by"));
    }

    [Fact]
    public void A_task_in_interaction_has_no_end_question_and_a_job_in_action_is_a_routine()
    {
        using var r = WithJob();
        Assert.Equal("ok", r.Do("begin", "--mode", "interaction", "--task", "Tidy my Downloads folder").Status);
        var end = r.Do("end", "--result", "done");
        Assert.Equal("ok", end.Status);
        Assert.False(end.Json.ContainsKey("clean"));
        // Since D-137 an Action run of a job is a routine the owner asked for: allowed, with no end question.
        Assert.Equal("ok", r.Do("begin", "--mode", "action", "--job", "inbox-triage").Status);
        var routineEnd = r.Do("end", "--result", "done");
        Assert.Equal("ok", routineEnd.Status);
        Assert.False(routineEnd.Json.ContainsKey("clean"));
        Assert.Null(r.Ui.Showing);
    }

    // ───────────── BL-4.2 ─────────────

    [Fact]
    public async Task Three_clean_runs_bring_the_question_and_yes_earns_the_job()
    {
        using var r = WithJob();
        await Agree(r);
        await RunJob(r, ["yes"], "yes");
        await RunJob(r, ["yes"], "yes");
        var third = await RunJob(r, ["yes"], "yes", promotionAnswer: "yes");
        Assert.Equal("true", r.S(third, "promoted"));
        Assert.Equal("earned", r.S(third, "trust"));
        var j = r.Do("job", "list").Json["jobs"]!.AsArray().Single(x => x!["job"]!.ToString() == "inbox-triage")!;
        Assert.Equal("earned", j["trust"]!.ToString());
    }

    [Fact]
    public async Task Not_yet_changes_nothing_and_it_is_asked_again_after_the_next_clean_run()
    {
        using var r = WithJob();
        await Agree(r);
        await RunJob(r, ["yes"], "yes");
        await RunJob(r, ["yes"], "yes");
        var third = await RunJob(r, ["yes"], "yes", promotionAnswer: "no");
        Assert.Equal("false", r.S(third, "promoted"));
        Assert.Equal("interaction", r.S(third, "trust"));
        Assert.Equal("3", r.S(third, "cleanRuns"));
        var fourth = await RunJob(r, ["yes"], "yes", promotionAnswer: "yes");
        Assert.Equal("true", r.S(fourth, "promoted"));
    }

    [Fact]
    public async Task A_no_at_a_stop_or_the_end_steps_an_earned_job_back()
    {
        using var r = WithJob();
        await Agree(r);
        r.Store.State.Jobs["inbox-triage"].Trust = Names.Earned; // stand-in for three clean runs and a yes
        r.Restart();
        var a = await RunJob(r, ["yes"], "no");
        Assert.Equal("interaction", r.S(a, "trust"));
        Assert.Equal("0", r.S(a, "cleanRuns"));
    }

    [Fact]
    public async Task Job_reset_steps_back_without_asking()
    {
        using var r = WithJob();
        await Agree(r);
        await RunJob(r, ["yes"], "yes");
        var a = r.Do("job", "reset", "inbox-triage", "--why", "the owner said refunds must never be answered");
        Assert.Equal("ok", a.Status);
        Assert.Equal("interaction", r.S(a, "trust"));
        Assert.Equal("0", r.S(a, "cleanRuns"));
        Assert.Equal("bad-request", r.Do("job", "reset", "inbox-triage").Status);
    }

    [Fact]
    public async Task A_changed_agreement_sends_the_job_back_and_an_autonomous_begin_is_refused()
    {
        using var r = WithJob();
        await Agree(r);
        r.Store.State.Jobs["inbox-triage"].Trust = Names.Earned;
        r.Restart();
        File.WriteAllText(Path.Combine(r.Work.Root, "notebook", "jobs", "inbox-triage", "agreement.md"), AgreementRulesTests.InboxTriage.Replace("40 looks", "41 looks"));
        var a = r.Do("begin", "--mode", "autonomous", "--job", "inbox-triage");
        Assert.Equal("refused", a.Status);
        Assert.Equal("agreement-changed", r.S(a, "reason"));
        var j = r.Do("job", "list").Json["jobs"]!.AsArray()[0]!;
        Assert.Equal("interaction", j["trust"]!.ToString());
        Assert.Equal(0, (int)j["cleanRuns"]!);
    }

    [Fact]
    public async Task An_autonomous_begin_needs_an_earned_job_and_an_away_session()
    {
        using var r = WithJob();
        await Agree(r);
        Assert.Equal("not-earned", r.S(r.Do("begin", "--mode", "autonomous", "--job", "inbox-triage"), "reason"));
        r.Store.State.Jobs["inbox-triage"].Trust = Names.Earned;
        r.Restart();
        Assert.Equal("no-away-session", r.S(r.Do("begin", "--mode", "autonomous", "--job", "inbox-triage"), "reason"));
    }

    [Fact]
    public async Task Job_runs_lists_every_run()
    {
        using var r = WithJob();
        await Agree(r);
        await RunJob(r, ["yes"], "yes");
        await RunJob(r, ["no"], "yes");
        var a = r.Do("job", "runs", "inbox-triage");
        Assert.Equal("2", r.S(a, "runs"));
        var text = File.ReadAllText(r.S(a, "file"));
        Assert.Contains("interaction", text);
        Assert.Contains("send=yes by owner", text);
        Assert.Contains("send=no by owner", text);
        Assert.Contains(" clean", text);
        Assert.Contains("not clean", text);
    }

    [Fact]
    public async Task The_menu_lists_the_jobs_and_their_trust()
    {
        using var r = WithJob();
        await Agree(r);
        Assert.Equal([("inbox-triage", "interaction", 0)], r.Engine.JobsAndTrust());
    }
}
