using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Body.Core;

/// <summary>One blank of a routine (D-137): its name, and a few words saying what goes in it.</summary>
public sealed record RoutineBlank(string Name, string? Hint);

/// <summary>
/// What the host reads from a guide (02 §6, D-137): its title, one line about it, and its blanks. Everything
/// else in the guide is for Claude and the owner. <see cref="Problem"/> says what is wrong with the header.
/// </summary>
public sealed record GuideHeader(string Title, string? Description, IReadOnlyList<RoutineBlank> Blanks, string? Problem);

/// <summary>One run of a routine, as the Routines window (U11) shows it.</summary>
public sealed record RoutineRun(DateTime Began, string Mode, string? Filled, int Looks, int Minutes, string Result, bool? Clean);

/// <summary>One routine, as the Routines window (U11) shows it: the guide's header, its trust and its runs.</summary>
public sealed record RoutineView(
    string Name,
    string Title,
    string? Description,
    IReadOnlyList<RoutineBlank> Blanks,
    string Trust,
    int CleanRuns,
    DateTime? LastRun,
    IReadOnlyList<RoutineRun> Runs,
    string? GuideFile,
    string? Problem);

/// <summary>
/// Routines (D-137): a job the owner taught in chat, run when the owner asks, with blanks filled in for each
/// run. The guide's header names the blanks; <c>begin --fill</c> fills them; the run record keeps them.
/// </summary>
public static partial class RoutineRules
{
    public const int MaxBlanks = 8;
    public const int MaxValueChars = 100;

    [GeneratedRegex("^[a-z][a-z0-9-]{0,31}$")]
    private static partial Regex BlankName();

    [GeneratedRegex(@"^(?<name>[A-Za-z][A-Za-z0-9-]*)\s*(?:\((?<hint>.*)\))?$")]
    private static partial Regex BlankItem();

    /// <summary>
    /// Reads a guide's header: an optional block between two <c>---</c> lines with <c>title:</c>,
    /// <c>description:</c> and <c>blanks:</c>. With no title there, the first <c># </c> line is the title, and
    /// with none at all, the folder's name. A guide with no header has no blanks.
    /// </summary>
    public static GuideHeader ReadGuide(string text, string folder)
    {
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        string? title = null, description = null, blanks = null;
        var bodyFrom = 0;
        if (lines.Length > 0 && lines[0].Trim() == "---")
        {
            var end = Array.FindIndex(lines, 1, l => l.Trim() == "---");
            if (end > 0)
            {
                for (var k = 1; k < end; k++)
                {
                    var line = lines[k];
                    var colon = line.IndexOf(':');
                    if (colon <= 0) continue;
                    var value = Unquote(line[(colon + 1)..].Trim());
                    switch (line[..colon].Trim().ToLowerInvariant())
                    {
                        case "title": title = value; break;
                        case "description": description = value; break;
                        case "blanks": blanks = value; break;
                    }
                }
                bodyFrom = end + 1;
            }
        }
        if (string.IsNullOrWhiteSpace(title))
        {
            for (var k = bodyFrom; k < lines.Length; k++)
            {
                if (!lines[k].StartsWith("# ", StringComparison.Ordinal)) continue;
                title = lines[k][2..].Trim();
                break;
            }
        }
        if (string.IsNullOrWhiteSpace(title)) title = folder;
        var parsed = ParseBlanks(blanks, out var problem);
        return new GuideHeader(title!, string.IsNullOrWhiteSpace(description) ? null : description, parsed, problem);
    }

    private static string Unquote(string v) =>
        v.Length >= 2 && (v[0] == '"' || v[0] == '\'') && v[^1] == v[0] ? v[1..^1].Trim() : v;

    /// <summary>
    /// The <c>blanks:</c> line: <c>month (the month to do, such as Dec 2026); client (Northwind or Contoso)</c>.
    /// Each blank is a name, then what goes in it in brackets; a semicolon outside brackets parts them.
    /// </summary>
    public static IReadOnlyList<RoutineBlank> ParseBlanks(string? text, out string? problem)
    {
        problem = null;
        var list = new List<RoutineBlank>();
        if (string.IsNullOrWhiteSpace(text) || text.Trim() is "none" or "-") return list;
        foreach (var part in SplitOutsideBrackets(text, ';'))
        {
            var item = part.Trim();
            if (item.Length == 0) continue;
            var m = BlankItem().Match(item);
            var name = m.Success ? m.Groups["name"].Value.ToLowerInvariant() : "";
            if (!m.Success || !BlankName().IsMatch(name))
            {
                problem = $"the blank '{item}' is not a name and what goes in it, such as 'month (the month to do, such as Dec 2026)'";
                return [];
            }
            if (list.Any(b => b.Name == name)) { problem = $"the blank '{name}' is named twice"; return []; }
            var hint = m.Groups["hint"].Success ? m.Groups["hint"].Value.Trim() : "";
            list.Add(new RoutineBlank(name, hint.Length == 0 ? null : hint));
        }
        if (list.Count > MaxBlanks) { problem = $"a routine has at most {MaxBlanks} blanks"; return []; }
        return list;
    }

