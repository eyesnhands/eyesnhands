using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Body.Core;

/// <summary>
/// Jobs and their trust (BL-2.3 onward, 02 §8). A job is a folder of the notebook with a guide; its
/// trust lives in the host's record, which only real-key answers move up (INV-11).
/// </summary>
public sealed partial class BodyEngine
{
    private static readonly Regex JobName = new("^[a-z0-9][a-z0-9-]{0,63}$", RegexOptions.CultureInvariant);

    private string JobsDir => Path.Combine(_paths.Notebook, "jobs");

    /// <summary>The jobs the notebook has a guide for: each is at least <c>seen</c> (02 §8).</summary>
    private IEnumerable<string> NotebookJobs() =>
        Directory.Exists(JobsDir)
            ? Directory.GetDirectories(JobsDir)
                .Where(d => File.Exists(Path.Combine(d, "guide.md")))
                .Select(d => Path.GetFileName(d))
                .Where(n => JobName.IsMatch(n))
            : [];

    private bool JobExists(string job) => File.Exists(Path.Combine(JobsDir, job, "guide.md"));

    private string GuideFile(string job) => Path.Combine(JobsDir, job, "guide.md");

    /// <summary>The guide's header (D-137); a job with no guide is named by its folder and has no blanks.</summary>
    private GuideHeader GuideOf(string job)
    {
        try
        {
            var f = GuideFile(job);
            if (File.Exists(f)) return RoutineRules.ReadGuide(File.ReadAllText(f, System.Text.Encoding.UTF8), job);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return new GuideHeader(job, null, [], null);
    }

    /// <summary>
    /// <c>begin --job --fill</c>: what is wrong with the blanks given for this run, or null (D-137). A job
    /// with no guide, or a bad name, is left to the usual checks.
    /// </summary>
    private string? FillProblem(string job, IReadOnlyDictionary<string, string>? filled)
    {
        if (!JobName.IsMatch(job) || !JobExists(job)) return null;
        return RoutineRules.CheckFill(job, GuideOf(job), filled);
    }

    /// <summary>The blanks a run record holds, in a few words, or null.</summary>
    private static string? FilledOf(JsonObject record)
    {
        if (record["filled"] is not JsonObject f || f.Count == 0) return null;
        return string.Join(", ", f.Select(kv => $"{kv.Key}={kv.Value}"));
    }

    /// <summary>Every run record, each parsed once; lines that are not JSON are skipped.</summary>
    private List<JsonObject> RunRecords()
    {
        var list = new List<JsonObject>();
        IReadOnlyList<string> lines;
        try { lines = _e.Store.ReadRuns(); }
        catch (Exception ex) { _e.Log.Error($"run records: cannot read ({ex.GetType().Name})"); return list; }
        foreach (var line in lines)
        {
            try { if (JsonNode.Parse(line) is JsonObject o) list.Add(o); }
            catch (System.Text.Json.JsonException) { }
        }
        return list;
    }

    private static string? JobOf(JsonObject record) => record["job"] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static DateTime? TimeOf(JsonObject record, string key) =>
        record[key]?.ToString() is { } s && DateTime.TryParseExact(s, "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;

    /// <summary>Per job: how many runs it has, and when the newest ended (D-137: a routine's last run in any mode).</summary>
    private static Dictionary<string, (int Count, DateTime? LastEnded)> RunsByJob(IEnumerable<JsonObject> records)
    {
        var by = new Dictionary<string, (int, DateTime?)>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in records)
        {
            if (JobOf(r) is not { } job) continue;
            var (count, last) = by.GetValueOrDefault(job);
            var ended = TimeOf(r, "ended");
            by[job] = (count + 1, ended is { } e && (last is null || e > last) ? e : last);
        }
        return by;
    }

    private static DateTime? Later(DateTime? a, DateTime? b) => a is null ? b : b is null ? a : a > b ? a : b;

    private async Task<Answer> DoJob(ParsedArgs a, CancellationToken ct)
    {
        switch (a[0])
        {
            case "list":
                if (a.Positionals.Count != 1 || a.Options.Count > 0) return Answer.Bad("usage: body job list");
                return JobList();
            case "drop":
                return JobDrop(a);
            default:
                var more = JobMore(a, ct);
                return more is null
                    ? Answer.Bad("usage: body job list | drop <job> | agree <job> | reset <job> --why \"<text>\" | runs <job>")
                    : await more.ConfigureAwait(false);
        }
    }

    partial void JobMoreImpl(ParsedArgs a, CancellationToken ct, ref Task<Answer>? result);
    private Task<Answer>? JobMore(ParsedArgs a, CancellationToken ct) { Task<Answer>? r = null; JobMoreImpl(a, ct, ref r); return r; }

    private Answer JobList()
    {
        var names = NotebookJobs().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var runs = RunsByJob(RunRecords());
        lock (_gate)
        {
            foreach (var j in _state.Jobs.Keys) names.Add(j);
            // A changed agreement sends its job back (R-25), whoever looks first.
            foreach (var j in names) AgreementChangedLocked(j);
            var jobs = new JsonArray();
            foreach (var name in names.OrderBy(n => n, StringComparer.Ordinal))
            {
                _state.Jobs.TryGetValue(name, out var t);
                var guide = GuideOf(name);
                var (count, lastEnded) = runs.GetValueOrDefault(name);
                var o = new JsonObject
                {
                    ["job"] = name,
                    ["title"] = guide.Title,
                    ["description"] = guide.Description,
                    ["blanks"] = new JsonArray(guide.Blanks.Select(b => (JsonNode)JsonValue.Create(b.Name)!).ToArray()),
                    ["trust"] = t?.Trust ?? Names.Seen,
                    ["cleanRuns"] = t?.CleanRuns ?? 0,
                    ["agreed"] = t?.Agreed?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["schedule"] = t?.Schedule,
                    ["lastRun"] = Later(t?.LastRun, lastEnded)?.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture),
                    ["runs"] = count,
                    ["guide"] = JobExists(name),
                };
                if (guide.Problem is { } p) o["problem"] = p;
                jobs.Add(o);
            }
            return Answer.Ok().With("jobs", jobs);
        }
    }

