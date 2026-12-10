using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Body.Core;

namespace Body.Host;

/// <summary>
/// Starts and watches the ears worker (D-48, Job 3): one helper program, at a lower priority than the
/// host, reached through its standard input and output (a channel only the host holds). The speech
/// model is checked against its fingerprint before every load (D-50). The worker keeps no rules: the
/// engine decides what it hears and where each line goes.
/// </summary>
internal sealed class EarsHost : IEars, IDisposable
{
    private readonly BodyEngine _engine;
    private readonly IBodyLog _log;
    private readonly string _workerExe;
    private readonly string _modelsDir;
    private readonly Func<string?> _wordList;
    private readonly BlockingCollection<string> _outbox = new();
    private readonly object _lock = new();
    private Process? _worker;
    private Thread? _writer;
    private readonly Queue<DateTime> _failures = new();
    private volatile bool _stopping;
    private bool _gaveUp;
    private DateTime? _downSince;
    private System.Threading.Timer? _tick;

    public EarsHost(BodyEngine engine, IBodyLog log, string installDir, string modelsDir, Func<string?> wordList)
    {
        _engine = engine;
        _log = log;
        _workerExe = Path.Combine(installDir, "eyesnhands-ears.exe");
        _modelsDir = modelsDir;
        _wordList = wordList;
    }

    /// <summary>The model setup picked: <c>models\model.json</c> beside the models (03 §11).</summary>
    /// <param name="ProcessorOnly">Setup found that the engine fails on this PC's graphics chip, so the worker keeps to the processor (E58).</param>
    public sealed record ModelChoice(string Name, string File, string Sha256, bool ProcessorOnly = false);

    public ModelChoice? ReadChoice()
    {
        var f = Path.Combine(_modelsDir, "model.json");
        if (!File.Exists(f)) return null;
        try
        {
            var o = JsonNode.Parse(File.ReadAllText(f))!.AsObject();
            return new ModelChoice(o["name"]!.GetValue<string>(), Path.Combine(_modelsDir, o["file"]!.GetValue<string>()), o["sha256"]!.GetValue<string>(),
                o["processorOnly"]?.GetValue<bool>() ?? false);
        }
        catch (Exception) { return null; }
    }

    public void Start()
    {
        _writer = new Thread(Write) { IsBackground = true, Name = "ears channel" };
        _writer.Start();
        _tick = new System.Threading.Timer(_ => { try { _engine.EarsTick(); } catch (Exception) { } }, null, 1000, 1000);
        Launch();
    }

    /// <summary>The owner turned the ears on again after they stayed off (E47): try once more.</summary>
    public void TryAgain()
    {
        lock (_lock)
        {
            _gaveUp = false;
            _failures.Clear();
        }
        Launch();
    }

