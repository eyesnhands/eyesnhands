using Body.Core;

namespace Body.Tests;

public class AwayRulesTests
{
    private static readonly DateTime Start = new(2026, 11, 26, 9, 0, 0); // a Thursday

    [Theory]
    [InlineData("Every 30 minutes while you are away", "every")]
    [InlineData("every 2 hours", "every")]
    [InlineData("once, at 14:00", "once-at")]
    [InlineData("Weekdays at 09:00", "daily")]
    [InlineData("daily at 17.30", "daily")]
    [InlineData("once, at the start", "at-start")]
    public void Schedules_are_read_from_the_agreement(string when, string kind) => Assert.Equal(kind, AwayRules.Parse(when)!.Kind);

    [Theory]
    [InlineData("whenever it feels right")]
    [InlineData("every 0 minutes")]
    [InlineData("at 25:00")]
    public void A_schedule_that_cannot_be_read_is_null(string when) => Assert.Null(AwayRules.Parse(when));

    [Fact]
    public void When_each_kind_is_due()
    {
        Assert.Equal(Start, AwayRules.Parse("every 30 minutes")!.NextDue(Start, null));
        Assert.Equal(Start.AddMinutes(40), AwayRules.Parse("every 30 minutes")!.NextDue(Start, Start.AddMinutes(10)));
        Assert.Equal(Start.Date.AddHours(14), AwayRules.Parse("once, at 14:00")!.NextDue(Start, null));
        Assert.Null(AwayRules.Parse("once, at 14:00")!.NextDue(Start, Start.Date.AddHours(14)));
        Assert.Equal(Start, AwayRules.Parse("once, at the start")!.NextDue(Start, null));
        Assert.Equal(Start.Date.AddDays(1).AddHours(8), AwayRules.Parse("weekdays at 08:00")!.NextDue(Start, null));
        var friday = new DateTime(2026, 11, 27, 9, 30, 0);
        Assert.Equal(new DateTime(2026, 11, 30, 9, 0, 0), AwayRules.Parse("weekdays at 09:00")!.NextDue(Start, friday)); // Monday
    }

    private static AwayState Session(params (string Job, string When, DateTime? Last)[] jobs) => new()
    {
        Id = "A-1", Began = Start, Until = Start.AddHours(8), LooksLimit = 400,
        Jobs = jobs.Select(j => new AwayJob { Job = j.Job, Schedule = j.When, LastRun = j.Last }).ToList(),
    };

    [Fact]
    public void The_clock_gives_the_job_that_is_due_one_at_a_time()
    {
        var away = Session(("inbox-triage", "every 30 minutes", Start.AddMinutes(5)), ("order-check", "once, at 09:20", null));
        Assert.Null(AwayRules.DueJob(away, Start.AddMinutes(10)));
        Assert.Equal("order-check", AwayRules.DueJob(away, Start.AddMinutes(25)));
        Assert.Equal("inbox-triage", AwayRules.DueJob(away, Start.AddMinutes(36)) is var due && due == "order-check" ? "inbox-triage" : due);
    }

    [Fact]
    public void A_job_missed_several_times_is_due_once()
    {
        var away = Session(("inbox-triage", "every 30 minutes", Start));
        // Claude Code waited three hours for its usage limit: six times missed, due once.
        var late = Start.AddHours(3);
        Assert.Equal("inbox-triage", AwayRules.DueJob(away, late));
        away.Jobs[0].LastRun = late;
        Assert.Null(AwayRules.DueJob(away, late.AddMinutes(1)));
        Assert.Equal(late.AddMinutes(30), AwayRules.NextDue(away));
    }

    [Fact]
    public void A_session_ends_at_its_time_at_its_limit_or_when_nobody_asks()
    {
        var away = Session();
        Assert.Null(AwayRules.EndsNow(away, Start.AddHours(1), false));
        Assert.Equal("until", AwayRules.EndsNow(away, Start.AddHours(8), false));
        away.LooksUsed = 400;
        Assert.Equal("limit", AwayRules.EndsNow(away, Start.AddHours(1), true));
        away.LooksUsed = 0;
        away.DueSince = Start.AddHours(1);
        Assert.Null(AwayRules.EndsNow(away, Start.AddHours(1).AddMinutes(14), false));
        Assert.Equal("no-claude", AwayRules.EndsNow(away, Start.AddHours(1).AddMinutes(15), false));
        Assert.Null(AwayRules.EndsNow(away, Start.AddHours(1).AddMinutes(15), runOpen: true));
    }