    /// <summary>
    /// For the Routines window (U11): every job with a guide or a trust record, its header, its trust and its
    /// runs, newest first. Read-only: nothing here changes the trust record.
    /// </summary>
    public IReadOnlyList<RoutineView> Routines()
    {
        var names = NotebookJobs().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var records = RunRecords();
        var byJob = RunsByJob(records);
        lock (_gate)
        {
            foreach (var j in _state.Jobs.Keys) names.Add(j);
            var list = new List<RoutineView>();
            foreach (var name in names.OrderBy(n => n, StringComparer.Ordinal))
            {
                _state.Jobs.TryGetValue(name, out var t);
                var guide = GuideOf(name);
                var runs = records.Where(r => string.Equals(JobOf(r), name, StringComparison.OrdinalIgnoreCase))
                    .Select(ToRoutineRun).Where(r => r is not null).Select(r => r!)
                    .OrderByDescending(r => r.Began).ToList();
                list.Add(new RoutineView(name, guide.Title, guide.Description, guide.Blanks, t?.Trust ?? Names.Seen, t?.CleanRuns ?? 0,
                    Later(t?.LastRun, byJob.GetValueOrDefault(name).LastEnded), runs, JobExists(name) ? GuideFile(name) : null, guide.Problem));
            }
            return list;
        }
    }

    private static RoutineRun? ToRoutineRun(JsonObject r)
    {
        if (r["began"]?.ToString() is not { } b
            || !DateTime.TryParseExact(b, "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var began)) return null;
        static int Int(JsonNode? n) => n is JsonValue v && v.TryGetValue<int>(out var i) ? i : 0;
        bool? clean = r["clean"] is JsonValue c && c.TryGetValue<bool>(out var cv) ? cv : null;
        return new RoutineRun(began, r["mode"]?.ToString() ?? "", FilledOf(r), Int(r["looksUsed"]), Int(r["minutes"]), r["result"]?.ToString() ?? "", clean);
    }

    /// <summary>The owner no longer wants the job done: trust becomes <c>seen</c>, with no agreement (02 §8).</summary>
    private Answer JobDrop(ParsedArgs a)
    {
        if (a.Positionals.Count != 2 || a.Options.Count > 0) return Answer.Bad("usage: body job drop <job>");
        var job = a[1]!;
        if (!JobName.IsMatch(job)) return Answer.Bad("a job is named by its folder in the notebook, such as inbox-triage");
        lock (_gate)
        {
            if (!JobExists(job) && !_state.Jobs.ContainsKey(job)) return Answer.Bad($"there is no job '{job}'");
            var t = TrustOfLocked(job);
            t.Trust = Names.Seen;
            t.CleanRuns = 0;
            t.Agreed = null;
            t.Fingerprint = null;
            t.Schedule = null;
            t.PromotionDeclined = false;
            _e.Log.Info($"job {job} dropped to seen");
            SaveLocked();
            return Answer.Ok().With("job", job).With("trust", t.Trust).With("cleanRuns", t.CleanRuns).With("agreed", (string?)null);
        }
    }

    private JobTrust TrustOfLocked(string job)
    {
        if (!_state.Jobs.TryGetValue(job, out var t))
        {
            t = new JobTrust { Job = job };
            _state.Jobs[job] = t;
        }
        return t;
    }
}
