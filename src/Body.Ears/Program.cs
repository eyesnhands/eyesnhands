using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Body.Core;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Body.Ears;

/// <summary>
/// The ears worker (D-48, Job 3). Its standard input and output are its only channel, to the host
/// that started it. It turns stretches of speech into words and hands them back; it keeps no rules
/// and writes nothing to disk — sound lives in memory only, until it is words (INV-19).
/// </summary>
internal static class Program
{
    public const int Rate = 16000;

    private static async Task<int> Main(string[] args)
    {
        Console.InputEncoding = Encoding.UTF8;
        try
        {
            if (args.Length >= 3 && args[0] == "--speed-test") return SpeedTest(args[1], args[2]);
            if (args.Length >= 3 && args[0] == "--transcribe") return Transcribe(args[1], args[2], args.Length >= 5 && args[3] == "--prompt" ? args[4] : null);
            if (args.Length >= 3 && args[0] == "--play-as-call") return PlayAsCall(args[1], int.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture));
            var engineArg = args.Contains("--engine") ? args[Array.IndexOf(args, "--engine") + 1] : null;
            var fake = engineArg is "fake" or "slow-fake";
            var wav = args.Contains("--from-wav") ? args[Array.IndexOf(args, "--from-wav") + 1] : null;
            // C-13's check: a second file for the microphone side, both fed at the pace of real sound.
            var meWav = args.Contains("--me-wav") ? args[Array.IndexOf(args, "--me-wav") + 1] : null;
            using var worker = new Worker(fake, wav) { SlowFake = engineArg == "slow-fake", MeWav = meWav, Paced = args.Contains("--paced") };
            await worker.RunAsync().ConfigureAwait(false);
            return 0;
        }
        catch (Exception ex)
        {
            Output.Event(new JsonObject { ["evt"] = "error", ["message"] = $"{ex.GetType().Name}: {ex.Message}" });
            return 2;
        }
    }

    /// <summary>The size of the pieces the speed test times: about what a call is cut into (C-13: half of all stretches are under 2.7 s).</summary>
    public const int SpeedTestPieceSeconds = 3;

    /// <summary>
    /// Setup's speed test (D-50): seconds of speech per second of work, on the built-in sample cut into
    /// pieces the size a call is heard in. Each stretch costs the engine about the same, however short,
    /// so timing the sample whole would promise far more than a call gets (C-13).
    /// </summary>
    private static int SpeedTest(string model, string sampleWav)
    {
        var samples = Wav.Read16kMono(sampleWav);
        using var engine = new WhisperEngine(model, "auto", null);
        var piece = Rate * SpeedTestPieceSeconds;
        engine.Transcribe(samples[..Math.Min(samples.Length, piece)]); // warm up
        var words = new List<string>();
        var pieces = 0;
        var sw = Stopwatch.StartNew();
        for (var i = 0; i < samples.Length; i += piece, pieces++)
            if (engine.Transcribe(samples[i..Math.Min(samples.Length, i + piece)]) is { } r) words.Add(r.Words);
        sw.Stop();
        var audio = samples.Length / (double)Rate;
        Output.Event(new JsonObject
        {
            ["speed"] = Math.Round(audio / Math.Max(0.001, sw.Elapsed.TotalSeconds), 2),
            ["audioSeconds"] = Math.Round(audio, 1),
            ["seconds"] = Math.Round(sw.Elapsed.TotalSeconds, 2),
            ["pieces"] = pieces,
            ["runtime"] = engine.Runtime,
            ["flashAttention"] = engine.FlashAttention,
            ["words"] = string.Join(" ", words),
        });
        return 0;
    }

    /// <summary>A test aid: the words of a sound file, through the real engine.</summary>
    private static int Transcribe(string model, string wav, string? prompt)
    {
        using var engine = new WhisperEngine(model, "auto", prompt);
        var samples = Wav.Read16kMono(wav);
        var r = engine.Transcribe(samples, prompt);
        Output.Event(new JsonObject { ["words"] = r?.Words, ["unclear"] = r?.Unclear ?? false, ["runtime"] = engine.Runtime });
        return 0;
    }

    /// <summary>
    /// A test aid: plays a sound file, over and over, the way a call app plays the other side — as a
    /// "communications" stream, with the microphone open (D-143). It says when it is playing.
    /// </summary>
    private static int PlayAsCall(string wav, int seconds)
    {
        using var mic = new WasapiRecorderBuilder().WithDefaultDeviceStreamRouting().BuildAsync().GetAwaiter().GetResult();
        mic.DataAvailable += (_, _, _, _) => { };
        mic.StartRecording();
        using var reader = new WaveFileReader(wav);
        using var player = new WasapiPlayerBuilder().WithCategory(AudioStreamCategory.Communications).Build();
        player.Init(new Looped(reader));
        player.Play();
        Output.Event(new JsonObject { ["evt"] = "playing", ["pid"] = Environment.ProcessId });
        Thread.Sleep(TimeSpan.FromSeconds(seconds));
        player.Stop();
        mic.StopRecording();
        return 0;
    }

    private sealed class Looped(WaveStream source) : IWaveProvider
    {
        public WaveFormat WaveFormat => source.WaveFormat;

        public int Read(Span<byte> buffer)
        {
            var total = 0;
            while (total < buffer.Length)
            {
                var n = source.Read(buffer[total..]);
                if (n == 0) { source.Position = 0; continue; }
                total += n;
            }
            return total;
        }
    }
}

