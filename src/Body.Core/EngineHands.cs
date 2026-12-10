namespace Body.Core;

/// <summary>
/// The hands (03b §6, 03 §5): move, click, drag, scroll, type, press — with the real mouse and
/// keyboard, aimed by points named in looks, gliding like a hand and never jumping (D-9, D-59).
/// </summary>
public sealed partial class BodyEngine
{
    private readonly Random _random = new();
    private int _peekCounter;

    /// <summary>Thrown inside the hands when they must stop: the answer to give.</summary>
    private sealed class HandsHalted(Answer answer) : Exception
    {
        public Answer Answer { get; } = answer;
    }

    private static readonly HashSet<string> HandsVerbs = ["move", "click", "drag", "scroll", "type", "press"];

    private Answer DoHands(ParsedArgs a)
    {
        var speedOpt = a.Opt("speed");
        if (speedOpt is not null && Array.IndexOf(Names.Speeds, speedOpt) < 0) return Answer.Bad("--speed must be watch, normal or fast");

        RunState run;
        Pace pace;
        lock (_gate)
        {
            if (ModeRules.NeedsRun(_state) is { } no) return no;
            run = _state.Run!;
            if (HandsPausedLocked(run) is { } paused) return paused;
            pace = Pace.Of(speedOpt ?? _settings.Speed);
        }

        return a.Verb switch
        {
            "move" => PointerVerb(a, run, pace, "move", ["speed"], 1),
            "click" => PointerVerb(a, run, pace, "click", ["speed", "button", "times", "with"], 1),
            "drag" => PointerVerb(a, run, pace, "drag", ["speed"], 2),
            "scroll" => PointerVerb(a, run, pace, "scroll", ["speed", "notches"], 2),
            "type" => TypeVerb(a, run, pace),
            _ => PressVerb(a, run, pace),
        };
    }

    partial void HandsPausedImpl(RunState run, ref Answer? result);
    private Answer? HandsPausedLocked(RunState run) { Answer? r = null; HandsPausedImpl(run, ref r); return r; }

    // ───────────────────────────── move, click, drag, scroll ─────────────────────────────

