using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace Body.Core;

/// <summary>One line of the transcript (02 §9). The fields are pinned: at, until, who, app, words, unclear.</summary>
public sealed record TranscriptLine(DateTime At, DateTime Until, string Who, string App, string Words, bool Unclear = false)
{
    public const string Me = "me", Them = "them", Mixed = "mixed";

    public string ToJson()
    {
        var o = new JsonObject
        {
            ["at"] = LogLine.Stamp(At), ["until"] = LogLine.Stamp(Until), ["who"] = Who, ["app"] = App, ["words"] = Words,
        };
        if (Unclear) o["unclear"] = true;
        return OneLineJson.Write(o);
    }

    public static TranscriptLine? Parse(string json)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject o) return null;
            return FromJson(o);
        }
        catch (Exception) { return null; }
    }

    public static TranscriptLine? FromJson(JsonObject o)
    {
        try
        {
            static DateTime T(JsonNode? n) => DateTime.ParseExact(n!.GetValue<string>(), "yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture);
            return new TranscriptLine(T(o["at"]), T(o["until"]), o["who"]!.GetValue<string>(), o["app"]?.GetValue<string>() ?? "",
                o["words"]?.GetValue<string>() ?? "", o["unclear"]?.GetValue<bool>() ?? false);
        }
        catch (Exception) { return null; }
    }

    public int WordCount => Words.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>As the words window and the study hand-outs show it: "10:41:05  them · Teams   Can you…".</summary>
    public string Show() =>
        $"{At:HH:mm:ss}  {Who,-4} · {App}   {(Unclear ? "unclear: " : "")}{Words}";
}

/// <summary>An app that plays sound, or uses the microphone, as the ears worker reports it.</summary>
public sealed record AudioApp(int Pid, string App);

/// <summary>What the ears hear for (R-32, R-37).</summary>
public enum HearFor { Nothing, Learning, Run }

/// <summary>
/// What the ears are told to hear now. <paramref name="Call"/>: a call is on, and its other side is
/// heard through the whole PC's sound (D-143); the apps are then not heard one by one.
/// </summary>
public sealed record EarsSources(bool Mic, IReadOnlyList<AudioApp> Apps, EarsCall? Call = null)
{
    public static readonly EarsSources None = new(false, []);
}

/// <summary>
/// A call (D-143): <paramref name="App"/> has the microphone and plays sound. Its lines say
/// <paramref name="Label"/>: the call's app, or <c>mixed</c> when another app plays sound too.
/// </summary>
public sealed record EarsCall(string App, string Label);

/// <summary>
/// The ears' rules (03 §5b). The host keeps every one of them; the ears worker keeps none (D-48).
/// </summary>
public static class EarsRules
{
    public const string NoModel = "no-model", Down = "down";

    /// <summary>The ears follow watching (D-51): learning while watching is on with the ears on; a run hears the PC's sound only.</summary>
    public static HearFor Mode(HostState s, BodySettings settings, bool fault)
    {
        if (fault || s.Stopped) return HearFor.Nothing;
        if (s.Run is not null) return HearFor.Run;
        if (s.Away is not null) return HearFor.Nothing; // an away session, between runs (D-51)
        if (s.LearnOn && !s.WatchPausedByKey && settings.Ears == Names.On) return HearFor.Learning;
        return HearFor.Nothing;
    }

    /// <summary>The <c>ears</c> word of <c>status</c> (03b §3).</summary>
    public static string Status(HostState s, BodySettings settings, string? faultWhy)
    {
        if (faultWhy is not null) return Names.EarsFault;
        if (s.Stopped) return Names.Off;
        if (s.Run is not null) return Names.EarsRun;
        if (s.Away is not null) return Names.Suspended;
        if (settings.Ears != Names.On || !s.LearnOn) return Names.Off;
        if (s.WatchPausedByKey) return Names.Paused;
        return Names.On;
    }

    public static bool Listed(string app, BodySettings settings) =>
        NeverRecord.Matches(new WindowInfo(0, app, "", default), settings.NeverRecord)
        || NeverRecord.Matches(new WindowInfo(0, app, "", default), settings.NeverHear);

