using System.Text.Json.Nodes;

namespace Body.Core;

/// <summary>
/// Giving way and asking the owner (BL-1.3): the pause when the owner touches the mouse or keyboard
/// (R-8, R-9), <c>wait</c>, <c>confirm</c> (U3), <c>notify</c>, and the owner's real answers (INV-1).
/// </summary>
public sealed partial class BodyEngine
{
    private sealed class PendingQuestion
    {
        public required string Kind { get; init; }
        public required string Step { get; init; }
        public required StopRecord Stop { get; init; }
        public TaskCompletionSource<string> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private PendingQuestion? _question;
    private TaskCompletionSource<string>? _pauseDecision;

    /// <summary>The flags the listener reads inside its hook, kept in step with the state.</summary>
    private void SyncSignalsLocked()
    {
        var s = _e.Signals;
        s.Stopped = _state.Stopped;
        s.RunOpen = _state.Run is not null && !_state.Stopped;
        s.RunPaused = _state.Run?.Paused ?? false;
        s.QuestionShowing = _question is not null;
        s.GiveWayPixels = _settings.GiveWayPixels;
        if (_state.Run is null) s.GiveWayNow = false;
        s.WatchingOn = ModeRules.WatchingOf(_state) == Names.On;
        s.AwayOn = _state.Away is not null && !_state.Stopped;
        s.PauseLive = !_state.Stopped && (_state.LearnOn || _state.WatchPausedByKey);
        UpdateEarsLocked();
    }

    // ───────────────────────────── giving way ─────────────────────────────

    /// <summary>
    /// The owner touched the mouse or keyboard during a run (E3). The listener already set the flag
    /// that stops the hands before their next event; this pauses the run.
    /// </summary>
    public void GiveWay()
    {
        lock (_gate)
        {
            if (_state.Stopped || _question is not null && _question.Kind != "back")
            {
                _e.Signals.GiveWayNow = false;
                return;
            }
            if (_state.Run is not { } run)
            {
                // Between runs of an away session: no hands to stop, only the question (E39).
                if (_state.Away is not null) AskBackLocked();
                _e.Signals.GiveWayNow = false;
                return;
            }
            if (run.Paused) return;
            _e.Signals.GiveWayNow = true;
            run.Paused = true;
            run.GaveWay++;
            _epoch++; // after carrying on, every earlier look is stale
            _e.Hands.ReleaseAll();
            _e.Hands.Ring(false, default);
            _pauseDecision = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var (yes, no) = YesNoKeys();
            if (_state.Away is not null) AskBackLocked(); // in an away session the owner is asked "Are you back?" (U6)
            else _e.Ui.Notice($"Paused — you have the mouse. {yes} to carry on, {no} to end.", persistent: true);
            _e.Log.Info($"run {run.Id} gave way");
            SaveLocked();
        }
    }

    private (string Yes, string No) YesNoKeys() => (
        KeyChord.TryParse(_settings.Keys.Yes, out var y) ? y.ToString() : "Ctrl+Alt+Y",
        KeyChord.TryParse(_settings.Keys.No, out var n) ? n.ToString() : "Ctrl+Alt+N");

    partial void HandsPausedImpl(RunState run, ref Answer? result)
    {
        if (run.Paused) result = GaveWayAnswer();
    }

    partial void GaveWayAnswerImpl(ref Answer? answer) =>
        answer = Answer.Of(Status.GaveWay).With("message", "the owner took the mouse or keyboard; the action was dropped and the run is paused: run 'body wait'");

    /// <summary>
    /// The owner's real yes or no (Ctrl+Alt+Y / Ctrl+Alt+N, or a real click on a card): answers the
    /// question showing, or carries on or ends a paused run (R-9). Nothing a program sends gets here.
    /// </summary>
    public void OwnerSaid(string what)
    {
        lock (_gate)
        {
            if (_question is { } q)
            {
                q.Stop.Answer = what;
                q.Stop.By = "owner";
                q.Stop.At = _e.Clock.Now;
                CloseQuestionLocked(what);
                _e.Log.Info($"question answered {what} by the owner");
                SaveLocked();
                return;
            }
            if (_state.Run is { Paused: true } run)
            {
                if (what == "yes")
                {
                    run.Paused = false;
                    _e.Signals.GiveWayNow = false;
                    _e.Ui.ClearNotice();
                    _e.Log.Info($"run {run.Id} carries on");
                    _pauseDecision?.TrySetResult("yes");
                    _pauseDecision = null;
                    SaveLocked();
                }
                else
                {
                    _e.Log.Info($"run {run.Id} ended by the owner after giving way");
                    var decision = _pauseDecision;
                    _pauseDecision = null;
                    EndRunLocked(Names.Parked, "the owner ended it after taking over", _e.Clock.Now);
                    _e.Ui.ClearNotice();
                    SaveLocked();
                    decision?.TrySetResult("no");
                }
                return;
            }
            OwnerSaidExtraLocked(what);
        }
    }

