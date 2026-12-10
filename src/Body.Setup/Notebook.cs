using System.Diagnostics;
using System.Text;

namespace Body.Setup;

/// <summary>
/// The notebook (02 §4): plain files in the owner's folder, outside every code repo, with their own
/// saved history (a local git repository with no remote: INV-14). Setup creates the shape once and
/// never deletes it; uninstall leaves it (E36).
/// </summary>
internal static partial class Notebook
{
    public const string FormatLine = "format: eyesnhands-notebook 1";

    public static readonly string[] Folders =
    [
        "owner/profile", "owner/people", "owner/rhythm", "owner/ways", "owner/decisions", "owner/writing",
        "owner/talking", "owner/other", "computer/apps", "computer/screens", "jobs", "reports", "journal",
    ];

    /// <summary>Creates what is missing. Returns what it did, for the setup screen.</summary>
    public static string Ensure(string dir)
    {
        var existed = Directory.Exists(dir) && File.Exists(Path.Combine(dir, "INDEX.md"));
        Directory.CreateDirectory(dir);
        var moved = MoveRoutinesPage(dir);
        foreach (var f in Folders) Directory.CreateDirectory(Path.Combine(dir, f));
        WriteIfMissing(Path.Combine(dir, "INDEX.md"), Index);
        WriteIfMissing(Path.Combine(dir, "questions.md"), Questions);
        WriteIfMissing(Path.Combine(dir, "words.md"), Words);
        foreach (var f in Folders) WriteIfMissing(Path.Combine(dir, f, ".keep"), "");
        var history = EnsureHistory(dir);
        if (moved is not null) SaveMove(dir, moved);
        return (existed ? "kept the notebook at " : "created the notebook at ") + dir + history
            + (moved is null ? "" : "; the page owner/routines is now owner/rhythm");
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"(?m)^kind:[ \t]*routine(?=[ \t]*\r?$)")]
    private static partial System.Text.RegularExpressions.Regex RoutineKind();

    /// <summary>
    /// D-137: the page for the shape of a day and a week was <c>owner/routines</c>; it is now
    /// <c>owner/rhythm</c>, so that "routine" means only a routine the owner saved. Its facts move with it,
    /// their kind <c>routine</c> becomes <c>rhythm</c>, and INDEX's lines follow. Nothing is deleted.
    /// Returns the files it changed (for the one-line save), or null when there was nothing to move.
    /// </summary>
    internal static List<string>? MoveRoutinesPage(string dir)
    {
        var old = Path.Combine(dir, "owner", "routines");
        var now = Path.Combine(dir, "owner", "rhythm");
        if (!Directory.Exists(old) || Directory.Exists(now)) return null;
        Directory.Move(old, now);
        var changed = new List<string> { "owner/routines", "owner/rhythm" };
        foreach (var f in Directory.GetFiles(now, "*.md"))
        {
            var text = File.ReadAllText(f, Encoding.UTF8);
            var fixedText = RoutineKind().Replace(text, "kind: rhythm", 1);
            if (fixedText != text) File.WriteAllText(f, fixedText, new UTF8Encoding(false));
        }
        var index = Path.Combine(dir, "INDEX.md");
        if (File.Exists(index))
        {
            var text = File.ReadAllText(index, Encoding.UTF8);
            var fixedText = text.Replace("owner/routines/", "owner/rhythm/");
            if (fixedText != text)
            {
                File.WriteAllText(index, fixedText, new UTF8Encoding(false));
                changed.Add("INDEX.md");
            }
        }
        return changed;
    }

    /// <summary>The move is saved in the notebook's history with one line of its own, and nothing else with it.</summary>
    private static void SaveMove(string dir, List<string> paths)
    {
        if (!Directory.Exists(Path.Combine(dir, ".git"))) return;
        // One path at a time: a path git never knew (an empty page) must not stop the others being added.
        foreach (var path in paths) Git(dir, "add", "-A", "--", path);
        Git(dir, "commit", "-q", "-m", "Setup: the page owner/routines is now owner/rhythm (D-137)");
    }

    private static void WriteIfMissing(string file, string text)
    {
        if (!File.Exists(file)) File.WriteAllText(file, text, new UTF8Encoding(false));
    }

    private static string EnsureHistory(string dir)
    {
        if (Directory.Exists(Path.Combine(dir, ".git"))) return "";
        if (!Git(dir, "init", "-q")) return " (no saved history: git was not found)";
        Git(dir, "config", "user.name", "eyesNhands");
        Git(dir, "config", "user.email", "notebook@eyesnhands.invalid");
        Git(dir, "add", "-A");
        Git(dir, "commit", "-q", "-m", "The notebook begins");
        return "";
    }

    internal static bool Git(string dir, params string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo("git") { WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit(30_000);
            return p.ExitCode == 0;
        }
        catch (Exception) { return false; }
    }

    private const string Index = """
        format: eyesnhands-notebook 1

        # INDEX — read first, every time

        One line per page: `path — description`. Claude keeps this list up to date; the owner may edit
        anything by hand (an edited fact becomes `told`).

        ## owner

        ## computer

        ## jobs

        ## pages

        - questions.md — what it could not work out by watching or hearing, and the owner's answers
        - words.md — the names and terms the owner uses, one per line, for the ears
        - journal/ — one dated entry per run, study session and away session
        - reports/ — behaviour reports and away reports, dated

        """;

    private const string Questions = """
        # Questions

        What it could not work out by watching or hearing. The owner's answers become `told` facts.

        """;

    private const string Words = """
        # Words

        The names and terms the owner uses, one per line, with a few words saying what each is.
        For example: Fabrikam — the supplier the owner orders parts from.

        """;
}
