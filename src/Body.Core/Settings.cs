using System.Text.Json;
using System.Text.Json.Nodes;

namespace Body.Core;

/// <summary>The keys of the owner (05 §2). Each works only from the real keyboard.</summary>
public sealed record KeySettings
{
    public string Yes { get; init; } = "ctrl+alt+y";
    public string No { get; init; } = "ctrl+alt+n";
    public string Pause { get; init; } = "ctrl+alt+p";
    public string Rearm { get; init; } = "ctrl+alt+r";
}

/// <summary>
/// The settings the owner can change (03b §10), and the never-record and never-hear lists (02 §1).
/// Unknown or broken values fall back to the default and are reported, never fatal.
/// </summary>
public sealed record BodySettings
{
    public string Speed { get; init; } = Names.Normal;
    public int LooksPerRun { get; init; } = 80;
    public int LooksPerAway { get; init; } = 400;
    public int PicturesPerStudy { get; init; } = 40;
    public int KeepRecordingsDays { get; init; } = 14;
    public int KeepTranscriptsDays { get; init; } = 90;
    public double RecordingsDiskLimitGb { get; init; } = 5;
    public int WordsPerStudy { get; init; } = 40000;
    public string Ears { get; init; } = Names.On;
    public string EarsMic { get; init; } = "calls";
    public string EarsLanguage { get; init; } = "auto";
    public int ConfirmWaitSeconds { get; init; } = 240;
    public int GiveWayPixels { get; init; } = 30;
    public KeySettings Keys { get; init; } = new();
    public IReadOnlyList<string> NeverRecord { get; init; } = DefaultNeverRecord;
    public IReadOnlyList<string> NeverHear { get; init; } = DefaultNeverHear;

    /// <summary>R-16: password managers, banking titles, private and incognito windows.</summary>
    public static readonly IReadOnlyList<string> DefaultNeverRecord =
    [
        "app:1password", "app:bitwarden", "app:keepass", "app:keepassxc", "app:lastpass", "app:dashlane",
        "app:nordpass", "app:roboform", "app:enpass", "app:keeper", "app:proton pass",
        "title:bank", "title:banking",
        "title:inprivate", "title:incognito", "title:private browsing",
    ];

    /// <summary>R-36: the never-hear list starts with music players.</summary>
    public static readonly IReadOnlyList<string> DefaultNeverHear =
    [
        "app:spotify", "app:itunes", "app:applemusic", "app:music.ui", "app:groove", "app:winamp",
        "app:foobar2000", "app:musicbee", "app:aimp", "app:tidal", "app:deezer", "app:amazon music",
        "app:youtube music", "app:vlc",
    ];

    public static BodySettings Defaults { get; } = new();