    private static IEnumerable<string> SplitOutsideBrackets(string text, char separator)
    {
        var depth = 0;
        var sb = new StringBuilder();
        foreach (var c in text)
        {
            if (c == '(') depth++;
            else if (c == ')' && depth > 0) depth--;
            if (c == separator && depth == 0)
            {
                yield return sb.ToString();
                sb.Clear();
                continue;
            }
            sb.Append(c);
        }
        yield return sb.ToString();
    }

    /// <summary>
    /// <c>--fill "month=Dec 2026; client=Northwind"</c>: the blanks of this run. Null, with the reason, when it is
    /// not a list of <c>name=value</c> pairs.
    /// </summary>
    public static Dictionary<string, string>? ParseFill(string text, out string? problem)
    {
        problem = null;
        var filled = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in text.Split(';'))
        {
            var item = part.Trim();
            if (item.Length == 0) continue;
            var eq = item.IndexOf('=');
            if (eq <= 0) { problem = $"--fill takes name=value pairs parted by ';', such as \"month=Dec 2026\"; '{item}' is not one"; return null; }
            var name = item[..eq].Trim().ToLowerInvariant();
            var value = item[(eq + 1)..].Trim();
            if (!BlankName().IsMatch(name)) { problem = $"'{name}' is not the name of a blank: lowercase letters, digits and dashes"; return null; }
            if (value.Length == 0) { problem = $"the blank '{name}' is empty"; return null; }
            if (value.Length > MaxValueChars) { problem = $"the blank '{name}' is longer than {MaxValueChars} characters"; return null; }
            if (value.Any(char.IsControl)) { problem = $"the blank '{name}' must be one line"; return null; }
            if (!filled.TryAdd(name, value)) { problem = $"the blank '{name}' is given twice"; return null; }
        }
        if (filled.Count == 0) { problem = "--fill is empty"; return null; }
        return filled;
    }

    /// <summary>
    /// Every blank the guide names must be filled, and nothing else (D-137): null when they match, otherwise
    /// what to tell Claude.
    /// </summary>
    public static string? CheckFill(string routine, GuideHeader guide, IReadOnlyDictionary<string, string>? filled)
    {
        if (guide.Problem is { } p) return $"the guide of '{routine}' has a header problem: {p}";
        filled ??= new Dictionary<string, string>();
        var blanks = guide.Blanks;
        if (filled.Keys.FirstOrDefault(k => blanks.All(b => b.Name != k)) is { } unknown)
            return blanks.Count == 0
                ? $"'{routine}' has no blanks: leave out --fill"
                : $"'{routine}' has no blank '{unknown}'; its blanks are: {string.Join(", ", blanks.Select(b => b.Name))}";
        var missing = blanks.Where(b => !filled.ContainsKey(b.Name)).ToList();
        if (missing.Count == 0) return null;
        var how = string.Join("; ", missing.Select(b => b.Name + "=…"));
        var what = string.Join("; ", missing.Select(b => b.Hint is null ? b.Name : $"{b.Name}: {b.Hint}"));
        return $"'{routine}' needs its blanks filled: --fill \"{how}\" ({what})";
    }

    /// <summary>The blanks of a run in a few words: <c>month=Dec 2026, client=Northwind</c>.</summary>
    public static string? Describe(IReadOnlyDictionary<string, string>? filled) =>
        filled is null || filled.Count == 0 ? null : string.Join(", ", filled.Select(kv => $"{kv.Key}={kv.Value}"));

    /// <summary>What the light names for a run of a routine (U1): the routine, then the values filled in.</summary>
    public static string LightWords(string routine, IReadOnlyDictionary<string, string>? filled) =>
        filled is null || filled.Count == 0 ? routine : $"{routine} · {string.Join(", ", filled.Values)}";

    public static JsonObject? ToJson(IReadOnlyDictionary<string, string>? filled)
    {
        if (filled is null || filled.Count == 0) return null;
        var o = new JsonObject();
        foreach (var (k, v) in filled) o[k] = v;
        return o;
    }

    /// <summary>The words the owner can paste into Claude Code to run the routine (U11).</summary>
    public static string AskWords(string routine, IReadOnlyList<RoutineBlank> blanks) => blanks.Count switch
    {
        0 => $"Run {routine}",
        1 => $"Run {routine} for <{blanks[0].Name}>",
        _ => $"Run {routine} with {string.Join(", ", blanks.Select(b => $"{b.Name} = <…>"))}",
    };
}