/// <summary>One line of JSON at a time on standard output: the only way out of the worker.</summary>
internal static class Output
{
    private static readonly object Lock = new();
    private static readonly Stream Out = Console.OpenStandardOutput();

    public static void Event(JsonObject e)
    {
        var bytes = Encoding.UTF8.GetBytes(OneLineJson.Write(e) + "\n");
        lock (Lock)
        {
            Out.Write(bytes);
            Out.Flush();
        }
    }
}

/// <summary>The speech engine's interface (D-49). Whisper is the first; the tests use a stand-in.</summary>
internal interface ISpeechEngine : IDisposable
{
    (string Words, bool Unclear)? Transcribe(float[] samples, string? prompt = null);
    string Runtime { get; }
}

/// <summary>The worker's main loop: commands in, events out.</summary>
internal sealed class Worker : IDisposable
{
    private readonly bool _fake;
    private readonly string? _wav;
    private ISpeechEngine? _engine;
    private string? _prompt;
    private readonly Transcriber _transcriber;
    private readonly Dictionary<string, Source> _sources = [];
    private readonly object _lock = new();
    private readonly CancellationTokenSource _quit = new();
    private Sessions? _sessions;
    private string? _callApp;
    private volatile string _callLabel = "";

    public bool SlowFake { get; init; }
    public string? MeWav { get; init; }
    public bool Paced { get; init; }

    public Worker(bool fake, string? wav)
    {
        _fake = fake;
        _wav = wav;
        _transcriber = new Transcriber(() => _engine, () => _prompt);
    }

    public async Task RunAsync()
    {
        _transcriber.Start();
        if (_wav is null)
        {
            _sessions = new Sessions();
            _sessions.Start(_quit.Token);
        }
        var stdin = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
        while (!_quit.IsCancellationRequested)
        {
            var line = await stdin.ReadLineAsync().ConfigureAwait(false);
            if (line is null) break; // the host went away: so do we
            if (string.IsNullOrWhiteSpace(line)) continue;
            JsonObject? cmd;
            try { cmd = JsonNode.Parse(line) as JsonObject; } catch (Exception) { continue; }
            if (cmd is null) continue;
            switch (cmd["cmd"]?.GetValue<string>())
            {
                case "load": Load(cmd); break;
                case "sources": SetSources(cmd); break;
                case "prompt": _prompt = cmd["prompt"]?.GetValue<string>(); break;
                case "drop": Drop(); break;
                case "quit": _quit.Cancel(); break;
            }
        }
        Drop();
    }

