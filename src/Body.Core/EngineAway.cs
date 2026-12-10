using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Body.Core;

/// <summary>
/// Away sessions (BL-5.1, BL-5.2, 01 §13): the owner leaves, earned jobs run on time, everything else —
/// money included — waits; the session ends cleanly however it ends, and the owner is told what happened.
/// </summary>
public sealed partial class BodyEngine
{
    private DateTime _lastRealInput = DateTime.MinValue;

    private string AwayId(DateTime now)
    {
        var day = now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        if (_state.AwayCounterDate != day) { _state.AwayCounterDate = day; _state.AwayCounter = 0; }
        _state.AwayCounter++;
        return $"A-{day}-{_state.AwayCounter:000}";
    }

    private async Task<Answer> DoAway(ParsedArgs a, CancellationToken ct) => a[0] switch
    {
        "start" => await AwayStart(a, ct).ConfigureAwait(false),
        "wait" => await AwayWait(a, ct).ConfigureAwait(false),
        "stop" => AwayStop(a),
        "report" => AwayReport(a),
        _ => Answer.Bad("usage: body away start --until <time> [--looks <n>] | wait | stop | report [<away>]"),
    };

    // ───────────────────────────── start (U6) ─────────────────────────────

    private async Task<Answer> AwayStart(ParsedArgs a, CancellationToken ct)
    {
        if (a.UnknownOption("until", "looks") is { } bad) return Answer.Bad($"away start does not take --{bad}");
        if (a.Opt("until") is not { } untilText) return Answer.Bad("usage: body away start --until 16:00 [--looks <n>]");
        var now = _e.Clock.Now;
        if (AwayRules.Until(untilText, now) is not { } until) return Answer.Bad("--until is a time still to come: 16:00, or 2026-11-26T16:00");
        int looks;
        lock (_gate) looks = _settings.LooksPerAway;
        if (a.Has("looks") && !a.TryInt("looks", 1, 100000, out looks, out var lerr)) return Answer.Bad(lerr!);

        List<AwayJob> jobs = [];
        List<string> waited = [];
        lock (_gate)
        {
            if (_state.Stopped) return Answer.Of(Status.Stopped);
            if (_state.Away is not null) return Answer.Of(Status.Busy).With("away", _state.Away.Id);
            if (_state.Run is not null) return Answer.Of(Status.Busy).With("run", _state.Run.Id);
            if (_state.Study is not null) return Answer.Of(Status.Busy).With("study", _state.Study.Id);
            var names = NotebookJobs().ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var j in _state.Jobs.Keys) names.Add(j);
            foreach (var name in names.OrderBy(n => n, StringComparer.Ordinal))
            {
                var changed = AgreementChangedLocked(name);
                _state.Jobs.TryGetValue(name, out var t);
                var schedule = t?.Schedule is { } s ? AwayRules.Parse(s) : null;
                // Only earned jobs with an unchanged agreement and a schedule it can read run alone (INV-8, R-27).
                if (t is { Trust: Names.Earned } && !changed && schedule is not null) jobs.Add(new AwayJob { Job = name, Schedule = t.Schedule! });
                else waited.Add(name);
            }
        }

        var (yes, no) = YesNoKeys();
        IReadOnlyList<(string, string)> rows =
        [
            ("It will do", jobs.Count == 0 ? "nothing: no job is earned yet" : string.Join("\n", jobs.Select(j => $"{Title(j.Job)} — {j.Schedule}"))),
            ("Waiting", waited.Count == 0 ? "—" : string.Join("\n", waited.Select(w => $"{Title(w)} (not earned yet)"))),
            ("Limit", $"{looks} looks"),
        ];
        var said = await AskOwnerAsync(new QuestionView($"Leave it in charge until {until:HH:mm}?", null,
            "Paying always waits for you. Esc three times stops it.", $"Yes, go   {yes}", $"No   {no}", false, rows), ct).ConfigureAwait(false);
        switch (said)
        {
            case "stopped": return Answer.Of(Status.Stopped);
            case "busy": return Answer.Of(Status.Busy).With("message", "another question is showing");
            case "timeout": return Answer.Of(Status.NoAnswer).With("message", "the owner has not answered the away question");
        }

