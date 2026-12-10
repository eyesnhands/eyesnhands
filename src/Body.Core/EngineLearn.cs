using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Body.Core;

/// <summary>
/// Learn mode (BL-2.1): watching on and off, the pause key, the never-record list, forgetting, the
/// trimmer, and opening and closing a study session with its timeline.
/// </summary>
public sealed partial class BodyEngine
{
    private DateTime _lastTrimDay = DateTime.MinValue;

    // ───────────────────────────── learn ─────────────────────────────

    private async Task<Answer> DoLearn(ParsedArgs a, CancellationToken ct)
    {
        switch (a[0])
        {
            case "start":
            case "stop":
                if (a.Positionals.Count != 1 || a.Options.Count > 0) return Answer.Bad($"usage: body learn {a[0]}");
                return a[0] == "start" ? LearnStart(byOwner: false) : LearnStop();
            case "forget":
                return LearnForget(a);
            case "never":
                return await LearnNever(a, ct).ConfigureAwait(false);
            default:
                var more = LearnMore(a, ct);
                return more is null
                    ? Answer.Bad("usage: body learn start | stop | forget --from <time> --to <time> | never --list | --add <entry> | --remove <entry>")
                    : await more.ConfigureAwait(false);
        }
    }

    /// <summary>The ears' learn verbs (BL-3.x) plug in here.</summary>
    partial void LearnMoreImpl(ParsedArgs a, CancellationToken ct, ref Task<Answer>? result);
    private Task<Answer>? LearnMore(ParsedArgs a, CancellationToken ct) { Task<Answer>? r = null; LearnMoreImpl(a, ct, ref r); return r; }

    /// <summary>Turns watching on (Learn mode). The owner's menu may also lift the pause; Claude may not (R-17).</summary>
    public Answer LearnStart(bool byOwner)
    {
        lock (_gate)
        {
            if (_state.Stopped) return Answer.Of(Status.Stopped);
            if (_state.WatchPausedByKey && !byOwner)
                return Answer.Refused(Reason.OwnerOnly).With("message", "the owner paused watching with the pause key; only the owner can start it again");
            if (byOwner && _state.WatchPausedByKey)
            {
                _state.WatchPausedByKey = false;
                _e.Recordings.Append(new LogLine(_e.Clock.Now, LogLine.Resumed, []));
            }
            _state.LearnOn = true;
            _fault = null;
            _e.Log.Info("watching turned on");
            SaveLocked();
            return Answer.Ok().With("watching", ModeRules.WatchingOf(_state));
        }
    }

    public Answer LearnStop()
    {
        lock (_gate)
        {
            if (_state.Stopped) return Answer.Of(Status.Stopped);
            _state.LearnOn = false;
            _e.Log.Info("watching turned off");
            SaveLocked();
            return Answer.Ok().With("watching", ModeRules.WatchingOf(_state));
        }
    }

    public bool LearnIsOn { get { lock (_gate) return _state.LearnOn; } }
    public bool WatchPaused { get { lock (_gate) return _state.WatchPausedByKey; } }

    /// <summary>The owner's real pause key (R-17): watching (and, from BL-3.1, hearing) pause and carry on. Nothing else can.</summary>
    public void PauseKey()
    {
        lock (_gate)
        {
            if (_state.Stopped || !(_state.LearnOn || _state.WatchPausedByKey)) return;
            var now = _e.Clock.Now;
            _state.WatchPausedByKey = !_state.WatchPausedByKey;
            if (_state.WatchPausedByKey)
            {
                _e.Recordings.Append(new LogLine(now, LogLine.Paused, []));
                var key = KeyChord.TryParse(_settings.Keys.Pause, out var k) ? k.ToString() : "Ctrl+Alt+P";
                _e.Ui.Notice($"Watching is paused. {key} to start again.");
                _e.Log.Info("watching paused by the owner");
            }
            else
            {
                _e.Recordings.Append(new LogLine(now, LogLine.Resumed, []));
                _e.Ui.ClearNotice();
                _e.Log.Info("watching resumed by the owner");
            }
            SaveLocked();
        }
    }