    private void Load(JsonObject cmd)
    {
        try
        {
            _engine?.Dispose();
            _prompt = cmd["prompt"]?.GetValue<string>();
            if (cmd["maxWaitingSeconds"]?.GetValue<int>() is int max and > 0) _transcriber.MaxWaitingSeconds = max;
            _engine = _fake ? new FakeEngine(SlowFake ? 1500 : 0) : new WhisperEngine(cmd["model"]!.GetValue<string>(), cmd["language"]?.GetValue<string>() ?? "auto", _prompt);
            Output.Event(new JsonObject { ["evt"] = "ready", ["runtime"] = _engine.Runtime });
            if (_wav is not null) _ = Task.Run(() => { if (Paced) FeedPaced(_wav, MeWav); else FeedWav(_wav); });
        }
        catch (Exception ex)
        {
            Output.Event(new JsonObject { ["evt"] = "error", ["message"] = "the speech model would not load: " + ex.Message });
        }
    }

    /// <summary>The test mode: a sound file stands in for an app that plays it.</summary>
    private void FeedWav(string file)
    {
        var samples = Wav.Read16kMono(file);
        var seg = new Segmenter(TranscriptLine.Them, "test-player", _transcriber);
        const int chunk = Program.Rate / 10;
        var start = DateTime.Now;
        for (var i = 0; i < samples.Length && !_quit.IsCancellationRequested; i += chunk)
        {
            var n = Math.Min(chunk, samples.Length - i);
            seg.Feed(samples.AsSpan(i, n), start.AddSeconds(i / (double)Program.Rate));
        }
        seg.Flush(start.AddSeconds(samples.Length / (double)Program.Rate));
    }

    /// <summary>
    /// C-13's test mode: two files stand in for a call — the other side as an app's sound (<c>them</c>),
    /// the owner as the microphone (<c>me</c>) — fed in 100 ms pieces at the pace of real sound and
    /// stamped with the real time, as the sources do. It says when it starts and when it has fed it all.
    /// </summary>
    private void FeedPaced(string themFile, string? meFile)
    {
        var them = Wav.Read16kMono(themFile);
        var me = meFile is null ? [] : Wav.Read16kMono(meFile);
        var segThem = new Segmenter(TranscriptLine.Them, "test-player", _transcriber);
        var segMe = new Segmenter(TranscriptLine.Me, "", _transcriber);
        const int chunk = Program.Rate / 10;
        var length = Math.Max(them.Length, me.Length);
        Output.Event(new JsonObject { ["evt"] = "feeding", ["at"] = LogLine.Stamp(DateTime.Now), ["seconds"] = Math.Round(length / (double)Program.Rate, 1) });
        var clock = Stopwatch.StartNew();
        for (var i = 0; i < length && !_quit.IsCancellationRequested; i += chunk)
        {
            var wait = TimeSpan.FromSeconds((i + chunk) / (double)Program.Rate) - clock.Elapsed;
            if (wait > TimeSpan.Zero) Thread.Sleep(wait);
            var now = DateTime.Now;
            if (i < them.Length) segThem.Feed(them.AsSpan(i, Math.Min(chunk, them.Length - i)), now);
            if (i < me.Length) segMe.Feed(me.AsSpan(i, Math.Min(chunk, me.Length - i)), now);
        }
        var end = DateTime.Now;
        segThem.Flush(end);
        segMe.Flush(end);
        Output.Event(new JsonObject { ["evt"] = "fed", ["at"] = LogLine.Stamp(end) });
    }

    /// <summary>Hear exactly what the host says (it decided, by its rules): the microphone and these apps.</summary>
    private void SetSources(JsonObject cmd)
    {
        if (_wav is not null) return;
        var wanted = new Dictionary<string, (string Who, string App, int Pid)>();
        if (cmd["mic"]?.GetValue<bool>() == true) wanted["mic"] = (TranscriptLine.Me, "", 0);
        if (cmd["apps"] is JsonArray apps)
            foreach (var a in apps.OfType<JsonObject>())
            {
                var pid = a["pid"]?.GetValue<int>() ?? 0;
                if (pid > 0) wanted["pid:" + pid] = (TranscriptLine.Them, a["app"]?.GetValue<string>() ?? "", pid);
            }
        lock (_lock)
        {
            if (wanted.Keys.Any(k => k.StartsWith("pid:", StringComparison.Ordinal)) && _sources.ContainsKey("mixed")) wanted["mixed"] = (TranscriptLine.Them, TranscriptLine.Mixed, -1);
            foreach (var key in _sources.Keys.Where(k => k != "call" && !wanted.ContainsKey(k)).ToList())
            {
                _sources[key].Dispose();
                _sources.Remove(key);
            }
            foreach (var (key, w) in wanted)
            {
                if (_sources.ContainsKey(key) || w.Pid < 0) continue;
                try
                {
                    var s = w.Pid == 0 ? Source.Microphone(_transcriber, () => _sessions?.MicApp ?? "") : Source.App(w.Pid, w.App, _transcriber);
                    _sources[key] = s;
                }
                catch (Exception ex)
                {
                    Output.Event(new JsonObject { ["evt"] = "error", ["message"] = $"cannot hear {(w.Pid == 0 ? "the microphone" : w.App)} on its own: {ex.GetType().Name}: {ex.Message}" });
                    // An app that cannot be heard on its own is heard with the rest of the PC's sound, as "mixed" (E52).
                    if (w.Pid != 0 && !_sources.ContainsKey("mixed"))
                    {
                        try { _sources["mixed"] = Source.WholePc(_transcriber); }
                        catch (Exception) { }
                    }
                }
            }
            Call(cmd["call"] as JsonObject);
        }
    }