    /// <summary>
    /// Which streams to hear (R-32, R-36, INV-21): every app that plays sound except a listed one;
    /// the microphone, while learning only, when an app other than the ears is using it (or always,
    /// with <c>earsMic</c> <c>always</c>), and never while a listed app has it. During a call, the whole
    /// PC's sound in place of the apps one by one (D-143).
    /// </summary>
    public static EarsSources Sources(HearFor mode, BodySettings settings, IReadOnlyList<AudioApp> playing, IReadOnlyList<AudioApp> micUsers, bool micPresent)
    {
        if (mode == HearFor.Nothing) return EarsSources.None;
        var apps = playing.Where(a => !Listed(a.App, settings)).DistinctBy(a => a.Pid).OrderBy(a => a.Pid).ToList();
        if (mode == HearFor.Run) return new EarsSources(false, apps);
        var listedHasMic = micUsers.Any(a => Listed(a.App, settings));
        var mic = micPresent && !listedHasMic && (settings.EarsMic == "always" || micUsers.Count > 0);
        if (CallOf(settings, apps, playing, micUsers) is { } call) return new EarsSources(mic, [], call);
        return new EarsSources(mic, apps);
    }

    /// <summary>
    /// A call while learning (D-143). Windows hands an app's own stream nothing but silence for a call's
    /// sound (call apps play it as a "communications" stream, which hearing app by app leaves out), so
    /// while an app both has the microphone and plays sound, the other side is heard through the whole
    /// PC's sound instead. Never while a listed app plays sound or has the microphone: the whole PC's
    /// sound would carry it (INV-21).
    /// </summary>
    public static EarsCall? CallOf(BodySettings settings, IReadOnlyList<AudioApp> heard, IReadOnlyList<AudioApp> playing, IReadOnlyList<AudioApp> micUsers)
    {
        if (playing.Any(a => Listed(a.App, settings)) || micUsers.Any(a => Listed(a.App, settings))) return null;
        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        var app = micUsers.Select(m => m.App).FirstOrDefault(name => name.Length > 0 && heard.Any(p => Same(p.App, name)));
        if (app is null) return null;
        var alone = heard.All(p => micUsers.Any(m => Same(m.App, p.App)));
        return new EarsCall(app, alone ? app : TranscriptLine.Mixed);
    }

    public enum Destination { Nowhere, Transcript, RunHearing }

    /// <summary>Where a line goes (03 §5b): the transcript while learning, the run's hearing in a run (the PC's sound only), else nowhere.</summary>
    public static Destination Route(TranscriptLine line, HearFor mode, BodySettings settings)
    {
        if (Listed(line.App, settings)) return Destination.Nowhere;
        if (string.IsNullOrWhiteSpace(line.Words)) return Destination.Nowhere;
        return mode switch
        {
            HearFor.Learning => Destination.Transcript,
            HearFor.Run when line.Who == TranscriptLine.Them => Destination.RunHearing,
            _ => Destination.Nowhere,
        };
    }

    /// <summary>Words that are not speech: what the speech model writes for music, noise and silence (E53).</summary>
    public static bool IsNotSpeech(string words)
    {
        var w = words.Trim().Trim('.', ' ', '-', '…').ToLowerInvariant();
        if (w.Length == 0) return true;
        if (w.All(c => !char.IsLetterOrDigit(c))) return true; // "♪ ♪", "..."
        string[] markers = ["[music]", "(music)", "[blank_audio]", "[ silence ]", "[silence]", "(silence)", "[noise]", "(applause)", "[applause]", "[laughter]", "(upbeat music)", "[inaudible]", "♪"];
        if (markers.Any(m => w == m || (w.StartsWith('[') && w.EndsWith(']')) || (w.StartsWith('(') && w.EndsWith(')')))) return true;
        return false;
    }
}

/// <summary>The speech model's check and the setup's choice of model (D-50).</summary>
public static class ModelCheck
{
    public sealed record Model(string Name, string File, long Bytes, string Sha256, string Url);

