namespace Body.Core;

/// <summary>
/// The kill switch, Stopped and re-arm (01 §6, R-5 to R-7, INV-2, INV-9, D-30), and the listener's
/// health (D-31, E8).
/// </summary>
public sealed partial class BodyEngine
{
    private readonly ListenerHealth _health = new();
    private int _seq;
    private DateTime? _listenerRestoredAt;

    public Signals Signals => _e.Signals;

    /// <summary>
    /// Esc three times on the real keyboard. The listener has already set the stop flag inside its
    /// hook, so the hands stopped before their next event; this saves Stopped first, then lets go of
    /// everything, ends the run as <c>stopped</c>, and turns watching off (01 §6).
    /// </summary>
    public void KillSwitch(string reason = StopReasons.KillSwitch)
    {
        _e.Signals.StopNow = true;
        _e.Signals.Stopped = true;
        lock (_gate)
        {
            if (_state.Stopped) return;
            var now = _e.Clock.Now;
            _state.Stopped = true;
            _state.StoppedReason = reason;
            _state.StoppedAt = now;
            // Stopped is saved before anything else is done about it (INV-2).
            try { _e.Store.SaveState(_state); } catch (Exception ex) { _e.Log.Error($"state: cannot save Stopped ({ex.GetType().Name})"); }
            _e.Hands.ReleaseAll();
            _e.Hands.Ring(false, default);
            if (_state.Run is not null) EndRunLocked(Names.ResultStopped, reason == StopReasons.KillSwitch ? "the kill switch" : "the listener could not hear the keyboard", now, keepSessions: true);
            _state.LearnOn = false;
            OnStoppedLocked(now);
            _waitingForOwner = false;
            var rearm = KeyChord.TryParse(_settings.Keys.Rearm, out var k) ? k.ToString() : "Ctrl+Alt+R";
            _e.Ui.Notice(reason == StopReasons.CannotHearKeyboard
                ? $"Cannot hear the keyboard. Stopped. {rearm} to re-arm."
                : $"Stopped. Nothing will act until you re-arm: {rearm}.", persistent: true);
            _e.Log.Info($"STOPPED ({reason})");
            SaveLocked();
        }
    }

    partial void OnStoppedImpl(DateTime now);
    private void OnStoppedLocked(DateTime now) => OnStoppedImpl(now);

    /// <summary>Re-arm, by the owner's real Ctrl+Alt+R or a real click on the menu (R-7). Nothing restarts by itself.</summary>
    public bool Rearm()
    {
        lock (_gate)
        {
            if (!_state.Stopped) return false;
            _state.Stopped = false;
            _state.StoppedReason = null;
            _state.StoppedAt = null;
            _state.ControllingSessions.Clear();
            _epoch++; // every look before the re-arm is stale (03b §5)
            _e.Signals.StopNow = false;
            _e.Signals.Stopped = false;
            _e.Signals.GiveWayNow = false;
            _e.Ui.Notice("Ready. Nothing restarts by itself.");
            _e.Log.Info("re-armed by the owner");
            SaveLocked();
            return true;
        }
    }

    public bool IsStopped { get { lock (_gate) return _state.Stopped; } }

    /// <summary>The listener heard one of the hands' own events.</summary>
    public void Heard(int seq) => _health.Heard(seq);

    private int NextSeq()
    {
        while (true)
        {
            var s = Interlocked.Increment(ref _seq) & 0xFFFF;
            if (s != 0) return s;
        }
    }

    /// <summary>At the start of every run the host checks that the listener still hears (03 §6).</summary>
    private Answer? CheckListenerAtRunStart()
    {
        // On the lock screen nothing can be sent or heard; the run's first action answers blocked (E4).
        if (!_e.Desktop.InputDesktopIsOurs()) return null;
        if (_e.Listener.Probe()) return null;
        _e.Log.Error("listener: did not hear the run-start probe; restoring it");
        if (_e.Listener.Restore() && _e.Listener.Probe()) return null;
        KillSwitch(StopReasons.CannotHearKeyboard);
        return Answer.Of(Status.Stopped).With("why", "the body cannot hear the keyboard, so it stopped");
    }

    private long _prevWindowsInput = long.MinValue;
    private long _prevListenerEvent = long.MinValue;

    /// <summary>
    /// The minute check (03 §6). A miss is new input that Windows saw since the last check while the
    /// listener heard nothing new. Input on Windows' own secure screens (unlocking, an admin prompt)
    /// is one such burst, never two checks running, so: the first miss installs the listener again;
    /// a second miss in a row means it still cannot hear, and the mode becomes Stopped (E8).
    /// </summary>
    public void MinuteCheck(long windowsLastInputMs, long listenerLastEventMs, bool sessionLocked)
    {
        var first = _prevWindowsInput == long.MinValue;
        var missed = !first
                     && windowsLastInputMs > _prevWindowsInput
                     && listenerLastEventMs <= _prevListenerEvent
                     && ListenerHealth.MissedInput(windowsLastInputMs, listenerLastEventMs);
        _prevWindowsInput = windowsLastInputMs;
        _prevListenerEvent = listenerLastEventMs;
        if (sessionLocked || !missed) { _listenerRestoredAt = null; return; }
        if (_listenerRestoredAt is not null)
        {
            _e.Log.Error("listener: still missing input after it was restored");
            _listenerRestoredAt = null;
            KillSwitch(StopReasons.CannotHearKeyboard);
            return;
        }
        _e.Log.Error("listener: missed input; restoring it");
        _listenerRestoredAt = _e.Clock.Now;
        _e.Listener.Restore();
    }
}
