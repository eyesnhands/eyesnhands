using System.Text.Json.Nodes;

namespace Body.Core;

/// <summary>
/// The Windows edges, kept thin and behind the rules so that the tests need no real screen (03 §12).
/// The host implements them; the tests use stand-ins.
/// </summary>
public interface IClock
{
    DateTime Now { get; }
    /// <summary>A steady count of milliseconds, for timing the hands.</summary>
    long Ms { get; }
    void Sleep(int ms);
}

public sealed class SystemClock : IClock
{
    private static readonly System.Diagnostics.Stopwatch Watch = System.Diagnostics.Stopwatch.StartNew();
    public DateTime Now => DateTime.Now;
    public long Ms => Watch.ElapsedMilliseconds;
    public void Sleep(int ms) { if (ms > 0) Thread.Sleep(ms); }
}

/// <summary>
/// The hands' Windows edge: one input event at a time, each tagged with a sequence number so the
/// listener can be checked (D-31). Nothing here decides anything.
/// </summary>
public interface IHands
{
    void MoveTo(PointI p, int seq);
    void Button(MouseButton button, bool down, int seq);
    /// <summary>One notch is 120; positive is up (or right when horizontal).</summary>
    void Wheel(int delta, bool horizontal, int seq);
    void Key(int vk, bool down, int seq);
    void Unicode(char c, bool down, int seq);
    /// <summary>Lets go of every key and button (INV-9).</summary>
    void ReleaseAll();
    /// <summary>The ring around the pointer while the hands move it (U2).</summary>
    void Ring(bool show, PointI at);
    /// <summary>The key and modifiers that type a character on the keyboard layout in use, or null.</summary>
    (int Vk, Mods Mods)? KeyFor(char c);
}

/// <summary>The listener's health (D-31): restore it once when it has stalled; probe it at the start of a run.</summary>
public interface IListenerControl
{
    /// <summary>Sends one harmless tagged event and waits for the listener to hear it.</summary>
    bool Probe();
    /// <summary>Installs the listener again; true when it hears again.</summary>
    bool Restore();
}

/// <summary>Flags the listener sets from inside its hook, read by the hands before every event.</summary>
public sealed class Signals
{
    /// <summary>The kill switch fired: the hands stop before their next event (R-5).</summary>
    public volatile bool StopNow;
    /// <summary>Stopped: the listener drops every sent event, whoever sent it (D-30).</summary>
    public volatile bool Stopped;
    /// <summary>The owner touched the mouse or keyboard during a run (R-8).</summary>
    public volatile bool GiveWayNow;
    /// <summary>The hands are sending right now (the ring, the give-way rule).</summary>
    public volatile bool HandsBusy;
    /// <summary>The last of the hands' own events the listener heard (D-31).</summary>
    public volatile int HeardSeq;
    /// <summary>A run is open: the owner's touch gives way (R-8).</summary>
    public volatile bool RunOpen;
    /// <summary>The run gave way and waits for the owner: Ctrl+Alt+Y and N are answers.</summary>
    public volatile bool RunPaused;
    /// <summary>A question card shows: Ctrl+Alt+Y and N are answers, and touching does not give way.</summary>
    public volatile bool QuestionShowing;
    /// <summary>The setting: how far a real mouse move must go to count as the owner taking over.</summary>
    public volatile int GiveWayPixels = 30;
    /// <summary>The pause key is live (Learn mode, or paused).</summary>
    public volatile bool PauseLive;
    /// <summary>Watching is on: Learn, not paused, no run, not Stopped (02 §11).</summary>
    public volatile bool WatchingOn;
    /// <summary>An away session is on: the owner's touch, even between runs, gives way and asks "Are you back?" (E39).</summary>
    public volatile bool AwayOn;
}

