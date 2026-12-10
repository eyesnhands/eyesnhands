using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Body.Core;

/// <summary>The edges the engine is given. The host passes the Windows ones; the tests pass stand-ins.</summary>
public sealed class EngineEdges
{
    public required IDesktop Desktop { get; init; }
    public required IOwnerUi Ui { get; init; }
    public required IStore Store { get; init; }
    public required IWorkFolder Work { get; init; }
    public required IBodyLog Log { get; init; }
    public IClock Clock { get; init; } = new SystemClock();
    public IPower Power { get; init; } = new NoPower();
    public IHands Hands { get; init; } = new NoHands();
    public IListenerControl Listener { get; init; } = new NoListener();
    public Signals Signals { get; init; } = new();
    public ITextReader Reader { get; init; } = new NoReader();
    public IRecordings Recordings { get; init; } = new NoRecordings();
    public IEars Ears { get; init; } = new NoEars();

    private sealed class NoEars : IEars
    {
        public void Send(JsonObject command) { }
    }

    private sealed class NoRecordings : IRecordings
    {
        public void Append(LogLine line) { }
        public IReadOnlyList<DateTime> Days() => [];
        public IReadOnlyList<LogLine> Read(DateTime from, DateTime to) => [];
        public IReadOnlyList<(DateTime At, string File)> Pictures(DateTime from, DateTime to) => [];
        public (int Lines, int Pictures) Forget(DateTime from, DateTime to) => (0, 0);
        public IReadOnlyList<RecordingFile> Files() => [];
        public void Delete(RecordingFile file) { }
        public SizeI PictureSize(string file) => new(1, 1);
        public void CopyShrunk(string from, string to, SizeI size) { }
        public void AppendTranscript(TranscriptLine line) { }
        public IReadOnlyList<TranscriptLine> ReadTranscript(DateTime from, DateTime to) => [];
        public int ForgetTranscript(DateTime from, DateTime to) => 0;
    }

    private sealed class NoReader : ITextReader
    {
        public IReadOnlyList<TextLine> Read(RectI region) => [];
    }

    private sealed class NoPower : IPower { public void KeepAwake(bool on) { } }

    private sealed class NoListener : IListenerControl
    {
        public bool Probe() => true;
        public bool Restore() => true;
    }

    private sealed class NoHands : IHands
    {
        public void MoveTo(PointI p, int seq) { }
        public void Button(MouseButton button, bool down, int seq) { }
        public void Wheel(int delta, bool horizontal, int seq) { }
        public void Key(int vk, bool down, int seq) { }
        public void Unicode(char c, bool down, int seq) { }
        public void ReleaseAll() { }
        public void Ring(bool show, PointI at) { }
        public (int Vk, Mods Mods)? KeyFor(char c) => null;
    }
}

/// <summary>
/// The body host's brain: every verb of the contract (03b), every lock of 03 §7, and the state that
/// survives restarts. It makes no Windows calls; the edges do.
/// </summary>
public sealed partial class BodyEngine
{
    private readonly EngineEdges _e;
    private readonly BodyPaths _paths;
    private readonly string _version;

    private readonly object _gate = new();
    private readonly SemaphoreSlim _runLane = new(1, 1);
    private HostState _state = new();
    private BodySettings _settings = BodySettings.Defaults;
    private readonly LookBook _looks = new();
    private string? _layoutFingerprint;
    private int _layoutVersion;
    private int _epoch;
    private int _commandsInProgress;
    private bool _waitingForOwner;
    private string? _fault;

    public BodyEngine(EngineEdges edges, BodyPaths paths, string version)
    {
        _e = edges;
        _paths = paths;
        _version = version;
    }

    public string Version => _version;
    public BodySettings Settings { get { lock (_gate) return _settings; } }

    /// <summary>A copy of the state, for the UI and the tests.</summary>
    public HostState StateSnapshot()
    {
        lock (_gate) return Clone(_state);
    }

    public string Mode { get { lock (_gate) return ModeRules.ModeOf(_state); } }

    private static HostState Clone(HostState s) =>
        System.Text.Json.JsonSerializer.Deserialize<HostState>(System.Text.Json.JsonSerializer.Serialize(s))!;

    // ───────────────────────────── start, tick, screens ─────────────────────────────