    /// <summary>
    /// A call (D-143): its other side, through the whole sound of the device the call plays on. A new
    /// label (another app started or stopped playing) is taken at once, without opening again.
    /// </summary>
    private void Call(JsonObject? call)
    {
        var app = call?["app"]?.GetValue<string>();
        if (app is null)
        {
            if (_sources.Remove("call", out var old)) old.Dispose();
            _callApp = null;
            return;
        }
        _callLabel = call!["label"]?.GetValue<string>() ?? app;
        if (_sources.ContainsKey("call") && string.Equals(_callApp, app, StringComparison.OrdinalIgnoreCase)) return;
        if (_sources.Remove("call", out var other)) other.Dispose();
        try
        {
            _sources["call"] = Source.Call(app, () => _callLabel, _transcriber);
            _callApp = app;
        }
        catch (Exception ex)
        {
            Output.Event(new JsonObject { ["evt"] = "error", ["message"] = $"cannot hear the call in {app}: {ex.GetType().Name}: {ex.Message}" });
        }
    }

    /// <summary>Stopped (INV-2): stop hearing and drop every bit of waiting sound at once.</summary>
    private void Drop()
    {
        lock (_lock)
        {
            foreach (var s in _sources.Values) s.Dispose();
            _sources.Clear();
        }
        _transcriber.DropAll();
    }

    public void Dispose()
    {
        _quit.Cancel();
        Drop();
        _transcriber.Dispose();
        _engine?.Dispose();
        _sessions?.Dispose();
    }
}

/// <summary>One stream of sound: the microphone (<c>me</c>) or one app's sound (<c>them</c>), at 16 kHz mono.</summary>
internal sealed class Source : IDisposable
{
    private readonly Func<WasapiRecorder> _build;
    private readonly Segmenter _segmenter;
    private readonly string _who;
    private WasapiRecorder? _recorder;
    private WaveFormat _format = new(Program.Rate, 16, 1);
    private volatile bool _disposed;
    private DateTime? _lostAt;
    private readonly object _lock = new();

    private Source(Func<WasapiRecorder> build, Segmenter segmenter, string who)
    {
        _build = build;
        _segmenter = segmenter;
        _who = who;
        Open();
    }

    private void Open()
    {
        var rec = _build();
        lock (_lock)
        {
            if (_disposed) { rec.Dispose(); return; }
            _recorder = rec;
            _format = rec.WaveFormat;
            rec.DataAvailable += OnData;
            rec.RecordingStopped += OnStopped;
            rec.StartRecording();
        }
        if (_lostAt is { } lost)
        {
            // Back after a device change (E50): tell the host how long the gap was.
            var seconds = (int)Math.Round((DateTime.Now - lost).TotalSeconds);
            _lostAt = null;
            Output.Event(new JsonObject { ["evt"] = "gap", ["who"] = _who, ["seconds"] = seconds, ["at"] = LogLine.Stamp(lost) });
        }
    }

