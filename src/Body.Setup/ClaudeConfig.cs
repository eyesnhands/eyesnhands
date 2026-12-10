using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Body.Setup;

/// <summary>
/// The owner's Claude Code settings: the allow rules that let <c>body</c> run without a prompt from
/// both shells (C-10), and the session-start hook (03 §2). Everything else in the file is left as it
/// was, and a copy of the original is kept beside it.
/// </summary>
internal static class ClaudeConfig
{
    /// <summary>
    /// <c>body</c> from both shells (C-10), and the skill itself: a skill that carries hooks asks for
    /// permission before it loads, and without this the owner would be asked in every session (C-3).
    /// </summary>
    public static readonly string[] AllowRules = ["Bash(body *)", "PowerShell(body *)", "Skill(eyesnhands)"];

    /// <summary>
    /// A hook in exec form: the program and its arguments, run with no shell, so neither the shell's
    /// quoting nor what PATH a session has can break it.
    /// </summary>
    public static JsonObject ExecHook(string installDir, string which, int timeout) => new()
    {
        ["type"] = "command",
        ["command"] = Path.Combine(installDir, "body.exe"),
        ["args"] = new JsonArray("hook", which),
        ["timeout"] = timeout,
    };

    /// <summary>Is this hook one of ours (any form an earlier version wrote)?</summary>
    private static bool IsOurs(JsonNode? hook, string which)
    {
        if (hook?["command"]?.GetValue<string>() is not { } c || !c.Contains("body.exe", StringComparison.OrdinalIgnoreCase)) return false;
        if (c.Contains("hook " + which, StringComparison.Ordinal)) return true;
        return hook["args"] is JsonArray args && args.Select(a => a?.GetValue<string>()).SequenceEqual(["hook", which]);
    }

    /// <summary>Adds the allow rules and the session-start hook; running it twice changes nothing more.</summary>
    public static JsonObject AddBody(JsonObject settings, string installDir)
    {
        var perms = settings["permissions"] as JsonObject;
        if (perms is null) { perms = []; settings["permissions"] = perms; }
        var allow = perms["allow"] as JsonArray;
        if (allow is null) { allow = []; perms["allow"] = allow; }
        foreach (var rule in AllowRules)
            if (!allow.Any(n => n?.GetValue<string>() == rule)) allow.Add(rule);

        RemoveOurHooks(settings);
        var hooks = settings["hooks"] as JsonObject;
        if (hooks is null) { hooks = []; settings["hooks"] = hooks; }
        var start = hooks["SessionStart"] as JsonArray;
        if (start is null) { start = []; hooks["SessionStart"] = start; }
        start.Add(new JsonObject
        {
            ["matcher"] = "startup|resume|clear|compact",
            ["hooks"] = new JsonArray(ExecHook(installDir, "session-start", 10)),
        });
        return settings;
    }

    /// <summary>Takes away exactly what <see cref="AddBody"/> added.</summary>
    public static JsonObject RemoveBody(JsonObject settings)
    {
        if (settings["permissions"] is JsonObject perms && perms["allow"] is JsonArray allow)
        {
            foreach (var n in allow.Where(n => AllowRules.Contains(n?.GetValue<string>())).ToList()) allow.Remove(n);
            // What adding the rules created, and is now empty, goes too.
            if (allow.Count == 0) perms.Remove("allow");
            if (perms.Count == 0) settings.Remove("permissions");
        }
        RemoveOurHooks(settings);
        RemoveFreezeHook(settings);
        return settings;
    }

    private static void RemoveOurHooks(JsonObject settings)
    {
        if (settings["hooks"] is not JsonObject hooks) return;
        if (hooks["SessionStart"] is JsonArray start)
        {
            foreach (var group in start.OfType<JsonObject>().ToList())
            {
                if (group["hooks"] is JsonArray inner)
                    foreach (var h in inner.Where(h => IsOurs(h, "session-start")).ToList()) inner.Remove(h);
                if (group["hooks"] is JsonArray { Count: 0 }) start.Remove(group);
            }
            if (start.Count == 0) hooks.Remove("SessionStart");
        }
        if (hooks.Count == 0) settings.Remove("hooks");
    }

    private static readonly JsonSerializerOptions Write = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Reads, changes and writes the settings file. When adding (<paramref name="keepFirstCopy"/>), it
    /// keeps a copy of what was there before eyesNhands first touched it.
    /// </summary>
    public static void Apply(string settingsFile, Func<JsonObject, JsonObject> change, bool keepFirstCopy = true)
    {
        JsonObject settings = [];
        if (File.Exists(settingsFile))
        {
            var text = File.ReadAllText(settingsFile);
            if (!string.IsNullOrWhiteSpace(text))
                settings = JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
                           ?? throw new InvalidDataException($"{settingsFile} is not a JSON object; it was left as it is");
            var backup = settingsFile + ".before-eyesnhands";
            if (keepFirstCopy && !File.Exists(backup)) File.Copy(settingsFile, backup);
        }
        var updated = change(settings);
        Directory.CreateDirectory(Path.GetDirectoryName(settingsFile)!);
        WriteWhole(settingsFile, updated.ToJsonString(Write) + Environment.NewLine);
    }

