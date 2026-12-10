using System.Globalization;
using System.Text.RegularExpressions;

namespace Body.Core;

/// <summary>When a job runs in an away session, as its agreement says (02 §7): every N minutes or hours, once at a time, at the start, on weekdays or daily at a time.</summary>
public sealed record Schedule(string Kind, TimeSpan? Every, TimeSpan? At, bool WeekdaysOnly, string Text)
{
    public const string EveryKind = "every", OnceAt = "once-at", AtStart = "at-start", Daily = "daily";

    /// <summary>When the job is next due after <paramref name="lastRun"/> (or, never run, from the session's start).</summary>
    public DateTime? NextDue(DateTime sessionStart, DateTime? lastRun)
    {
        switch (Kind)
        {
            case AtStart:
                return lastRun is null ? sessionStart : null;
            case EveryKind:
                return lastRun is null ? sessionStart : lastRun.Value + Every!.Value;
            case OnceAt:
            {
                if (lastRun is not null) return null;
                var at = sessionStart.Date + At!.Value;
                return at < sessionStart ? at.AddDays(1) : at;
            }
            default: // daily, optionally weekdays only
            {
                var from = lastRun ?? sessionStart.AddTicks(-1);
                var day = from.Date;
                for (var i = 0; i < 8; i++, day = day.AddDays(1))
                {
                    var at = day + At!.Value;
                    if (at <= from) continue;
                    if (WeekdaysOnly && at.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
                    if (lastRun is null && at < sessionStart) continue;
                    return at;
                }
                return null;
            }
        }
    }
}

public static partial class AwayRules
{
    [GeneratedRegex(@"every\s+(?<n>\d+)?\s*(?<unit>minute|min|hour|hr)s?", RegexOptions.IgnoreCase)]
    private static partial Regex Every();

    [GeneratedRegex(@"(?<h>\d{1,2})[:.](?<m>\d{2})")]
    private static partial Regex Clock();

    /// <summary>Reads the schedule an agreement's *When* line gives. Null when it cannot be read: the job then waits.</summary>
    public static Schedule? Parse(string when)
    {
        var w = when.Trim();
        if (Every().Match(w) is { Success: true } e)
        {
            var n = e.Groups["n"].Success ? int.Parse(e.Groups["n"].Value, CultureInfo.InvariantCulture) : 1;
            var unit = e.Groups["unit"].Value.ToLowerInvariant();
            var span = unit.StartsWith('h') ? TimeSpan.FromHours(n) : TimeSpan.FromMinutes(n);
            return span < TimeSpan.FromMinutes(1) ? null : new Schedule(Schedule.EveryKind, span, null, false, w);
        }
        if (w.Contains("start", StringComparison.OrdinalIgnoreCase)) return new Schedule(Schedule.AtStart, null, null, false, w);
        if (Clock().Match(w) is { Success: true } c)
        {
            var at = new TimeSpan(int.Parse(c.Groups["h"].Value, CultureInfo.InvariantCulture), int.Parse(c.Groups["m"].Value, CultureInfo.InvariantCulture), 0);
            if (at >= TimeSpan.FromDays(1)) return null;
            if (w.Contains("once", StringComparison.OrdinalIgnoreCase)) return new Schedule(Schedule.OnceAt, null, at, false, w);
            return new Schedule(Schedule.Daily, null, at, w.Contains("weekday", StringComparison.OrdinalIgnoreCase), w);
        }
        return null;
    }

    /// <summary>
    /// The away clock (Job 5): the one job that is due now — the earliest whose time has come. A job
    /// missed several times (Claude Code waited for its usage limit) is due once, not once per miss (E44).
    /// </summary>
    public static string? DueJob(AwayState away, DateTime now)
    {
        string? best = null;
        DateTime bestAt = DateTime.MaxValue;
        foreach (var j in away.Jobs)
        {
            var schedule = Parse(j.Schedule);
            var due = schedule?.NextDue(away.Began, j.LastRun);
            if (due is null || due > now) continue;
            if (due < bestAt) { best = j.Job; bestAt = due.Value; }
        }
        return best;
    }

    /// <summary>When the next job is due, for the light and the answer.</summary>
    public static DateTime? NextDue(AwayState away) =>
        away.Jobs.Select(j => Parse(j.Schedule)?.NextDue(away.Began, j.LastRun)).Where(d => d is not null).Min();

    /// <summary>Why an away session ends now, if it does (R-26, E41, E42): its time came, its look limit, or nobody asked for a due job for 15 minutes.</summary>
    public static string? EndsNow(AwayState away, DateTime now, bool runOpen)
    {
        if (now >= away.Until) return Ended.Until;
        if (away.LooksUsed >= away.LooksLimit) return Ended.Limit;
        if (!runOpen && away.DueSince is { } since && now - since >= NoClaudeAfter) return Ended.NoClaude;
        return null;
    }

    public static readonly TimeSpan NoClaudeAfter = TimeSpan.FromMinutes(15);

    /// <summary>The owner touched the PC in an away session and then did nothing: after five minutes it carries on by itself (R-9, E39).</summary>
    public static readonly TimeSpan CarryOnAfter = TimeSpan.FromMinutes(5);

    public static bool CarriesOnByItself(DateTime askedAt, DateTime lastRealInput, DateTime now) =>
        now - (lastRealInput > askedAt ? lastRealInput : askedAt) >= CarryOnAfter;

    /// <summary>The <c>--until</c> of <c>away start</c>: a time today (tomorrow if it has passed) or a full local time.</summary>
    public static DateTime? Until(string text, DateTime now)
    {
        if (Times.TryParse(text, out var full)) return full > now ? full : null;
        if (TimeSpan.TryParseExact(text.Trim(), ["h\\:mm", "hh\\:mm"], CultureInfo.InvariantCulture, out var at) && at < TimeSpan.FromDays(1))
        {
            var t = now.Date + at;
            return t > now ? t : t.AddDays(1);
        }
        return null;
    }

    /// <summary>In Autonomous, <c>confirm</c> answers by rule (03b §7, INV-10): <c>yes</c> by the agreement for a kind it covers; <c>park</c> by rule for paying or anything else.</summary>
    public static (string Answer, string By) Confirm(string kind, Agreement? agreement)
    {
        if (kind == "pay") return ("park", "rule");
        if (agreement is not null && agreement.MayAlone.Any(k => k.Kind == kind)) return ("yes", "agreement");
        return ("park", "rule");
    }
}

/// <summary>The <c>ended</c> values of an away session (03b §9).</summary>
public static class Ended
{
    public const string Until = "until", OwnerBack = "owner-back", Limit = "limit", Stopped = "stopped", Blocked = "blocked", NoClaude = "no-claude";
}
