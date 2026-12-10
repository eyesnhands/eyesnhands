namespace Body.Core;

/// <summary>
/// Where each backlog item plugs into the engine's fixed steps. One place, so it is easy to see what
/// runs when.
/// </summary>
public sealed partial class BodyEngine
{
    partial void OnStartLocked()
    {
        // Stopped survives a restart (INV-2); nothing is left held when the host starts (INV-9).
        _e.Signals.Stopped = _state.Stopped;
        _e.Signals.StopNow = _state.Stopped;
        _e.Signals.GiveWayNow = false;
        _e.Hands.ReleaseAll();
        // A study session left open by a restart is closed: its hand-outs are gone with the working folder.
        if (_state.Study is { } study)
        {
            _state.LastStudyTo = study.To;
            _state.Study = null;
        }
    }

    partial void DispatchExtra(ParsedArgs a, ClientInfo client, CancellationToken ct, ref Task<Answer>? result)
    {
        if (HandsVerbs.Contains(a.Verb)) result = InLane(() => DoHands(a), ct);
        else result = a.Verb switch
        {
            "find" => InLane(() => DoFind(a), ct),
            "confirm" => InLaneAsync(() => DoConfirm(a, ct), ct),
            "wait" => InLaneAsync(() => DoWait(a, ct), ct),
            "notify" => Task.FromResult(DoNotify(a)),
            "learn" => DoLearn(a, ct),
            "study" => Task.FromResult(DoStudy(a, ct)),
            "job" => DoJob(a, ct),
            "hear" => InLaneAsync(() => DoHear(a, ct), ct),
            "away" => DoAway(a, ct),
            _ => null,
        };
    }

    partial void OnTickLocked(DateTime now)
    {
        TrimIfNewDayLocked(now);
        AwayCheckLocked(now);
    }

    partial void OnStartedImpl() => AwayAtStartLocked();

    partial void OnLookCountedImpl(RunState run) => AwayLookCountedLocked(run);

    partial void SessionContextExtraImpl(ref string extra) => extra += AwayContextLocked();

    partial void AddStatusExtrasImpl(Answer answer, ref bool done)
    {
        answer.With("ears", EarsRules.Status(_state, _settings, _earsWhy));
        if (_earsWhy is { } why) answer.With("earsWhy", why);
        answer.With("mic", _micPresent ? _settings.EarsMic : "none");
        if (_state.Study is { } study) answer.With("study", study.Id);
    }

    partial void LearnMoreImpl(ParsedArgs a, CancellationToken ct, ref Task<Answer>? result)
    {
        result = a[0] switch
        {
            "ears" => Task.FromResult(LearnEars(a)),
            _ => LearnEarsMore(a, ct),
        };
    }

    partial void LearnEarsMoreImpl(ParsedArgs a, CancellationToken ct, ref Task<Answer>? result);
    private Task<Answer>? LearnEarsMore(ParsedArgs a, CancellationToken ct) { Task<Answer>? r = null; LearnEarsMoreImpl(a, ct, ref r); return r; }

    partial void ForgetMoreImpl(DateTime from, DateTime to, ref int lines) => lines = _e.Recordings.ForgetTranscript(from, to);

    /// <summary>The owner turned the ears on again: the host tries the worker once more (E47).</summary>
    partial void EarsTurnedOnImpl()
    {
        if (!_earsGaveUp) return;
        _earsGaveUp = false;
        _e.Ears.Send(new System.Text.Json.Nodes.JsonObject { ["cmd"] = "restart" });
    }

    partial void AddRunRecordAwayImpl(System.Text.Json.Nodes.JsonObject record, RunState run);
    private void AddRunRecordAwayLocked(System.Text.Json.Nodes.JsonObject record, RunState run) => AddRunRecordAwayImpl(record, run);

    public event Action<TranscriptLine>? TranscriptAdded;

    partial void OnTranscriptLineImpl(TranscriptLine line) => TranscriptAdded?.Invoke(line);

    partial void AdjustLightLocked(ref LightView view)
    {
        if (view.State == LightState.Stopped) return;
        var hearing = _hearingApp is not null && _e.Clock.Now <= _hearingUntil;
        if (view.State == LightState.LearnWatching)
        {
            if (hearing) view = view with { Detail = $"hearing {_hearingApp}" };
            else if (_settings.Ears != Names.On) view = view with { Detail = "ears off" };
            else if (_earsWhy == EarsRules.NoModel) view = view with { Detail = "Ears off: the speech model is missing" };
            else if (_earsWhy == EarsRules.Down) view = view with { Detail = "Ears off" };
        }
        else if (hearing && view.State is LightState.Action or LightState.Interaction or LightState.Autonomous)
        {
            view = view with { Detail = "hearing" };
        }
    }

    partial void OnStoppedImpl(DateTime now)
    {
        // An away session ends as stopped (R-26).
        EndAwayLocked(Ended.Stopped);
        // Stopped stops the ears at once and drops every bit of waiting sound (INV-2).
        _e.Ears.Send(new System.Text.Json.Nodes.JsonObject { ["cmd"] = "drop" });
        _runHearing.Clear();
        _hearingApp = null;
        // A question showing when the owner stopped it counts as not answered (E33).
        CloseQuestionLocked("stopped");
        _pauseDecision?.TrySetResult("stopped");
        _pauseDecision = null;
    }

    partial void OnRunBeganLocked(RunState run)
    {
        _e.Signals.GiveWayNow = false;
        _runHearing.Clear();
        AwayRunBeganLocked(run);
    }

    partial void OnRunEndingLocked(RunState run, string result)
    {
        CloseQuestionLocked(result == Names.ResultStopped ? "stopped" : "ended");
        _pauseDecision?.TrySetResult(result == Names.ResultStopped ? "stopped" : result);
        _pauseDecision = null;
        if (run.Paused) _e.Ui.ClearNotice();
        // What the ears heard in the run is deleted when the run ends (R-37).
        _runHearing.Clear();
    }

    partial void AddRunRecordExtrasImpl(System.Text.Json.Nodes.JsonObject record, RunState run)
    {
        record["stops"] = new System.Text.Json.Nodes.JsonArray(run.Stops.Select(st => (System.Text.Json.Nodes.JsonNode)new System.Text.Json.Nodes.JsonObject
        {
            ["kind"] = st.Kind, ["words"] = st.Words, ["answer"] = st.Answer, ["by"] = st.By, ["at"] = st.When,
        }).ToArray());
        // For an Interaction run of a job: the end question's answer, and so whether it was clean (02 §8).
        // A routine the owner asked for in Action mode has no end question, so neither is kept (D-137).
        if (run.Job is not null && run.Mode != Names.Action)
        {
            record["endAnswer"] = _endAnswer;
            record["clean"] = _runClean ?? false;
        }
        AddRunRecordAwayLocked(record, run);
    }
}