    partial void OwnerSaidExtraImpl(string what);
    private void OwnerSaidExtraLocked(string what) => OwnerSaidExtraImpl(what);

    private void CloseQuestionLocked(string result)
    {
        if (_question is not { } q) return;
        _question = null;
        _e.Ui.HideQuestion();
        _waitingForOwner = false;
        q.Answer.TrySetResult(result);
    }

    // ───────────────────────────── wait ─────────────────────────────

    private async Task<Answer> DoWait(ParsedArgs a, CancellationToken ct)
    {
        if (a.UnknownOption("wait") is { } bad) return Answer.Bad($"wait does not take --{bad}");
        if (a.Positionals.Count > 0) return Answer.Bad("usage: body wait");
        TaskCompletionSource<string> decision;
        int seconds;
        lock (_gate)
        {
            if (ModeRules.NeedsRun(_state) is { } no) return no;
            if (!_state.Run!.Paused) return Answer.Ok().With("resumed", true);
            decision = _pauseDecision ??= new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            seconds = _settings.ConfirmWaitSeconds;
        }
        if (a.Opt("wait") is { } w && !(int.TryParse(w, out seconds) && seconds is >= 1 and <= 86400)) return Answer.Bad("--wait must be a number of seconds");
        var done = await Task.WhenAny(decision.Task, Task.Delay(TimeSpan.FromSeconds(seconds), ct)).ConfigureAwait(false);
        if (done != decision.Task)
            return Answer.Of(Status.NoAnswer).With("message", "the owner has not decided yet; the run is still paused. Wait again, or end your turn and say you are waiting");
        return decision.Task.Result switch
        {
            "yes" => Answer.Ok().With("resumed", true),
            "no" => Answer.Ok().With("resumed", false).With("ended", "owner"),
            "stopped" => Answer.Of(Status.Stopped),
            var other => Answer.Ok().With("resumed", false).With("ended", other),
        };
    }

    // ───────────────────────────── confirm ─────────────────────────────

    private async Task<Answer> DoConfirm(ParsedArgs a, CancellationToken ct)
    {
        if (a.UnknownOption("kind", "step", "wait") is { } bad) return Answer.Bad($"confirm does not take --{bad}");
        var kind = a.Opt("kind");
        var step = a.Opt("step")?.Trim();
        if (kind is null || Array.IndexOf(Names.StepKinds, kind) < 0) return Answer.Bad("--kind must be send, delete, pay, publish, install, setting or other");
        if (string.IsNullOrEmpty(step)) return Answer.Bad("--step must say what it is about to do");
        int seconds;
        lock (_gate) seconds = _settings.ConfirmWaitSeconds;
        if (a.Opt("wait") is { } w && !(int.TryParse(w, out seconds) && seconds is >= 1 and <= 86400)) return Answer.Bad("--wait must be a number of seconds");

        PendingQuestion q;
        lock (_gate)
        {
            if (ModeRules.NeedsRun(_state) is { } no) return no;
            var run = _state.Run!;
            Answer? byRule = null;
            ConfirmByRuleLocked(run, kind, step, ref byRule);
            if (byRule is not null) return byRule;

            if (_question is { } current && current.Kind == kind && current.Step == step)
            {
                q = current; // the same call again waits on the same question (E31)
            }
            else
            {
                CloseQuestionLocked("replaced");
                var stop = new StopRecord { Kind = kind, Words = step, At = _e.Clock.Now };
                run.Stops.Add(stop);
                q = new PendingQuestion { Kind = kind, Step = step, Stop = stop };
                _question = q;
                var words = step.EndsWith('?') || step.EndsWith('.') ? step : step + "?";
                var (yes, no2) = YesNoKeys();
                _e.Ui.ShowQuestion(new QuestionView("eyesNhands asks", kind.ToUpperInvariant(), words, $"Yes   {yes}", $"No   {no2}", Pay: kind == "pay"));
                _waitingForOwner = true;
                _e.Log.Info($"question: {kind}");
                SaveLocked();
            }
        }

        var done = await Task.WhenAny(q.Answer.Task, Task.Delay(TimeSpan.FromSeconds(seconds), ct)).ConfigureAwait(false);
        if (done != q.Answer.Task)
            return Answer.Of(Status.NoAnswer).With("message", "the owner has not answered yet; the question is still showing. Ask again with the same call, or end your turn and say you are waiting. Silence is never a yes");
        return q.Answer.Task.Result switch
        {
            "yes" => Answer.Ok().With("answer", "yes").With("by", "owner"),
            "no" => Answer.Ok().With("answer", "no").With("by", "owner"),
            "stopped" => Answer.Of(Status.Stopped),
            "replaced" => Answer.Of(Status.NoAnswer).With("message", "another question took this one's place"),
            _ => Answer.Refused(Reason.NoRun).With("message", "the run ended while the question was showing"),
        };
    }