    private Answer LearnForget(ParsedArgs a)
    {
        if (a.UnknownOption("from", "to") is { } bad) return Answer.Bad($"learn forget does not take --{bad}");
        if (!Times.TryParse(a.Opt("from"), out var from) || !Times.TryParse(a.Opt("to"), out var to))
            return Answer.Bad("usage: body learn forget --from 2026-11-21T09:30 --to 2026-11-21T10:30");
        if (to <= from) return Answer.Bad("--to must be after --from");
        var (lines, pictures) = _e.Recordings.Forget(from, to);
        var words = ForgetMore(from, to);
        _e.Log.Info($"forgot a stretch: {lines} lines, {pictures} pictures, {words} transcript lines");
        var answer = Answer.Ok().With("from", Times.Show(from)).With("to", Times.Show(to)).With("lines", lines).With("pictures", pictures);
        if (words >= 0) answer.With("transcriptLines", words);
        return answer;
    }

    partial void ForgetMoreImpl(DateTime from, DateTime to, ref int lines);
    private int ForgetMore(DateTime from, DateTime to) { var n = -1; ForgetMoreImpl(from, to, ref n); return n; }

    private async Task<Answer> LearnNever(ParsedArgs a, CancellationToken ct)
    {
        if (a.UnknownOption("list", "add", "remove") is { } bad) return Answer.Bad($"learn never does not take --{bad}");
        if (a.Has("list") || a.Options.Count == 0)
        {
            lock (_gate) return Answer.Ok().With("never", new JsonArray(_settings.NeverRecord.Select(e => (JsonNode)JsonValue.Create(e)!).ToArray()));
        }
        if (a.Opt("add") is { } add)
        {
            if (!NeverRecord.IsValidEntry(add)) return Answer.Bad("an entry is app:<program> or title:\"<words>\"");
            var entry = NeverRecord.Normalise(add);
            lock (_gate)
            {
                if (!_settings.NeverRecord.Select(NeverRecord.Normalise).Contains(entry))
                {
                    _settings = _settings with { NeverRecord = [.. _settings.NeverRecord, entry] };
                    WriteSettingsLocked();
                }
                return Answer.Ok().With("never", new JsonArray(_settings.NeverRecord.Select(e => (JsonNode)JsonValue.Create(e)!).ToArray()));
            }
        }
        if (a.Opt("remove") is { } remove)
        {
            var entry = NeverRecord.IsValidEntry(remove) ? NeverRecord.Normalise(remove) : remove.Trim().ToLowerInvariant();
            lock (_gate)
                if (!_settings.NeverRecord.Select(e => NeverRecord.IsValidEntry(e) ? NeverRecord.Normalise(e) : e).Contains(entry))
                    return Answer.Bad($"'{remove}' is not on the never-record list");
            // Removing needs the owner's real yes on screen (R-16).
            var said = await AskOwnerAsync(new QuestionView("eyesNhands asks", "SETTING",
                $"Take \"{entry}\" off the never-record list? It will be recorded when it is in front.", "Yes", "No", false), ct).ConfigureAwait(false);
            if (said != "yes") return Answer.Refused(Reason.OwnerOnly).With("message", said == "busy" ? "another question is showing" : "the owner did not say yes on screen");
            lock (_gate)
            {
                _settings = _settings with { NeverRecord = _settings.NeverRecord.Where(e => (NeverRecord.IsValidEntry(e) ? NeverRecord.Normalise(e) : e) != entry).ToList() };
                WriteSettingsLocked();
                return Answer.Ok().With("never", new JsonArray(_settings.NeverRecord.Select(e => (JsonNode)JsonValue.Create(e)!).ToArray()));
            }
        }
        return Answer.Bad("usage: body learn never --list | --add <entry> | --remove <entry>");
    }

    private void WriteSettingsLocked()
    {
        try { _e.Store.WriteSettingsText(_settings.ToJson()); }
        catch (Exception ex) { _e.Log.Error($"settings: cannot write ({ex.GetType().Name})"); }
    }