    /// <summary>The two models setup may fetch (B-6): fixed addresses and fingerprints, nothing read from the PC.</summary>
    public static readonly Model Large = new("large-v3-turbo-q5_0", "ggml-large-v3-turbo-q5_0.bin", 574041195,
        "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2",
        "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo-q5_0.bin");

    public static readonly Model Small = new("small-q5_1", "ggml-small-q5_1.bin", 190085487,
        "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb",
        "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small-q5_1.bin");

    public static readonly IReadOnlyList<Model> Known = [Large, Small];

    public static string Sha256Of(string file)
    {
        using var s = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
    }

    /// <summary>The model is loaded only when its fingerprint matches the one the installer carries (D-50).</summary>
    public static bool Matches(string file, string expectedSha256) =>
        File.Exists(file) && string.Equals(Sha256Of(file), expectedSha256, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The speed test's choice (D-50, E58): the large model when it runs at least twice as fast as
    /// speech, so two people talking at once still keep up; otherwise the small one if it keeps up;
    /// otherwise the ears are set to off. Speeds are seconds of speech per second of work.
    /// </summary>
    public static string Choose(double? largeSpeed, double? smallSpeed)
    {
        if (largeSpeed is >= 2.0) return Large.Name;
        if (smallSpeed is >= 1.0) return Small.Name;
        return "off";
    }
}

/// <summary>When the ears worker fails (E47): start it again at once, up to three failures in an hour.</summary>
public static class EarsWorkerRules
{
    public const int FailuresPerHour = 3;

    /// <summary>Start it again after this failure? <paramref name="failuresInLastHour"/> counts this one.</summary>
    public static bool StartAgain(int failuresInLastHour) => failuresInLastHour < FailuresPerHour;
}

/// <summary>
/// Echo (R-33, E51): with speakers and no headset the microphone also picks up the other side. A
/// <c>me</c> line that repeats a <c>them</c> line from the same moment is an echo copy and is dropped.
/// </summary>
public static class EchoRule
{
    public static readonly TimeSpan Slack = TimeSpan.FromSeconds(2);
    public const double SameWords = 0.6;

    public static bool IsEcho(TranscriptLine me, IEnumerable<TranscriptLine> recentThem)
    {
        if (me.Who != TranscriptLine.Me) return false;
        foreach (var them in recentThem)
        {
            if (them.Who != TranscriptLine.Them) continue;
            var overlaps = them.At <= me.Until + Slack && them.Until >= me.At - Slack;
            if (overlaps && Similarity(me.Words, them.Words) >= SameWords) return true;
        }
        return false;
    }

    /// <summary>How much of the shorter line's words the longer one holds, in order (0 to 1).</summary>
    public static double Similarity(string a, string b)
    {
        var x = FindRules.Normalize(a).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var y = FindRules.Normalize(b).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (x.Length == 0 || y.Length == 0) return 0;
        var lcs = new int[x.Length + 1, y.Length + 1];
        for (var i = 1; i <= x.Length; i++)
            for (var j = 1; j <= y.Length; j++)
                lcs[i, j] = x[i - 1] == y[j - 1] ? lcs[i - 1, j - 1] + 1 : Math.Max(lcs[i - 1, j], lcs[i, j - 1]);
        return lcs[x.Length, y.Length] / (double)Math.Min(x.Length, y.Length);
    }
}

/// <summary>Keeping up (R-34, E48): speech waits in memory while the engine works; beyond 5 minutes, the oldest is dropped.</summary>
public static class KeepUpRule
{
    public const int MaxWaitingSeconds = 300;
    public static readonly TimeSpan NoticeEvery = TimeSpan.FromHours(1);

    /// <summary>The notice that the ears fell behind shows at most once an hour.</summary>
    public static bool ShowNotice(DateTime? lastShown, DateTime now) => lastShown is null || now - lastShown.Value >= NoticeEvery;

    public static string Notice(int seconds) =>
        $"The ears fell behind: {Math.Max(1, (int)Math.Round(seconds / 60.0))} minute{(seconds >= 90 ? "s" : "")} were not written.";
}
