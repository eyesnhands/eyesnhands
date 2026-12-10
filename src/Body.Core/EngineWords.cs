using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Body.Core;

/// <summary>
/// Learning from what it hears (BL-3.3): calls in the timeline, the words of a stretch merged into its
/// log within the words limit (R-40), and the word list handed to the ears (R-38).
/// </summary>
public sealed partial class BodyEngine
{
    private static readonly AsyncLocal<ClientInfo?> Client = new();

    /// <summary>The command that sent the request in hand (its folder resolves relative paths).</summary>
    private static string? ClientCwd => Client.Value?.Cwd;

    // ───────────────────────────── the timeline with calls ─────────────────────────────

    partial void TimelineTextImpl(IReadOnlyList<LogLine> log, DateTime now, ref string? text)
    {
        if (log.Count == 0) return;
        var from = log.Min(l => l.At).Date;
        var to = log.Max(l => l.At).Date.AddDays(1).AddTicks(-1);
        var words = _e.Recordings.ReadTranscript(from, to);
        text = WordsRules.TimelineWithCalls(log, words, now);
    }

    partial void AddStudyBeginExtrasImpl(Answer answer, StudyState study, IReadOnlyList<LogLine> log)
    {
        var words = _e.Recordings.ReadTranscript(study.From, study.To.AddDays(1).AddTicks(-1)).Sum(l => l.WordCount);
        answer.With("words", words).With("wordsLimit", study.WordsLimit);
    }

    partial void AddStudyEndExtrasImpl(Answer answer, StudyState study) => answer.With("wordsUsed", study.WordsUsed);

    /// <summary>
    /// The words of the stretch, merged into its log by time (R-40), counted against the words limit.
    /// At the limit the log comes without them, and <c>wordsLeft</c> is 0 (E59).
    /// </summary>
    partial void StudyDetailWordsImpl(StudyState study, DateTime from, DateTime to, IReadOnlyList<LogLine> lines, bool noWords, Answer answer, ref string? merged)
    {
        if (noWords)
        {
            lock (_gate) answer.With("wordsGiven", 0).With("wordsLeft", Math.Max(0, study.WordsLimit - study.WordsUsed));
            return;
        }
        var transcript = _e.Recordings.ReadTranscript(from, to);
        int given;
        int left;
        List<TranscriptLine> handed;
        lock (_gate)
        {
            var s = _state.Study ?? study;
            (handed, given) = WordsRules.Within(transcript, Math.Max(0, s.WordsLimit - s.WordsUsed));
            s.WordsUsed += given;
            left = Math.Max(0, s.WordsLimit - s.WordsUsed);
            SaveLocked();
        }
        answer.With("wordsGiven", given).With("wordsLeft", left);
        if (handed.Count < transcript.Count) answer.With("message", "the words limit was reached: some or all of the words of this stretch were left out");
        merged = WordsRules.Merge(lines, handed);
    }

    // ───────────────────────────── the word list ─────────────────────────────

    private string WordsFile => Path.Combine(Places.PrivateDir(_paths.DataRoot), "words.txt");

    partial void LearnWordsImpl(ParsedArgs a, CancellationToken ct, ref Task<Answer>? result)
    {
        if (a[0] != "words") return;
        result = Task.FromResult(LearnWords(a));
    }

    /// <summary><c>learn words --set &lt;file&gt;</c>: the names and terms the owner uses, given to the ears as a hint (R-38).</summary>
    private Answer LearnWords(ParsedArgs a)
    {
        if (a.UnknownOption("set") is { } bad) return Answer.Bad($"learn words does not take --{bad}");
        if (a.Opt("set") is not { } file) return Answer.Bad("usage: body learn words --set <file>");
        var path = Path.IsPathRooted(file) ? file : Path.Combine(ClientCwd ?? Environment.CurrentDirectory, file);
        if (!File.Exists(path)) return Answer.Bad($"there is no file {path}");
        var names = WordsRules.Parse(File.ReadAllLines(path, Encoding.UTF8));
        Directory.CreateDirectory(Path.GetDirectoryName(WordsFile)!);
        File.WriteAllText(WordsFile, string.Join("\n", names) + "\n", new UTF8Encoding(false));
        // The ears take the new hint at once: the names come out spelled as listed. It helps spelling only.
        _e.Ears.Send(new JsonObject { ["cmd"] = "prompt", ["prompt"] = WordsRules.Prompt(names) });
        _e.Log.Info($"word list: {names.Count} names and terms");
        return Answer.Ok().With("words", names.Count);
    }

    /// <summary>The word list as the ears' hint, for the host when it starts the worker.</summary>
    public string? WordListPrompt()
    {
        if (!File.Exists(WordsFile)) return null;
        var p = WordsRules.Prompt(WordsRules.Parse(File.ReadAllLines(WordsFile, Encoding.UTF8)));
        return p.Length == 0 ? null : p;
    }
}

