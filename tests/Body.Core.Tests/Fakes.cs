using System.Collections.Concurrent;
using Body.Core;

namespace Body.Tests;

/// <summary>Stand-ins for the Windows edges (03 §12): no real screen, no real input, no real sound.</summary>
public sealed class FakeClock : IClock
{
    private static readonly DateTime Epoch = new(2026, 11, 21, 0, 0, 0);
    public DateTime Now { get; set; } = new(2026, 11, 21, 9, 30, 0);
    public long Ms => (long)(Now - Epoch).TotalMilliseconds;
    public long Slept { get; private set; }
    public void Advance(TimeSpan t) => Now += t;
    public void Sleep(int ms) { if (ms > 0) { Now = Now.AddMilliseconds(ms); Slept += ms; } }
}

public sealed class FakeDesktop : IDesktop
{
    /// <summary>The owner's PC shape (B-3): 2560×1440 at 150% (main) and 1920×1080 at 100% to its right.</summary>
    public ScreenLayout Layout { get; set; } = ScreenLayout.Numbered(
    [
        (new RectI(0, 0, 2560, 1440), 150, true, @"\\.\DISPLAY1"),
        (new RectI(2560, 0, 1920, 1080), 100, false, @"\\.\DISPLAY2"),
    ]);

    public List<WindowInfo> Windows { get; } =
    [
        new(1001, "notepad", "Untitled - Notepad", new RectI(400, 200, 1600, 900)),
        new(1002, "explorer", "Downloads", new RectI(3600, 100, 1200, 800)),
    ];

    public long? ForegroundId { get; set; } = 1001;
    public PointI PointerAt { get; set; } = new(1000, 500);
    public bool Locked { get; set; }
    public bool NextSnapBlank { get; set; }
    public List<(RectI Region, SizeI Size, string File)> Snaps { get; } = [];

    public PointI? CaretAt { get; set; }
    public List<(RectI Region, string File)> Peeks { get; } = [];

    public ScreenLayout ReadScreens() => Layout;
    public PointI? Caret() => CaretAt;
    public void Peek(RectI region, string file, int maxWaitMs)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, [0x89, 0x50, 0x4E, 0x47]);
        Peeks.Add((region, file));
    }
    public WindowInfo? Foreground() => Windows.FirstOrDefault(w => w.Id == ForegroundId);
    public IReadOnlyList<WindowInfo> VisibleWindows() => Windows.ToList();
    public RectI? WindowRect(long id) => Windows.FirstOrDefault(w => w.Id == id)?.Rect;
    public PointI Pointer() => PointerAt;
    public bool InputDesktopIsOurs() => !Locked;

    public SnapResult Snap(RectI region, SizeI size, (int X, int Y)? pointerInPicture, string file, long? window)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, [0x89, 0x50, 0x4E, 0x47]);
        Snaps.Add((region, size, file));
        var blank = NextSnapBlank;
        NextSnapBlank = false;
        return new SnapResult(blank);
    }

    public void MoveWindow(long id, RectI to)
    {
        var i = Windows.FindIndex(w => w.Id == id);
        Windows[i] = Windows[i] with { Rect = to };
    }
}

/// <summary>The hands, recorded: every event, with the pointer moved as Windows would move it.</summary>
public sealed class FakeHands(FakeDesktop desktop, Signals signals) : IHands
{
    public List<string> Events { get; } = [];
    public List<PointI> Moves { get; } = [];
    public HashSet<int> KeysDown { get; } = [];
    public HashSet<MouseButton> ButtonsDown { get; } = [];
    public int Releases { get; private set; }
    public bool Hear { get; set; } = true;
    public bool RingShown { get; private set; }
    public int RingShows { get; private set; }
    /// <summary>Called after each event with the count so far: lets a test press Esc mid-move.</summary>
    public Action<int>? AfterEvent { get; set; }
    public Func<char, (int Vk, Mods Mods)?> Layout { get; set; } = c =>
        c is >= 'a' and <= 'z' ? (char.ToUpperInvariant(c), Mods.None)
        : c is >= 'A' and <= 'Z' ? (c, Mods.Shift)
        : c == ' ' ? (0x20, Mods.None)
        : c is >= '0' and <= '9' ? (c, Mods.None)
        : null;

    private void Heard(int seq, string what)
    {
        Events.Add(what);
        if (Hear && seq != 0) signals.HeardSeq = seq;
        AfterEvent?.Invoke(Events.Count);
    }