    /// <summary>
    /// A question for the owner outside a run (the never-record list, an agreement, an away session):
    /// shown on screen, answered only by real input (INV-1). "yes", "no", "timeout", "stopped" or "busy".
    /// </summary>
    private async Task<string> AskOwnerAsync(QuestionView view, CancellationToken ct, int? seconds = null)
    {
        PendingQuestion q;
        int wait;
        lock (_gate)
        {
            if (_state.Stopped) return "stopped";
            if (_question is not null) return "busy";
            var stop = new StopRecord { Kind = "other", Words = view.Words, At = _e.Clock.Now };
            q = new PendingQuestion { Kind = "owner", Step = view.Words, Stop = stop };
            _question = q;
            _e.Ui.ShowQuestion(view);
            _waitingForOwner = true;
            wait = seconds ?? _settings.ConfirmWaitSeconds;
            SaveLocked();
        }
        var done = await Task.WhenAny(q.Answer.Task, Task.Delay(TimeSpan.FromSeconds(wait), ct)).ConfigureAwait(false);
        if (done == q.Answer.Task) return q.Answer.Task.Result;
        lock (_gate)
        {
            if (_question == q) CloseQuestionLocked("timeout");
            SaveLocked();
        }
        return "timeout";
    }

    // ───────────────────────────── recording failures and the trimmer ─────────────────────────────

    /// <summary>
    /// The watcher could not write (E23): the oldest pictures go first and the write is tried again;
    /// if it still fails, watching turns off and the light says so. Returns true to try again.
    /// </summary>
    public bool RecordingFailed(bool afterTrim)
    {
        if (!afterTrim)
        {
            _e.Log.Error("recordings: a write failed; deleting the oldest pictures first");
            Trim(emergency: true);
            return true;
        }
        lock (_gate)
        {
            _e.Log.Error("recordings: still cannot write; watching is off");
            _state.LearnOn = false;
            _fault = "Watching is off: disk full";
            SaveLocked();
        }
        return false;
    }

    /// <summary>The trimmer (Job 4): at start, once a day, and when the recordings cannot be written.</summary>
    public void Trim(bool emergency = false)
    {
        BodySettings s;
        lock (_gate) s = _settings;
        try
        {
            var files = _e.Recordings.Files();
            var limit = (long)(s.RecordingsDiskLimitGb * 1024 * 1024 * 1024);
            if (emergency) limit = Math.Max(0, files.Sum(f => f.Bytes) - Math.Max(50L * 1024 * 1024, files.Sum(f => f.Bytes) / 10));
            var delete = TrimRules.ToDelete(files, _e.Clock.Now, s.KeepRecordingsDays, s.KeepTranscriptsDays, limit);
            var failed = 0;
            foreach (var f in delete)
            {
                try { _e.Recordings.Delete(f); }
                catch (Exception) { failed++; }
            }
            if (delete.Count > 0) _e.Log.Info($"trimmer: deleted {delete.Count - failed} recording files" + (failed > 0 ? $", {failed} to try again" : ""));
        }
        catch (Exception ex) { _e.Log.Error($"trimmer: {ex.GetType().Name}"); }
    }

    private void TrimIfNewDayLocked(DateTime now)
    {
        if (now.Date == _lastTrimDay) return;
        _lastTrimDay = now.Date;
        ThreadPool.QueueUserWorkItem(_ => Trim());
    }

    // ───────────────────────────── study begin and end ─────────────────────────────

    private Answer DoStudy(ParsedArgs a, CancellationToken ct) => a[0] switch
    {
        "begin" => StudyBegin(a),
        "end" => StudyEnd(a),
        _ => StudyMore(a) ?? Answer.Bad("usage: body study begin [--from <date>] [--to <date>] [--pictures <n>] | detail | picture | end"),
    };

    partial void StudyMoreImpl(ParsedArgs a, ref Answer? result);
    private Answer? StudyMore(ParsedArgs a) { Answer? r = null; StudyMoreImpl(a, ref r); return r; }