    private void Launch()
    {
        if (_stopping) return;
        var choice = ReadChoice();
        // The model is loaded only after its fingerprint matches (D-50); a missing or changed one stops the ears (E46).
        if (choice is null || !ModelCheck.Matches(choice.File, choice.Sha256))
        {
            _log.Error(choice is null ? "ears: no speech model has been set up" : "ears: the speech model does not match its fingerprint");
            _engine.EarsFault(EarsRules.NoModel);
            return;
        }
        if (!File.Exists(_workerExe))
        {
            _log.Error("ears: the ears worker is missing");
            _engine.EarsFault(EarsRules.Down);
            return;
        }
        var psi = new ProcessStartInfo(_workerExe)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardInputEncoding = new UTF8Encoding(false),
            WorkingDirectory = Path.GetDirectoryName(_workerExe)!,
        };
        if (choice.ProcessorOnly) psi.Environment["EYESNHANDS_EARS_CPU"] = "1";
        // A developer's or a test's extra arguments for the worker (the engine stand-in, a sound file).
        if (Environment.GetEnvironmentVariable("EYESNHANDS_EARS_ARGS") is { Length: > 0 } extra)
            foreach (var arg in extra.Split('|', StringSplitOptions.RemoveEmptyEntries)) psi.ArgumentList.Add(arg);
        Process p;
        try
        {
            p = Process.Start(psi)!;
            // Normal priority, not lower (C-13): on a busy PC a lower one starved it for seconds at a time and
            // lines came late. The kill switch is safe either way: the listener runs above it, in the host.
        }
        catch (Exception ex)
        {
            _log.Error($"ears: cannot start the worker ({ex.GetType().Name})");
            Failed();
            return;
        }
        lock (_lock) _worker = p;
        p.EnableRaisingEvents = true;
        p.Exited += (_, _) => OnExit(p);
        var reader = new Thread(() => Read(p)) { IsBackground = true, Name = "ears events" };
        reader.Start();
        p.ErrorDataReceived += (_, _) => { }; // nothing the worker says on standard error is kept (it could hold words)
        p.BeginErrorReadLine();
        _outbox.Add(OneLineJson.Write(new JsonObject
        {
            ["cmd"] = "load",
            ["model"] = choice.File,
            ["language"] = _engine.Settings.EarsLanguage,
            ["prompt"] = _wordList(),
            ["maxWaitingSeconds"] = KeepUpRule.MaxWaitingSeconds,
        }));
        _log.Info($"ears: worker started with the {choice.Name} model");
    }

    private void Read(Process p)
    {
        try
        {
            string? line;
            while ((line = p.StandardOutput.ReadLine()) is not null)
            {
                JsonObject? e;
                try { e = JsonNode.Parse(line) as JsonObject; } catch (JsonException) { continue; }
                if (e is null) continue;
                if (e["evt"]?.GetValue<string>() == "ready")
                {
                    _log.Info($"ears: ready on the {e["runtime"]?.GetValue<string>() ?? "?"} runtime");
                    var gap = _downSince;
                    _downSince = null;
                    _engine.EarsReady();
                    if (gap is { } since) _engine.EarsGap(since, DateTime.Now);
                    continue;
                }
                _engine.EarsEvent(e);
            }
        }
        catch (Exception) { /* the worker went away */ }
    }

    private void OnExit(Process p)
    {
        lock (_lock) if (_worker == p) _worker = null;
        if (_stopping) return;
        _log.Error($"ears: the worker stopped (exit {SafeExit(p)})");
        Failed();
    }

    private static int SafeExit(Process p) { try { return p.ExitCode; } catch (Exception) { return -1; } }

    /// <summary>E47: start it again at once; after three failures in an hour the ears stay off until turned on again.</summary>
    private void Failed()
    {
        _downSince ??= DateTime.Now;
        bool again;
        lock (_lock)
        {
            var now = DateTime.Now;
            _failures.Enqueue(now);
            while (_failures.Count > 0 && now - _failures.Peek() > TimeSpan.FromHours(1)) _failures.Dequeue();
            again = EarsWorkerRules.StartAgain(_failures.Count);
            _gaveUp = !again;
        }
        if (again)
        {
            _engine.EarsFault(EarsRules.Down, notify: false);
            Launch();
        }
        else
        {
            _log.Error("ears: three failures in an hour; the ears stay off");
            _engine.EarsGaveUp();
        }
    }

    public void Send(JsonObject command)
    {
        if (command["cmd"]?.GetValue<string>() == "restart") { ThreadPool.QueueUserWorkItem(_ => TryAgain()); return; }
        _outbox.TryAdd(OneLineJson.Write(command));
    }

    private void Write()
    {
        foreach (var line in _outbox.GetConsumingEnumerable())
        {
            Process? p;
            lock (_lock) p = _worker;
            if (p is null) continue;
            try
            {
                p.StandardInput.WriteLine(line);
                p.StandardInput.Flush();
            }
            catch (Exception) { /* the worker is going; its exit is handled */ }
        }
    }

    public void Dispose()
    {
        _stopping = true;
        _tick?.Dispose();
        Process? p;
        lock (_lock) p = _worker;
        if (p is not null)
        {
            try
            {
                // Shutdown (03c): the ears drop any waiting sound.
                p.StandardInput.WriteLine("{\"cmd\":\"drop\"}");
                p.StandardInput.WriteLine("{\"cmd\":\"quit\"}");
                p.StandardInput.Flush();
                if (!p.WaitForExit(2000)) p.Kill();
            }
            catch (Exception) { }
        }
        _outbox.CompleteAdding();
    }
}