    /// <summary>Interaction and Autonomous answers by rule (BL-4.1, BL-5.1) plug in here.</summary>
    partial void ConfirmByRuleImpl(RunState run, string kind, string step, ref Answer? answer);
    private void ConfirmByRuleLocked(RunState run, string kind, string step, ref Answer? answer) => ConfirmByRuleImpl(run, kind, step, ref answer);

    // ───────────────────────────── notify ─────────────────────────────

    private Answer DoNotify(ParsedArgs a)
    {
        if (a.UnknownOption("waiting") is { } bad) return Answer.Bad($"notify does not take --{bad}");
        var text = string.Join(' ', a.Positionals).Trim();
        if (text.Length == 0) return Answer.Bad("usage: body notify \"<text>\" [--waiting]");
        if (text.Length > 300) text = text[..300] + "…";
        lock (_gate)
        {
            var waiting = a.Has("waiting");
            _e.Ui.Notice(text, persistent: waiting);
            if (waiting) _waitingForOwner = true;
            RefreshLightLocked();
        }
        return Answer.Ok();
    }

    /// <summary>*Waiting for you* lasts until the next command (03b §7).</summary>
    private void NextCommandLocked(string verb)
    {
        if (verb is "status" or "hook" or "notify" or "wait" or "confirm") return;
        if (_waitingForOwner && _question is null)
        {
            _waitingForOwner = false;
            RefreshLightLocked();
        }
    }

    // ───────────────────────────── find ─────────────────────────────

    private Answer DoFind(ParsedArgs a)
    {
        if (a.UnknownOption("in") is { } bad) return Answer.Bad($"find does not take --{bad}");
        var words = string.Join(' ', a.Positionals).Trim();
        if (words.Length == 0) return Answer.Bad("usage: body find \"<words>\" [--in <look>]");
        LookRecord look;
        lock (_gate)
        {
            if (ModeRules.NeedsRun(_state) is { } no) return no;
            var id = a.Opt("in");
            var found = id is null ? _looks.Latest : _looks.Find(id);
            if (found is null) return Answer.Bad(id is null ? "take a look first: find reads the words in a look" : $"there is no look {id} in this run");
            look = found;
            if (look.LayoutVersion != _layoutVersion || look.Epoch != _epoch)
                return Answer.Of(Status.StaleLook).With("look", look.Id).With("why", look.LayoutVersion != _layoutVersion ? "the screens changed" : "the run gave way or was re-armed since");
            if (look.ShownWindow is { } shown)
            {
                var now = _e.Desktop.WindowRect(shown.Id);
                if (now != shown.Rect) return Answer.Of(Status.StaleLook).With("look", look.Id).With("why", now is null ? "the window closed" : "the window moved or changed size");
            }
        }
        if (!_e.Desktop.InputDesktopIsOurs()) return Blocked();
        var lines = _e.Reader.Read(look.Region);
        var matches = FindRules.Match(lines, words);
        var array = new JsonArray();
        foreach (var m in matches)
        {
            if (look.PointName(m.Center) is not { } name) continue;
            array.Add(new JsonObject { ["text"] = m.Text, ["point"] = name });
        }
        if (array.Count == 0) return Answer.Of(Status.NotFound).With("look", look.Id).With("message", "those words were not read in the look; look, and name the point yourself");
        return Answer.Ok().With("look", look.Id).With("matches", array);
    }
}
