using System.Globalization;
using System.Text;

namespace Body.Core;

/// <summary>
/// Giving way (R-8, D-22): the owner touching the mouse or keyboard during a run pauses it. Pure
/// arithmetic, so the listener can decide inside its hook and the hands stop before their next event.
/// Only real input reaches it (INV-1).
/// </summary>
public sealed class GiveWayRule
{
    public const int BurstGapMs = 400;
    private int _anchorX, _anchorY;
    private long _lastMoveAt = long.MinValue;

    /// <summary>Is the run in a state where the owner's touch pauses it?</summary>
    public static bool Live(Signals s) => (s.RunOpen || s.AwayOn) && !s.RunPaused && !s.QuestionShowing && !s.Stopped;

    /// <summary>A real key press, button press or wheel turn: gives way at once.</summary>
    public static bool OnPress(Signals s) => Live(s);

    /// <summary>A real mouse move: gives way when the burst it belongs to went further than the setting.</summary>
    public bool OnMove(Signals s, int x, int y, long timeMs)
    {
        if (timeMs - _lastMoveAt > BurstGapMs || _lastMoveAt == long.MinValue)
        {
            _anchorX = x;
            _anchorY = y;
        }
        _lastMoveAt = timeMs;
        if (!Live(s)) return false;
        var dx = (double)x - _anchorX;
        var dy = (double)y - _anchorY;
        return Math.Sqrt(dx * dx + dy * dy) > Math.Max(1, s.GiveWayPixels);
    }

    /// <summary>After the hands moved the pointer, the owner's next movement starts a new burst.</summary>
    public void Reset() => _lastMoveAt = long.MinValue;
}

/// <summary>One line the text reader found, with its words and where they are on the screen.</summary>
public sealed record TextLine(string Text, IReadOnlyList<TextWord> Words);

public sealed record TextWord(string Text, RectI Rect);

/// <summary>A match of <c>find</c>: the words as read, and the middle of the matched words on the screen.</summary>
public sealed record FindMatch(string Text, PointI Center, RectI Rect);

/// <summary>Matching the words of a <c>find</c> against what the text reader read (D-29).</summary>
public static class FindRules
{
    public const int MaxMatches = 20;

    public static string Normalize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s.Normalize(NormalizationForm.FormKC))
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
            else if (char.IsWhiteSpace(ch)) sb.Append(' ');
        }
        return sb.ToString().Trim();
    }

    private static string[] Tokens(string s) => Normalize(s).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    public static IReadOnlyList<FindMatch> Match(IReadOnlyList<TextLine> lines, string words)
    {
        var query = Tokens(words);
        if (query.Length == 0) return [];
        var whole = Search(lines, query, (word, q) => word == q);
        var found = whole.Count > 0 ? whole : Search(lines, query, (word, q) => word.Contains(q, StringComparison.Ordinal));
        // Last, the words run together: the text reader splits a code where it drops a hyphen
        // ("INV-20431" read as "INV" "20431" at 9 point, 100 %: build check C-8).
        if (found.Count == 0) found = SearchJoined(lines, string.Concat(query));
        // Last of all, for numbers: the reader puts O or D for 0 and l or I for 1 in amounts and codes
        // ("£1,245.00" read as "El,245.DO", C-8). Only words that have a digit in them are read that way.
        if (found.Count == 0 && query.Any(q => q.Any(char.IsDigit)))
            found = Search(lines, query.Select(DigitSafe).ToArray(), (word, q) => DigitSafe(word).Contains(q, StringComparison.Ordinal));
        return found
            .OrderBy(m => m.Rect.Y / 8)       // the same row, give or take a few pixels
            .ThenBy(m => m.Rect.X)
            .Take(MaxMatches)
            .ToList();
    }

    private static List<FindMatch> Search(IReadOnlyList<TextLine> lines, string[] query, Func<string, string, bool> same)
    {
        var result = new List<FindMatch>();
        foreach (var line in lines)
        {
            var tokens = line.Words.Select(w => Normalize(w.Text)).ToArray();
            for (var i = 0; i + query.Length <= tokens.Length; i++)
            {
                var ok = true;
                for (var j = 0; j < query.Length && ok; j++) ok = same(tokens[i + j], query[j]);
                if (!ok) continue;
                var rect = RectI.Union(line.Words.Skip(i).Take(query.Length).Select(w => w.Rect));
                result.Add(new FindMatch(line.Text, rect.Center, rect));
            }
        }
        return result;
    }

    /// <summary>A normalised word with a digit in it, with the letters the text reader mistakes for digits read as those digits.</summary>
    internal static string DigitSafe(string word) =>
        word.Any(char.IsDigit) ? new string(word.Select(c => c switch { 'o' or 'd' => '0', 'l' or 'i' => '1', _ => c }).ToArray()) : word;

    /// <summary>Neighbouring words of a line that, joined without spaces, are exactly the query joined without spaces.</summary>
    private static List<FindMatch> SearchJoined(IReadOnlyList<TextLine> lines, string joined)
    {
        var result = new List<FindMatch>();
        if (joined.Length == 0) return result;
        foreach (var line in lines)
        {
            var tokens = line.Words.Select(w => Normalize(w.Text).Replace(" ", "", StringComparison.Ordinal)).ToArray();
            for (var i = 0; i < tokens.Length; i++)
            {
                var sb = new StringBuilder();
                for (var k = i; k < tokens.Length && sb.Length < joined.Length; k++)
                {
                    sb.Append(tokens[k]);
                    if (!joined.StartsWith(sb.ToString(), StringComparison.Ordinal)) break;
                    if (sb.Length != joined.Length) continue;
                    var rect = RectI.Union(line.Words.Skip(i).Take(k - i + 1).Select(w => w.Rect));
                    result.Add(new FindMatch(line.Text, rect.Center, rect));
                }
            }
        }
        return result;
    }
}

/// <summary>One stop of a run (02 §8): the kind, the words shown, the answer, who gave it, and when.</summary>
public sealed class StopRecord
{
    public string Kind { get; set; } = "";
    public string Words { get; set; } = "";
    public string? Answer { get; set; }
    public string? By { get; set; }
    public DateTime At { get; set; }

    public string When => At.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
}

/// <summary>A question on the screen (U3, U4, U5, U6): its title, its kind label, its words, its two answers.</summary>
public sealed record QuestionView(string Title, string? Label, string Words, string YesText, string NoText, bool Pay, IReadOnlyList<(string Name, string Value)>? Rows = null);
