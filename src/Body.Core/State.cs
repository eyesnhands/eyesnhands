using System.Globalization;

namespace Body.Core;

/// <summary>One open run (02 §8). Only the host writes it.</summary>
public sealed class RunState
{
    public string Id { get; set; } = "";
    public string Mode { get; set; } = Names.Action;
    public string? Job { get; set; }
    public string? Task { get; set; }
    /// <summary>The blanks of a routine's run, filled in by <c>begin --fill</c> (D-137).</summary>
    public Dictionary<string, string>? Filled { get; set; }
    public DateTime Began { get; set; }
    public DateTime LastActivity { get; set; }
    public int LooksUsed { get; set; }
    public int LooksLimit { get; set; }
    public int GaveWay { get; set; }
    public bool Paused { get; set; }
    /// <summary>The Claude Code session that opened the run, when the hook told us (D-30).</summary>
    public string? Session { get; set; }
    /// <summary>Each <c>confirm</c> of the run: kind, words, answer, by whom, when (02 §8).</summary>
    public List<StopRecord> Stops { get; set; } = [];
}

/// <summary>
/// The trust record of one job (02 §8). Only the host writes it, from real-key answers (INV-11):
/// nothing Claude writes in the notebook changes it.
/// </summary>
public sealed class JobTrust
{
    public string Job { get; set; } = "";
    public string Trust { get; set; } = Names.Seen;
    public int CleanRuns { get; set; }
    public DateTime? Agreed { get; set; }
    /// <summary>The fingerprint of the agreement the owner approved (02 §7).</summary>
    public string? Fingerprint { get; set; }
    public string? Schedule { get; set; }
    public DateTime? LastRun { get; set; }
    /// <summary>The owner said "not yet" to the promotion question; it is asked again after the next clean run.</summary>
    public bool PromotionDeclined { get; set; }
}

/// <summary>An away session (02 §8): when it began, until when, its earned jobs as they stood, its look limit, its runs, and why it ended.</summary>
public sealed class AwayState
{
    public string Id { get; set; } = "";
    public DateTime Began { get; set; }
    public DateTime Until { get; set; }
    public int LooksLimit { get; set; }
    public int LooksUsed { get; set; }
    public List<AwayJob> Jobs { get; set; } = [];
    public List<string> Waited { get; set; } = [];
    public List<string> Runs { get; set; } = [];
    /// <summary>When a job came due and nobody has asked for it yet (for <c>no-claude</c>, E41).</summary>
    public DateTime? DueSince { get; set; }
    public string? DueJob { get; set; }
    /// <summary>The owner touched the mouse or keyboard: "Are you back?" is showing since then (E39).</summary>
    public DateTime? BackAskedAt { get; set; }
    /// <summary>Why and when it ended (03b §9): until, owner-back, limit, stopped, blocked, no-claude.</summary>
    public string? EndedWhy { get; set; }
    public DateTime? EndedAt { get; set; }
    /// <summary>Ended, and its away report not yet asked for: told to Claude at the next session start (E41).</summary>
    public bool ReportPending { get; set; }
}

/// <summary>An earned job in an away session, with its schedule as it stood when the owner said yes.</summary>
public sealed class AwayJob
{
    public string Job { get; set; } = "";
    public string Schedule { get; set; } = "";
    public DateTime? LastRun { get; set; }
    public DateTime? NextDue { get; set; }
}

/// <summary>One open study session (01 §10).</summary>
public sealed class StudyState
{
    public string Id { get; set; } = "";
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public DateTime Began { get; set; }
    public int PicturesLimit { get; set; }
    public int PicturesUsed { get; set; }
    public int WordsLimit { get; set; }
    public int WordsUsed { get; set; }
}