    private Answer StudyBegin(ParsedArgs a)
    {
        if (a.UnknownOption("from", "to", "pictures") is { } bad) return Answer.Bad($"study begin does not take --{bad}");
        var now = _e.Clock.Now;
        DateTime from, to;
        int pictures;
        lock (_gate)
        {
            if (_state.Run is not null) return Answer.Of(Status.Busy).With("run", _state.Run.Id).With("message", "a run is open; one run or one study session at a time");
            if (_state.Study is not null) return Answer.Of(Status.Busy).With("study", _state.Study.Id);
            to = now.Date;
            from = _state.LastStudyTo is { } last && last.Date < now.Date ? last.Date.AddDays(1) : now.Date.AddDays(-(_settings.KeepRecordingsDays - 1));
            pictures = _settings.PicturesPerStudy;
        }
        if (a.Opt("from") is { } f && !Times.TryParseDate(f, out from)) return Answer.Bad("--from is a date: 2026-11-21");
        if (a.Opt("to") is { } t && !Times.TryParseDate(t, out to)) return Answer.Bad("--to is a date: 2026-11-21");
        if (to < from) return Answer.Bad("--to must not be before --from");
        if (a.Has("pictures") && !a.TryInt("pictures", 0, 10000, out pictures, out var perr)) return Answer.Bad(perr!);

        var days = _e.Recordings.Days().Where(d => d.Date >= from.Date && d.Date <= to.Date).OrderBy(d => d).ToList();
        var log = days.Count == 0 ? [] : _e.Recordings.Read(from.Date, to.Date.AddDays(1).AddTicks(-1));
        string id;
        StudyState study;
        lock (_gate)
        {
            if (_state.Run is not null || _state.Study is not null) return Answer.Of(Status.Busy);
            id = Ids.Study(now, _state);
            study = new StudyState { Id = id, From = from.Date, To = to.Date, Began = now, PicturesLimit = pictures, WordsLimit = _settings.WordsPerStudy };
            _state.Study = study;
            SaveLocked();
        }
        var dir = StudyDir(id);
        var file = Path.Combine(dir, "timeline.txt");
        var header = new StringBuilder()
            .Append("# Timeline ").Append(from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(" to ").Append(to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
            .Append(" — study ").Append(id).Append('\n')
            .Append("# One line per stretch in one window: time, length, app — window | clicks, typed keys (counts only), shortcuts, words most often clicked.\n")
            .Append("# Ask for the full log of a stretch with `body study detail`, and for a picture with `body study picture --at`.\n\n");
        var body = days.Count == 0 ? "(no recordings for these days)\n" : TimelineText(log, now);
        File.WriteAllText(file, header + body, new UTF8Encoding(false));
        _e.Log.Info($"study {id} began: {days.Count} day(s)");
        var answer = Answer.Ok()
            .With("study", id)
            .With("timeline", file)
            .With("days", new JsonArray(days.Select(d => (JsonNode)JsonValue.Create(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))!).ToArray()))
            .With("picturesLimit", pictures);
        AddStudyBeginExtras(answer, study, log);
        return answer;
    }

    /// <summary>The timeline text; the ears add call lines (BL-3.3).</summary>
    private string TimelineText(IReadOnlyList<LogLine> log, DateTime now)
    {
        string? text = null;
        TimelineTextImpl(log, now, ref text);
        return text ?? Timeline.Build(log, now);
    }

    partial void TimelineTextImpl(IReadOnlyList<LogLine> log, DateTime now, ref string? text);
    partial void AddStudyBeginExtrasImpl(Answer answer, StudyState study, IReadOnlyList<LogLine> log);
    private void AddStudyBeginExtras(Answer answer, StudyState study, IReadOnlyList<LogLine> log) => AddStudyBeginExtrasImpl(answer, study, log);

    private string StudyDir(string id)
    {
        var d = Path.Combine(_e.Work.Root, "studies", id);
        Directory.CreateDirectory(d);
        return d;
    }

    private Answer StudyEnd(ParsedArgs a)
    {
        if (a.Positionals.Count != 1 || a.Options.Count > 0) return Answer.Bad("usage: body study end");
        lock (_gate)
        {
            if (_state.Study is not { } study) return Answer.Refused(Reason.NoRun).With("message", "no study session is open");
            var now = _e.Clock.Now;
            var answer = Answer.Ok().With("study", study.Id).With("picturesUsed", study.PicturesUsed);
            AddStudyEndExtras(answer, study);
            answer.With("minutes", ModeRules.Minutes(study.Began, now));
            _state.LastStudyTo = study.To;
            _state.Study = null;
            SaveLocked();
            try { Directory.Delete(Path.Combine(_e.Work.Root, "studies", study.Id), recursive: true); } catch (IOException) { }
            _e.Log.Info($"study {study.Id} ended: {study.PicturesUsed} pictures");
            return answer;
        }
    }

    partial void AddStudyEndExtrasImpl(Answer answer, StudyState study);
    private void AddStudyEndExtras(Answer answer, StudyState study) => AddStudyEndExtrasImpl(answer, study);
}
