using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Body.Core;

/// <summary>
/// An agreement (02 §7): what the job is, when it runs, what it may do alone once earned, what it always
/// parks, and its limits. Short enough to read on one screen, because the owner approves it there (U4).
/// </summary>
public sealed record Agreement(
    string Title,
    string What,
    string When,
    IReadOnlyList<(string Kind, string What)> MayAlone,
    string Parks,
    int? LooksLimit,
    int? MinutesLimit,
    string Fingerprint);

public static partial class AgreementRules
{
    /// <summary>
    /// The fingerprint of an agreement (02 §7): if the page later differs by one character, the job is
    /// no longer approved. Line endings are not characters of the page, so they are made the same first.
    /// </summary>
    public static string Fingerprint(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n").Replace('\r', '\n')))).ToLowerInvariant();

    [GeneratedRegex(@"^\s*\*\*(?<label>[^*:]+):?\*\*:?\s*(?<value>.*)$")]
    private static partial Regex Labelled();

    [GeneratedRegex(@"^\s*[-*]\s*(?<kind>[a-z]+)\s*[:—–-]\s*(?<what>.+)$")]
    private static partial Regex KindLine();

    [GeneratedRegex(@"(?<n>\d+)\s*looks?", RegexOptions.IgnoreCase)]
    private static partial Regex Looks();

    [GeneratedRegex(@"(?<n>\d+)\s*min", RegexOptions.IgnoreCase)]
    private static partial Regex Minutes();

    /// <summary>
    /// Reads the agreement page: a title line, then <c>**What it is:**</c>, <c>**When:**</c>,
    /// <c>**Alone it may:**</c> (one line per kind: <c>- send: replies about delivery times</c>),
    /// <c>**Always parks:**</c> and <c>**Limits:**</c>. Null with a reason when the page is not one.
    /// </summary>
    public static Agreement? Parse(string text, out string? problem)
    {
        problem = null;
        string title = "", what = "", when = "", parks = "", limits = "";
        var may = new List<(string, string)>();
        string? section = null;
        foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.StartsWith("# ", StringComparison.Ordinal) && title.Length == 0) { title = line[2..].Trim(); continue; }
            var m = Labelled().Match(line);
            if (m.Success)
            {
                section = m.Groups["label"].Value.Trim().ToLowerInvariant();
                var value = m.Groups["value"].Value.Trim();
                switch (section)
                {
                    case "what it is": what = value; break;
                    case "when": when = value; break;
                    case "always parks": parks = value; break;
                    case "limits": limits = value; break;
                    case "alone it may":
                        if (value.Length > 0 && KindLine().Match("- " + value) is { Success: true } inline) may.Add((inline.Groups["kind"].Value, inline.Groups["what"].Value.Trim()));
                        break;
                }
                continue;
            }
            if (line.Trim().Length == 0) continue;
            if (section == "alone it may" && KindLine().Match(line) is { Success: true } k) { may.Add((k.Groups["kind"].Value, k.Groups["what"].Value.Trim())); continue; }
            // A value that runs on to the next line.
            switch (section)
            {
                case "what it is": what = (what + " " + line.Trim()).Trim(); break;
                case "when": when = (when + " " + line.Trim()).Trim(); break;
                case "always parks": parks = (parks + " " + line.Trim()).Trim(); break;
                case "limits": limits = (limits + " " + line.Trim()).Trim(); break;
            }
        }
        if (title.Length == 0 || what.Length == 0 || when.Length == 0)
        {
            problem = "an agreement needs a title line (# …), **What it is:** and **When:**";
            return null;
        }
        foreach (var (kind, _) in may)
        {
            if (kind == "pay") { problem = "paying is never in an agreement: it always waits for the owner (INV-10)"; return null; }
            if (Array.IndexOf(Names.StepKinds, kind) < 0) { problem = $"'{kind}' is not a kind of step; the kinds are {string.Join(", ", Names.StepKinds.Where(k => k != "pay"))}"; return null; }
        }
        int? looks = Looks().Match(limits) is { Success: true } l ? int.Parse(l.Groups["n"].Value) : null;
        int? minutes = Minutes().Match(limits) is { Success: true } mi ? int.Parse(mi.Groups["n"].Value) : null;
        return new Agreement(title, what, when, may, parks, looks, minutes, Fingerprint(text));
    }

    /// <summary>The rows of the card that asks the owner to approve it (U4).</summary>
    public static IReadOnlyList<(string Name, string Value)> CardRows(Agreement a) =>
    [
        ("What it is", a.What),
        ("When", a.When),
        ("Alone it may", a.MayAlone.Count == 0 ? "nothing alone: it asks before every step that matters" : string.Join("\n", a.MayAlone.Select(k => $"{k.Kind} — {k.What}"))),
        ("Always parks", a.Parks.Length == 0 ? "—" : a.Parks),
        ("Limits", (a.LooksLimit, a.MinutesLimit) switch
        {
            ({ } l, { } m) => $"{l} looks and {m} minutes a run",
            ({ } l, null) => $"{l} looks a run",
            (null, { } m) => $"{m} minutes a run",
            _ => "the usual limits",
        }),
    ];
}

/// <summary>Trust (02 §8, R-24, R-25): only the host writes it, and only real-key answers raise it (INV-11).</summary>
public static class TrustRules
{
    public const int CleanRunsToEarn = 3;

    /// <summary>
    /// A run is clean when it was an Interaction run of a job, every stop got the owner's yes, and the end
    /// question got a yes (R-24).
    /// </summary>
    public static bool IsClean(string mode, string? job, IReadOnlyList<StopRecord> stops, string? endAnswer) =>
        mode == Names.Interaction && job is not null
        && stops.All(s => s.Answer == "yes" && s.By == "owner")
        && endAnswer == "yes";

    /// <summary>A no at a stop or at the end question steps the job back (R-25).</summary>
    public static bool OwnerSaidNo(IReadOnlyList<StopRecord> stops, string? endAnswer) =>
        endAnswer == "no" || stops.Any(s => s.Answer == "no" && s.By == "owner");

    /// <summary>
    /// The count after a run of an agreed job: a clean run adds one, any other run sets it to 0 — except a
    /// run cut short by the host going down, which leaves it as it was (BL-4.1).
    /// </summary>
    public static void AfterRun(JobTrust t, bool clean, string result)
    {
        if (result == Names.Interrupted) return;
        if (t.Trust == Names.Seen) return;
        t.CleanRuns = clean ? t.CleanRuns + 1 : 0;
    }

    /// <summary>Back to <c>interaction</c> with a count of 0 (R-25): a no, a correction, a changed agreement.</summary>
    public static void StepBack(JobTrust t)
    {
        if (t.Trust == Names.Seen) return;
        t.Trust = Names.Interaction;
        t.CleanRuns = 0;
        t.PromotionDeclined = false;
    }

    /// <summary>Three clean runs in a row bring the promotion question (R-24); a "not yet" waits for the next clean run.</summary>
    public static bool AskPromotion(JobTrust t, bool cleanJustNow) =>
        t.Trust == Names.Interaction && cleanJustNow && t.CleanRuns >= CleanRunsToEarn;
}