    /// <summary>The device went away (unplugged, or a Bluetooth headset switching to its call mode): open again shortly.</summary>
    private void OnStopped(object? sender, StoppedEventArgs e)
    {
        if (_disposed) return;
        _lostAt ??= DateTime.Now;
        lock (_lock)
        {
            if (_recorder is { } r)
            {
                r.DataAvailable -= OnData;
                r.RecordingStopped -= OnStopped;
                try { r.Dispose(); } catch (Exception) { }
                _recorder = null;
            }
        }
        _ = Task.Run(async () =>
        {
            for (var attempt = 0; attempt < 30 && !_disposed; attempt++)
            {
                await Task.Delay(1000).ConfigureAwait(false);
                try { Open(); return; }
                catch (Exception) { /* the new device is not ready yet */ }
            }
        });
    }

    /// <summary>
    /// The microphone, following Windows' default device (E50). That routing is opened asynchronously:
    /// <c>Build()</c> refuses it with an InvalidOperationException, so it must be <c>BuildAsync()</c> (D-144).
    /// </summary>
    public static Source Microphone(Transcriber t, Func<string> appUsingMic) => new(() => new WasapiRecorderBuilder()
            .WithDefaultDeviceStreamRouting() // follows a headset plugged in or out (E50)
            .WithFormat(new WaveFormat(Program.Rate, 16, 1))
            .BuildAsync().GetAwaiter().GetResult(),
        new Segmenter(TranscriptLine.Me, appUsingMic, t), TranscriptLine.Me);

    /// <summary>
    /// A call's other side (D-143): everything the device the call plays on is playing. An app's own
    /// stream (<see cref="App"/>) is silent for a call, because Windows leaves "communications" streams
    /// out of hearing app by app; the whole device's sound has them.
    /// </summary>
    public static Source Call(string callApp, Func<string> label, Transcriber t) => new(() =>
        {
            using var devices = new MMDeviceEnumerator();
            var render = Sessions.DeviceOf(devices, callApp) ?? devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Communications);
            return new WasapiRecorderBuilder().WithDevice(render).WithLoopbackCapture().WithFormat(new WaveFormat(Program.Rate, 16, 1)).Build();
        },
        new Segmenter(TranscriptLine.Them, label, t), TranscriptLine.Them);

    public static Source App(int pid, string app, Transcriber t) => new(() => new WasapiRecorderBuilder()
            .WithProcessLoopback((uint)pid, ProcessLoopbackMode.IncludeTargetProcessTree)
            .WithFormat(new WaveFormat(Program.Rate, 16, 1))
            .BuildAsync().GetAwaiter().GetResult(),
        new Segmenter(TranscriptLine.Them, app, t), TranscriptLine.Them);

    /// <summary>All the PC's sound at once, when an app cannot be heard on its own: its lines say "mixed" (E52).</summary>
    public static Source WholePc(Transcriber t) => new(() =>
        {
            using var devices = new MMDeviceEnumerator();
            var render = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            return new WasapiRecorderBuilder().WithDevice(render).WithLoopbackCapture().WithFormat(new WaveFormat(Program.Rate, 16, 1)).Build();
        },
        new Segmenter(TranscriptLine.Them, TranscriptLine.Mixed, t), TranscriptLine.Them);

    private void OnData(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags, long devicePosition, long qpc)
    {
        var samples = Pcm.ToFloat(buffer, _format);
        _segmenter.Feed(samples, DateTime.Now);
    }

    public void Dispose()
    {
        _disposed = true;
        lock (_lock)
        {
            if (_recorder is { } r)
            {
                r.RecordingStopped -= OnStopped;
                try { r.StopRecording(); } catch (Exception) { }
                r.DataAvailable -= OnData;
                r.Dispose();
                _recorder = null;
            }
        }
        _segmenter.Drop();
    }
}

internal static class Pcm
{
    /// <summary>Turns captured bytes into mono floats at the capture's own rate (16 kHz, as asked for).</summary>
    public static float[] ToFloat(ReadOnlySpan<byte> buffer, WaveFormat f)
    {
        var channels = Math.Max(1, f.Channels);
        if (f.Encoding == WaveFormatEncoding.IeeeFloat || f.BitsPerSample == 32)
        {
            var all = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(buffer);
            var mono = new float[all.Length / channels];
            for (var i = 0; i < mono.Length; i++)
            {
                float sum = 0;
                for (var c = 0; c < channels; c++) sum += all[i * channels + c];
                mono[i] = sum / channels;
            }
            return mono;
        }
        var s16 = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(buffer);
        var m = new float[s16.Length / channels];
        for (var i = 0; i < m.Length; i++)
        {
            float sum = 0;
            for (var c = 0; c < channels; c++) sum += s16[i * channels + c] / 32768f;
            m[i] = sum / channels;
        }
        return m;
    }
}

