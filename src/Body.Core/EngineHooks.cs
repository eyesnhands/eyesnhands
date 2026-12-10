namespace Body.Core;

/// <summary>
/// What the skill's hooks ask (03 §2): the state at session start, and before every tool call whether
/// this session is frozen (D-30). The hooks also tell the host which Claude Code session uses the
/// body, because only hook input carries the session id.
/// </summary>
public sealed partial class BodyEngine
{
    private readonly Dictionary<string, DateTime> _recentBodySessions = new(StringComparer.Ordinal);

    private Answer DoHook(ParsedArgs a)
    {
        var which = a[0];
        var session = a[1] ?? "";
        lock (_gate)
        {
            switch (which)
            {
                case "pretool":
                {
                    var usesBody = a[2] == "body";
                    if (usesBody && session.Length > 0)
                    {
                        _recentBodySessions[session] = _e.Clock.Now;
                        // A session that drives the body during a run has control of it (D-30).
                        if (_state.Run is not null && !_state.Stopped && !_state.ControllingSessions.Contains(session))
                        {
                            _state.ControllingSessions.Add(session);
                            SaveLocked();
                        }
                    }
                    var freeze = _state.Stopped && session.Length > 0 && _state.ControllingSessions.Contains(session);
                    var hook = Answer.Ok().With("freeze", freeze);
                    if (freeze && _state.StoppedReason is { } reason) hook.With("stoppedBy", reason);
                    return hook;
                }
                case "session-start":
                    return Answer.Ok().With("context", SessionContextLocked(session));
                default:
                    return Answer.Bad("unknown hook");
            }
        }
    }

    /// <summary>When a run begins, the sessions that ran the body in the last moments are the ones in control.</summary>
    private void ClaimControllingSessionsLocked(DateTime now)
    {
        foreach (var kv in _recentBodySessions.Where(kv => now - kv.Value < TimeSpan.FromSeconds(30)).ToList())
            if (!_state.ControllingSessions.Contains(kv.Key)) _state.ControllingSessions.Add(kv.Key);
        foreach (var old in _recentBodySessions.Where(kv => now - kv.Value > TimeSpan.FromMinutes(30)).Select(kv => kv.Key).ToList())
            _recentBodySessions.Remove(old);
    }

    private string SessionContextLocked(string session)
    {
        var s = _state;
        if (s.Stopped)
        {
            return s.ControllingSessions.Contains(session)
                ? "eyesNhands: STOPPED by the owner (Esc three times). Do nothing with the body; tell the owner it was stopped. Only the owner can re-arm (Ctrl+Alt+R)."
                : "eyesNhands: STOPPED by the owner; the body refuses everything until the owner re-arms.";
        }
        var mode = ModeRules.ModeOf(s);
        var text = $"eyesNhands body host {_version}: mode {mode}, armed";
        if (s.Run is { } r)
            text += $"; run {r.Id} ({r.Mode}) is open with {r.LooksUsed}/{r.LooksLimit} looks used — if it is not yours, a second 'body begin' answers busy";
        else text += "; no run is open";
        text += SessionContextExtraLocked();
        return text + ". To act on the PC, the owner says: \"You have control of my PC: …\".";
    }

    partial void SessionContextExtraImpl(ref string extra);
    private string SessionContextExtraLocked() { var extra = ""; SessionContextExtraImpl(ref extra); return extra; }
}
