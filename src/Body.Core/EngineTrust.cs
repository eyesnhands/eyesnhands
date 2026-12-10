using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Body.Core;

/// <summary>
/// Handing over a job and earning trust (BL-4.1, BL-4.2): the agreement approved on screen with real keys,
/// Interaction runs of a job, the end-of-run question, clean runs, the promotion question, stepping back.
/// Only real-key answers raise trust (INV-11).
/// </summary>
public sealed partial class BodyEngine
{
    private string AgreementFile(string job) => Path.Combine(JobsDir, job, "agreement.md");

    private Agreement? ReadAgreement(string job, out string? problem)
    {
        problem = null;
        var f = AgreementFile(job);
        if (!File.Exists(f)) { problem = $"there is no agreement for '{job}': write jobs/{job}/agreement.md first"; return null; }
        return AgreementRules.Parse(File.ReadAllText(f, Encoding.UTF8), out problem);
    }

    /// <summary>
    /// A changed agreement sends the job back (R-25, E27): it differs from the one the owner approved by even
    /// one character. Checked whenever the job is listed or begun.
    /// </summary>
    private bool AgreementChangedLocked(string job)
    {
        if (!_state.Jobs.TryGetValue(job, out var t) || t.Fingerprint is null) return false;
        var f = AgreementFile(job);
        var now = File.Exists(f) ? AgreementRules.Fingerprint(File.ReadAllText(f, Encoding.UTF8)) : "";
        if (now == t.Fingerprint) return false;
        if (t.Trust == Names.Earned || t.CleanRuns > 0)
        {
            TrustRules.StepBack(t);
            _e.Log.Info($"job {job}: the agreement changed; back to interaction");
            SaveLocked();
        }
        return true;
    }

    partial void JobMoreImpl(ParsedArgs a, CancellationToken ct, ref Task<Answer>? result)
    {
        result = a[0] switch
        {
            "agree" => JobAgree(a, ct),
            "reset" => Task.FromResult(JobReset(a)),
            "runs" => Task.FromResult(JobRuns(a)),
            _ => null,
        };
    }

    // ───────────────────────────── job agree (U4) ─────────────────────────────