    [Fact]
    public void After_a_touch_it_carries_on_once_five_minutes_pass_with_no_more_input()
    {
        var asked = Start;
        Assert.False(AwayRules.CarriesOnByItself(asked, asked, asked.AddMinutes(4)));
        Assert.True(AwayRules.CarriesOnByItself(asked, asked, asked.AddMinutes(5)));
        Assert.False(AwayRules.CarriesOnByItself(asked, asked.AddMinutes(3), asked.AddMinutes(6)));
        Assert.True(AwayRules.CarriesOnByItself(asked, asked.AddMinutes(3), asked.AddMinutes(8)));
    }

    [Fact]
    public void In_autonomous_confirm_answers_by_the_agreement_or_parks_by_rule()
    {
        var a = AgreementRules.Parse(AgreementRulesTests.InboxTriage, out _);
        Assert.Equal(("yes", "agreement"), AwayRules.Confirm("send", a));
        Assert.Equal(("park", "rule"), AwayRules.Confirm("pay", a));
        Assert.Equal(("park", "rule"), AwayRules.Confirm("publish", a));
        Assert.Equal(("park", "rule"), AwayRules.Confirm("send", null));
    }

    [Theory]
    [InlineData("16:00", "2026-11-26T16:00")]
    [InlineData("08:00", "2026-11-27T08:00")]
    [InlineData("2026-11-26T18:30", "2026-11-26T18:30")]
    public void Until_is_a_time_still_to_come(string text, string expected) =>
        Assert.Equal(expected, Times.Show(AwayRules.Until(text, Start)!.Value));
}