/// <summary>
/// Finds the stretches of speech in one stream (an energy detector with hysteresis): a stretch ends
/// after 0.6 s of quiet, or at 25 s. Silence costs almost nothing: only stretches reach the engine.
/// </summary>
internal sealed class Segmenter
{
    private const int Frame = Program.Rate / 50; // 20 ms
    private readonly string _who;
    private readonly Func<string> _app;
    private readonly Transcriber _out;
    private readonly List<float> _speech = new(Program.Rate * 30);
    private readonly Queue<float[]> _preroll = new();
    private float _noise = 0.003f;
    private int _quietFrames;
    private bool _inSpeech;
    private DateTime _start;
    private DateTime _lastActivity = DateTime.MinValue;
    private readonly List<float> _pending = new(Frame * 2);
    private readonly object _lock = new();

    public Segmenter(string who, string app, Transcriber output) : this(who, () => app, output) { }

    public Segmenter(string who, Func<string> app, Transcriber output)
    {
        _who = who;
        _app = app;
        _out = output;
    }

    public void Feed(ReadOnlySpan<float> samples, DateTime now)
    {
        lock (_lock)
        {
            foreach (var s in samples) _pending.Add(s);
            var frames = _pending.Count / Frame;
            for (var f = 0; f < frames; f++)
            {
                var frame = _pending.GetRange(f * Frame, Frame).ToArray();
                Frame1(frame, now.AddMilliseconds(-(frames - f - 1) * 20.0));
            }
            _pending.RemoveRange(0, frames * Frame);
        }
    }

    private void Frame1(float[] frame, DateTime at)
    {
        double sum = 0;
        foreach (var s in frame) sum += s * s;
        var rms = (float)Math.Sqrt(sum / frame.Length);
        var loud = rms > Math.Max(0.006f, _noise * 3.2f);
        if (!loud) _noise = _noise * 0.995f + rms * 0.005f;
        if (_inSpeech)
        {
            _speech.AddRange(frame);
            _quietFrames = loud ? 0 : _quietFrames + 1;
            if (_quietFrames >= 30 || _speech.Count >= Program.Rate * 25) Close(at);
            else if (loud && (at - _lastActivity).TotalSeconds >= 1)
            {
                _lastActivity = at;
                Output.Event(new JsonObject { ["evt"] = "speech", ["who"] = _who, ["app"] = _app() });
            }
            return;
        }
        _preroll.Enqueue(frame);
        while (_preroll.Count > 10) _preroll.Dequeue();
        if (!loud) return;
        _inSpeech = true;
        _quietFrames = 0;
        _start = at.AddMilliseconds(-_preroll.Count * 20.0);
        foreach (var p in _preroll) _speech.AddRange(p);
        _preroll.Clear();
        _lastActivity = at;
        Output.Event(new JsonObject { ["evt"] = "speech", ["who"] = _who, ["app"] = _app() });
    }

    private void Close(DateTime at)
    {
        _inSpeech = false;
        var samples = _speech.ToArray();
        _speech.Clear();
        _quietFrames = 0;
        if (samples.Length < Program.Rate * 0.4) return; // under 0.4 s: a click, not speech
        _out.Enqueue(new Stretch(_who, _app(), _start, at, samples));
    }

    public void Flush(DateTime at)
    {
        lock (_lock) if (_inSpeech) Close(at);
    }

    public void Drop()
    {
        lock (_lock)
        {
            _speech.Clear();
            _pending.Clear();
            _preroll.Clear();
            _inSpeech = false;
        }
    }
}

/// <summary>One stretch of speech waiting to become words. Memory only (INV-19).</summary>
internal sealed record Stretch(string Who, string App, DateTime At, DateTime Until, float[] Samples)
{
    public double Seconds => Samples.Length / (double)Program.Rate;
}