    private async Task<Answer> JobAgree(ParsedArgs a, CancellationToken ct)
    {
        if (a.Positionals.Count != 2 || a.Options.Count > 0) return Answer.Bad("usage: body job agree <job>");
        var job = a[1]!;
        if (!JobName.IsMatch(job) || !JobExists(job)) return Answer.Bad($"there is no job '{job}' with a guide in the notebook");
        var agreement = ReadAgreement(job, out var problem);
        if (agreement is null) return Answer.Bad(problem!);
        var (yes, no) = YesNoKeys();
        var said = await AskOwnerAsync(new QuestionView("Hand over this job?", agreement.Title,
            "It will ask before every step that matters until you have approved three runs in a row.",
            $"Approve   {yes}", $"Not now   {no}", false, AgreementRules.CardRows(agreement)), ct).ConfigureAwait(false);
        switch (said)
        {
            case "stopped": return Answer.Of(Status.Stopped);
            case "busy": return Answer.Of(Status.Busy).With("message", "another question is showing");
            case "timeout": return Answer.Of(Status.NoAnswer).With("message", "the owner has not answered; ask again with the same call");
        }
        lock (_gate)
        {
            var t = TrustOfLocked(job);
            if (said == "yes")
            {
                // A real-key yes: the job is handed over, in Interaction mode until earned (R-23).
                t.Trust = Names.Interaction;
                t.CleanRuns = 0;
                t.Agreed = _e.Clock.Now;
                t.Fingerprint = agreement.Fingerprint;
                t.Schedule = agreement.When;
                t.PromotionDeclined = false;
                _e.Log.Info($"job {job}: the owner approved the agreement");
                SaveLocked();
            }
            return Answer.Ok().With("job", job).With("answer", said).With("by", "owner")
                .With("trust", t.Trust).With("cleanRuns", t.CleanRuns)
                .With("agreed", t.Agreed?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
    }

    // ───────────────────────────── begin a job's run ─────────────────────────────

    partial void CheckBeginExtraImpl(string mode, string? task, string? job, ref Answer? result)
    {
        if (job is not null && !JobName.IsMatch(job)) { result = Answer.Bad("a job is named by its folder in the notebook, such as inbox-triage"); return; }
        // An Action run of a job is a routine the owner asked for (D-137): allowed at any trust, and it never
        // changes the trust.
        if (job is not null && !JobExists(job)) { result = Answer.Bad($"there is no job '{job}' with a guide in the notebook"); return; }
        if (mode == Names.Autonomous)
        {
            if (job is null) { result = Answer.Bad("an autonomous run is always a job: --job <job>"); return; }
            // INV-8: an unchanged agreement, an earned job, and an away session the owner started.
            var changed = AgreementChangedLocked(job);
            _state.Jobs.TryGetValue(job, out var t);
            if (changed) { result = Answer.Refused(Reason.AgreementChanged).With("message", "the agreement differs from the one the owner approved: run 'body job agree'"); return; }
            if (t is not { Trust: Names.Earned }) { result = Answer.Refused(Reason.NotEarned); return; }
            if (_state.Away is null) { result = Answer.Refused(Reason.NoAwaySession); return; }
            AutonomousBeginLocked(job, ref result);
        }
        else if (job is not null) AgreementChangedLocked(job);
    }

    partial void AutonomousBeginImpl(string job, ref Answer? result);
    private void AutonomousBeginLocked(string job, ref Answer? result) => AutonomousBeginImpl(job, ref result);

    partial void LooksLimitForImpl(string mode, string? job, ref int limit)
    {
        // An agreement's limits are for the runs it governs; a routine the owner asked for has the usual limit.
        if (job is not null && mode != Names.Action && ReadAgreement(job, out _) is { LooksLimit: { } l }) limit = Math.Min(limit, l);
        LooksLimitAwayLocked(mode, ref limit);
    }

    partial void LooksLimitAwayImpl(string mode, ref int limit);
    private void LooksLimitAwayLocked(string mode, ref int limit) => LooksLimitAwayImpl(mode, ref limit);

    partial void AddBeginExtrasImpl(Answer answer, RunState run)
    {
        if (run.Job is null) return;
        _state.Jobs.TryGetValue(run.Job, out var t);
        answer.With("trust", t?.Trust ?? Names.Seen).With("cleanRuns", t?.CleanRuns ?? 0);
    }

    // ───────────────────────────── end: the end question and promotion (U5) ─────────────────────────────

    private string? _endAnswer;

    /// <summary>
    /// <c>end</c>. For an Interaction run of a job, the host first asks the owner on screen whether it was
    /// done their way (U5), and reports <c>clean</c>, <c>cleanRuns</c>, <c>trust</c> and <c>promoted</c> (R-24).
    /// </summary>
    private async Task<Answer> DoEndAsync(ParsedArgs a, CancellationToken ct)
    {
        if (a.UnknownOption("result", "note") is { } bad) return Answer.Bad($"end does not take --{bad}");
        if (a.Positionals.Count > 0) return Answer.Bad("usage: body end --result done|parked|failed [--note \"…\"]");
        var result = a.Opt("result");
        if (result is null || Array.IndexOf(Names.EndResults, result) < 0) return Answer.Bad("--result must be done, parked or failed");

        RunState run;
        lock (_gate)
        {
            if (_state.Run is not { } r) return Answer.Refused(Reason.NoRun);
            run = r;
        }
        var jobRun = run.Mode == Names.Interaction && run.Job is not null;
        if (!jobRun) return DoEnd(a);

        string? endAnswer = null;
        if (result == Names.Done)
        {
            var (yes, no) = YesNoKeys();
            endAnswer = await AskRunQuestionAsync("end", "Did it do this the way you would?", run.Job!, $"Yes   {yes}", $"No   {no}", ct).ConfigureAwait(false);
            if (endAnswer == "stopped") return Answer.Of(Status.Stopped);
            if (endAnswer == "timeout")
                return Answer.Of(Status.NoAnswer).With("message", "the owner has not answered the end question; it is still showing: run the same end again, or end your turn and say you are waiting");
            if (endAnswer is not ("yes" or "no")) return Answer.Refused(Reason.NoRun);
        }

        bool clean, promoted = false, askPromotion;
        JobTrust t;
        lock (_gate)
        {
            if (_state.Run?.Id != run.Id) return Answer.Refused(Reason.NoRun);
            t = TrustOfLocked(run.Job!);
            clean = TrustRules.IsClean(run.Mode, run.Job, run.Stops, endAnswer) && result == Names.Done;
            TrustRules.AfterRun(t, clean, result);
            if (TrustRules.OwnerSaidNo(run.Stops, endAnswer)) TrustRules.StepBack(t);
            t.LastRun = _e.Clock.Now;
            askPromotion = TrustRules.AskPromotion(t, clean);
            _endAnswer = endAnswer;
            SaveLocked();
        }

        if (askPromotion)
        {
            // Three clean runs in a row: let it work alone? A no changes nothing; it is asked after the next clean run (R-24).
            var (yes, _) = YesNoKeys();
            var title = ReadAgreement(run.Job!, out _)?.Title ?? run.Job!;
            var said = await AskRunQuestionAsync("promotion", $"Let it do \"{title}\" alone while you are away?", run.Job!, $"Yes   {yes}", "Not yet", ct).ConfigureAwait(false);
            lock (_gate)
            {
                if (said == "yes" && t.Trust == Names.Interaction)
                {
                    t.Trust = Names.Earned;
                    promoted = true;
                    _e.Log.Info($"job {run.Job}: earned");
                }
                SaveLocked();
            }
        }

        lock (_gate)
        {
            if (_state.Run?.Id != run.Id) return Answer.Refused(Reason.NoRun);
            var now = _e.Clock.Now;
            var answer = Answer.Ok().With("run", run.Id).With("looksUsed", run.LooksUsed).With("minutes", ModeRules.Minutes(run.Began, now))
                .With("clean", clean).With("cleanRuns", t.CleanRuns).With("trust", t.Trust).With("promoted", promoted);
            _runClean = clean;
            EndRunLocked(result, a.Opt("note"), now);
            _runClean = null;
            _endAnswer = null;
            SaveLocked();
            return answer;
        }
    }

    private bool? _runClean;

    /// <summary>A question of the run (the end question, promotion): shown on screen, answered only by real input.</summary>
    private async Task<string> AskRunQuestionAsync(string kind, string words, string job, string yesText, string noText, CancellationToken ct)
    {
        PendingQuestion q;
        int seconds;
        lock (_gate)
        {
            if (_state.Stopped) return "stopped";
            if (_question is { } current && current.Kind == kind && current.Step == words) q = current;
            else
            {
                CloseQuestionLocked("replaced");
                q = new PendingQuestion { Kind = kind, Step = words, Stop = new StopRecord { Kind = kind, Words = words, At = _e.Clock.Now } };
                _question = q;
                _e.Ui.ShowQuestion(new QuestionView("eyesNhands asks", job, words, yesText, noText, false));
                _waitingForOwner = true;
                SaveLocked();
            }
            seconds = _settings.ConfirmWaitSeconds;
        }
        var done = await Task.WhenAny(q.Answer.Task, Task.Delay(TimeSpan.FromSeconds(seconds), ct)).ConfigureAwait(false);
        return done == q.Answer.Task ? q.Answer.Task.Result : "timeout";
    }

    // ───────────────────────────── job reset and job runs (BL-4.2) ─────────────────────────────

    /// <summary><c>job reset &lt;job&gt; --why</c>: a correction afterwards steps the job back (R-25, D-25). Needs no approval.</summary>
    private Answer JobReset(ParsedArgs a)
    {
        if (a.UnknownOption("why") is { } bad) return Answer.Bad($"job reset does not take --{bad}");
        if (a.Positionals.Count != 2 || string.IsNullOrWhiteSpace(a.Opt("why"))) return Answer.Bad("usage: body job reset <job> --why \"<what the owner corrected>\"");
        var job = a[1]!;
        if (!JobName.IsMatch(job)) return Answer.Bad("a job is named by its folder in the notebook, such as inbox-triage");
        lock (_gate)
        {
            if (!JobExists(job) && !_state.Jobs.ContainsKey(job)) return Answer.Bad($"there is no job '{job}'");
            var t = TrustOfLocked(job);
            TrustRules.StepBack(t);
            _e.Log.Info($"job {job}: reset by a correction");
            SaveLocked();
            return Answer.Ok().With("job", job).With("trust", t.Trust).With("cleanRuns", t.CleanRuns);
        }
    }

    /// <summary><c>job runs &lt;job&gt;</c>: a text file of every run of the job — date, mode, looks, minutes, stops, result, clean.</summary>
    private Answer JobRuns(ParsedArgs a)
    {
        if (a.Positionals.Count != 2 || a.Options.Count > 0) return Answer.Bad("usage: body job runs <job>");
        var job = a[1]!;
        if (!JobName.IsMatch(job)) return Answer.Bad("a job is named by its folder in the notebook, such as inbox-triage");
        var runs = new List<JsonObject>();
        foreach (var line in _e.Store.ReadRuns())
        {
            try
            {
                if (JsonNode.Parse(line) is JsonObject o && o["job"]?.GetValue<string>() == job) runs.Add(o);
            }
            catch (JsonException) { }
        }
        var sb = new StringBuilder();
        sb.Append("# Runs of ").Append(job).Append('\n');
        sb.Append("# date · mode · looks · minutes · stops (kind=answer by whom) · result · clean (— when asked for by the owner) [· for the blanks filled]\n\n");
        foreach (var r in runs)
        {
            var stops = r["stops"] is JsonArray st && st.Count > 0
                ? string.Join(", ", st.OfType<JsonObject>().Select(s => $"{s["kind"]}={s["answer"]?.ToString() ?? "no answer"} by {s["by"]?.ToString() ?? "—"}"))
                : "no stops";
            sb.Append(r["began"]).Append(" · ").Append(r["mode"]).Append(" · ").Append(r["looksUsed"]).Append(" looks · ")
              .Append(r["minutes"]).Append(" min · ").Append(stops).Append(" · ").Append(r["result"]).Append(" · ")
              .Append(r["clean"] is null ? "—" : r["clean"]!.GetValue<bool>() ? "clean" : "not clean");
            if (FilledOf(r) is { } filled) sb.Append(" · for ").Append(filled);
            sb.Append('\n');
        }
        if (runs.Count == 0) sb.Append("(no runs yet)\n");
        var dir = Path.Combine(_e.Work.Root, "jobs");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"{job}-runs.txt");
        File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
        return Answer.Ok().With("job", job).With("file", file).With("runs", runs.Count);
    }

    /// <summary>For the light's menu (U8): each job, its trust and its clean runs.</summary>
    public IReadOnlyList<(string Job, string Trust, int CleanRuns)> JobsAndTrust()
    {
        var names = NotebookJobs().ToHashSet(StringComparer.OrdinalIgnoreCase);
        lock (_gate)
        {
            foreach (var j in _state.Jobs.Keys) names.Add(j);
            return names.OrderBy(n => n, StringComparer.Ordinal)
                .Select(n => _state.Jobs.TryGetValue(n, out var t) ? (n, t.Trust, t.CleanRuns) : (n, Names.Seen, 0))
                .ToList();
        }
    }
}