    /// <summary>Reads the settings page. Missing keys keep their defaults; bad ones are listed in <paramref name="problems"/>.</summary>
    public static BodySettings FromJson(string? json, out List<string> problems)
    {
        problems = [];
        var s = new BodySettings();
        if (string.IsNullOrWhiteSpace(json)) return s;
        JsonObject? o;
        try { o = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject; }
        catch (JsonException e) { problems.Add($"settings are not valid JSON ({e.Message}); using the defaults"); return s; }
        if (o is null) { problems.Add("settings are not a JSON object; using the defaults"); return s; }

        var p = problems;
        string Str(string key, string def, params string[] allowed)
        {
            if (o[key] is not JsonValue v || !v.TryGetValue<string>(out var str)) { if (o.ContainsKey(key)) p.Add($"{key} is not text"); return def; }
            if (allowed.Length > 0 && Array.IndexOf(allowed, str) < 0) { p.Add($"{key} must be one of {string.Join(", ", allowed)}"); return def; }
            return str;
        }
        int Int(string key, int def, int min, int max)
        {
            if (o[key] is not JsonValue v) return def;
            if (v.TryGetValue<int>(out var i) && i >= min && i <= max) return i;
            if (v.TryGetValue<double>(out var d) && d == Math.Floor(d) && d >= min && d <= max) return (int)d;
            p.Add($"{key} must be a whole number from {min} to {max}");
            return def;
        }
        double Dbl(string key, double def, double min, double max)
        {
            if (o[key] is not JsonValue v) return def;
            if (v.TryGetValue<double>(out var d) && d >= min && d <= max) return d;
            p.Add($"{key} must be a number from {min} to {max}");
            return def;
        }
        IReadOnlyList<string> List(string key, IReadOnlyList<string> def)
        {
            if (o[key] is null) return def;
            if (o[key] is not JsonArray a) { p.Add($"{key} is not a list"); return def; }
            var list = new List<string>();
            foreach (var item in a)
                if (item is JsonValue iv && iv.TryGetValue<string>(out var str) && !string.IsNullOrWhiteSpace(str)) list.Add(str.Trim());
            return list;
        }

        var keys = new KeySettings();
        if (o["keys"] is JsonObject k)
        {
            string Key(string name, string def) => k[name] is JsonValue v && v.TryGetValue<string>(out var str) && KeyChord.TryParse(str, out _) ? str : def;
            keys = new KeySettings
            {
                Yes = Key("yes", keys.Yes),
                No = Key("no", keys.No),
                Pause = Key("pause", keys.Pause),
                Rearm = Key("rearm", keys.Rearm),
            };
        }

        return new BodySettings
        {
            Speed = Str("speed", s.Speed, Names.Speeds),
            LooksPerRun = Int("looksPerRun", s.LooksPerRun, 1, 10000),
            LooksPerAway = Int("looksPerAway", s.LooksPerAway, 1, 100000),
            PicturesPerStudy = Int("picturesPerStudy", s.PicturesPerStudy, 0, 10000),
            KeepRecordingsDays = Int("keepRecordingsDays", s.KeepRecordingsDays, 1, 3650),
            KeepTranscriptsDays = Int("keepTranscriptsDays", s.KeepTranscriptsDays, 1, 3650),
            RecordingsDiskLimitGb = Dbl("recordingsDiskLimitGb", s.RecordingsDiskLimitGb, 0.1, 10000),
            WordsPerStudy = Int("wordsPerStudy", s.WordsPerStudy, 0, 10_000_000),
            Ears = Str("ears", s.Ears, Names.On, Names.Off),
            EarsMic = Str("earsMic", s.EarsMic, "calls", "always"),
            EarsLanguage = Str("earsLanguage", s.EarsLanguage),
            ConfirmWaitSeconds = Int("confirmWaitSeconds", s.ConfirmWaitSeconds, 1, 86400),
            GiveWayPixels = Int("giveWayPixels", s.GiveWayPixels, 1, 10000),
            Keys = keys,
            NeverRecord = List("neverRecord", s.NeverRecord),
            NeverHear = List("neverHear", s.NeverHear),
        };
    }

    public string ToJson()
    {
        var o = new JsonObject
        {
            ["speed"] = Speed,
            ["looksPerRun"] = LooksPerRun,
            ["looksPerAway"] = LooksPerAway,
            ["picturesPerStudy"] = PicturesPerStudy,
            ["keepRecordingsDays"] = KeepRecordingsDays,
            ["keepTranscriptsDays"] = KeepTranscriptsDays,
            ["recordingsDiskLimitGb"] = RecordingsDiskLimitGb,
            ["wordsPerStudy"] = WordsPerStudy,
            ["ears"] = Ears,
            ["earsMic"] = EarsMic,
            ["earsLanguage"] = EarsLanguage,
            ["confirmWaitSeconds"] = ConfirmWaitSeconds,
            ["giveWayPixels"] = GiveWayPixels,
            ["keys"] = new JsonObject { ["yes"] = Keys.Yes, ["no"] = Keys.No, ["pause"] = Keys.Pause, ["rearm"] = Keys.Rearm },
            ["neverRecord"] = new JsonArray(NeverRecord.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()),
            ["neverHear"] = new JsonArray(NeverHear.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()),
        };
        return o.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }
}
