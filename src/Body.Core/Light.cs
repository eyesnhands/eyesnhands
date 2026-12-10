namespace Body.Core;

/// <summary>The states of the status light (U1). Each has its own word and its own colour.</summary>
public enum LightState
{
    Ready,
    LearnWatching,
    LearnPaused,
    Action,
    Interaction,
    Autonomous,
    Waiting,
    GaveWay,
    Stopped,
    Fault,
}

/// <summary>What the status light shows: the main words, an optional counter (looks used of the limit) and an optional second part.</summary>
public sealed record LightView(LightState State, string Text, string? Counter = null, string? Detail = null)
{
    public string FullText => Detail is null ? Text : $"{Text} · {Detail}";
}

public static class LightRules
{
    /// <summary>The task in a few words, for the light (U1).</summary>
    public static string FewWords(string? text, int maxWords = 6, int maxChars = 36)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var words = text.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var few = string.Join(' ', words.Take(maxWords));
        if (few.Length > maxChars) few = few[..maxChars].TrimEnd();
        return few.Length < text.Trim().Length ? few + "…" : few;
    }

    /// <summary>The light for the host's state (INV-6: the light tells the truth).</summary>
    public static LightView For(HostState s, BodySettings settings, string? fault = null, bool waitingForOwner = false)
    {
        if (s.Stopped)
        {
            var rearm = KeyChord.TryParse(settings.Keys.Rearm, out var k) ? k.ToString() : "Ctrl+Alt+R";
            var detail = s.StoppedReason == StopReasons.CannotHearKeyboard ? "Cannot hear the keyboard" : null;
            return new LightView(LightState.Stopped, $"STOPPED — {rearm} to re-arm", Detail: detail);
        }
        if (s.Run is { } r)
        {
            var counter = $"{r.LooksUsed}/{r.LooksLimit}";
            if (r.Paused) return new LightView(LightState.GaveWay, "Paused — you have the mouse", counter);
            if (waitingForOwner) return new LightView(LightState.Waiting, "Waiting for you", counter);
            var what = FewWords(r.Job is { } job ? RoutineRules.LightWords(job, r.Filled) : r.Task);
            return r.Mode switch
            {
                Names.Interaction => new LightView(LightState.Interaction, Join("Interaction", what), counter),
                Names.Autonomous => new LightView(LightState.Autonomous, Join("Autonomous", what), counter),
                _ => new LightView(LightState.Action, Join("Action", what), counter),
            };
        }
        if (s.Away is { } away)
        {
            if (waitingForOwner) return new LightView(LightState.Waiting, "Waiting for you");
            return new LightView(LightState.Autonomous, "Autonomous — waiting for the next job", Detail: $"until {away.Until:HH:mm}");
        }
        if (fault is not null) return new LightView(LightState.Fault, fault);
        if (waitingForOwner) return new LightView(LightState.Waiting, "Waiting for you");
        if (s.LearnOn)
            return s.WatchPausedByKey
                ? new LightView(LightState.LearnPaused, "Learn — paused")
                : new LightView(LightState.LearnWatching, "Learn — watching");
        return new LightView(LightState.Ready, "Ready");
    }

    private static string Join(string mode, string what) => string.IsNullOrEmpty(what) ? mode : $"{mode} — {what}";
}

public static class StopReasons
{
    public const string KillSwitch = "kill-switch";
    public const string CannotHearKeyboard = "cannot-hear-keyboard";
}
