using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Body.Core;

namespace Body.Cli;

/// <summary>
/// The skill's two hooks (03 §2). They must be fast, must never fail the tool call they guard by
/// accident, and always exit 0: a hook that cannot reach the host goes by the saved state (03 §6).
/// </summary>
internal static class Hooks
{
    public static int Run(string[] args)
    {
        var which = args.Length > 1 ? args[1].ToLowerInvariant() : "";
        JsonObject input;
        try { input = ReadInput(); } catch (Exception) { input = []; }
        try
        {
            return which switch
            {
                "session-start" => SessionStart(input),
                "pretool" => PreTool(input),
                _ => 0,
            };
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private static JsonObject ReadInput()
    {
        if (!Console.IsInputRedirected) return [];
        using var stdin = Console.OpenStandardInput();
        using var reader = new StreamReader(stdin, Encoding.UTF8);
        var text = reader.ReadToEnd();
        return string.IsNullOrWhiteSpace(text) ? [] : JsonNode.Parse(text) as JsonObject ?? [];
    }

    private static string? Str(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    // ───────────── session start: tell Claude the mode and any open run ─────────────

    private static int SessionStart(JsonObject input)
    {
        var session = Str(input, "session_id") ?? "";
        var answer = Channel.Send(["hook", "session-start", session], connectTimeoutMs: 1200);
        string text;
        if (answer is null || answer.Status == Status.NoHost)
        {
            var saved = SavedState();
            text = saved is { Stopped: true } && saved.ControllingSessions.Contains(session)
                ? "eyesNhands: STOPPED by the owner (Esc three times). Do nothing with the body; tell the owner it was stopped. Only the owner can re-arm (Ctrl+Alt+R)."
                : "eyesNhands: the body host is not running. If the owner gives you control of the PC, run 'body host start' once.";
        }
        else
        {
            text = answer.Json["context"]?.GetValue<string>() ?? "eyesNhands: the body host answered.";
        }
        Emit(new JsonObject
        {
            ["hookSpecificOutput"] = new JsonObject
            {
                ["hookEventName"] = "SessionStart",
                ["additionalContext"] = text,
            },
        });
        return 0;
    }

    // ───────────── before every tool call: the freeze (D-30) ─────────────

    private static int PreTool(JsonObject input)
    {
        var session = Str(input, "session_id") ?? "";
        var tool = Str(input, "tool_name") ?? "";
        var command = (input["tool_input"] as JsonObject) is { } ti ? Str(ti, "command") : null;
        var usesBody = command is not null && (tool is "Bash" or "PowerShell") && CommandUsesBody(command);

        var answer = Channel.Send(["hook", "pretool", session, usesBody ? "body" : "other"], connectTimeoutMs: 800);
        bool freeze;
        string? stoppedBy;
        if (answer is null || answer.Status == Status.NoHost)
        {
            // The host does not answer: go by the saved state. Stopped stays Stopped.
            var saved = SavedState();
            freeze = saved is { Stopped: true } && saved.ControllingSessions.Contains(session);
            stoppedBy = saved?.StoppedReason;
        }
        else
        {
            freeze = answer.Json["freeze"]?.GetValue<bool>() ?? false;
            stoppedBy = answer.Json["stoppedBy"]?.GetValue<string>();
        }
        if (!freeze) return 0;
        Emit(new JsonObject
        {
            ["hookSpecificOutput"] = new JsonObject
            {
                ["hookEventName"] = "PreToolUse",
                ["permissionDecision"] = "deny",
                ["permissionDecisionReason"] = StoppedWords(stoppedBy),
            },
        });
        return 0;
    }

    /// <summary>Why the session is frozen, in the words Claude passes on: the kill switch, or the body's own safety stop.</summary>
    internal static string StoppedWords(string? stoppedBy) =>
        (stoppedBy == StopReasons.CannotHearKeyboard
            ? "eyesNhands is STOPPED: the body stopped itself because it could not hear the keyboard, so the kill switch was not sure to work. "
            : "eyesNhands is STOPPED: the owner pressed Esc three times. ") +
        "Every tool call of this session is refused until the owner re-arms with their own keys (Ctrl+Alt+R). " +
        "Do nothing else: tell the owner you were stopped, and why.";

    /// <summary>Does a shell command run the body command (as a command word, not inside some other word)?</summary>
    internal static bool CommandUsesBody(string command)
    {
        var tokens = command.Split([' ', '\t', '\n', '\r', ';', '&', '|', '(', ')', '{', '}', '`', '"', '\''], StringSplitOptions.RemoveEmptyEntries);
        foreach (var t in tokens)
        {
            var name = Path.GetFileName(t.Replace('/', '\\'));
            if (name.Equals("body", StringComparison.OrdinalIgnoreCase) || name.Equals("body.exe", StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static PublicState? SavedState()
    {
        try
        {
            var sid = System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value;
            var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            var file = Places.PublicStateFile(Places.DataRoot(sid, programData, Places.DevRoot()));
            return File.Exists(file) ? JsonSerializer.Deserialize<PublicState>(File.ReadAllText(file)) : null;
        }
        catch (Exception) { return null; }
    }

    private static void Emit(JsonObject o)
    {
        var bytes = Encoding.ASCII.GetBytes(OneLineJson.Write(o) + Environment.NewLine);
        using var stdout = Console.OpenStandardOutput();
        stdout.Write(bytes);
        stdout.Flush();
    }
}
