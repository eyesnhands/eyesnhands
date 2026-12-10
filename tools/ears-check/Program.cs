using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

// ears-check — build checks C-13 (the ears keep up) and C-17 (no sound on disk).
//
//   ears-check --ears <eyesnhands-ears.exe> --model <ggml model> --sample <folder from make-conversation.ps1>
//              [--busy <threads>] [--priority BelowNormal|Normal] [--out <folder>]
//
// It starts the ears worker in its paced test mode (the sample's two sides fed as an app and the
// microphone, at the pace of real sound), at below-normal priority as the host runs it, keeps <busy>
// threads of the processor at full work, and records when each line arrives. Meanwhile it watches the
// disk for anything written that holds sound. At the end it writes report.md and lines.jsonl.

var opt = Options.Parse(args);
var ears = opt.Need("ears");
var model = opt.Need("model");
var sample = opt.Need("sample");
var busy = int.Parse(opt.Get("busy") ?? Math.Max(1, Environment.ProcessorCount * 3 / 4).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
var outDir = opt.Get("out") ?? Path.Combine(sample, "result-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
Directory.CreateDirectory(outDir);
var script = JsonNode.Parse(File.ReadAllText(Path.Combine(sample, "script.json")))!.AsArray()
    .Select(n => new Turn(n!["who"]!.GetValue<string>(), n["start"]!.GetValue<double>(), n["end"]!.GetValue<double>(), n["text"]!.GetValue<string>())).ToList();

// ── The disk watch (C-17): every file written anywhere on the system drive while the worker runs. ──
var written = new System.Collections.Concurrent.ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
var lostEvents = 0;
var systemDrive = Path.GetPathRoot(Environment.SystemDirectory)!;
using var watch = new FileSystemWatcher(systemDrive) { IncludeSubdirectories = true, InternalBufferSize = 64 * 1024, NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
watch.Created += (_, e) => written[e.FullPath] = DateTime.Now;
watch.Changed += (_, e) => written[e.FullPath] = DateTime.Now;
watch.Renamed += (_, e) => written[e.FullPath] = DateTime.Now;
watch.Error += (_, _) => Interlocked.Increment(ref lostEvents);
watch.EnableRaisingEvents = true;

// ── The busy PC. ──
using var stopBusy = new CancellationTokenSource();
var burners = Enumerable.Range(0, busy).Select(_ => new Thread(() =>
{
    var x = 1.0;
    while (!stopBusy.IsCancellationRequested) for (var i = 0; i < 100_000; i++) x = Math.Sqrt(x + i) * 1.0000001;
}) { IsBackground = true, Priority = ThreadPriority.Normal }).ToList();
burners.ForEach(t => t.Start());

// ── The worker. ──
var psi = new ProcessStartInfo(ears) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8 };
foreach (var a in new[] { "--from-wav", Path.Combine(sample, "them.wav"), "--me-wav", Path.Combine(sample, "me.wav"), "--paced" }) psi.ArgumentList.Add(a);
using var worker = Process.Start(psi)!;
var priority = Enum.Parse<ProcessPriorityClass>(opt.Get("priority") ?? "BelowNormal", ignoreCase: true);
try { worker.PriorityClass = priority; } catch (Exception) { }
_ = worker.StandardError.ReadToEndAsync();
worker.StandardInput.WriteLine(new JsonObject { ["cmd"] = "load", ["model"] = model, ["language"] = "auto" }.ToJsonString());
worker.StandardInput.Flush();

var events = new List<(DateTime Arrived, JsonObject Event)>();
var log = new StreamWriter(Path.Combine(outDir, "lines.jsonl"), false, new UTF8Encoding(false));
DateTime? feeding = null, fed = null;
var lastLine = DateTime.Now;
var reader = Task.Run(async () =>
{
    while (await worker.StandardOutput.ReadLineAsync() is { } line)
    {
        var now = DateTime.Now;
        JsonObject? e;
        try { e = JsonNode.Parse(line) as JsonObject; } catch (Exception) { continue; }
        if (e is null) continue;
        lock (events) events.Add((now, e));
        log.WriteLine(new JsonObject { ["arrived"] = Stamp(now), ["event"] = e.DeepClone() }.ToJsonString());
        log.Flush();
        switch (e["evt"]?.GetValue<string>())
        {
            case "feeding": feeding = ParseStamp(e["at"]!.GetValue<string>()); Console.WriteLine($"{now:HH:mm:ss} feeding {e["seconds"]} s of sound"); break;
            case "fed": fed = now; Console.WriteLine($"{now:HH:mm:ss} all of it fed"); break;
            case "line": lastLine = now; break;
            case "ready": Console.WriteLine($"{now:HH:mm:ss} ready on {e["runtime"]}"); break;
            case "missed": Console.WriteLine($"{now:HH:mm:ss} MISSED {e["seconds"]} s"); break;
            case "error": Console.WriteLine($"{now:HH:mm:ss} error: {e["message"]}"); break;
        }
    }
});

var progressAt = DateTime.Now;
while (fed is null || DateTime.Now - lastLine < TimeSpan.FromSeconds(45))
{
    if (worker.HasExited) break;
    Thread.Sleep(1000);
    if (DateTime.Now - progressAt > TimeSpan.FromMinutes(5))
    {
        progressAt = DateTime.Now;
        int n; lock (events) n = events.Count(e => e.Event["evt"]?.GetValue<string>() == "line");
        Console.WriteLine($"{DateTime.Now:HH:mm:ss} {n} lines so far");
    }
}
stopBusy.Cancel();
try { worker.StandardInput.WriteLine("{\"cmd\":\"quit\"}"); worker.StandardInput.Flush(); } catch (Exception) { }
if (!worker.WaitForExit(30_000)) worker.Kill();
await reader;
log.Dispose();
watch.EnableRaisingEvents = false;
Thread.Sleep(2000); // the worker's last writes, if it made any, are seen

// ── C-13: lateness, what was missed, how right the words are. ──
List<(DateTime Arrived, JsonObject Event)> all;
lock (events) all = [.. events];
var lines = all.Where(e => e.Event["evt"]?.GetValue<string>() == "line")
    .Select(e => new Line(e.Event["who"]!.GetValue<string>(), ParseStamp(e.Event["at"]!.GetValue<string>()), ParseStamp(e.Event["until"]!.GetValue<string>()), e.Event["words"]!.GetValue<string>(), e.Arrived))
    .ToList();
var late = lines.Select(l => (l.Arrived - l.Until).TotalSeconds).OrderBy(x => x).ToList();
var missed = all.Where(e => e.Event["evt"]?.GetValue<string>() == "missed").Select(e => e.Event["seconds"]!.GetValue<int>()).ToList();
var errors = all.Where(e => e.Event["evt"]?.GetValue<string>() == "error").Select(e => e.Event["message"]!.GetValue<string>()).ToList();
var runtime = all.FirstOrDefault(e => e.Event["evt"]?.GetValue<string>() == "ready").Event?["runtime"]?.GetValue<string>() ?? "?";

string Report(string who)
{
    var said = Words(string.Join(' ', script.Where(t => t.Who == who).OrderBy(t => t.Start).Select(t => t.Text)));
    var heard = Words(string.Join(' ', lines.Where(l => l.Who == who).OrderBy(l => l.At).Select(l => l.Words)));
    var errorsOf = EditDistance(said, heard);
    return $"| {who} | {script.Count(t => t.Who == who)} turns, {said.Length} words | {lines.Count(l => l.Who == who)} lines, {heard.Length} words | {errorsOf} | {100.0 * errorsOf / Math.Max(1, said.Length):0.0} % |";
}

// ── C-17: anything written while it ran that holds sound, or that grew large. ──
var me = Environment.ProcessPath!;
var soundFiles = new List<string>();
var bigFiles = new List<string>();
var startedWatching = all.Count > 0 ? all[0].Arrived.AddMinutes(-1) : DateTime.Now.AddHours(-2);
foreach (var (path, _) in written)
{
    try
    {
        if (!File.Exists(path) || path.StartsWith(outDir, StringComparison.OrdinalIgnoreCase)) continue;
        var info = new FileInfo(path);
        if (HoldsSound(path)) soundFiles.Add($"{path} ({info.Length:N0} bytes)");
        else if (info.Length > 5_000_000 && info.LastWriteTime >= startedWatching) bigFiles.Add($"{path} ({info.Length:N0} bytes)");
    }
    catch (Exception) { }
}
var workerFolderSound = Directory.EnumerateFiles(Path.GetDirectoryName(ears)!, "*", SearchOption.AllDirectories)
    .Where(f => File.GetLastWriteTime(f) >= startedWatching && HoldsSound(f)).ToList();

var sb = new StringBuilder();
var feedSeconds = feeding is { } f0 && fed is { } f1 ? (f1 - f0).TotalSeconds : 0;
sb.AppendLine("# ears-check report");
sb.AppendLine();
sb.AppendLine($"- When: {DateTime.Now:yyyy-MM-dd HH:mm}; model {Path.GetFileName(model)} on the {runtime} runtime; the worker's process at {priority} priority.");
sb.AppendLine($"- Sound: {feedSeconds / 60:0.0} minutes, two sides of a call fed at the pace of real sound; {script.Count} turns, {script.Count(t => script.Any(o => o.Who != t.Who && o.Start < t.End && t.Start < o.End))} of them overlapping the other side.");
sb.AppendLine($"- Busy: {busy} of {Environment.ProcessorCount} logical processors kept at full work at normal priority, the whole time.");
sb.AppendLine();
sb.AppendLine("## C-13 — keeping up");
sb.AppendLine();
sb.AppendLine($"- Lines: {lines.Count}. Seconds from the end of the speech to its line: median {Pct(late, 50):0.0}, 95th percentile {Pct(late, 95):0.0}, worst {(late.Count > 0 ? late[^1] : 0):0.0}.");
sb.AppendLine($"- Lines later than 5 seconds (R-35): **{late.Count(x => x > 5)}**.");
sb.AppendLine($"- `missed`: **{missed.Count}** ({missed.Sum()} s).");
sb.AppendLine($"- Errors from the worker: {(errors.Count == 0 ? "none" : string.Join("; ", errors.Distinct()))}.");
sb.AppendLine();
sb.AppendLine("| Side | Said | Heard | Word differences | Word error rate |");
sb.AppendLine("|---|---|---|---|---|");
sb.AppendLine(Report("them"));
sb.AppendLine(Report("me"));
sb.AppendLine();
sb.AppendLine("## C-17 — no sound on disk");
sb.AppendLine();
sb.AppendLine($"- Files written on {systemDrive} while it ran: {written.Count:N0}{(lostEvents > 0 ? $" (the watch overflowed {lostEvents} times, so some may be missing)" : "")}.");
sb.AppendLine($"- Of them, holding sound (a RIFF/WAVE, FLAC, Ogg or MP3 header): **{soundFiles.Count}**{(soundFiles.Count > 0 ? ": " + string.Join("; ", soundFiles.Take(20)) : "")}.");
sb.AppendLine($"- Of the rest, larger than 5 MB: {bigFiles.Count}{(bigFiles.Count > 0 ? ": " + string.Join("; ", bigFiles.Take(20)) : "")}.");
sb.AppendLine($"- In the worker's own folder, files with sound written while it ran: **{workerFolderSound.Count}**.");
File.WriteAllText(Path.Combine(outDir, "report.md"), sb.ToString(), new UTF8Encoding(false));
Console.WriteLine(sb.ToString());
Console.WriteLine($"Report: {Path.Combine(outDir, "report.md")}");
return 0;

static string Stamp(DateTime t) => t.ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture);
static DateTime ParseStamp(string s) => DateTime.ParseExact(s, "yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture);
static double Pct(List<double> sorted, int p) => sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(p / 100.0 * sorted.Count) - 1)];