        lock (_gate)
        {
            var answer = Answer.Ok().With("answer", said);
            if (said != "yes") return answer.With("away", (string?)null);
            if (_state.Away is not null || _state.Run is not null) return Answer.Of(Status.Busy);
            var away = new AwayState { Id = AwayId(now), Began = _e.Clock.Now, Until = until, LooksLimit = looks, Jobs = jobs, Waited = waited };
            _state.Away = away;
            _e.Power.KeepAwake(true); // the PC and its screens stay awake for the session (Job 5)
            _e.Log.Info($"away session {away.Id} began: {jobs.Count} earned job(s), {waited.Count} waiting");
            SaveLocked();
            return answer.With("away", away.Id)
                .With("jobs", new JsonArray(jobs.Select(j => (JsonNode)new JsonObject { ["job"] = j.Job, ["schedule"] = j.Schedule }).ToArray()))
                .With("waited", new JsonArray(waited.Select(w => (JsonNode)JsonValue.Create(w)!).ToArray()))
                .With("until", Times.Show(until))
                .With("looksLimit", looks);
        }
    }

    private string Title(string job) => ReadAgreement(job, out _)?.Title ?? job;

    // ───────────────────────────── wait (Job 8) ─────────────────────────────

    /// <summary>
    /// <c>away wait</c>: Claude runs it in the background and ends its turn; it ends when a job is due —
    /// which wakes Claude — or when the session ends (03b §9). The host is the clock.
    /// </summary>
    private async Task<Answer> AwayWait(ParsedArgs a, CancellationToken ct)
    {
        if (a.Positionals.Count != 1 || a.Options.Count > 0) return Answer.Bad("usage: body away wait");
        lock (_gate)
            if (_state.Away is null)
                return _lastAwayEnded is { } why ? Answer.Ok().With("ended", why).With("away", _lastAwayId) : Answer.Refused(Reason.NoAwaySession);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            lock (_gate)
            {
                var now = _e.Clock.Now;
                AwayCheckLocked(now);
                if (_state.Away is not { } away) return Answer.Ok().With("ended", _lastAwayEnded ?? Ended.Until).With("away", _lastAwayId);
                if (_state.Run is null && away.BackAskedAt is null && AwayRules.DueJob(away, now) is { } due)
                {
                    if (away.DueJob != due) { away.DueJob = due; away.DueSince = now; SaveLocked(); }
                    return Answer.Ok().With("due", due).With("away", away.Id);
                }
            }
            await Task.Delay(250, ct).ConfigureAwait(false);
        }
    }

    // ───────────────────────────── stop, report ─────────────────────────────

    private Answer AwayStop(ParsedArgs a)
    {
        if (a.Positionals.Count != 1 || a.Options.Count > 0) return Answer.Bad("usage: body away stop");
        lock (_gate)
        {
            if (_state.Away is not { } away) return Answer.Refused(Reason.NoAwaySession);
            EndAwayLocked(Ended.OwnerBack);
            SaveLocked();
            return Answer.Ok().With("ended", Ended.OwnerBack).With("away", away.Id);
        }
    }

    private string? _lastAwayEnded;
    private string? _lastAwayId;

    /// <summary>Ends the away session (R-26): the run in progress is parked, the screens may sleep again, the owner is told.</summary>
    private void EndAwayLocked(string why)
    {
        if (_state.Away is not { } away) return;
        var now = _e.Clock.Now;
        if (_state.Run is { } run && run.Mode == Names.Autonomous && why != Ended.Stopped)
            EndRunLocked(Names.Parked, $"the away session ended ({why})", now);
        away.EndedWhy = why;
        away.EndedAt = now;
        away.ReportPending = true;
        _state.AwayHistory.Add(away);
        while (_state.AwayHistory.Count > 20) _state.AwayHistory.RemoveAt(0);
        _state.Away = null;
        _lastAwayEnded = why;
        _lastAwayId = away.Id;
        CloseQuestionLocked("ended");
        if (_state.Run is null) _e.Power.KeepAwake(false);
        var runs = ReadAwayRuns(away.Id);
        var done = runs.Count(r => r["result"]?.ToString() == Names.Done);
        var parked = runs.Count(r => r["result"]?.ToString() == Names.Parked);
        _e.Ui.Notice($"Away session over: {done} run{(done == 1 ? "" : "s")} done, {parked} parked. See Claude Code for the report.");
        _e.Log.Info($"away session {away.Id} ended: {why}");
    }

    private List<JsonObject> ReadAwayRuns(string awayId)
    {
        var list = new List<JsonObject>();
        foreach (var line in _e.Store.ReadRuns())
        {
            try { if (JsonNode.Parse(line) is JsonObject o && o["away"]?.GetValue<string>() == awayId) list.Add(o); }
            catch (System.Text.Json.JsonException) { }
        }
        return list;
    }

    /// <summary><c>away report</c>: the facts for the away report — runs, results, parked steps and why, jobs that waited, looks, minutes.</summary>
    private Answer AwayReport(ParsedArgs a)
    {
        if (a.Options.Count > 0 || a.Positionals.Count > 2) return Answer.Bad("usage: body away report [<away>]");
        AwayState? away;
        lock (_gate)
        {
            var id = a[1];
            away = id is null
                ? _state.Away ?? _state.AwayHistory.LastOrDefault()
                : _state.Away?.Id == id ? _state.Away : _state.AwayHistory.FirstOrDefault(h => h.Id == id);
            if (away is null) return Answer.Bad(id is null ? "there has been no away session" : $"there is no away session {id}");
            away.ReportPending = false;
            SaveLocked();
        }
        var runs = ReadAwayRuns(away.Id);
        var sb = new StringBuilder();
        sb.Append("# Away session ").Append(away.Id).Append('\n');
        sb.Append("Began ").Append(Times.Show(away.Began)).Append(", until ").Append(Times.Show(away.Until));
        sb.Append(away.EndedWhy is { } w ? $"; ended {Times.Show(away.EndedAt ?? away.Until)} ({w})" : "; still on").Append('\n');
        sb.Append("Looks: ").Append(away.LooksUsed).Append(" of ").Append(away.LooksLimit).Append('\n');
        sb.Append("Minutes in runs: ").Append(runs.Sum(r => r["minutes"]?.GetValue<int>() ?? 0)).Append("\n\n");
        sb.Append("## Runs\n");
        if (runs.Count == 0) sb.Append("(none)\n");
        foreach (var r in runs)
            sb.Append($"- {r["began"]} {r["job"]}: {r["result"]}, {r["looksUsed"]} looks, {r["minutes"]} min{(r["note"] is { } n ? $" — {n}" : "")}\n");
        sb.Append("\n## Parked steps\n");
        var parkedSteps = runs.SelectMany(r => (r["stops"] as JsonArray ?? []).OfType<JsonObject>().Where(s => s["answer"]?.ToString() == "park").Select(s => (Run: r, Stop: s))).ToList();
        if (parkedSteps.Count == 0) sb.Append("(none)\n");
        foreach (var (r, s) in parkedSteps)
            sb.Append($"- {r["job"]}: {s["kind"]} — {s["words"]} (by {s["by"]}{(s["kind"]?.ToString() == "pay" ? ": paying always waits for the owner" : ": not in the agreement")})\n");
        sb.Append("\n## Jobs that waited\n");
        sb.Append(away.Waited.Count == 0 ? "(none)\n" : string.Join("", away.Waited.Select(j => $"- {j} (not earned)\n")));
        var dir = Path.Combine(_e.Work.Root, "away");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"{away.Id}.txt");
        File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
        return Answer.Ok().With("file", file).With("away", away.Id).With("ended", away.EndedWhy);
    }

    // ───────────────────────────── the clock and the endings (Job 5) ─────────────────────────────

    /// <summary>Called from the tick and from <c>away wait</c>: ends the session when its time, its limit or 15 minutes of nobody asking comes (R-26, E41, E42); carries on after five quiet minutes (E39).</summary>
    private void AwayCheckLocked(DateTime now)
    {
        if (_state.Away is not { } away) return;
        if (away.BackAskedAt is { } asked && AwayRules.CarriesOnByItself(asked, _lastRealInput, now))
        {
            _e.Log.Info("away: no more real input for five minutes; carrying on");
            CarryOnAwayLocked();
        }
        if (AwayRules.EndsNow(away, now, _state.Run is not null) is { } why)
        {
            EndAwayLocked(why);
            SaveLocked();
        }
    }

    /// <summary>The owner touched the mouse or keyboard in an away session (E39): give way and ask *Are you back?*</summary>
    private void AskBackLocked()
    {
        if (_state.Away is not { } away || away.BackAskedAt is not null) return;
        away.BackAskedAt = _e.Clock.Now;
        _lastRealInput = _e.Clock.Now;
        var (yes, no) = YesNoKeys();
        CloseQuestionLocked("replaced");
        var q = new PendingQuestion { Kind = "back", Step = "Are you back?", Stop = new StopRecord { Kind = "back", Words = "Are you back?", At = _e.Clock.Now } };
        _question = q;
        _e.Ui.ShowQuestion(new QuestionView("Are you back?", null, "", $"Carry on   {yes}", $"I am back   {no}", false));
        _ = q.Answer.Task.ContinueWith(t =>
        {
            lock (_gate)
            {
                if (_state.Away?.Id != away.Id) return;
                if (t.Result == "no") { EndAwayLocked(Ended.OwnerBack); SaveLocked(); }
                else if (t.Result == "yes") CarryOnAwayLocked();
            }
        }, TaskScheduler.Default);
        SaveLocked();
    }

    private void CarryOnAwayLocked()
    {
        if (_state.Away is not { } away) return;
        away.BackAskedAt = null;
        if (_question?.Kind == "back") CloseQuestionLocked("carry-on");
        if (_state.Run is { Paused: true } run)
        {
            run.Paused = false;
            _e.Signals.GiveWayNow = false;
            _pauseDecision?.TrySetResult("yes");
            _pauseDecision = null;
        }
        _e.Signals.GiveWayNow = false;
        _e.Ui.ClearNotice();
        SaveLocked();
    }

    /// <summary>The listener heard the owner's real input: in an away session, the five quiet minutes start again.</summary>
    public void OwnerTouched()
    {
        lock (_gate) _lastRealInput = _e.Clock.Now;
    }

    /// <summary>Windows locked, or is signing out or restarting (E40): an away session ends as <c>blocked</c>; nothing runs at the lock screen.</summary>
    public void SessionLocked()
    {
        lock (_gate)
        {
            if (_state.Away is null) return;
            EndAwayLocked(Ended.Blocked);
            SaveLocked();
        }
    }

    public bool AwayOn { get { lock (_gate) return _state.Away is not null; } }

    // ───────────────────────────── the engine's fixed steps ─────────────────────────────

    partial void AutonomousBeginImpl(string job, ref Answer? result)
    {
        // One run at a time (E38) is held by begin itself; the job must be one of the session's.
        if (_state.Away is { } away && away.Jobs.All(j => !j.Job.Equals(job, StringComparison.OrdinalIgnoreCase)))
            result = Answer.Refused(Reason.NotEarned).With("message", "this job was not earned when the away session began");
    }

    partial void LooksLimitAwayImpl(string mode, ref int limit)
    {
        if (mode == Names.Autonomous && _state.Away is { } away) limit = Math.Max(0, Math.Min(limit, away.LooksLimit - away.LooksUsed));
    }

    /// <summary>In Autonomous, the host answers <c>confirm</c> itself, by the agreement or by rule, and keeps the stop (03b §7, INV-10).</summary>
    partial void ConfirmByRuleImpl(RunState run, string kind, string step, ref Answer? answer)
    {
        if (run.Mode != Names.Autonomous) return;
        var (said, by) = AwayRules.Confirm(kind, run.Job is null ? null : ReadAgreement(run.Job, out _));
        run.Stops.Add(new StopRecord { Kind = kind, Words = step, Answer = said, By = by, At = _e.Clock.Now });
        _e.Log.Info($"autonomous confirm: {kind} → {said} by {by}");
        SaveLocked();
        answer = Answer.Ok().With("answer", said).With("by", by);
    }

    partial void AddStatusAwayImpl(Answer answer, ref bool done)
    {
        if (_state.Away is not { } away) return;
        done = true;
        var next = AwayRules.NextDue(away);
        answer.With("away", new JsonObject
        {
            ["id"] = away.Id,
            ["until"] = Times.Show(away.Until),
            ["looksUsed"] = away.LooksUsed,
            ["looksLimit"] = away.LooksLimit,
            ["jobs"] = new JsonArray(away.Jobs.Select(j => (JsonNode)JsonValue.Create(j.Job)!).ToArray()),
            ["next"] = next is { } n ? Times.Show(n) : null,
        });
    }

    partial void AddRunRecordAwayImpl(JsonObject record, RunState run)
    {
        if (run.Mode == Names.Autonomous && (_state.Away?.Runs.Contains(run.Id) == true)) record["away"] = _state.Away!.Id;
    }

    /// <summary>An Autonomous run began: it is the session's, its job is no longer waiting to be asked for.</summary>
    private void AwayRunBeganLocked(RunState run)
    {
        if (run.Mode != Names.Autonomous || _state.Away is not { } away) return;
        away.Runs.Add(run.Id);
        if (away.Jobs.FirstOrDefault(j => j.Job.Equals(run.Job, StringComparison.OrdinalIgnoreCase)) is { } j) j.LastRun = run.Began;
        away.DueJob = null;
        away.DueSince = null;
    }

    /// <summary>Every look of an Autonomous run also counts against the session's limit; at it, the run is parked and the session ends (E42).</summary>
    private void AwayLookCountedLocked(RunState run)
    {
        if (run.Mode != Names.Autonomous || _state.Away is not { } away) return;
        away.LooksUsed++;
        if (away.LooksUsed >= away.LooksLimit) EndAwayLocked(Ended.Limit);
    }

    private void AwayAtStartLocked()
    {
        if (_state.Away is not { } away) return;
        // A host restart before the end time carries the session on (E43).
        if (_e.Clock.Now >= away.Until) { EndAwayLocked(Ended.Until); return; }
        away.BackAskedAt = null;
        _e.Power.KeepAwake(true);
        _e.Log.Info($"away session {away.Id} carries on after a restart");
    }

    /// <summary>For the session-start hook: an away session that ended while Claude Code was closed still needs its report (E41).</summary>
    private string AwayContextLocked()
    {
        if (_state.Away is { } on) return $"; an away session ({on.Id}) is on until {on.Until:HH:mm} — keep 'body away wait' running in the background";
        if (_state.AwayHistory.LastOrDefault() is { ReportPending: true } last)
            return $"; the away session {last.Id} ended ({last.EndedWhy}) and its report has not been written: run 'body away report' and write it";
        return "";
    }
}
