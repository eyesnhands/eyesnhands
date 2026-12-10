using System.Text.Json.Nodes;
using System.Xml.Linq;
using Body.Setup;

namespace Body.Integration;

/// <summary>The installer's parts that change the owner's files, on copies in a temporary folder.</summary>
public class SetupTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "eyesnhands-setup-tests", Guid.NewGuid().ToString("N"));

    public SetupTests() => Directory.CreateDirectory(_dir);
    public void Dispose()
    {
        // git keeps its objects read-only; clear that first so the folder can go.
        foreach (var f in Directory.EnumerateFiles(_dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        try { Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private const string OwnersSettings = """
        {
          "permissions": {
            "allow": [ "Bash(dotnet build *)", "PowerShell(git status)" ],
            "additionalDirectories": [ "c:\\tmp" ]
          },
          "model": "opus",
          "hooks": {
            "SessionStart": [ { "matcher": "startup", "hooks": [ { "type": "command", "command": "echo hi" } ] } ]
          }
        }
        """;

    [Fact]
    public void Adding_the_body_keeps_everything_else_and_is_idempotent()
    {
        var file = Path.Combine(_dir, "settings.json");
        File.WriteAllText(file, OwnersSettings);
        ClaudeConfig.Apply(file, s => ClaudeConfig.AddBody(s, @"C:\Program Files\eyesNhands"));
        ClaudeConfig.Apply(file, s => ClaudeConfig.AddBody(s, @"C:\Program Files\eyesNhands"));
        var o = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        var allow = o["permissions"]!["allow"]!.AsArray().Select(n => n!.GetValue<string>()).ToList();
        Assert.Equal(["Bash(dotnet build *)", "PowerShell(git status)", "Bash(body *)", "PowerShell(body *)", "Skill(eyesnhands)"], allow);
        Assert.Equal("opus", o["model"]!.GetValue<string>());
        Assert.Equal(@"c:\tmp", o["permissions"]!["additionalDirectories"]![0]!.GetValue<string>());
        var start = o["hooks"]!["SessionStart"]!.AsArray();
        Assert.Equal(2, start.Count);
        Assert.Equal("echo hi", start[0]!["hooks"]![0]!["command"]!.GetValue<string>());
        var ours = start[1]!["hooks"]![0]!;
        Assert.EndsWith("body.exe", ours["command"]!.GetValue<string>());
        Assert.Equal("[\"hook\",\"session-start\"]", ours["args"]!.ToJsonString());
        Assert.True(File.Exists(file + ".before-eyesnhands"));
    }

    [Fact]
    public void Removing_the_body_takes_away_exactly_what_was_added()
    {
        var file = Path.Combine(_dir, "settings.json");
        File.WriteAllText(file, OwnersSettings);
        var before = JsonNode.Parse(OwnersSettings)!.ToJsonString();
        ClaudeConfig.Apply(file, s => ClaudeConfig.AddBody(s, @"C:\Program Files\eyesNhands"));
        ClaudeConfig.Apply(file, ClaudeConfig.RemoveBody);
        Assert.Equal(before, JsonNode.Parse(File.ReadAllText(file))!.ToJsonString());
    }

    [Fact]
    public void A_missing_settings_file_is_created()
    {
        var file = Path.Combine(_dir, "new", "settings.json");
        ClaudeConfig.Apply(file, s => ClaudeConfig.AddBody(s, @"C:\X"));
        Assert.Contains("Bash(body *)", File.ReadAllText(file));
    }

    [Fact]
    public void The_skill_is_copied_into_the_personal_skills_folder()
    {
        var from = Path.Combine(_dir, "payload-skill");
        Directory.CreateDirectory(from);
        File.WriteAllText(Path.Combine(from, "SKILL.md"), "---\nname: eyesnhands\ncommand: '\"{{BODY_EXE}}\" hook pretool'\n---\n");
        File.WriteAllText(Path.Combine(from, "action.md"), "x");
        var home = Path.Combine(_dir, ".claude");
        ClaudeConfig.InstallSkill(from, home, @"C:\Program Files\eyesNhands", "1.2.3");
        var skill = File.ReadAllText(Path.Combine(home, "skills", "eyesnhands", "SKILL.md"));
        Assert.Contains("C:/Program Files/eyesNhands/body.exe", skill);
        Assert.DoesNotContain("{{BODY_EXE}}", skill);
        ClaudeConfig.RemoveSkill(home);
        Assert.False(Directory.Exists(Path.Combine(home, "skills", "eyesnhands")));
    }

    // Found on the first real install: the skill landing made Claude Code read its settings again just
    // as setup replaced them, and Windows will not replace a file that anything has open.
    [Fact]
    public async Task A_settings_file_that_Claude_Code_is_reading_is_written_once_it_lets_go()
    {
        var file = Path.Combine(_dir, "settings.json");
        File.WriteAllText(file, OwnersSettings);
        var reader = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var letGo = Task.Run(async () => { await Task.Delay(400); reader.Dispose(); });

        ClaudeConfig.Apply(file, s => ClaudeConfig.AddBody(s, @"C:\Program Files\eyesNhands"));
        await letGo;

        Assert.Contains("Bash(body *)", File.ReadAllText(file));
        Assert.Equal(["settings.json", "settings.json.before-eyesnhands"], Directory.GetFiles(_dir).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_skill_that_Claude_Code_is_watching_and_reading_is_written_over_in_place()
    {
        var from = Path.Combine(_dir, "payload-skill");
        Directory.CreateDirectory(from);
        File.WriteAllText(Path.Combine(from, "SKILL.md"), "---\nname: eyesnhands\n---\nThis skill is version {{VERSION}}.\n");
        File.WriteAllText(Path.Combine(from, "action.md"), "how to act");
        var home = Path.Combine(_dir, ".claude");
        var skill = Path.Combine(home, "skills", "eyesnhands");
        ClaudeConfig.InstallSkill(from, home, @"C:\Program Files\eyesNhands", "1.0.0");
        File.WriteAllText(Path.Combine(skill, "gone.md"), "a page an older version had");

        using var watcher = new FileSystemWatcher(skill) { IncludeSubdirectories = true, EnableRaisingEvents = true };
        var reader = new FileStream(Path.Combine(skill, "SKILL.md"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var letGo = Task.Run(async () => { await Task.Delay(400); reader.Dispose(); });
        ClaudeConfig.InstallSkill(from, home, @"C:\Program Files\eyesNhands", "1.0.1");
        await letGo;

        Assert.Contains("This skill is version 1.0.1.", File.ReadAllText(Path.Combine(skill, "SKILL.md")));
        Assert.Equal(["SKILL.md", "action.md"], Directory.GetFiles(skill).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_file_that_stays_in_use_is_named_when_setup_gives_up_and_is_left_as_it_was()
    {
        var file = Path.Combine(_dir, "settings.json");
        File.WriteAllText(file, "{}");
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var e = Assert.Throws<IOException>(() => ClaudeConfig.WriteWhole(file, "{\"model\":\"opus\"}", TimeSpan.FromMilliseconds(300)));
            Assert.Contains(file, e.Message);
        }
        Assert.Equal("{}", File.ReadAllText(file));
        Assert.Equal(["settings.json"], Directory.GetFiles(_dir).Select(Path.GetFileName));
    }

    [Fact]
    public void The_notebook_gets_its_shape_and_is_never_overwritten()
    {
        var nb = Path.Combine(_dir, "notebook");
        Notebook.Ensure(nb);
        Assert.StartsWith(Notebook.FormatLine, File.ReadAllText(Path.Combine(nb, "INDEX.md")));
        foreach (var f in Notebook.Folders) Assert.True(Directory.Exists(Path.Combine(nb, f)), f);
        File.WriteAllText(Path.Combine(nb, "words.md"), "Fabrikam — the parts supplier\n");
        Notebook.Ensure(nb);
        Assert.Equal("Fabrikam — the parts supplier\n", File.ReadAllText(Path.Combine(nb, "words.md")));
    }

    [Fact]
    public void The_old_routines_page_becomes_rhythm_with_its_facts_and_one_line_of_history()
    {
        var nb = Path.Combine(_dir, "notebook-old");
        Notebook.Ensure(nb);
        // A notebook from before D-137: the page was owner/routines, with a fact of kind routine.
        Directory.Move(Path.Combine(nb, "owner", "rhythm"), Path.Combine(nb, "owner", "routines"));
        File.WriteAllText(Path.Combine(nb, "owner", "routines", "monday-invoices.md"),
            "---\r\nname: monday-invoices\r\nkind: routine\r\nsource: seen\r\n---\r\nInvoices go out on Mondays; the routine is fixed.\r\n");
        File.AppendAllText(Path.Combine(nb, "INDEX.md"), "- owner/routines/monday-invoices.md — invoices go out on Mondays\n");
        Notebook.Git(nb, "add", "-A");
        Notebook.Git(nb, "commit", "-q", "-m", "before");
        File.WriteAllText(Path.Combine(nb, "words.md"), "an edit of the owner's, not yet saved\n");

        var said = Notebook.Ensure(nb);

        Assert.Contains("owner/rhythm", said);
        Assert.False(Directory.Exists(Path.Combine(nb, "owner", "routines")));
        var fact = File.ReadAllText(Path.Combine(nb, "owner", "rhythm", "monday-invoices.md"));
        Assert.Contains("kind: rhythm\r\n", fact);
        Assert.Contains("the routine is fixed", fact);
        Assert.Contains("owner/rhythm/monday-invoices.md", File.ReadAllText(Path.Combine(nb, "INDEX.md")));
        // Saved with a line of its own; the owner's unsaved edit is left for the next study session (D-88).
        var status = Git(nb, "status", "--porcelain");
        Assert.Contains("words.md", status);
        Assert.DoesNotContain("rhythm", status);
        Assert.Contains("owner/rhythm", Git(nb, "log", "-1", "--name-only", "--format=%s"));
        // Run again: nothing more to move.
        Assert.DoesNotContain("now owner/rhythm", Notebook.Ensure(nb));
    }

    private static string Git(string dir, params string[] args)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("git") { WorkingDirectory = dir, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = System.Diagnostics.Process.Start(psi)!;
        var output = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return output;
    }

    [Fact]
    public void The_sign_in_task_starts_the_host_with_admin_rights_one_copy_and_restarts_it()
    {
        var x = XDocument.Parse(SignInTask.Xml("S-1-5-21-1-2-3-1001", @"C:\Program Files\eyesNhands\eyesnhands-host.exe", new DateTime(2026, 11, 26, 9, 0, 0)));
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        Assert.Equal("HighestAvailable", x.Descendants(ns + "RunLevel").Single().Value);
        Assert.Equal("IgnoreNew", x.Descendants(ns + "MultipleInstancesPolicy").Single().Value);
        Assert.Equal("PT1M", x.Descendants(ns + "Interval").First().Value);
        Assert.Equal("S-1-5-21-1-2-3-1001", x.Descendants(ns + "LogonTrigger").Single().Element(ns + "UserId")!.Value);
        Assert.Equal("4", x.Descendants(ns + "Priority").Single().Value);
        Assert.Equal("PT0S", x.Descendants(ns + "ExecutionTimeLimit").Single().Value);
        Assert.Contains("eyesnhands-host.exe", x.Descendants(ns + "Command").Single().Value);
    }

    [Fact]
    public void Uninstall_can_keep_the_recordings_and_delete_the_rest()
    {
        var data = Path.Combine(_dir, "data");
        var rec = Path.Combine(data, "private", "recordings", "2026-11-21");
        Directory.CreateDirectory(rec);
        File.WriteAllText(Path.Combine(rec, "log.jsonl"), "x");
        File.WriteAllText(Path.Combine(data, "private", "state.json"), "{}");
        Directory.CreateDirectory(Path.Combine(data, "public"));
        File.WriteAllText(Path.Combine(data, "public", "settings.json"), "{}");
        Elevated.DeleteExcept(data, Path.Combine(data, "private", "recordings"));
        Assert.True(File.Exists(Path.Combine(rec, "log.jsonl")));
        Assert.False(File.Exists(Path.Combine(data, "private", "state.json")));
        Assert.False(Directory.Exists(Path.Combine(data, "public")));
        Elevated.DeleteExcept(data, null);
        Assert.False(Directory.Exists(data));
    }
}