static string[] Words(string text) =>
    Regex.Replace(text.ToLowerInvariant().Replace("’", "'"), "[^a-z0-9' ]+", " ").Replace("'", "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

static int EditDistance(string[] a, string[] b)
{
    var prev = new int[b.Length + 1];
    var cur = new int[b.Length + 1];
    for (var j = 0; j <= b.Length; j++) prev[j] = j;
    for (var i = 1; i <= a.Length; i++)
    {
        cur[0] = i;
        for (var j = 1; j <= b.Length; j++)
            cur[j] = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        (prev, cur) = (cur, prev);
    }
    return prev[b.Length];
}

static bool HoldsSound(string file)
{
    try
    {
        using var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var head = new byte[12];
        var n = s.Read(head, 0, head.Length);
        if (n < 4) return false;
        var text = Encoding.ASCII.GetString(head, 0, n);
        return (text.StartsWith("RIFF", StringComparison.Ordinal) && n >= 12 && text[8..12] == "WAVE")
               || text.StartsWith("fLaC", StringComparison.Ordinal) || text.StartsWith("OggS", StringComparison.Ordinal) || text.StartsWith("ID3", StringComparison.Ordinal);
    }
    catch (Exception) { return false; }
}

internal sealed record Turn(string Who, double Start, double End, string Text);
internal sealed record Line(string Who, DateTime At, DateTime Until, string Words, DateTime Arrived);

internal sealed class Options
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    public static Options Parse(string[] args)
    {
        var o = new Options();
        for (var i = 0; i + 1 < args.Length; i += 2)
            if (args[i].StartsWith("--", StringComparison.Ordinal)) o._values[args[i][2..]] = args[i + 1];
        return o;
    }

    public string? Get(string name) => _values.GetValueOrDefault(name);
    public string Need(string name) => Get(name) ?? throw new ArgumentException($"--{name} is needed");
}