    private Answer PointerVerb(ParsedArgs a, RunState run, Pace pace, string verb, string[] options, int positionals)
    {
        if (a.UnknownOption(options) is { } bad) return Answer.Bad($"{verb} does not take --{bad}");
        var usage = verb switch
        {
            "move" => "body move <point>",
            "click" => "body click <point> [--button left|right|middle] [--times 1|2|3] [--with ctrl|shift|alt]",
            "drag" => "body drag <point> <point> [<point> …]",
            _ => "body scroll <point> up|down|left|right [--notches <n>]",
        };
        if (verb == "drag" ? a.Positionals.Count < 2 : a.Positionals.Count != positionals) return Answer.Bad("usage: " + usage);
        if (verb == "drag" && a.Positionals.Count > PathPlan.MaxPoints) return Answer.Bad($"a drag takes at most {PathPlan.MaxPoints} points");

        var button = MouseButton.Left;
        var times = 1;
        var with = Mods.None;
        var notches = 3;
        var direction = "";
        if (verb == "click")
        {
            switch (a.Opt("button") ?? "left")
            {
                case "left": break;
                case "right": button = MouseButton.Right; break;
                case "middle": button = MouseButton.Middle; break;
                default: return Answer.Bad("--button must be left, right or middle");
            }
            if (a.Opt("times") is { } t && !(int.TryParse(t, out times) && times is >= 1 and <= 3)) return Answer.Bad("--times must be 1, 2 or 3");
            if (a.Opt("with") is { } w)
            {
                foreach (var part in w.Split(['+', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var m = part.ToLowerInvariant() switch { "ctrl" or "control" => Mods.Ctrl, "shift" => Mods.Shift, "alt" => Mods.Alt, _ => Mods.None };
                    if (m == Mods.None) return Answer.Bad("--with must be ctrl, shift or alt (or several joined with +)");
                    with |= m;
                }
            }
        }
        if (verb == "scroll")
        {
            direction = a[1]!.ToLowerInvariant();
            if (direction is not ("up" or "down" or "left" or "right")) return Answer.Bad("the direction must be up, down, left or right");
            if (a.Opt("notches") is { } n && !(int.TryParse(n, out notches) && notches is >= 1 and <= 50)) return Answer.Bad("--notches must be a whole number from 1 to 50");
        }

        // Every point is checked before anything moves: a bad or stale point clicks nothing (E5, E6).
        var targets = new List<(PointI Screen, LookRecord? Look)>();
        var pointCount = verb == "drag" ? a.Positionals.Count : 1;
        lock (_gate)
        {
            for (var i = 0; i < pointCount; i++)
            {
                if (!PointRef.TryParse(a[i], out var p, out var err)) return Answer.Bad(err!);
                var r = ResolvePointLocked(p);
                if (r.Error is not null) return r.Error;
                targets.Add((r.Screen, r.Look));
            }
        }
        if (!_e.Desktop.InputDesktopIsOurs()) return Blocked();

        var target = targets[^1].Screen;
        try
        {
            _e.Signals.HandsBusy = true;
            switch (verb)
            {
                case "move":
                    Glide(targets[0].Screen, pace);
                    break;
                case "click":
                    Glide(targets[0].Screen, pace);
                    Rest(pace.PauseBeforePressMs);
                    foreach (var vk in ModVks(with)) Send(seq => _e.Hands.Key(vk, true, seq));
                    for (var i = 0; i < times; i++)
                    {
                        if (i > 0) Rest(70 + _random.Next(40));
                        Send(seq => _e.Hands.Button(button, true, seq));
                        Rest(45 + _random.Next(40));
                        Send(seq => _e.Hands.Button(button, false, seq));
                    }
                    foreach (var vk in ModVks(with).Reverse()) Send(seq => _e.Hands.Key(vk, false, seq));
                    break;
                case "drag":
                    Glide(targets[0].Screen, pace);
                    Rest(pace.PauseBeforePressMs);
                    Send(seq => _e.Hands.Button(MouseButton.Left, true, seq));
                    Rest(120);
                    if (targets.Count == 2) Glide(targets[1].Screen, pace);
                    else Trace([.. targets.Select(t => t.Screen)], pace);
                    Rest(Math.Max(80, pace.PauseBeforePressMs / 2));
                    Send(seq => _e.Hands.Button(MouseButton.Left, false, seq));
                    break;
                case "scroll":
                    Glide(targets[0].Screen, pace);
                    Rest(pace.PauseBeforePressMs);
                    var horizontal = direction is "left" or "right";
                    var delta = direction is "up" or "right" ? 120 : -120;
                    for (var i = 0; i < notches; i++)
                    {
                        if (i > 0) Rest(pace == Pace.Watch ? 160 : pace == Pace.Fast ? 25 : 60);
                        Send(seq => _e.Hands.Wheel(delta, horizontal, seq));
                    }
                    break;
            }
            ConfirmHeard();
        }
        catch (HandsHalted h)
        {
            return h.Answer;
        }
        finally
        {
            _e.Signals.HandsBusy = false;
            _e.Hands.ReleaseAll();
            _e.Hands.Ring(false, default);
        }
        return HandsAnswer(run, target, targets[^1].Look);
    }

    private static IEnumerable<int> ModVks(Mods m)
    {
        if (m.HasFlag(Mods.Ctrl)) yield return KeyChord.VkLControl;
        if (m.HasFlag(Mods.Alt)) yield return KeyChord.VkLMenu;
        if (m.HasFlag(Mods.Shift)) yield return KeyChord.VkLShift;
        if (m.HasFlag(Mods.Win)) yield return KeyChord.VkLWin;
    }

    // ───────────────────────────── type and press ─────────────────────────────

    private Answer TypeVerb(ParsedArgs a, RunState run, Pace pace)
    {
        if (a.UnknownOption("speed") is { } bad) return Answer.Bad($"type does not take --{bad}");
        if (a.Positionals.Count == 0) return Answer.Bad("usage: body type \"<text>\"");
        var text = string.Join(' ', a.Positionals);
        if (text.Length > 20000) return Answer.Bad("the text is too long to type (over 20 000 characters)");
        if (!_e.Desktop.InputDesktopIsOurs()) return Blocked();

        var plan = TypingPlan.Plan(text, _e.Hands.KeyFor);
        var front = _e.Desktop.Foreground();
        var startWindow = front?.Id;
        var typed = 0;
        try
        {
            _e.Signals.HandsBusy = true;
            foreach (var stroke in plan)
            {
                // The window in front changed while typing: stop, say how much went in (E15).
                if (_e.Desktop.Foreground()?.Id != startWindow)
                    return Answer.Of(Status.FocusChanged).With("typed", typed).With("of", plan.Count).With("window", _e.Desktop.Foreground()?.Title);
                Stroke(stroke, pace);
                typed++;
                Rest(TypingPlan.DelayMs(pace, _random));
            }
            ConfirmHeard();
        }
        catch (HandsHalted h)
        {
            return h.Answer.Status == Status.Stopped || h.Answer.Status == Status.GaveWay ? h.Answer.With("typed", typed) : h.Answer;
        }
        finally
        {
            _e.Signals.HandsBusy = false;
            _e.Hands.ReleaseAll();
        }
        return HandsAnswer(run, null, null, front);
    }

    private void Stroke(KeyStroke k, Pace pace)
    {
        if (k.IsUnicode)
        {
            Send(seq => _e.Hands.Unicode(k.Unicode, true, seq));
            Send(seq => _e.Hands.Unicode(k.Unicode, false, seq));
            return;
        }
        var mods = ModVks(k.Mods).ToList();
        foreach (var vk in mods) Send(seq => _e.Hands.Key(vk, true, seq));
        Send(seq => _e.Hands.Key(k.Vk, true, seq));
        Rest(Math.Max(4, pace.KeyIntervalMs / 4));
        Send(seq => _e.Hands.Key(k.Vk, false, seq));
        for (var i = mods.Count - 1; i >= 0; i--) { var vk = mods[i]; Send(seq => _e.Hands.Key(vk, false, seq)); }
    }

    private Answer PressVerb(ParsedArgs a, RunState run, Pace pace)
    {
        if (a.UnknownOption("speed") is { } bad) return Answer.Bad($"press does not take --{bad}");
        if (a.Positionals.Count != 1 || !KeyChord.TryParse(a[0], out var chord))
            return Answer.Bad("usage: body press <keys>, such as enter, ctrl+s, alt+tab or win");
        if (!_e.Desktop.InputDesktopIsOurs()) return Blocked();
        // The keys go to the window in front now; a key such as Alt+F4 can close it and bring another forward.
        var front = _e.Desktop.Foreground();
        try
        {
            _e.Signals.HandsBusy = true;
            var mods = chord.ModifierVks().ToList();
            foreach (var vk in mods) { Send(seq => _e.Hands.Key(vk, true, seq)); Rest(25); }
            Send(seq => _e.Hands.Key(chord.Vk, true, seq));
            Rest(Math.Max(30, pace.KeyIntervalMs));
            Send(seq => _e.Hands.Key(chord.Vk, false, seq));
            for (var i = mods.Count - 1; i >= 0; i--) { var vk = mods[i]; Rest(15); Send(seq => _e.Hands.Key(vk, false, seq)); }
            ConfirmHeard();
        }
        catch (HandsHalted h)
        {
            return h.Answer;
        }
        finally
        {
            _e.Signals.HandsBusy = false;
            _e.Hands.ReleaseAll();
        }
        return HandsAnswer(run, null, null, front);
    }

    // ───────────────────────────── the driver ─────────────────────────────

    /// <summary>The pointer travels from where it is to the target, step by small step, with the ring (D-59, U2).</summary>
    private void Glide(PointI to, Pace pace)
    {
        var from = _e.Desktop.Pointer();
        var steps = GlidePlan.Plan(from, to, pace, _random);
        _e.Hands.Ring(true, from);
        foreach (var s in steps)
        {
            Rest(s.DelayMs);
            var p = new PointI(s.X, s.Y);
            Send(seq => _e.Hands.MoveTo(p, seq));
            _e.Hands.Ring(true, p);
        }
    }

    /// <summary>With the button held, the pointer follows the points in order, straight between them (D-134).</summary>
    private void Trace(IReadOnlyList<PointI> points, Pace pace)
    {
        foreach (var s in PathPlan.Plan(points, pace))
        {
            Rest(s.DelayMs);
            var p = new PointI(s.X, s.Y);
            Send(seq => _e.Hands.MoveTo(p, seq));
            _e.Hands.Ring(true, p);
        }
    }

    /// <summary>Sends one event, after checking that nothing has asked the hands to stop (R-5, R-8, D-31).</summary>
    private void Send(Action<int> send)
    {
        CheckHalt();
        var seq = NextSeq();
        _health.Sent(seq, _e.Clock.Ms);
        send(seq);
        if (_e.Signals.StopNow) { _e.Hands.ReleaseAll(); CheckHalt(); }
    }

    /// <summary>Waits in small slices, so a stop is answered within milliseconds, not after a long pause.</summary>
    private void Rest(int ms)
    {
        while (ms > 0)
        {
            CheckHalt();
            var slice = Math.Min(ms, 10);
            _e.Clock.Sleep(slice);
            ms -= slice;
        }
        CheckHalt();
    }

    private void CheckHalt()
    {
        if (_e.Signals.StopNow) throw new HandsHalted(Answer.Of(Status.Stopped));
        if (_e.Signals.GiveWayNow) throw new HandsHalted(GaveWayAnswer());
        _health.Heard(_e.Signals.HeardSeq);
        if (_health.Stalled(_e.Clock.Ms)) ListenerStalledDuringHands();
    }

    partial void GaveWayAnswerImpl(ref Answer? answer);
    private Answer GaveWayAnswer() { Answer? a = null; GaveWayAnswerImpl(ref a); return a ?? Answer.Of(Status.GaveWay); }

    /// <summary>At the end of an action, every event sent must have been heard (D-31).</summary>
    private void ConfirmHeard()
    {
        var until = _e.Clock.Ms + ListenerHealth.HearWithinMs + 50;
        while (true)
        {
            _health.Heard(_e.Signals.HeardSeq);
            if (_health.AllHeard) return;
            if (_e.Clock.Ms > until) { ListenerStalledDuringHands(); return; }
            _e.Clock.Sleep(5);
        }
    }

    /// <summary>The listener did not hear an event the hands sent (E8): the hands stop; restore it once; else Stopped.</summary>
    private void ListenerStalledDuringHands()
    {
        _e.Hands.ReleaseAll();
        if (!_e.Desktop.InputDesktopIsOurs())
        {
            _health.Forget();
            throw new HandsHalted(Blocked());
        }
        _e.Log.Error("listener: an event the hands sent was not heard; restoring the listener");
        _health.Forget();
        if (_e.Listener.Restore() && _e.Listener.Probe()) throw new HandsHalted(Answer.Of(Status.StaleLook).With("why", "the body checked its keyboard listener mid-action; look again before acting"));
        KillSwitch(StopReasons.CannotHearKeyboard);
        throw new HandsHalted(Answer.Of(Status.Stopped).With("why", "the body cannot hear the keyboard, so it stopped"));
    }

    private static Answer Blocked() => Answer.Of(Status.Blocked).With("message", "Windows is showing the lock screen or its own admin prompt; no program can act there");

    /// <summary>The hands answer: a peek of the spot once the screen settled, the window that got the input, and the pointer (03b §6).
    /// Keys went to <paramref name="keysWentTo"/>, the window in front when they were sent; a click's window is the one in front after it.</summary>
    private Answer HandsAnswer(RunState run, PointI? target, LookRecord? look, WindowInfo? keysWentTo = null)
    {
        var pointer = _e.Desktop.Pointer();
        var centre = target ?? _e.Desktop.Caret() ?? pointer;
        var layout = _e.Desktop.ReadScreens();
        var screen = layout.ScreenAt(centre) ?? layout.Main;
        var region = RectI.CenteredWithin(centre, 336, 224, screen.Bounds);
        var file = Path.Combine(_e.Work.RunDir(run.Id), $"peek-{Interlocked.Increment(ref _peekCounter)}.png");
        _e.Desktop.Peek(region, file, 700);
        string? pointerName;
        lock (_gate)
        {
            pointerName = look?.PointName(pointer) ?? _looks.Latest?.PointName(pointer);
            if (_state.Run is { } r) r.LastActivity = _e.Clock.Now;
        }
        return Answer.Ok().With("peek", file).With("window", (keysWentTo ?? _e.Desktop.Foreground())?.Title).With("pointer", pointerName);
    }
}