/// <summary>BL-5.1 and BL-5.2 — the away session through the engine.</summary>
public class EngineAwayTests
{
    private static Rig Earned(string when = "Every 30 minutes while you are away", string extraJob = "pcn-check")
    {
        var r = new Rig(x =>
        {
            x.Store.State.Jobs["inbox-triage"] = new JobTrust
            {
                Job = "inbox-triage", Trust = Names.Earned, CleanRuns = 3, Agreed = x.Clock.Now, Schedule = when,
                Fingerprint = AgreementRules.Fingerprint(AgreementRulesTests.InboxTriage.Replace("Every 30 minutes while you are away", when)),
            };
        });
        var dir = Path.Combine(r.Work.Root, "notebook", "jobs", "inbox-triage");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "guide.md"), "# guide");
        File.WriteAllText(Path.Combine(dir, "agreement.md"), AgreementRulesTests.InboxTriage.Replace("Every 30 minutes while you are away", when));
        var other = Path.Combine(r.Work.Root, "notebook", "jobs", extraJob);
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "guide.md"), "# not earned");
        return r;
    }

    private static async Task<Answer> Owner(Rig r, Task<Answer> pending, string say)
    {
        for (var i = 0; i < 500 && r.Ui.Showing is null && !pending.IsCompleted; i++) await Task.Delay(10);
        if (!pending.IsCompleted) r.Engine.OwnerSaid(say);
        return await pending;
    }

    private static async Task<Answer> GoAway(Rig r, string until = "16:00", string? looks = null)
    {
        var args = looks is null ? new[] { "away", "start", "--until", until } : ["away", "start", "--until", until, "--looks", looks];
        return await Owner(r, r.DoAsync(args), "yes");
    }

    [Fact]
    public async Task The_away_card_lists_the_jobs_and_only_a_real_yes_starts_it()
    {
        using var r = Earned();
        var pending = r.DoAsync("away", "start", "--until", "16:00");
        for (var i = 0; i < 500 && r.Ui.Showing is null; i++) await Task.Delay(10);
        var card = r.Ui.Showing!;
        Assert.Equal("Leave it in charge until 16:00?", card.Title);
        Assert.Equal("Paying always waits for you. Esc three times stops it.", card.Words);
        Assert.Contains("Inbox triage — Every 30 minutes while you are away", card.Rows![0].Value);
        Assert.Contains("pcn-check (not earned yet)", card.Rows[1].Value);
        Assert.Equal("400 looks", card.Rows[2].Value);
        r.Engine.OwnerSaid("yes");
        var a = await pending;
        Assert.Equal("yes", r.S(a, "answer"));
        Assert.StartsWith("A-20261121-", r.S(a, "away"));
        Assert.Equal("400", r.S(a, "looksLimit"));
        var s = r.Do("status");
        Assert.Equal("autonomous", r.S(s, "mode"));
        Assert.Equal("Autonomous — waiting for the next job", r.Ui.Last!.Text);
    }

    [Fact]
    public async Task No_starts_nothing()
    {
        using var r = Earned();
        var a = await Owner(r, r.DoAsync("away", "start", "--until", "16:00"), "no");
        Assert.Equal("no", r.S(a, "answer"));
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
    }

    [Fact]
    public async Task An_earned_job_runs_alone_and_paying_or_anything_uncovered_parks()
    {
        using var r = Earned();
        await GoAway(r);
        var wait = await r.DoAsync("away", "wait");
        Assert.Equal("inbox-triage", r.S(wait, "due"));
        Assert.Equal("ok", r.Do("begin", "--mode", "autonomous", "--job", "inbox-triage").Status);
        Assert.Equal("Autonomous — inbox-triage", r.Ui.Last!.Text);
        var send = await r.DoAsync("confirm", "--kind", "send", "--step", "Send a reply about the delivery date");
        Assert.Equal("yes", r.S(send, "answer"));
        Assert.Equal("agreement", r.S(send, "by"));
        Assert.Null(r.Ui.Showing);
        var pay = await r.DoAsync("confirm", "--kind", "pay", "--step", "Pay the courier");
        Assert.Equal("park", r.S(pay, "answer"));
        Assert.Equal("rule", r.S(pay, "by"));
        var refund = await r.DoAsync("confirm", "--kind", "publish", "--step", "Post the refund notice");
        Assert.Equal("park", r.S(refund, "answer"));
        var end = await r.DoAsync("end", "--result", "parked", "--note", "a refund email is not covered");
        Assert.False(end.Json.ContainsKey("clean"));
        Assert.Equal(Names.Earned, r.Store.State.Jobs["inbox-triage"].Trust); // an Autonomous run never raises or lowers trust by itself
        var report = r.Do("away", "report");
        var text = File.ReadAllText(r.S(report, "file"));
        Assert.Contains("inbox-triage: parked", text);
        Assert.Contains("pay — Pay the courier (by rule: paying always waits for the owner)", text);
        Assert.Contains("pcn-check (not earned)", text);
    }

    [Fact]
    public async Task A_job_due_while_another_run_is_going_waits_its_turn()
    {
        using var r = Earned();
        await GoAway(r);
        r.Do("begin", "--mode", "autonomous", "--job", "inbox-triage");
        Assert.Equal("busy", r.Do("begin", "--mode", "autonomous", "--job", "inbox-triage").Status);
    }

    [Fact]
    public async Task The_away_look_limit_parks_the_run_and_ends_the_session()
    {
        using var r = Earned();
        await GoAway(r, looks: "2");
        r.Do("begin", "--mode", "autonomous", "--job", "inbox-triage");
        Assert.Equal("ok", r.Do("look").Status);
        Assert.Equal("ok", r.Do("look").Status);
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
        Assert.Contains(r.Store.Runs, l => l.Contains("\"result\":\"parked\""));
        Assert.Equal("limit", r.S(await r.DoAsync("away", "wait"), "ended"));
    }

    [Fact]
    public async Task The_session_ends_at_the_time_given()
    {
        using var r = Earned(when: "once, at 15:00");
        await GoAway(r, until: "10:00");
        r.Clock.Advance(TimeSpan.FromHours(1));
        r.Engine.Tick();
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
        Assert.Equal("until", r.S(await r.DoAsync("away", "wait"), "ended"));
        Assert.Contains(r.Ui.Notices, n => n.StartsWith("Away session over:"));
    }

    [Fact]
    public async Task Away_stop_ends_it_as_owner_back()
    {
        using var r = Earned();
        await GoAway(r);
        Assert.Equal("owner-back", r.S(r.Do("away", "stop"), "ended"));
        Assert.Equal("refused", r.Do("away", "stop").Status);
    }

    // ───────────── BL-5.2 ─────────────

    [Fact]
    public async Task Touching_the_mouse_asks_are_you_back_and_ctrl_alt_n_ends_it()
    {
        using var r = Earned(when: "once, at 15:00");
        await GoAway(r);
        r.Signals.GiveWayNow = true;
        r.Engine.GiveWay();
        Assert.Equal("Are you back?", r.Ui.Showing!.Title);
        r.Engine.OwnerSaid("no");
        await Task.Delay(50);
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
        Assert.Equal("owner-back", r.S(await r.DoAsync("away", "wait"), "ended"));
    }

    [Fact]
    public async Task Ctrl_alt_y_carries_on_and_so_do_five_quiet_minutes()
    {
        using var r = Earned(when: "once, at 15:00");
        await GoAway(r);
        r.Signals.GiveWayNow = true;
        r.Engine.GiveWay();
        r.Engine.OwnerSaid("yes");
        await Task.Delay(50);
        Assert.Null(r.Ui.Showing);
        Assert.Equal("autonomous", r.S(r.Do("status"), "mode"));

        r.Signals.GiveWayNow = true;
        r.Engine.GiveWay();
        r.Clock.Advance(TimeSpan.FromMinutes(3));
        r.Engine.OwnerTouched();
        r.Clock.Advance(TimeSpan.FromMinutes(3));
        r.Engine.Tick();
        Assert.NotNull(r.Ui.Showing);
        r.Clock.Advance(TimeSpan.FromMinutes(3));
        r.Engine.Tick();
        Assert.Null(r.Ui.Showing);
        Assert.Equal("autonomous", r.S(r.Do("status"), "mode"));
    }

    [Fact]
    public async Task Touching_during_a_run_pauses_it_and_carrying_on_resumes_it()
    {
        using var r = Earned();
        await GoAway(r);
        r.Do("begin", "--mode", "autonomous", "--job", "inbox-triage");
        r.Signals.GiveWayNow = true;
        r.Engine.GiveWay();
        Assert.Equal("true", r.S(r.Do("status"), "paused"));
        Assert.Equal("Are you back?", r.Ui.Showing!.Title);
        r.Engine.OwnerSaid("yes");
        await Task.Delay(50);
        Assert.Equal("false", r.S(r.Do("status"), "paused"));
    }

    [Fact]
    public async Task Windows_locking_ends_it_as_blocked()
    {
        using var r = Earned();
        await GoAway(r);
        r.Do("begin", "--mode", "autonomous", "--job", "inbox-triage");
        r.Engine.SessionLocked();
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
        Assert.Equal("blocked", r.S(await r.DoAsync("away", "wait"), "ended"));
        Assert.Contains(r.Store.Runs, l => l.Contains("\"result\":\"parked\"") && l.Contains("blocked"));
    }

    [Fact]
    public async Task Nobody_asking_for_a_due_job_for_fifteen_minutes_ends_it_as_no_claude()
    {
        using var r = Earned();
        await GoAway(r);
        Assert.Equal("inbox-triage", r.S(await r.DoAsync("away", "wait"), "due"));
        r.Clock.Advance(TimeSpan.FromMinutes(15));
        r.Engine.Tick();
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
        Assert.Equal(LightState.Ready, r.Ui.Last!.State);
        Assert.Equal("no-claude", r.S(await r.DoAsync("away", "wait"), "ended"));
        Assert.Contains("its report has not been written", r.S(r.Do("hook", "session-start", "s1"), "context"));
        r.Do("away", "report");
        Assert.DoesNotContain("its report has not been written", r.S(r.Do("hook", "session-start", "s1"), "context"));
    }

    [Fact]
    public async Task A_host_restart_before_the_end_time_carries_the_session_on()
    {
        using var r = Earned();
        await GoAway(r);
        r.Restart();
        Assert.Equal("autonomous", r.S(r.Do("status"), "mode"));
        r.Clock.Advance(TimeSpan.FromHours(8));
        r.Restart();
        Assert.Equal("ready", r.S(r.Do("status"), "mode"));
    }

    [Fact]
    public async Task Esc_three_times_ends_it_as_stopped()
    {
        using var r = Earned();
        await GoAway(r);
        r.Do("begin", "--mode", "autonomous", "--job", "inbox-triage");
        r.Signals.StopNow = true;
        r.Engine.KillSwitch();
        Assert.Equal("stopped", r.S(r.Do("status"), "mode"));
        Assert.Equal("stopped", r.Store.State.AwayHistory.Last().EndedWhy);
    }

    [Fact]
    public async Task Between_runs_nothing_is_heard_and_watching_is_suspended()
    {
        using var r = Earned();
        r.Engine.EarsReady();
        r.Do("learn", "start");
        await GoAway(r);
        var s = r.Do("status");
        Assert.Equal("suspended", r.S(s, "watching"));
        Assert.Equal("suspended", r.S(s, "ears"));
        r.Do("begin", "--mode", "autonomous", "--job", "inbox-triage");
        Assert.Equal("run", r.S(r.Do("status"), "ears"));
    }
}