    /// <summary>Called once when the host starts: loads the state, closes a run left open by a crash (E9).</summary>
    public void Start()
    {
        lock (_gate)
        {
            _state = _e.Store.LoadState();
            LoadSettingsLocked();
            OnStartLocked();
            if (_state.Run is { } run)
            {
                _e.Log.Info($"start: run {run.Id} was open when the host stopped; ending it as interrupted");
                RecordRunLocked(run, Names.Interrupted, "the host went down", _e.Clock.Now);
                _e.Work.DeleteRunDir(run.Id);
                _state.Run = null;
                _e.Ui.Notice("eyesNhands restarted.");
            }
            _state.ControllingSessions.Clear();
            CheckLayoutLocked(_e.Desktop.ReadScreens());
            OnStartedLocked();
            SaveLocked();
            _e.Log.Info($"start: mode {ModeRules.ModeOf(_state)}, host {_version}");
        }
    }

    partial void OnStartLocked();
    partial void OnStartedImpl();
    private void OnStartedLocked() => OnStartedImpl();
    partial void OnLookCountedImpl(RunState run);

    /// <summary>Called every few seconds by the host: the run watchdog (Job 6) and the timed rules.</summary>
    public void Tick()
    {
        lock (_gate)
        {
            var now = _e.Clock.Now;
            if (_state.Run is { } run && ModeRules.RunIsIdle(run, now, _commandsInProgress > 0))
            {
                _e.Log.Info($"watchdog: run {run.Id} had no command for 15 minutes; interrupted");
                EndRunLocked(Names.Interrupted, "no command for 15 minutes", now);
                _e.Ui.ClearNotice();
                SaveLocked();
            }
            OnTickLocked(now);
        }
    }

    partial void OnTickLocked(DateTime now);

    /// <summary>Windows said the screens changed (E10): every earlier look goes stale.</summary>
    public void ScreensMayHaveChanged()
    {
        lock (_gate) CheckLayoutLocked(_e.Desktop.ReadScreens());
    }

    private void CheckLayoutLocked(ScreenLayout layout)
    {
        var fp = layout.Fingerprint;
        if (fp == _layoutFingerprint) return;
        if (_layoutFingerprint is not null) _e.Log.Info($"screens changed: {layout.Screens.Count} screen(s); earlier looks are stale");
        _layoutFingerprint = fp;
        _layoutVersion++;
    }

    public void ReloadSettings()
    {
        lock (_gate)
        {
            LoadSettingsLocked();
            SaveLocked();
        }
    }

    private void LoadSettingsLocked()
    {
        string text;
        try { text = _e.Store.ReadSettingsText(); }
        catch (Exception ex) { _e.Log.Error($"settings: cannot read ({ex.GetType().Name}); using the defaults"); text = ""; }
        if (string.IsNullOrWhiteSpace(text))
        {
            _settings = BodySettings.Defaults;
            try { _e.Store.WriteSettingsText(_settings.ToJson()); } catch (Exception ex) { _e.Log.Error($"settings: cannot write the defaults ({ex.GetType().Name})"); }
            return;
        }
        _settings = BodySettings.FromJson(text, out var problems);
        foreach (var p in problems) _e.Log.Error("settings: " + p);
    }

    // ───────────────────────────── the request entry ─────────────────────────────

    private static readonly string[] AllVerbs =
        ["status", "host", "begin", "end", "look", "find", "hear", "move", "click", "drag", "scroll", "type", "press",
         "confirm", "wait", "notify", "learn", "study", "job", "away"];