    /// <summary>
    /// Writes a file whole: into a new file beside it, then moved over it in one step, so nothing that
    /// reads it ever sees half a file. Claude Code reads its settings and skills again whenever their
    /// folder changes, and Windows will not replace a file that anything has open, so a busy file is
    /// tried again for a while (found on the first real install, where the skill landing made Claude Code
    /// read the settings just as setup replaced them).
    /// </summary>
    internal static void WriteWhole(string file, string text, TimeSpan? patience = null) =>
        WriteWhole(file, new UTF8Encoding(false).GetBytes(text), patience);

    internal static void WriteWhole(string file, byte[] bytes, TimeSpan? patience = null)
    {
        var fresh = file + ".eyesnhands-new";
        File.WriteAllBytes(fresh, bytes);
        try { WhenFree(file, () => File.Move(fresh, file, overwrite: true), patience); }
        catch
        {
            try { File.Delete(fresh); } catch (Exception) { }
            throw;
        }
    }

    /// <summary>
    /// Does <paramref name="act"/> to <paramref name="file"/>, trying again, for up to half a minute,
    /// while another program has it open; then gives up with an error that names the file.
    /// </summary>
    internal static void WhenFree(string file, Action act, TimeSpan? patience = null)
    {
        var giveUp = DateTime.UtcNow + (patience ?? TimeSpan.FromSeconds(30));
        var wait = 25;
        while (true)
        {
            try { act(); return; }
            catch (Exception e) when (Busy(e))
            {
                if (DateTime.UtcNow >= giveUp)
                    throw new IOException($"{file} stayed in use by another program, so it could not be changed ({e.Message.TrimEnd('.')})", e);
                Thread.Sleep(wait);
                wait = Math.Min(wait * 2, 500);
            }
        }
    }

    /// <summary>What another program holding a file open looks like: access denied, a sharing or lock violation, a folder not yet empty.</summary>
    private static bool Busy(Exception e) =>
        e is UnauthorizedAccessException
        || (e is IOException and not FileNotFoundException and not DirectoryNotFoundException && (e.HResult & 0xFFFF) is 32 or 33 or 145);

    /// <summary>
    /// The skill goes in the owner's personal skills folder, over an older copy. Its hook names the body
    /// command by its full path, so the freeze never depends on what PATH a session has; and it carries
    /// the version it was installed with, so that it can tell the owner when the host differs. It is
    /// written over file by file, never by deleting the folder: Claude Code watches the folder, and a
    /// folder something is watching cannot be made again straight after it is deleted.
    /// </summary>
    public static void InstallSkill(string fromDir, string claudeHome, string installDir, string version)
    {
        var to = Path.Combine(claudeHome, "skills", "eyesnhands");
        var bodyExe = Path.Combine(installDir, "body.exe").Replace('\\', '/');
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var from in Directory.GetFiles(fromDir, "*", SearchOption.AllDirectories))
        {
            var file = Path.Combine(to, Path.GetRelativePath(fromDir, from));
            wanted.Add(file);
            var bytes = from.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
                ? new UTF8Encoding(false).GetBytes(File.ReadAllText(from)
                    .Replace("{{BODY_EXE}}", bodyExe, StringComparison.Ordinal)
                    .Replace("{{VERSION}}", version, StringComparison.Ordinal))
                : File.ReadAllBytes(from);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            if (File.Exists(file) && File.ReadAllBytes(file).AsSpan().SequenceEqual(bytes)) continue;
            WriteWhole(file, bytes);
        }
        // What an older version had and this one does not.
        foreach (var old in Directory.GetFiles(to, "*", SearchOption.AllDirectories).Where(f => !wanted.Contains(f)))
            WhenFree(old, () => File.Delete(old));
    }

    /// <summary>
    /// The fallback of build check C-3: the freeze as a hook in the user settings, for every session,
    /// going by the host's saved state when it does not answer. Used only if the skill's own hook does
    /// not fire in the IDE extension.
    /// </summary>
    public static JsonObject AddFreezeHook(JsonObject settings, string installDir)
    {
        RemoveFreezeHook(settings);
        var hooks = settings["hooks"] as JsonObject;
        if (hooks is null) { hooks = []; settings["hooks"] = hooks; }
        var pre = hooks["PreToolUse"] as JsonArray;
        if (pre is null) { pre = []; hooks["PreToolUse"] = pre; }
        pre.Add(new JsonObject
        {
            ["matcher"] = "*",
            ["hooks"] = new JsonArray(ExecHook(installDir, "pretool", 5)),
        });
        return settings;
    }

    public static JsonObject RemoveFreezeHook(JsonObject settings)
    {
        if (settings["hooks"] is not JsonObject hooks || hooks["PreToolUse"] is not JsonArray pre) return settings;
        foreach (var group in pre.OfType<JsonObject>().ToList())
        {
            if (group["hooks"] is JsonArray inner)
                foreach (var h in inner.Where(h => IsOurs(h, "pretool")).ToList())
                    inner.Remove(h);
            if (group["hooks"] is JsonArray { Count: 0 }) pre.Remove(group);
        }
        if (pre.Count == 0) hooks.Remove("PreToolUse");
        if (hooks.Count == 0) settings.Remove("hooks");
        return settings;
    }

    public static void RemoveSkill(string claudeHome)
    {
        var dir = Path.Combine(claudeHome, "skills", "eyesnhands");
        WhenFree(dir, () => { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); });
    }
}