/// <summary>One thread turns stretches into words, oldest first, and hands each line to the host.</summary>
internal sealed class Transcriber : IDisposable
{
    private readonly Func<ISpeechEngine?> _engine;
    private readonly Func<string?> _prompt;
    private readonly LinkedList<Stretch> _queue = new();
    private readonly object _lock = new();
    private readonly SemaphoreSlim _ready = new(0);
    private readonly Thread _thread;
    private volatile bool _quit;
    private int _generation;

    public Transcriber(Func<ISpeechEngine?> engine, Func<string?> prompt)
    {
        _engine = engine;
        _prompt = prompt;
        _thread = new Thread(Loop) { IsBackground = true, Name = "transcriber", Priority = ThreadPriority.Normal };
    }

    public void Start() => _thread.Start();

    /// <summary>How much speech waits, in seconds (the keeping-up limit is the host's rule, BL-3.2).</summary>
    public double Waiting { get { lock (_lock) return _queue.Sum(s => s.Seconds); } }

    /// <summary>How much speech may wait (the host's rule, R-34: 5 minutes).</summary>
    public int MaxWaitingSeconds { get; set; } = KeepUpRule.MaxWaitingSeconds;

    public void Enqueue(Stretch s)
    {
        lock (_lock) _queue.AddLast(s);
        // Beyond the limit, the oldest waiting speech is dropped, and the host is told how much (E48).
        var oldest = s.At;
        lock (_lock) if (_queue.First is { } first) oldest = first.Value.At;
        var dropped = DropOldest(MaxWaitingSeconds);
        if (dropped > 0) Output.Event(new JsonObject { ["evt"] = "missed", ["seconds"] = (int)Math.Ceiling(dropped), ["at"] = LogLine.Stamp(oldest) });
        _ready.Release();
    }

    /// <summary>Drops the oldest waiting speech until no more than <paramref name="maxSeconds"/> waits; returns what was dropped.</summary>
    public double DropOldest(double maxSeconds)
    {
        double dropped = 0;
        lock (_lock)
        {
            while (_queue.Count > 0 && _queue.Sum(s => s.Seconds) > maxSeconds)
            {
                dropped += _queue.First!.Value.Seconds;
                _queue.RemoveFirst();
            }
        }
        return dropped;
    }

    public void DropAll()
    {
        lock (_lock)
        {
            _queue.Clear();
            _generation++;
        }
    }

    private void Loop()
    {
        while (!_quit)
        {
            _ready.Wait(500);
            while (true)
            {
                Stretch s;
                int gen;
                lock (_lock)
                {
                    if (_queue.Count == 0) break;
                    s = _queue.First!.Value;
                    _queue.RemoveFirst();
                    gen = _generation;
                }
                var engine = _engine();
                if (engine is null) continue;
                Output.Event(new JsonObject { ["evt"] = "speech", ["who"] = s.Who, ["app"] = s.App });
                (string Words, bool Unclear)? r;
                try { r = engine.Transcribe(s.Samples, _prompt()); }
                catch (Exception ex)
                {
                    Output.Event(new JsonObject { ["evt"] = "error", ["message"] = "transcribing failed: " + ex.Message });
                    continue;
                }
                // Stopped while this stretch was being turned into words: it is dropped too.
                lock (_lock) if (gen != _generation) continue;
                if (r is not { } words || words.Words.Length == 0) continue;
                var line = new TranscriptLine(s.At, s.Until, s.Who, s.App, words.Words, words.Unclear);
                var o = JsonNode.Parse(line.ToJson())!.AsObject();
                o["evt"] = "line";
                Output.Event(o);
            }
        }
    }

    public void Dispose()
    {
        _quit = true;
        _ready.Release();
    }
}

/// <summary>Which apps play sound and which use the microphone (for the host's rules), every second.</summary>
internal sealed class Sessions : IDisposable
{
    private readonly MMDeviceEnumerator _devices = new();
    private string _last = "";
    private Timer? _timer;
    private readonly int _me = Environment.ProcessId;
    private readonly int _host = ParentId();

    public string MicApp { get; private set; } = "";

    public void Start(CancellationToken ct) => _timer = new Timer(_ => Tick(), null, 0, 1000);