    public void MoveTo(PointI p, int seq) { Moves.Add(p); desktop.PointerAt = p; Heard(seq, $"move {p}"); }
    public void Button(MouseButton b, bool down, int seq) { if (down) ButtonsDown.Add(b); else ButtonsDown.Remove(b); Heard(seq, $"{b} {(down ? "down" : "up")}"); }
    public void Wheel(int delta, bool horizontal, int seq) => Heard(seq, $"wheel {(horizontal ? "h" : "v")} {delta}");
    public void Key(int vk, bool down, int seq) { if (down) KeysDown.Add(vk); else KeysDown.Remove(vk); Heard(seq, $"key {vk:X2} {(down ? "down" : "up")}"); }
    public void Unicode(char c, bool down, int seq) => Heard(seq, $"char {c} {(down ? "down" : "up")}");
    public void ReleaseAll() { KeysDown.Clear(); ButtonsDown.Clear(); Releases++; }
    public void Ring(bool show, PointI at) { if (show && !RingShown) RingShows++; RingShown = show; }
    public (int Vk, Mods Mods)? KeyFor(char c) => Layout(c);
}

public sealed class FakeListener : IListenerControl
{
    public bool ProbeAnswer { get; set; } = true;
    public bool RestoreAnswer { get; set; } = true;
    public int Probes { get; private set; }
    public int Restores { get; private set; }
    public bool Probe() { Probes++; return ProbeAnswer; }
    public bool Restore() { Restores++; return RestoreAnswer; }
}

public sealed class FakeUi : IOwnerUi
{
    public ConcurrentQueue<LightView> Lights { get; } = new();
    public ConcurrentQueue<string> Notices { get; } = new();
    public ConcurrentQueue<QuestionView> Questions { get; } = new();
    public LightView? Last => Lights.LastOrDefault();
    public QuestionView? Showing { get; private set; }

    public void ShowLight(LightView view) => Lights.Enqueue(view);
    public void Notice(string text, bool persistent = false) => Notices.Enqueue(text);
    public void ClearNotice() { }
    public void ShowQuestion(QuestionView question) { Questions.Enqueue(question); Showing = question; }
    public void HideQuestion() => Showing = null;
}

/// <summary>The recordings, in memory.</summary>
public sealed class FakeRecordings : IRecordings
{
    public List<LogLine> Lines { get; } = [];
    public List<(DateTime At, string File)> PictureList { get; } = [];
    public List<RecordingFile> FileList { get; } = [];
    public List<(DateTime From, DateTime To)> Forgotten { get; } = [];
    public List<RecordingFile> Deleted { get; } = [];

    public void Append(LogLine line) { lock (Lines) Lines.Add(line); }
    public IReadOnlyList<DateTime> Days() { lock (Lines) return Lines.Select(l => l.At.Date).Distinct().OrderBy(d => d).ToList(); }
    public IReadOnlyList<LogLine> Read(DateTime from, DateTime to) { lock (Lines) return Lines.Where(l => l.At >= from && l.At <= to).OrderBy(l => l.At).ToList(); }
    public IReadOnlyList<(DateTime At, string File)> Pictures(DateTime from, DateTime to) => PictureList.Where(p => p.At >= from && p.At <= to).ToList();
    public (int Lines, int Pictures) Forget(DateTime from, DateTime to)
    {
        Forgotten.Add((from, to));
        lock (Lines)
        {
            var n = Lines.RemoveAll(l => l.At >= from && l.At <= to);
            var p = PictureList.RemoveAll(x => x.At >= from && x.At <= to);
            return (n, p);
        }
    }
    public IReadOnlyList<RecordingFile> Files() => FileList.ToList();
    public void Delete(RecordingFile file) { FileList.Remove(file); Deleted.Add(file); }
    public List<TranscriptLine> Transcript { get; } = [];
    public void AppendTranscript(TranscriptLine line) { lock (Transcript) Transcript.Add(line); }
    public IReadOnlyList<TranscriptLine> ReadTranscript(DateTime from, DateTime to) { lock (Transcript) return Transcript.Where(l => l.At >= from && l.At <= to).OrderBy(l => l.At).ToList(); }
    public int ForgetTranscript(DateTime from, DateTime to) { lock (Transcript) return Transcript.RemoveAll(l => l.At >= from && l.At <= to); }
    public SizeI PictureSizeOf { get; set; } = new(1920, 1080);
    public List<(string From, string To, SizeI Size)> Shrunk { get; } = [];
    public SizeI PictureSize(string file) => PictureSizeOf;
    public void CopyShrunk(string from, string to, SizeI size)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.WriteAllBytes(to, [0x89, 0x50]);
        Shrunk.Add((from, to, size));
    }
}

/// <summary>The ears worker, as the host reaches it: the commands it was sent.</summary>
public sealed class FakeEars : IEars
{
    public List<System.Text.Json.Nodes.JsonObject> Sent { get; } = [];
    public System.Text.Json.Nodes.JsonObject? LastSources => Sent.LastOrDefault(c => c["cmd"]?.ToString() == "sources");
    public void Send(System.Text.Json.Nodes.JsonObject command) { lock (Sent) Sent.Add(command); }
}

