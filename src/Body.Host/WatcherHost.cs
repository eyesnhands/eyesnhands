using System.Collections.Concurrent;
using Body.Core;

namespace Body.Host;

/// <summary>
/// Runs the watcher (Job 2) on its own thread: the listener's real input and a poll of the window in
/// front go in; log lines and pictures come out into the private store. Nothing here runs inside the
/// listener's hook (B-2).
/// </summary>
internal sealed class WatcherHost : IDisposable
{
    private readonly BlockingCollection<Action> _queue = new();
    private readonly Thread _thread;
    private readonly Watcher _watcher;
    private readonly RecordingStore _store;
    private readonly BodyEngine _engine;
    private readonly Desktop _desktop;
    private readonly ITextReader _reader;
    private readonly Signals _signals;
    private readonly IBodyLog _log;
    private readonly IClock _clock = new SystemClock();
    private System.Threading.Timer? _poll;
    private bool _active;

    public WatcherHost(RecordingStore store, BodyEngine engine, Desktop desktop, ITextReader reader, Signals signals, IBodyLog log)
    {
        _store = store;
        _engine = engine;
        _desktop = desktop;
        _reader = reader;
        _signals = signals;
        _log = log;
        _watcher = new Watcher(Write, TakePicture);
        _watcher.SetNeverRecord(w => NeverRecord.Matches(w, _engine.Settings.NeverRecord));
        _thread = new Thread(Loop) { IsBackground = true, Name = "eyesNhands watcher", Priority = ThreadPriority.BelowNormal };
    }

    public void Start()
    {
        _thread.Start();
        _poll = new System.Threading.Timer(_ => _queue.TryAdd(Poll), null, 1000, 250);
    }

    private void Loop()
    {
        foreach (var work in _queue.GetConsumingEnumerable())
        {
            try { work(); }
            catch (Exception ex) { _log.Error($"watcher: {ex.GetType().Name}: {ex.Message}"); }
        }
    }

    private void Poll()
    {
        var now = _clock.Now;
        // Nothing to watch on the lock screen: the owner is not at the PC.
        var on = _signals.WatchingOn && Desktop.SessionLocked() != true;
        if (on != _active)
        {
            _active = on;
            _watcher.SetActive(on, now);
            if (on) _store.ForgetLastPicture();
        }
        if (!on) return;
        _watcher.Foreground(_desktop.Foreground(), now);
        _watcher.Tick(now);
    }

    /// <summary>Real input only: the listener never hands on what a program sent (INV-1, INV-5).</summary>
    public void OnReal(RealInput e)
    {
        if (!_signals.WatchingOn) return;
        var now = _clock.Now;
        _queue.TryAdd(() =>
        {
            switch (e.Kind)
            {
                case RealKind.Key:
                    _watcher.Key(e.Vk, e.Down, e.Mods, now);
                    break;
                case RealKind.Move:
                    _watcher.Moved(now);
                    break;
                case RealKind.Wheel:
                    _watcher.Wheel(e.Delta, e.Vk == 1, now);
                    break;
                case RealKind.Button when e.Down:
                    var button = e.Vk switch { Native.WM_RBUTTONDOWN => "right", Native.WM_MBUTTONDOWN => "middle", Native.WM_XBUTTONDOWN => "x", _ => "left" };
                    var at = new PointI(e.X, e.Y);
                    if (_watcher.Click(button, at, now) is not { } place) break;
                    ReadClickWords(at, now, place.Button, place.X, place.Y);
                    break;
            }
        });
    }

    /// <summary>The words at the place of a click (D-29), read off this thread so the watcher never waits.</summary>
    private void ReadClickWords(PointI at, DateTime when, string button, int x, int y)
    {
        var layout = _desktop.ReadScreens();
        var screen = layout.ScreenAt(at) ?? layout.Main;
        var area = RectI.CenteredWithin(at, 420, 64, screen.Bounds);
        System.Drawing.Bitmap? shot = null;
        try { shot = Desktop.Grab(area); } catch (Exception) { }
        Task.Run(() =>
        {
            string? words = null;
            try
            {
                if (shot is not null)
                {
                    var lines = _reader.Read(area);
                    words = WordsAt(lines, at);
                }
            }
            catch (Exception ex) { _log.Error($"watcher: reading a click's words failed ({ex.GetType().Name})"); }
            finally { shot?.Dispose(); }
            _queue.TryAdd(() => _watcher.ClickWords(when, button, x, y, words));
        });
    }

    /// <summary>The line under the click, or the nearest one within a few pixels; at most a few words.</summary>
    internal static string? WordsAt(IReadOnlyList<TextLine> lines, PointI at)
    {
        TextLine? best = null;
        var bestDistance = double.MaxValue;
        foreach (var l in lines)
        {
            if (l.Words.Count == 0) continue;
            var r = RectI.Union(l.Words.Select(w => w.Rect));
            var dx = at.X < r.X ? r.X - at.X : at.X > r.Right ? at.X - r.Right : 0;
            var dy = at.Y < r.Y ? r.Y - at.Y : at.Y > r.Bottom ? at.Y - r.Bottom : 0;
            var d = Math.Sqrt(dx * dx + dy * dy);
            if (d < bestDistance) { best = l; bestDistance = d; }
        }
        if (best is null || bestDistance > 14) return null;
        var text = best.Text.Trim();
        return text.Length > 60 ? text[..60] : text;
    }

    private void Write(LogLine line)
    {
        try { _store.Append(line); }
        catch (IOException)
        {
            if (!_engine.RecordingFailed(afterTrim: false)) return;
            try { _store.Append(line); }
            catch (IOException) { _engine.RecordingFailed(afterTrim: true); }
        }
    }

    private void TakePicture(PictureRequest req)
    {
        if (!_signals.WatchingOn) return;
        var bounds = _desktop.ReadScreens().VirtualBounds;
        var area = req.Rect.Intersect(bounds);
        if (area.IsEmpty) return;
        try
        {
            using var shot = Desktop.Grab(area);
            if (Desktop.IsBlank(shot)) return;
            _store.SavePicture(req.At, shot);
        }
        catch (IOException)
        {
            if (_engine.RecordingFailed(afterTrim: false))
            {
                try
                {
                    using var again = Desktop.Grab(area);
                    _store.SavePicture(req.At, again);
                }
                catch (IOException) { _engine.RecordingFailed(afterTrim: true); }
            }
        }
        catch (System.Runtime.InteropServices.ExternalException) { /* a screen changing as we read it: the next picture will do */ }
    }

    public void Dispose()
    {
        _poll?.Dispose();
        _queue.CompleteAdding();
        // Shutdown (03c): the watcher finishes the line it is writing.
        _thread.Join(2000);
    }
}