/// <summary>
/// The host's own state (02 §1, "Host state"): kept in the private store and saved on every change,
/// so that it survives restarts. Stopped is saved before anything else is done about it (INV-2).
/// </summary>
public sealed class HostState
{
    public int Format { get; set; } = 1;
    public bool Stopped { get; set; }
    public string? StoppedReason { get; set; }
    public DateTime? StoppedAt { get; set; }
    public bool LearnOn { get; set; }
    public bool WatchPausedByKey { get; set; }
    public RunState? Run { get; set; }
    public string? RunCounterDate { get; set; }
    public int RunCounter { get; set; }
    public int LookCounter { get; set; }
    public StudyState? Study { get; set; }
    public string? StudyCounterDate { get; set; }
    public int StudyCounter { get; set; }
    /// <summary>The last day the last study session covered: the next one starts after it.</summary>
    public DateTime? LastStudyTo { get; set; }
    /// <summary>The away session, while one is on (02 §8).</summary>
    public AwayState? Away { get; set; }
    /// <summary>The away sessions that ended, the newest last (for <c>away report</c>).</summary>
    public List<AwayState> AwayHistory { get; set; } = [];
    public string? AwayCounterDate { get; set; }
    public int AwayCounter { get; set; }
    /// <summary>The trust record, by job (02 §8).</summary>
    public Dictionary<string, JobTrust> Jobs { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>The sessions that have used the body while a run was open: the ones the freeze applies to.</summary>
    public List<string> ControllingSessions { get; set; } = [];
}

/// <summary>What the hooks may read without asking the host: written by the host, readable by the owner (03 §6).</summary>
public sealed record PublicState(
    string Mode,
    bool Stopped,
    string? StoppedReason,
    string? Run,
    string? RunMode,
    IReadOnlyList<string> ControllingSessions,
    string Host,
    DateTime Written);

public static class Ids
{
    public static string Run(DateTime now, HostState s)
    {
        var day = now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        if (s.RunCounterDate != day) { s.RunCounterDate = day; s.RunCounter = 0; }
        s.RunCounter++;
        return $"R-{day}-{s.RunCounter:000}";
    }

    public static string Look(HostState s) => $"L{++s.LookCounter}";

    public static string Study(DateTime now, HostState s)
    {
        var day = now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        if (s.StudyCounterDate != day) { s.StudyCounterDate = day; s.StudyCounter = 0; }
        s.StudyCounter++;
        return $"S-{day}-{s.StudyCounter:000}";
    }
}

/// <summary>The mode rules (R-1): one mode at a time, worked out from the state.</summary>
public static class ModeRules
{
    public static string ModeOf(HostState s) =>
        s.Stopped ? Names.StoppedMode
        : s.Run is { } r ? r.Mode
        : s.Away is not null ? Names.Autonomous
        : s.LearnOn ? Names.Learn
        : Names.Ready;

    public static string WatchingOf(HostState s) =>
        !s.LearnOn || s.Stopped ? Names.Off
        : s.WatchPausedByKey ? Names.Paused
        : s.Run is not null || s.Away is not null ? Names.Suspended
        : Names.On;

    /// <summary>Can a run begin now? Null when yes, otherwise the answer to give.</summary>
    public static Answer? CanBegin(HostState s)
    {
        if (s.Stopped) return Answer.Of(Status.Stopped);
        if (s.Run is not null) return Answer.Of(Status.Busy).With("run", s.Run.Id);
        // One run or one study session at a time (INV-7).
        if (s.Study is not null) return Answer.Of(Status.Busy).With("study", s.Study.Id);
        return null;
    }

    /// <summary>Is a verb that needs a run allowed now? Null when yes.</summary>
    public static Answer? NeedsRun(HostState s)
    {
        if (s.Stopped) return Answer.Of(Status.Stopped);
        if (s.Run is null) return Answer.Refused(Reason.NoRun);
        return null;
    }

    /// <summary>The run watchdog (E20, Job 6): no command and no answer for 15 minutes.</summary>
    public static readonly TimeSpan RunIdleLimit = TimeSpan.FromMinutes(15);

    public static bool RunIsIdle(RunState run, DateTime now, bool commandInProgress) =>
        !commandInProgress && now - run.LastActivity >= RunIdleLimit;

    public static int Minutes(DateTime began, DateTime ended) =>
        Math.Max(0, (int)Math.Round((ended - began).TotalMinutes, MidpointRounding.AwayFromZero));
}
