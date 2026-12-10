using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Body.Core;

/// <summary>Status words (03b §1). Pinned at Gate 3.</summary>
public static class Status
{
    public const string Ok = "ok";
    public const string Stopped = "stopped";
    public const string GaveWay = "gave-way";
    public const string Refused = "refused";
    public const string Blocked = "blocked";
    public const string StaleLook = "stale-look";
    public const string LimitReached = "limit-reached";
    public const string NoAnswer = "no-answer";
    public const string FocusChanged = "focus-changed";
    public const string NotFound = "not-found";
    public const string Busy = "busy";
    public const string NoHost = "no-host";
    public const string NoEars = "no-ears";
    public const string BadRequest = "bad-request";
}

/// <summary>`reason` values for `refused` (03b §1).</summary>
public static class Reason
{
    public const string NoRun = "no-run";
    public const string NotEarned = "not-earned";
    public const string AgreementChanged = "agreement-changed";
    public const string NoAwaySession = "no-away-session";
    public const string OwnerOnly = "owner-only";
}

/// <summary>Pinned names of 02 §11.</summary>
public static class Names
{
    // Modes
    public const string Ready = "ready";
    public const string Learn = "learn";
    public const string Action = "action";
    public const string Interaction = "interaction";
    public const string Autonomous = "autonomous";
    public const string StoppedMode = "stopped";

    // Watching
    public const string On = "on";
    public const string Paused = "paused";
    public const string Suspended = "suspended";
    public const string Off = "off";

    // Ears (on/paused/suspended/off shared with watching)
    public const string EarsRun = "run";
    public const string EarsFault = "fault";

    // Run results
    public const string Done = "done";
    public const string Parked = "parked";
    public const string Failed = "failed";
    public const string ResultStopped = "stopped";
    public const string Interrupted = "interrupted";

    // Look kinds
    public const string Map = "map";
    public const string Window = "window";
    public const string Close = "close";

    // Trust levels
    public const string Seen = "seen";
    public const string Earned = "earned";

    // Speeds
    public const string Watch = "watch";
    public const string Normal = "normal";
    public const string Fast = "fast";

    public static readonly string[] RunModes = [Action, Interaction, Autonomous];
    public static readonly string[] EndResults = [Done, Parked, Failed];
    public static readonly string[] LookKinds = [Map, Window, Close];
    public static readonly string[] Speeds = [Watch, Normal, Fast];
    public static readonly string[] StepKinds = ["send", "delete", "pay", "publish", "install", "setting", "other"];
}

/// <summary>
/// One answer: one line of JSON with a <c>status</c> word first (03b §0).
/// </summary>
public sealed class Answer
{
    public JsonObject Json { get; }

    private Answer(string status)
    {
        Json = new JsonObject { ["status"] = status };
    }

    public string Status => (string)Json["status"]!;
    public bool IsOk => Status == Core.Status.Ok;

    public static Answer Ok() => new(Core.Status.Ok);
    public static Answer Of(string status) => new(status);
    public static Answer Bad(string message) => new Answer(Core.Status.BadRequest).With("message", message);
    public static Answer Refused(string reason) => new Answer(Core.Status.Refused).With("reason", reason);
    public static Answer NoHost(string? message = null)
    {
        var a = new Answer(Core.Status.NoHost);
        return message is null ? a : a.With("message", message);
    }

    public Answer With(string key, JsonNode? value)
    {
        Json[key] = value;
        return this;
    }

    public Answer With(string key, string? value) => With(key, value is null ? null : JsonValue.Create(value));
    public Answer With(string key, int value) => With(key, JsonValue.Create(value));
    public Answer With(string key, long value) => With(key, JsonValue.Create(value));
    public Answer With(string key, bool value) => With(key, JsonValue.Create(value));
    public Answer With(string key, double value) => With(key, JsonValue.Create(value));

    public string ToLine() => OneLineJson.Write(Json);

    public static Answer Parse(string line)
    {
        var node = JsonNode.Parse(line) as JsonObject ?? throw new FormatException("not a JSON object");
        var status = node["status"]?.GetValue<string>() ?? throw new FormatException("no status");
        var a = new Answer(status);
        foreach (var kv in node.ToList())
        {
            if (kv.Key == "status") continue;
            node.Remove(kv.Key);
            a.Json[kv.Key] = kv.Value;
        }
        return a;
    }

    public override string ToString() => ToLine();
}

/// <summary>
/// Writes JSON on one line, ASCII only: every character above 0x7E is escaped, so the line reads the
/// same in PowerShell 5.1, pwsh, Git Bash and cmd whatever their code page.
/// </summary>
public static class OneLineJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Write(JsonNode node) => AsciiOnly(node.ToJsonString(Options));

    public static string Serialize<T>(T value) => AsciiOnly(JsonSerializer.Serialize(value, Options));

    public static string AsciiOnly(string json)
    {
        StringBuilder? sb = null;
        for (var i = 0; i < json.Length; i++)
        {
            var c = json[i];
            if (c <= 0x7E && c != '\u007F')
            {
                sb?.Append(c);
                continue;
            }
            sb ??= new StringBuilder(json, 0, i, json.Length + 16);
            sb.Append("\\u").Append(((int)c).ToString("x4"));
        }
        return sb?.ToString() ?? json;
    }
}