    /// <summary>One request from the body command: its argv, as typed.</summary>
    public async Task<Answer> HandleAsync(IReadOnlyList<string> argv, ClientInfo client, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        Client.Value = client;
        var a = ParsedArgs.Parse(argv);
        Answer answer;
        if (a.Error is not null) answer = Answer.Bad(a.Error);
        else
        {
            try
            {
                answer = await DispatchAsync(a, client, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                answer = Answer.Bad("the request was cancelled");
            }
            catch (Exception ex)
            {
                _e.Log.Error($"{a.Verb}: failed with {ex.GetType().Name}: {ex.Message}");
                answer = Answer.Bad($"the body host failed on '{a.Verb}': {ex.GetType().Name}");
            }
        }
        // Logged: the verb and the status only, never the arguments (03 §10).
        _e.Log.Info($"{(a.Verb == "" ? "?" : a.Verb)} {answer.Status} {sw.ElapsedMilliseconds}ms");
        return answer;
    }

    private Task<Answer> DispatchAsync(ParsedArgs a, ClientInfo client, CancellationToken ct)
    {
        switch (a.Verb)
        {
            case "status": return Task.FromResult(DoStatus(a));
            case "host": return Task.FromResult(DoHost(a));
            case "hook": return Task.FromResult(DoHook(a));
            // Only the owner's real keys or mouse re-arm (R-7, INV-1): no verb can.
            case "rearm" or "re-arm" or "arm" or "unstop" or "resume":
                return Task.FromResult(Answer.Refused(Reason.OwnerOnly).With("message", "only the owner can re-arm, with Ctrl+Alt+R or the status light's menu"));
        }
        if (Array.IndexOf(AllVerbs, a.Verb) < 0)
            return Task.FromResult(Answer.Bad($"unknown verb '{a.Verb}'; the verbs are {string.Join(", ", AllVerbs)}"));
        lock (_gate)
        {
            // While Stopped, every verb except status answers stopped (E2, R-6).
            if (_state.Stopped) return Task.FromResult(Answer.Of(Status.Stopped));
            NextCommandLocked(a.Verb);
        }
        return a.Verb switch
        {
            "begin" => InLane(() => DoBegin(a, client), ct),
            "end" => InLaneAsync(() => DoEndAsync(a, ct), ct),
            "look" => InLane(() => DoLook(a), ct),
            _ => DispatchMoreAsync(a, client, ct),
        };
    }

    /// <summary>The verbs later backlog items add. Until then they answer bad-request.</summary>
    private Task<Answer> DispatchMoreAsync(ParsedArgs a, ClientInfo client, CancellationToken ct)
    {
        var handled = TryDispatchMore(a, client, ct);
        return handled ?? Task.FromResult(Answer.Bad($"'{a.Verb}' is not in this version of the body host"));
    }

    private Task<Answer>? TryDispatchMore(ParsedArgs a, ClientInfo client, CancellationToken ct)
    {
        Task<Answer>? result = null;
        DispatchExtra(a, client, ct, ref result);
        return result;
    }

    partial void DispatchExtra(ParsedArgs a, ClientInfo client, CancellationToken ct, ref Task<Answer>? result);

    /// <summary>Commands of a run are handled one at a time, in the order they arrive (03 §3).</summary>
    private async Task<Answer> InLane(Func<Answer> work, CancellationToken ct)
    {
        await _runLane.WaitAsync(ct).ConfigureAwait(false);
        Interlocked.Increment(ref _commandsInProgress);
        try { return work(); }
        finally
        {
            Interlocked.Decrement(ref _commandsInProgress);
            lock (_gate) if (_state.Run is { } r) r.LastActivity = _e.Clock.Now;
            _runLane.Release();
        }
    }

    private async Task<Answer> InLaneAsync(Func<Task<Answer>> work, CancellationToken ct)
    {
        await _runLane.WaitAsync(ct).ConfigureAwait(false);
        Interlocked.Increment(ref _commandsInProgress);
        try { return await work().ConfigureAwait(false); }
        finally
        {
            Interlocked.Decrement(ref _commandsInProgress);
            lock (_gate) if (_state.Run is { } r) r.LastActivity = _e.Clock.Now;
            _runLane.Release();
        }
    }

    // ───────────────────────────── status and host ─────────────────────────────

    private Answer DoStatus(ParsedArgs a)
    {
        if (a.Positionals.Count > 0 || a.Options.Count > 0) return Answer.Bad("status takes no arguments");
        var layout = _e.Desktop.ReadScreens();
        lock (_gate)
        {
            CheckLayoutLocked(layout);
            var s = _state;
            var answer = Answer.Ok()
                .With("mode", ModeRules.ModeOf(s))
                .With("armed", !s.Stopped)
                .With("paused", s.Run?.Paused ?? false)
                .With("watching", ModeRules.WatchingOf(s));
            AddStatusExtras(answer);
            answer.With("run", s.Run is { } r
                    ? new JsonObject
                    {
                        ["id"] = r.Id, ["mode"] = r.Mode, ["job"] = r.Job, ["filled"] = RoutineRules.ToJson(r.Filled),
                        ["looksUsed"] = r.LooksUsed, ["looksLimit"] = r.LooksLimit,
                    }
                    : null);
            AddStatusAway(answer);
            if (s.Stopped && s.StoppedReason is not null) answer.With("stoppedBy", s.StoppedReason);
            answer.With("screens", new JsonArray(layout.Screens.Select(sc => (JsonNode)new JsonObject
                {
                    ["id"] = sc.Id, ["width"] = sc.Bounds.Width, ["height"] = sc.Bounds.Height,
                    ["scale"] = sc.Scale, ["main"] = sc.Main,
                }).ToArray()))
                .With("notebook", _paths.Notebook)
                .With("host", _version);
            return answer;
        }
    }

    partial void AddStatusExtrasImpl(Answer answer, ref bool done);
    private void AddStatusExtras(Answer answer) { var done = false; AddStatusExtrasImpl(answer, ref done); }
    partial void AddStatusAwayImpl(Answer answer, ref bool done);
    private void AddStatusAway(Answer answer)
    {
        var done = false;
        AddStatusAwayImpl(answer, ref done);
        if (!done) answer.With("away", (JsonNode?)null);
    }

    private static Answer DoHost(ParsedArgs a)
    {
        // The command starts the host itself when it is down; a host that answers is already running.
        if (a[0] == "start" && a.Positionals.Count == 1) return Answer.Ok().With("started", false);
        return Answer.Bad("usage: body host start");
    }

    // ───────────────────────────── begin and end ─────────────────────────────

    private Answer DoBegin(ParsedArgs a, ClientInfo client)
    {
        if (a.UnknownOption("mode", "task", "job", "fill") is { } bad) return Answer.Bad($"begin does not take --{bad}");
        if (a.Positionals.Count > 0) return Answer.Bad("usage: body begin --mode action|interaction|autonomous --task \"…\" | --job <job> [--fill \"<blank>=<value>; …\"]");
        var mode = a.Opt("mode");
        if (mode is null || Array.IndexOf(Names.RunModes, mode) < 0) return Answer.Bad("--mode must be action, interaction or autonomous");
        var task = a.Opt("task");
        var job = a.Opt("job");
        if (task is not null && job is not null) return Answer.Bad("give --task or --job, not both");
        if (task is null && job is null) return Answer.Bad("give --task \"…\" or --job <job>");
        if (task is not null && string.IsNullOrWhiteSpace(task)) return Answer.Bad("--task is empty");
        Dictionary<string, string>? filled = null;
        if (a.Opt("fill") is { } fillText)
        {
            if (job is null) return Answer.Bad("--fill fills the blanks of a routine: give --job <routine> too");
            filled = RoutineRules.ParseFill(fillText, out var fillProblem);
            if (filled is null) return Answer.Bad(fillProblem!);
        }

        lock (_gate)
        {
            if (ModeRules.CanBegin(_state) is { } no) return no;
            // A routine's blanks are all filled, and nothing else (D-137), before anything else is checked.
            if (job is not null && FillProblem(job, filled) is { } fillBad) return Answer.Bad(fillBad);
            var extra = CheckBeginExtra(mode, task, job);
            if (extra is not null) return extra;
            var now = _e.Clock.Now;
            var run = new RunState
            {
                Id = Ids.Run(now, _state),
                Mode = mode,
                Task = task,
                Job = job,
                Filled = filled,
                Began = now,
                LastActivity = now,
                LooksLimit = LooksLimitFor(mode, job),
            };
            _state.Run = run;
            _looks.Clear();
            _waitingForOwner = false;
            _state.ControllingSessions.Clear();
            ClaimControllingSessionsLocked(now);
            _e.Ui.ClearNotice();
            OnRunBeganLocked(run);
            SaveLocked();
            _e.Power.KeepAwake(true);
            _e.Log.Info($"run {run.Id} began, mode {mode}");
            var answer = Answer.Ok().With("run", run.Id).With("mode", mode).With("job", job);
            if (filled is not null) answer.With("filled", RoutineRules.ToJson(filled));
            AddBeginExtras(answer, run);
            answer.With("looksLimit", run.LooksLimit);
            // The listener must still hear before the hands may work (03 §6, E8).
            if (CheckListenerAtRunStart() is { } stopped) return stopped;
            return answer;
        }
    }

    partial void CheckBeginExtraImpl(string mode, string? task, string? job, ref Answer? result);
    private Answer? CheckBeginExtra(string mode, string? task, string? job)
    {
        Answer? result = null;
        CheckBeginExtraImpl(mode, task, job, ref result);
        if (result is null && mode != Names.Action && !_modesSupported.Contains(mode))
            result = Answer.Bad($"--mode {mode} is not in this version of the body host");
        return result;
    }

    private readonly HashSet<string> _modesSupported = [Names.Action, Names.Interaction, Names.Autonomous];

    partial void LooksLimitForImpl(string mode, string? job, ref int limit);
    private int LooksLimitFor(string mode, string? job)
    {
        var limit = _settings.LooksPerRun;
        LooksLimitForImpl(mode, job, ref limit);
        return limit;
    }

    partial void OnRunBeganLocked(RunState run);
    partial void AddBeginExtrasImpl(Answer answer, RunState run);
    private void AddBeginExtras(Answer answer, RunState run) => AddBeginExtrasImpl(answer, run);

    private Answer DoEnd(ParsedArgs a)
    {
        if (a.UnknownOption("result", "note") is { } bad) return Answer.Bad($"end does not take --{bad}");
        if (a.Positionals.Count > 0) return Answer.Bad("usage: body end --result done|parked|failed [--note \"…\"]");
        var result = a.Opt("result");
        if (result is null || Array.IndexOf(Names.EndResults, result) < 0) return Answer.Bad("--result must be done, parked or failed");
        lock (_gate)
        {
            if (_state.Run is not { } run) return Answer.Refused(Reason.NoRun);
            var now = _e.Clock.Now;
            var looksUsed = run.LooksUsed;
            var minutes = ModeRules.Minutes(run.Began, now);
            var answer = Answer.Ok().With("run", run.Id).With("looksUsed", looksUsed).With("minutes", minutes);
            EndRunLocked(result, a.Opt("note"), now);
            SaveLocked();
            return answer;
        }
    }

    /// <summary>Closes the open run: records it, deletes its looks, gives the light back (02 §1: looks are deleted when the run ends).</summary>
    private void EndRunLocked(string result, string? note, DateTime now, bool keepSessions = false)
    {
        if (_state.Run is not { } run) return;
        RecordRunLocked(run, result, note, now);
        // A job's last run is its last run in any mode (D-137). Only a job that already has a trust record keeps
        // it there; for the others `job list` reads it from the run records, so a routine's run makes no record.
        if (run.Job is not null && _state.Jobs.TryGetValue(run.Job, out var trust)) trust.LastRun = now;
        OnRunEndingLocked(run, result);
        _e.Work.DeleteRunDir(run.Id);
        _looks.Clear();
        _state.Run = null;
        // Stopped keeps the sessions that had control frozen until the owner re-arms (D-30).
        if (!keepSessions) _state.ControllingSessions.Clear();
        _waitingForOwner = false;
        _e.Power.KeepAwake(false);
        _e.Log.Info($"run {run.Id} ended {result}, {run.LooksUsed} looks");
        RefreshLightLocked();
    }

    partial void OnRunEndingLocked(RunState run, string result);

    private void RecordRunLocked(RunState run, string result, string? note, DateTime ended)
    {
        var o = new JsonObject
        {
            ["id"] = run.Id,
            ["mode"] = run.Mode,
            ["job"] = run.Job,
            ["task"] = run.Task,
            ["began"] = run.Began.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            ["ended"] = ended.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            ["result"] = result,
            ["note"] = note,
            ["looksUsed"] = run.LooksUsed,
            ["minutes"] = ModeRules.Minutes(run.Began, ended),
            ["gaveWay"] = run.GaveWay,
        };
        if (RoutineRules.ToJson(run.Filled) is { } filled) o["filled"] = filled;
        AddRunRecordExtras(o, run);
        try { _e.Store.AppendRun(OneLineJson.Write(o)); }
        catch (Exception ex) { _e.Log.Error($"run record: cannot write ({ex.GetType().Name})"); }
    }

    partial void AddRunRecordExtrasImpl(JsonObject record, RunState run);
    private void AddRunRecordExtras(JsonObject record, RunState run) => AddRunRecordExtrasImpl(record, run);

    // ───────────────────────────── look ─────────────────────────────

    private Answer DoLook(ParsedArgs a)
    {
        if (a.UnknownOption("at") is { } bad) return Answer.Bad($"look does not take --{bad}");
        if (a.Positionals.Count > 1) return Answer.Bad("usage: body look [map|window|close] [--at <point>]");
        var kind = (a[0] ?? Names.Window).ToLowerInvariant();
        if (Array.IndexOf(Names.LookKinds, kind) < 0) return Answer.Bad("the look kind must be map, window or close");
        if (a.Has("at") && kind != Names.Close) return Answer.Bad("--at is for a close look");
        PointRef? at = null;
        if (a.Opt("at") is { } atText)
        {
            if (!PointRef.TryParse(atText, out var p, out var err)) return Answer.Bad(err!);
            at = p;
        }

        RunState run;
        PointI? atScreen = null;
        lock (_gate)
        {
            if (ModeRules.NeedsRun(_state) is { } no) return no;
            run = _state.Run!;
            if (LookBlockedLocked() is { } blockedAnswer) return blockedAnswer;
            if (run.LooksUsed >= run.LooksLimit)
            {
                _e.Ui.Notice("Look limit reached. It has stopped.");
                return Answer.Of(Status.LimitReached).With("looksUsed", run.LooksUsed).With("looksLimit", run.LooksLimit);
            }
            if (at is { IsHere: false } pt)
            {
                var resolved = ResolvePointLocked(pt);
                if (resolved.Error is not null) return resolved.Error;
                atScreen = resolved.Screen;
            }
        }

        if (!_e.Desktop.InputDesktopIsOurs()) return Answer.Of(Status.Blocked).With("message", "Windows is showing the lock screen or its own admin prompt");

        var layout = _e.Desktop.ReadScreens();
        WindowInfo? fg = null;
        RectI region;
        var pointer = _e.Desktop.Pointer();
        lock (_gate) CheckLayoutLocked(layout);
        var virtualBounds = layout.VirtualBounds;
        JsonObject covers;
        switch (kind)
        {
            case Names.Map:
                region = virtualBounds;
                covers = new JsonObject { ["screens"] = new JsonArray(layout.Screens.Select(s => (JsonNode)s.Id).ToArray()) };
                break;
            case Names.Window:
                fg = _e.Desktop.Foreground();
                region = fg is { IsBody: false } ? fg.Rect.Intersect(virtualBounds) : default;
                if (region.IsEmpty) { fg = null; region = layout.Main.Bounds; }
                covers = new JsonObject
                {
                    ["app"] = fg?.App,
                    ["window"] = fg?.Title,
                    ["screen"] = layout.ScreenFor(region).Id,
                };
                break;
            default:
                var center = atScreen ?? pointer;
                var screen = layout.ScreenAt(center) ?? layout.Main;
                region = RectI.CenteredWithin(center, LookRules.CloseWidth, LookRules.CloseHeight, screen.Bounds);
                var under = _e.Desktop.VisibleWindows().FirstOrDefault(w => w.Rect.Contains(center));
                covers = new JsonObject { ["screen"] = screen.Id, ["app"] = under?.App, ["window"] = under?.Title };
                break;
        }

        var size = LookRules.FitFor(kind, region);
        var windows = _e.Desktop.VisibleWindows();
        string id, file;
        int layoutVersion, epoch;
        lock (_gate)
        {
            if (_state.Run?.Id != run.Id) return Answer.Refused(Reason.NoRun);
            if (_state.Stopped) return Answer.Of(Status.Stopped);
            id = Ids.Look(_state);
            file = Path.Combine(_e.Work.RunDir(run.Id), id + ".png");
            layoutVersion = _layoutVersion;
            epoch = _epoch;
        }
        var probe = new LookRecord
        {
            Id = id, RunId = run.Id, Kind = kind, File = file, Region = region, Width = size.Width, Height = size.Height,
            LayoutVersion = layoutVersion, Epoch = epoch, Windows = windows, TakenAt = _e.Clock.Now,
            ShownWindow = kind == Names.Window ? fg : null,
        };
        var pointerInPicture = probe.ToPicture(pointer);
        var snap = _e.Desktop.Snap(region, size, pointerInPicture, file, fg?.Id);

        lock (_gate)
        {
            if (_state.Run?.Id != run.Id) return Answer.Refused(Reason.NoRun);
            _looks.Add(probe);
            run.LooksUsed++;
            run.LastActivity = _e.Clock.Now;
            OnLookCountedImpl(run);
            SaveLocked();
            var answer = Answer.Ok()
                .With("look", id).With("kind", kind).With("file", file)
                .With("width", size.Width).With("height", size.Height)
                .With("tokens", LookRules.Tokens(size.Width, size.Height))
                .With("covers", covers)
                .With("pointer", pointerInPicture is { } q ? $"{id}:{q.X},{q.Y}" : null)
                .With("looksUsed", run.LooksUsed).With("looksLimit", run.LooksLimit);
            if (snap.Blank) answer.With("blank", true).With("message", "the picture came out black: this window cannot be pictured (protected video or a screen that is off); do not read it as the screen");
            return answer;
        }
    }

    partial void LookBlockedLockedImpl(ref Answer? result);
    private Answer? LookBlockedLocked() { Answer? r = null; LookBlockedLockedImpl(ref r); return r; }

    /// <summary>The result of turning a point into a screen position: the position, or the answer to give (E5, E6).</summary>
    private readonly record struct Resolved(PointI Screen, LookRecord? Look, Answer? Error);

    private Resolved ResolvePointLocked(PointRef p)
    {
        if (p.IsHere) return new Resolved(_e.Desktop.Pointer(), null, null);
        var look = _looks.Find(p.Look!);
        if (look is null) return new Resolved(default, null, Answer.Bad($"there is no look {p.Look} in this run"));
        if (!look.InPicture(p.X, p.Y))
            return new Resolved(default, look, Answer.Bad($"{p} is outside the picture of {look.Id}, which is {look.Width}x{look.Height}"));
        var screen = look.ToScreen(p.X, p.Y);
        var staleness = LookRules.Check(look, screen, _layoutVersion, _epoch, id => _e.Desktop.WindowRect(id));
        if (staleness != Staleness.Fresh)
            return new Resolved(screen, look, Answer.Of(Status.StaleLook).With("look", look.Id).With("why", StaleWhy(staleness)));
        return new Resolved(screen, look, null);
    }

    private static string StaleWhy(Staleness s) => s switch
    {
        Staleness.ScreensChanged => "the screens changed",
        Staleness.GaveWayOrRearmed => "the run gave way or was re-armed since",
        Staleness.WindowMoved => "the window moved or changed size",
        Staleness.WindowClosed => "the window closed",
        _ => "",
    };

    // ───────────────────────────── state, light ─────────────────────────────

    private void SaveLocked()
    {
        SyncSignalsLocked();
        try { _e.Store.SaveState(_state); }
        catch (Exception ex) { _e.Log.Error($"state: cannot save ({ex.GetType().Name})"); }
        try
        {
            _e.Store.WritePublic(new PublicState(ModeRules.ModeOf(_state), _state.Stopped, _state.StoppedReason,
                _state.Run?.Id, _state.Run?.Mode, _state.ControllingSessions.ToList(), _version, _e.Clock.Now));
        }
        catch (Exception ex) { _e.Log.Error($"public state: cannot write ({ex.GetType().Name})"); }
        RefreshLightLocked();
    }

    private void RefreshLightLocked()
    {
        var view = LightRules.For(_state, _settings, _fault, _waitingForOwner);
        AdjustLightLocked(ref view);
        _e.Ui.ShowLight(view);
    }

    partial void AdjustLightLocked(ref LightView view);

    /// <summary>For the host's menu and the tests: the light as it should be now.</summary>
    public LightView CurrentLight()
    {
        lock (_gate)
        {
            var view = LightRules.For(_state, _settings, _fault, _waitingForOwner);
            AdjustLightLocked(ref view);
            return view;
        }
    }
}