/// <summary>
/// The recordings in the private store (02 §9): the activity log, the pictures and (BL-3.1) the
/// transcripts, by day. Only the watcher and the ears write them; Claude gets them only through
/// <c>study</c> (INV-16).
/// </summary>
public interface IRecordings
{
    void Append(LogLine line);
    IReadOnlyList<DateTime> Days();
    IReadOnlyList<LogLine> Read(DateTime from, DateTime to);
    IReadOnlyList<(DateTime At, string File)> Pictures(DateTime from, DateTime to);
    /// <summary>Deletes everything recorded between two times, for good. Returns lines and pictures removed.</summary>
    (int Lines, int Pictures) Forget(DateTime from, DateTime to);
    IReadOnlyList<RecordingFile> Files();
    void Delete(RecordingFile file);
    /// <summary>The size of a recorded picture.</summary>
    SizeI PictureSize(string file);
    /// <summary>Adds a line to the transcript of its day (02 §9).</summary>
    void AppendTranscript(TranscriptLine line);
    IReadOnlyList<TranscriptLine> ReadTranscript(DateTime from, DateTime to);
    /// <summary>Deletes the transcript lines of a stretch, for good.</summary>
    int ForgetTranscript(DateTime from, DateTime to);
    /// <summary>A recorded picture, shrunk, saved where Claude can view it (a study hand-out).</summary>
    void CopyShrunk(string from, string to, SizeI size);
}

/// <summary>The ears worker, as the host reaches it (D-48): commands go out; its events come back to the engine.</summary>
public interface IEars
{
    void Send(JsonObject command);
}

/// <summary>The text reader (D-29): reads the words in an area of the screen on this PC, with no AI.</summary>
public interface ITextReader
{
    IReadOnlyList<TextLine> Read(RectI region);
}

/// <summary>The eyes' edge: the screens, the windows, the pointer, and taking a picture.</summary>
public interface IDesktop
{
    ScreenLayout ReadScreens();
    WindowInfo? Foreground();
    /// <summary>Visible top-level windows, topmost first, the body's own windows left out.</summary>
    IReadOnlyList<WindowInfo> VisibleWindows();
    /// <summary>The window's rectangle now, or null when it has closed.</summary>
    RectI? WindowRect(long id);
    PointI Pointer();
    /// <summary>Where the text caret of the window in front is, when Windows says.</summary>
    PointI? Caret();
    /// <summary>
    /// Waits until the area stops changing (at most <paramref name="maxWaitMs"/>), then saves it at true size.
    /// </summary>
    void Peek(RectI region, string file, int maxWaitMs);
    /// <summary>
    /// Takes the region, shrinks it to <paramref name="size"/>, draws the pointer at
    /// <paramref name="pointerInPicture"/> when given, and saves a PNG at <paramref name="file"/>.
    /// <paramref name="window"/> is the window a <c>window</c> look shows, for the black-picture fallback.
    /// </summary>
    SnapResult Snap(RectI region, SizeI size, (int X, int Y)? pointerInPicture, string file, long? window);
    /// <summary>False while Windows shows the lock screen or its own admin prompt (E4).</summary>
    bool InputDesktopIsOurs();
}

/// <summary><see cref="Blank"/>: the picture came out black or empty even after a retry (C-12).</summary>
public sealed record SnapResult(bool Blank);

/// <summary>What the owner sees: the status light and the notices (U1, U7).</summary>
public interface IOwnerUi
{
    void ShowLight(LightView view);
    void Notice(string text, bool persistent = false);
    void ClearNotice();
    /// <summary>Shows a question card; only the owner's real keys or mouse answer it (INV-1).</summary>
    void ShowQuestion(QuestionView question);
    void HideQuestion();
}

/// <summary>The private store, the public mirror and the settings page (02 §1).</summary>
public interface IStore
{
    HostState LoadState();
    void SaveState(HostState state);
    void WritePublic(PublicState state);
    PublicState? ReadPublic();
    string ReadSettingsText();
    void WriteSettingsText(string json);
    void AppendRun(string jsonLine);
    /// <summary>The run records, one JSON line each, oldest first.</summary>
    IReadOnlyList<string> ReadRuns();
}

/// <summary>The working folder Claude can read: looks, peeks, the run's hearing and study hand-outs.</summary>
public interface IWorkFolder
{
    string Root { get; }
    string RunDir(string runId);
    void DeleteRunDir(string runId);
}

/// <summary>The host log: times, counts and status words only (03 §10).</summary>
public interface IBodyLog
{
    void Info(string line);
    void Error(string line);
}

/// <summary>Keeps the PC and its screens awake while asked (C-7 for runs; the away session later).</summary>
public interface IPower
{
    void KeepAwake(bool on);
}

/// <summary>The places the host reports and uses, resolved at every start (D-56).</summary>
public sealed record BodyPaths(string Notebook, string WorkRoot, string DataRoot);

public sealed record ClientInfo(int Pid, string? Cwd);