    private void Tick()
    {
        try
        {
            var playing = Active(DataFlow.Render);
            var mic = Active(DataFlow.Capture);
            bool micPresent;
            try { micPresent = _devices.HasDefaultAudioEndpoint(DataFlow.Capture, Role.Communications); }
            catch (Exception) { micPresent = false; }
            MicApp = mic.FirstOrDefault()?.App ?? "";
            var o = new JsonObject
            {
                ["evt"] = "sessions",
                ["playing"] = new JsonArray(playing.Select(a => (JsonNode)new JsonObject { ["pid"] = a.Pid, ["app"] = a.App }).ToArray()),
                ["mic"] = new JsonArray(mic.Select(a => (JsonNode)new JsonObject { ["pid"] = a.Pid, ["app"] = a.App }).ToArray()),
                ["micPresent"] = micPresent,
            };
            var text = o.ToJsonString();
            if (text == _last) return;
            _last = text;
            Output.Event(o);
        }
        catch (Exception) { /* a device changing as we read it: the next tick will do */ }
    }

    private List<AudioApp> Active(DataFlow flow)
    {
        var list = new List<AudioApp>();
        foreach (var device in _devices.EnumerateAudioEndPoints(flow, DeviceState.Active))
        {
            try
            {
                var sessions = device.AudioSessionManager.Sessions;
                for (var i = 0; i < sessions.Count; i++)
                {
                    var s = sessions[i];
                    if (s.IsSystemSoundsSession || s.State != NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive) continue;
                    var pid = (int)s.GetProcessID;
                    if (pid == 0 || pid == _me || pid == _host) continue;
                    list.Add(new AudioApp(pid, AppName(pid)));
                }
            }
            catch (Exception) { }
            finally { device.Dispose(); }
        }
        return list.DistinctBy(a => a.Pid).ToList();
    }

    /// <summary>The sound device an app plays on now (a call's headset may not be the default), or null.</summary>
    public static MMDevice? DeviceOf(MMDeviceEnumerator devices, string app)
    {
        foreach (var device in devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            var found = false;
            try
            {
                var sessions = device.AudioSessionManager.Sessions;
                for (var i = 0; i < sessions.Count && !found; i++)
                {
                    var s = sessions[i];
                    found = !s.IsSystemSoundsSession
                        && s.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive
                        && string.Equals(AppName((int)s.GetProcessID), app, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception) { }
            if (found) return device;
            device.Dispose();
        }
        return null;
    }

    private static string AppName(int pid)
    {
        try { return Process.GetProcessById(pid).ProcessName.ToLowerInvariant(); }
        catch (Exception) { return "unknown"; }
    }

    private static int ParentId()
    {
        try
        {
            using var p = Process.GetCurrentProcess();
            return 0;
        }
        catch (Exception) { return 0; }
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _devices.Dispose();
    }
}

/// <summary>Reading a sound file into 16 kHz mono floats (tests and the speed test only; never written).</summary>
internal static class Wav
{
    public static float[] Read16kMono(string file)
    {
        using var wave = new WaveFileReader(file);
        var reader = wave.ToSampleProvider();
        var samples = new List<float>();
        var buf = new float[reader.WaveFormat.SampleRate * reader.WaveFormat.Channels];
        int n;
        while ((n = reader.Read(buf.AsSpan())) > 0)
            for (var i = 0; i < n; i += reader.WaveFormat.Channels)
            {
                float sum = 0;
                for (var c = 0; c < reader.WaveFormat.Channels; c++) sum += buf[i + c];
                samples.Add(sum / reader.WaveFormat.Channels);
            }
        var rate = reader.WaveFormat.SampleRate;
        if (rate == Program.Rate) return samples.ToArray();
        // Linear resampling to 16 kHz.
        var outLen = (int)((long)samples.Count * Program.Rate / rate);
        var output = new float[outLen];
        for (var i = 0; i < outLen; i++)
        {
            var pos = i * (double)rate / Program.Rate;
            var j = (int)pos;
            var frac = (float)(pos - j);
            var a = samples[Math.Min(j, samples.Count - 1)];
            var b = samples[Math.Min(j + 1, samples.Count - 1)];
            output[i] = a + (b - a) * frac;
        }
        return output;
    }
}
