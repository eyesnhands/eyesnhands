using System.Text;
using System.Text.Json;
using Body.Core;

namespace Body.Host;

/// <summary>The private store, the public mirror and the settings page, as plain files (02 §1).</summary>
internal sealed class FileStore : IStore
{
    private readonly HostPaths _p;
    private readonly object _lock = new();
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public FileStore(HostPaths paths) => _p = paths;

    private string StateFile => Path.Combine(_p.PrivateDir, "state.json");
    private string RunsFile => Path.Combine(_p.PrivateDir, "runs.jsonl");

    public HostState LoadState()
    {
        lock (_lock)
        {
            if (!File.Exists(StateFile)) return new HostState();
            try { return JsonSerializer.Deserialize<HostState>(File.ReadAllText(StateFile)) ?? new HostState(); }
            catch (JsonException)
            {
                // A broken state file must never lose Stopped (INV-2): keep a copy and start Stopped.
                File.Copy(StateFile, StateFile + ".broken", overwrite: true);
                return new HostState { Stopped = true, StoppedReason = StopReasons.KillSwitch };
            }
        }
    }

    public void SaveState(HostState state)
    {
        lock (_lock) WriteAtomic(StateFile, JsonSerializer.Serialize(state, Json));
    }

    public void WritePublic(PublicState state)
    {
        lock (_lock) WriteAtomic(Places.PublicStateFile(_p.DataRoot), JsonSerializer.Serialize(state, Json));
    }

    public PublicState? ReadPublic()
    {
        var f = Places.PublicStateFile(_p.DataRoot);
        try { return File.Exists(f) ? JsonSerializer.Deserialize<PublicState>(File.ReadAllText(f)) : null; }
        catch (Exception) { return null; }
    }

    public string ReadSettingsText()
    {
        var f = Places.SettingsFile(_p.DataRoot);
        return File.Exists(f) ? File.ReadAllText(f) : "";
    }

    public void WriteSettingsText(string json)
    {
        lock (_lock) WriteAtomic(Places.SettingsFile(_p.DataRoot), json);
    }

    public void AppendRun(string jsonLine)
    {
        lock (_lock) File.AppendAllText(RunsFile, jsonLine + "\n", Encoding.UTF8);
    }

    public IReadOnlyList<string> ReadRuns()
    {
        lock (_lock) return File.Exists(RunsFile) ? File.ReadAllLines(RunsFile, Encoding.UTF8).Where(l => l.Length > 0).ToList() : [];
    }

    internal static void WriteAtomic(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var tmp = file + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var w = new StreamWriter(fs, new UTF8Encoding(false)))
        {
            w.Write(text);
            w.Flush();
            fs.Flush(flushToDisk: true);
        }
        File.Move(tmp, file, overwrite: true);
    }
}

/// <summary>One log file, a time on every line, trimmed at 5 MB (the ops-dashboard habit). Never secrets (03 §10).</summary>
internal sealed class HostLog : IBodyLog
{
    private readonly string _file;
    private readonly object _lock = new();
    private const long Limit = 5 * 1024 * 1024;

    public HostLog(string file)
    {
        _file = file;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        Trim();
    }

    public void Info(string line) => Write("info ", line);
    public void Error(string line) => Write("ERROR", line);

    private void Write(string level, string line)
    {
        lock (_lock)
        {
            try { File.AppendAllText(_file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {line}\n", Encoding.UTF8); }
            catch (IOException) { }
        }
    }

    private void Trim()
    {
        try
        {
            var fi = new FileInfo(_file);
            if (!fi.Exists || fi.Length <= Limit) return;
            var tail = File.ReadLines(_file).TakeLast(2000).ToList();
            File.WriteAllLines(_file, tail, Encoding.UTF8);
        }
        catch (IOException) { }
    }
}

/// <summary>The working folder Claude can read: one folder per run, deleted when the run ends.</summary>
internal sealed class WorkFolder : IWorkFolder
{
    public WorkFolder(string root)
    {
        Root = root;
        Directory.CreateDirectory(root);
    }

    public string Root { get; }

    public string RunDir(string runId)
    {
        var d = Path.Combine(Root, "runs", runId);
        Directory.CreateDirectory(d);
        return d;
    }

    public void DeleteRunDir(string runId)
    {
        var d = Path.Combine(Root, "runs", runId);
        try { if (Directory.Exists(d)) Directory.Delete(d, recursive: true); }
        catch (IOException) { /* the trimmer tries again (Job 4) */ }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>The trimmer's part for the working folder (Job 4): clears what ended runs left behind.</summary>
    public void ClearLeftovers(string? openRunId)
    {
        var runs = Path.Combine(Root, "runs");
        if (!Directory.Exists(runs)) return;
        foreach (var d in Directory.GetDirectories(runs))
        {
            if (openRunId is not null && string.Equals(Path.GetFileName(d), openRunId, StringComparison.OrdinalIgnoreCase)) continue;
            try { Directory.Delete(d, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