/// <summary>The text reader, reading what the test says is on the screen.</summary>
public sealed class FakeReader : ITextReader
{
    public List<TextLine> Lines { get; } = [];
    public int Reads { get; private set; }

    /// <summary>A line of words laid out left to right from (x, y), each 10 px a letter plus a space.</summary>
    public void Add(int x, int y, string text)
    {
        var words = new List<TextWord>();
        foreach (var w in text.Split(' '))
        {
            words.Add(new TextWord(w, new RectI(x, y, w.Length * 10, 16)));
            x += w.Length * 10 + 8;
        }
        Lines.Add(new TextLine(text, words));
    }

    public IReadOnlyList<TextLine> Read(RectI region) { Reads++; return Lines.Where(l => l.Words.Any(w => region.Contains(w.Rect.Center))).ToList(); }
}

public sealed class MemoryStore : IStore
{
    public HostState State { get; set; } = new();
    public PublicState? Public { get; private set; }
    public string Settings { get; set; } = "";
    public List<string> Runs { get; } = [];
    public int Saves { get; private set; }

    public HostState LoadState() => System.Text.Json.JsonSerializer.Deserialize<HostState>(System.Text.Json.JsonSerializer.Serialize(State))!;
    public void SaveState(HostState state)
    {
        State = System.Text.Json.JsonSerializer.Deserialize<HostState>(System.Text.Json.JsonSerializer.Serialize(state))!;
        Saves++;
    }
    public void WritePublic(PublicState state) => Public = state;
    public PublicState? ReadPublic() => Public;
    public string ReadSettingsText() => Settings;
    public void WriteSettingsText(string json) => Settings = json;
    public void AppendRun(string jsonLine) { lock (Runs) Runs.Add(jsonLine); }
    public IReadOnlyList<string> ReadRuns() { lock (Runs) return Runs.ToList(); }
}

public sealed class TempWork : IWorkFolder, IDisposable
{
    public TempWork()
    {
        Root = Path.Combine(Path.GetTempPath(), "eyesnhands-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }
    public string RunDir(string runId) { var d = Path.Combine(Root, "runs", runId); Directory.CreateDirectory(d); return d; }
    public void DeleteRunDir(string runId) { var d = Path.Combine(Root, "runs", runId); if (Directory.Exists(d)) Directory.Delete(d, true); }
    public void Dispose() { try { Directory.Delete(Root, true); } catch (IOException) { } }
}

public sealed class ListLog : IBodyLog
{
    public ConcurrentQueue<string> Lines { get; } = new();
    public void Info(string line) => Lines.Enqueue("info " + line);
    public void Error(string line) => Lines.Enqueue("ERROR " + line);
}

/// <summary>An engine on stand-ins, ready to take argv as the command would send it.</summary>
public sealed class Rig : IDisposable
{
    public FakeClock Clock { get; } = new();
    public FakeDesktop Desktop { get; } = new();
    public Signals Signals { get; } = new();
    public FakeHands Hands { get; }
    public FakeListener Listener { get; } = new();
    public FakeReader Reader { get; } = new();
    public FakeRecordings Recordings { get; } = new();
    public FakeEars Ears { get; } = new();
    public FakeUi Ui { get; } = new();
    public MemoryStore Store { get; } = new();
    public TempWork Work { get; } = new();
    public ListLog Log { get; } = new();
    public BodyEngine Engine { get; private set; } = null!;

    public Rig(Action<Rig>? before = null)
    {
        Hands = new FakeHands(Desktop, Signals);
        before?.Invoke(this);
        Engine = Build();
        Engine.Start();
    }

    public BodyEngine Build() => new(new EngineEdges
    {
        Desktop = Desktop, Ui = Ui, Store = Store, Work = Work, Log = Log, Clock = Clock,
        Hands = Hands, Listener = Listener, Signals = Signals, Reader = Reader, Recordings = Recordings, Ears = Ears,
    }, new BodyPaths(Path.Combine(Work.Root, "notebook"), Work.Root, Path.Combine(Work.Root, "data")), "1.0.0");

    /// <summary>Starts a new engine on the same store, as a host restart does.</summary>
    public void Restart()
    {
        Engine = Build();
        Engine.Start();
    }

    public Answer Do(params string[] argv) => Engine.HandleAsync(argv, new ClientInfo(1, Work.Root)).GetAwaiter().GetResult();

    public Task<Answer> DoAsync(params string[] argv) => Engine.HandleAsync(argv, new ClientInfo(1, Work.Root));

    public string S(Answer a, string key) => a.Json[key]?.ToString() ?? "";

    public void Dispose() => Work.Dispose();
}