/// <summary>The words' plain rules (BL-3.3, unit-tested).</summary>
public static class WordsRules
{
    /// <summary>
    /// The word list (R-38): one name or term per line, with an optional note after a dash. Headings,
    /// blank lines and list marks are skipped; the note is not part of the name.
    /// </summary>
    public static List<string> Parse(IEnumerable<string> lines)
    {
        var names = new List<string>();
        foreach (var raw in lines)
        {
            var l = raw.Trim();
            if (l.Length == 0 || l.StartsWith('#') || l.StartsWith("<!--", StringComparison.Ordinal)) continue;
            if (l.StartsWith("- ", StringComparison.Ordinal) || l.StartsWith("* ", StringComparison.Ordinal)) l = l[2..].Trim();
            foreach (var dash in new[] { " — ", " – ", " - " })
            {
                var i = l.IndexOf(dash, StringComparison.Ordinal);
                if (i > 0) { l = l[..i]; break; }
            }
            l = l.Trim().Trim('*', '`').Trim();
            if (l.Length is > 0 and <= 60 && !names.Contains(l, StringComparer.OrdinalIgnoreCase)) names.Add(l);
        }
        return names;
    }

    /// <summary>The hint the speech model is given: the names, joined, kept short (it is a hint for spelling only).</summary>
    public static string Prompt(IReadOnlyList<string> names)
    {
        var sb = new StringBuilder();
        foreach (var n in names)
        {
            if (sb.Length + n.Length + 2 > 800) break;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(n);
        }
        return sb.ToString();
    }

    /// <summary>The transcript lines that fit in what is left of the words limit, in time order (R-40).</summary>
    public static (List<TranscriptLine> Lines, int Words) Within(IReadOnlyList<TranscriptLine> lines, int wordsLeft)
    {
        var handed = new List<TranscriptLine>();
        var words = 0;
        foreach (var l in lines.OrderBy(l => l.At))
        {
            var n = l.WordCount;
            if (words + n > wordsLeft) break;
            handed.Add(l);
            words += n;
        }
        return (handed, words);
    }

    /// <summary>The log of a stretch with its transcript lines merged in by time, as 02 §9 shows it.</summary>
    public static string Merge(IReadOnlyList<LogLine> log, IReadOnlyList<TranscriptLine> words)
    {
        var rows = new List<(DateTime At, int Order, string Text)>();
        var detail = StudyRules.Detail(log).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var sorted = log.OrderBy(l => l.At).ToList();
        for (var i = 0; i < detail.Length && i < sorted.Count; i++) rows.Add((sorted[i].At, 0, detail[i]));
        foreach (var w in words)
            rows.Add((w.At, 1, $"{w.At:HH:mm:ss}  {w.Who.PadRight(9)}{w.App}   {(w.Unclear ? "unclear: " : "")}{w.Words}"));
        return string.Join("\n", rows.OrderBy(r => r.At).ThenBy(r => r.Order).Select(r => r.Text)) + "\n";
    }

    /// <summary>A call, or a stretch of other speech: one app, gaps under two minutes, with the words said by each side.</summary>
    public sealed record Call(DateTime Start, DateTime End, string App, int MeWords, int ThemWords);

    public static List<Call> Calls(IReadOnlyList<TranscriptLine> lines)
    {
        var calls = new List<Call>();
        foreach (var byApp in lines.GroupBy(l => l.App, StringComparer.OrdinalIgnoreCase))
        {
            Call? cur = null;
            foreach (var l in byApp.OrderBy(l => l.At))
            {
                if (cur is not null && l.At - cur.End > TimeSpan.FromMinutes(2))
                {
                    calls.Add(cur);
                    cur = null;
                }
                var me = l.Who == TranscriptLine.Me ? l.WordCount : 0;
                var them = l.Who == TranscriptLine.Me ? 0 : l.WordCount;
                cur = cur is null
                    ? new Call(l.At, l.Until, l.App, me, them)
                    : cur with { End = l.Until > cur.End ? l.Until : cur.End, MeWords = cur.MeWords + me, ThemWords = cur.ThemWords + them };
            }
            if (cur is not null) calls.Add(cur);
        }
        return calls.OrderBy(c => c.Start).ToList();
    }

    /// <summary>The timeline with a line of its own for every call or stretch of speech (02 §9).</summary>
    public static string TimelineWithCalls(IReadOnlyList<LogLine> log, IReadOnlyList<TranscriptLine> words, DateTime now)
    {
        var rows = Timeline.Rows(log, now);
        rows.AddRange(Calls(words).Select(c => (c.Start, Format(c))));
        return Timeline.Render(rows);
    }

    private static string Format(Call c)
    {
        var len = c.End - c.Start;
        var length = len.TotalMinutes >= 1 ? $"{(int)Math.Round(len.TotalMinutes)}m" : $"{Math.Max(1, (int)len.TotalSeconds)}s";
        return $"{c.Start:HH:mm:ss}  {length,5}  speech in {c.App} | me {c.MeWords} words, them {c.ThemWords} words";
    }
}
