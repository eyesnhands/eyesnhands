using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Body.Core;

/// <summary>One line of the activity log (02 §9). The kinds are pinned.</summary>
public sealed record LogLine(DateTime At, string Kind, JsonObject Fields)
{
    public const string Focus = "focus", Click = "click", Shortcut = "shortcut", Typing = "typing", Scroll = "scroll",
        Idle = "idle", Back = "back", Paused = "paused", Resumed = "resumed", Skipped = "skipped",
        MicOn = "mic-on", MicOff = "mic-off", Missed = "missed";

    public static readonly string[] Kinds = [Focus, Click, Shortcut, Typing, Scroll, Idle, Back, Paused, Resumed, Skipped, MicOn, MicOff, Missed];

    public static string Stamp(DateTime t) => t.ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture);

    public string Get(string key) => Fields[key]?.ToString() ?? "";
    public int Int(string key) => Fields[key] is JsonValue v && v.TryGetValue<int>(out var i) ? i : 0;

    public string ToJson()
    {
        var o = new JsonObject { ["at"] = Stamp(At), ["kind"] = Kind };
        foreach (var kv in Fields) o[kv.Key] = kv.Value?.DeepClone();
        return OneLineJson.Write(o);
    }

    public static LogLine? Parse(string json)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject o) return null;
            var at = DateTime.ParseExact(o["at"]!.GetValue<string>(), "yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture);
            var kind = o["kind"]!.GetValue<string>();
            o.Remove("at");
            o.Remove("kind");
            return new LogLine(at, kind, o);
        }
        catch (Exception) { return null; }
    }
}

/// <summary>The never-record list (R-16): <c>app:&lt;program&gt;</c> or <c>title:&lt;words&gt;</c>.</summary>
public static class NeverRecord
{
    public static bool IsValidEntry(string entry) =>
        (entry.StartsWith("app:", StringComparison.OrdinalIgnoreCase) || entry.StartsWith("title:", StringComparison.OrdinalIgnoreCase))
        && entry.IndexOf(':') < entry.Length - 1;

    public static string Normalise(string entry)
    {
        var i = entry.IndexOf(':');
        var kind = entry[..i].Trim().ToLowerInvariant();
        var value = entry[(i + 1)..].Trim().Trim('"');
        if (kind == "app") value = value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? value[..^4] : value;
        return $"{kind}:{value.ToLowerInvariant()}";
    }

    public static bool Matches(WindowInfo w, IEnumerable<string> entries)
    {
        foreach (var raw in entries)
        {
            if (!IsValidEntry(raw)) continue;
            var e = Normalise(raw);
            if (e.StartsWith("app:", StringComparison.Ordinal))
            {
                if (string.Equals(w.App, e[4..], StringComparison.OrdinalIgnoreCase)) return true;
            }
            else if (TitleHasWords(w.Title, e[6..])) return true;
        }
        return false;
    }

    /// <summary>The words appear in the title as whole words, in order (so "bank" matches "My Bank — Login", not "Bankruptcy").</summary>
    public static bool TitleHasWords(string title, string words)
    {
        var t = FindRules.Normalize(title).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var q = FindRules.Normalize(words).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (q.Length == 0) return false;
        for (var i = 0; i + q.Length <= t.Length; i++)
        {
            var ok = true;
            for (var j = 0; j < q.Length && ok; j++) ok = t[i + j] == q[j];
            if (ok) return true;
        }
        return false;
    }
}

/// <summary>A picture the watcher wants of the window in use.</summary>
public sealed record PictureRequest(DateTime At, long Window, RectI Rect);

/// <summary>
/// The watcher (Job 2): turns the owner's real input and the window in front into the activity log
/// and asks for pictures at the pinned cadence. It never sees sent input (the listener hands it real
/// input only), never keeps which keys were typed (INV-4), and records nothing while it is not active
/// (paused, a run, Stopped: INV-5, INV-2).
/// </summary>
public sealed class Watcher
{
    public static readonly TimeSpan TypingGap = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan ScrollGap = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan IdleAfter = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan FocusSettle = TimeSpan.FromMilliseconds(500);
    public static readonly TimeSpan ClickSettle = TimeSpan.FromMilliseconds(800);
    public static readonly TimeSpan ClickPictureGap = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan SteadyPicture = TimeSpan.FromMinutes(1);

    private readonly Action<LogLine> _write;
    private readonly Action<PictureRequest> _picture;
    private Func<WindowInfo, bool> _neverRecord = _ => false;

    private bool _active;
    private WindowInfo? _window;
    private bool _windowHidden; // a never-record window or the body's own
    private int _typed;
    private DateTime _typingStart, _typingLast;
    private int _scrolled;
    private bool _scrollHorizontal;
    private DateTime _scrollLast;
    private DateTime _lastInput = DateTime.MinValue;
    private bool _idle;
    private DateTime? _pictureDue;
    private DateTime _lastPicture = DateTime.MinValue;
    private DateTime _lastClickPicture = DateTime.MinValue;
    private readonly HashSet<int> _down = [];
    private bool _altGr;

    public Watcher(Action<LogLine> write, Action<PictureRequest> picture)
    {
        _write = write;
        _picture = picture;
    }

    public bool Active => _active;
    public WindowInfo? Window => _window;

    public void SetNeverRecord(Func<WindowInfo, bool> matcher) => _neverRecord = matcher;

    /// <summary>Watching turned on or off (Learn, the pause key, a run, Stopped). Turning off writes what is pending.</summary>
    public void SetActive(bool active, DateTime now)
    {
        if (_active == active) return;
        if (!active) Flush(now);
        _active = active;
        _pictureDue = null;
        if (active)
        {
            _window = null; // the window in front is written again
            _lastInput = now;
            _idle = false;
        }
    }

    public void PausedLine(DateTime now) { Flush(now); _write(new LogLine(now, LogLine.Paused, [])); }
    public void ResumedLine(DateTime now) => _write(new LogLine(now, LogLine.Resumed, []));

    /// <summary>The window in front, polled by the host.</summary>
    public void Foreground(WindowInfo? w, DateTime now)
    {
        if (!_active) return;
        if (w is null) return;
        if (_window is not null && w.Id == _window.Id && w.Title == _window.Title)
        {
            // The same window moved or resized: keep its place up to date for clicks and pictures.
            if (w.Rect != _window.Rect) _window = w;
            return;
        }
        Flush(now);
        _window = w;
        if (w.IsBody) { _windowHidden = true; _pictureDue = null; return; }
        if (_neverRecord(w))
        {
            // Nothing is recorded: no picture, no title, one skipped line (E21).
            _windowHidden = true;
            _pictureDue = null;
            _write(new LogLine(now, LogLine.Skipped, []));
            return;
        }
        _windowHidden = false;
        _write(new LogLine(now, LogLine.Focus, new JsonObject { ["app"] = w.App, ["title"] = w.Title }));
        _pictureDue = now + FocusSettle;
    }

    private void Touch(DateTime now)
    {
        if (_idle)
        {
            _idle = false;
            _write(new LogLine(now, LogLine.Back, []));
        }
        _lastInput = now;
    }

    /// <summary>A real key event. Only counts and shortcut names leave here, never which letters (INV-4).</summary>
    public void Key(int vk, bool down, Mods held, DateTime now)
    {
        if (vk == KeyChord.VkRMenu) _altGr = down; // AltGr: what it types is typing (INV-4)
        if (!down) { _down.Remove(vk); return; }
        if (!_down.Add(vk)) return; // a held key repeating
        if (!_active) return;
        Touch(now);
        if (_windowHidden) return;
        if (KeyChord.ModOfVk(vk) != Mods.None) return; // a modifier on its own is not a key typed
        var isFunction = vk is >= 0x70 and <= 0x87;
        var shortcutMods = held & (Mods.Ctrl | Mods.Alt | Mods.Win);
        if (_altGr && (shortcutMods & ~(Mods.Ctrl | Mods.Alt)) == 0) shortcutMods = Mods.None;
        if (shortcutMods != Mods.None || isFunction)
        {
            FlushTyping();
            var chord = new KeyChord(held & (Mods.Ctrl | Mods.Alt | Mods.Shift | Mods.Win), vk);
            _write(new LogLine(now, LogLine.Shortcut, new JsonObject { ["keys"] = chord.ToString() }));
            return;
        }
        if (_typed == 0) _typingStart = now;
        _typed++;
        _typingLast = now;
    }

    /// <summary>
    /// A real click. Returns where in the window it was when the words at that place should be read
    /// (the host reads them off this thread and then calls <see cref="ClickWords"/>), or null.
    /// </summary>
    public (string Button, int X, int Y)? Click(string button, PointI at, DateTime now)
    {
        if (!_active) return null;
        Touch(now);
        if (_windowHidden || _window is null) return null;
        FlushTyping();
        FlushScroll();
        if (now - _lastClickPicture >= ClickPictureGap)
        {
            _lastClickPicture = now;
            _pictureDue = now + ClickSettle;
        }
        return (button, at.X - _window.Rect.X, at.Y - _window.Rect.Y);
    }

    /// <summary>Writes the click line once its words were read (or not).</summary>
    public void ClickWords(DateTime at, string button, int x, int y, string? words)
    {
        var f = new JsonObject { ["button"] = button, ["x"] = x, ["y"] = y };
        if (!string.IsNullOrWhiteSpace(words)) f["words"] = words.Trim();
        _write(new LogLine(at, LogLine.Click, f));
    }

    public void Wheel(int delta, bool horizontal, DateTime now)
    {
        if (!_active) return;
        Touch(now);
        if (_windowHidden) return;
        FlushTyping();
        if (_scrolled != 0 && horizontal != _scrollHorizontal) FlushScroll();
        _scrollHorizontal = horizontal;
        _scrolled += Math.Sign(delta) * Math.Max(1, Math.Abs(delta) / 120);
        _scrollLast = now;
    }

    /// <summary>A real mouse move: only that the owner is there.</summary>
    public void Moved(DateTime now)
    {
        if (_active) Touch(now);
    }

    /// <summary>Called a few times a second: ends bursts, notices idle, and asks for due pictures.</summary>
    public void Tick(DateTime now)
    {
        if (!_active) return;
        if (_typed > 0 && now - _typingLast >= TypingGap) FlushTyping();
        if (_scrolled != 0 && now - _scrollLast >= ScrollGap) FlushScroll();
        if (!_idle && now - _lastInput >= IdleAfter)
        {
            _idle = true;
            _write(new LogLine(_lastInput + IdleAfter, LogLine.Idle, []));
            _pictureDue = null;
        }
        if (_idle || _windowHidden || _window is null) return;
        if (_pictureDue is null && now - _lastInput < SteadyPicture && now - _lastPicture >= SteadyPicture) _pictureDue = now;
        if (_pictureDue is { } due && now >= due)
        {
            _pictureDue = null;
            _lastPicture = now;
            _picture(new PictureRequest(now, _window.Id, _window.Rect));
        }
    }

    private void Flush(DateTime now)
    {
        FlushTyping();
        FlushScroll();
    }

    private void FlushTyping()
    {
        if (_typed == 0) return;
        _write(new LogLine(_typingStart, LogLine.Typing, new JsonObject
        {
            ["keys"] = _typed,
            ["ms"] = (int)Math.Max(0, (_typingLast - _typingStart).TotalMilliseconds),
        }));
        _typed = 0;
    }

    private void FlushScroll()
    {
        if (_scrolled == 0) return;
        var f = new JsonObject { ["notches"] = _scrolled };
        if (_scrollHorizontal) f["horizontal"] = true;
        _write(new LogLine(_scrollLast, LogLine.Scroll, f));
        _scrolled = 0;
    }
}

/// <summary>
/// The timeline (02 §9): what a study session reads first. Worked out with no AI: one line per
/// stretch in one window, with the time, how long, the clicks and typed keys, the shortcuts and the
/// words most often clicked. A day is a few hundred lines.
/// </summary>
public static class Timeline
{
    private sealed class Stretch
    {
        public DateTime Start;
        public DateTime End;
        public string What = "";
        public string Kind = LogLine.Focus;
        public int Clicks;
        public int Keys;
        public int Scrolls;
        public readonly Dictionary<string, int> Shortcuts = new(StringComparer.Ordinal);
        public readonly Dictionary<string, int> Words = new(StringComparer.OrdinalIgnoreCase);
    }

    public static string Build(IEnumerable<LogLine> log, DateTime? until = null) => Render(Rows(log, until));

    /// <summary>The timeline's rows: when each starts, and its text. Other rows (calls) can be added and sorted in.</summary>
    public static List<(DateTime At, string Text)> Rows(IEnumerable<LogLine> log, DateTime? until = null)
    {
        var lines = log.OrderBy(l => l.At).ToList();
        var rows = new List<(DateTime, string)>();
        foreach (var day in lines.GroupBy(l => l.At.Date))
            foreach (var s in Stretches(day.ToList(), until)) rows.Add((s.Start, Format(s)));
        return rows;
    }

    /// <summary>Rows grouped under a heading per day, in time order.</summary>
    public static string Render(IEnumerable<(DateTime At, string Text)> rows)
    {
        var sb = new StringBuilder();
        foreach (var day in rows.OrderBy(r => r.At).GroupBy(r => r.At.Date))
        {
            sb.Append("## ").Append(day.Key.ToString("yyyy-MM-dd (ddd)", CultureInfo.InvariantCulture)).Append('\n');
            foreach (var r in day) sb.Append(r.Text).Append('\n');
            sb.Append('\n');
        }
        return sb.ToString();
    }

    private static List<Stretch> Stretches(List<LogLine> day, DateTime? until)
    {
        var result = new List<Stretch>();
        Stretch? cur = null;
        void Close(DateTime at)
        {
            if (cur is null) return;
            cur.End = at;
            result.Add(cur);
            cur = null;
        }
        foreach (var l in day)
        {
            switch (l.Kind)
            {
                case LogLine.Focus:
                    Close(l.At);
                    cur = new Stretch { Start = l.At, What = $"{l.Get("app")} — {l.Get("title")}" };
                    break;
                case LogLine.Skipped:
                    Close(l.At);
                    cur = new Stretch { Start = l.At, Kind = LogLine.Skipped, What = "skipped (a never-record window)" };
                    break;
                case LogLine.Paused:
                    Close(l.At);
                    cur = new Stretch { Start = l.At, Kind = LogLine.Paused, What = "paused (the owner's pause key)" };
                    break;
                case LogLine.Idle:
                    Close(l.At);
                    cur = new Stretch { Start = l.At, Kind = LogLine.Idle, What = "idle (no input)" };
                    break;
                case LogLine.Resumed:
                case LogLine.Back:
                    if (cur?.Kind is LogLine.Paused or LogLine.Idle) Close(l.At);
                    break;
                case LogLine.Click:
                    if (cur is null) break;
                    cur.Clicks++;
                    var w = l.Get("words");
                    if (w.Length > 0) cur.Words[w.Length > 40 ? w[..40] : w] = cur.Words.GetValueOrDefault(w.Length > 40 ? w[..40] : w) + 1;
                    break;
                case LogLine.Typing:
                    if (cur is not null) cur.Keys += l.Int("keys");
                    break;
                case LogLine.Shortcut:
                    if (cur is not null) cur.Shortcuts[l.Get("keys")] = cur.Shortcuts.GetValueOrDefault(l.Get("keys")) + 1;
                    break;
                case LogLine.Scroll:
                    if (cur is not null) cur.Scrolls++;
                    break;
            }
        }
        var end = day.Count > 0 ? day[^1].At : DateTime.MinValue;
        if (until is { } u && u.Date == end.Date && u > end) end = u;
        Close(end);
        return result.Where(s => s.Kind != LogLine.Focus || s.End - s.Start >= TimeSpan.FromSeconds(2) || s.Clicks + s.Keys > 0).ToList();
    }

    private static string Format(Stretch s)
    {
        var len = s.End - s.Start;
        var length = len.TotalMinutes >= 1 ? $"{(int)Math.Round(len.TotalMinutes)}m" : $"{(int)len.TotalSeconds}s";
        var head = $"{s.Start:HH:mm:ss}  {length,5}  {s.What}";
        if (s.Kind != LogLine.Focus) return head;
        var parts = new List<string>();
        if (s.Clicks > 0) parts.Add($"clicks {s.Clicks}");
        if (s.Keys > 0) parts.Add($"keys {s.Keys}");
        if (s.Scrolls > 0) parts.Add($"scrolls {s.Scrolls}");
        if (s.Shortcuts.Count > 0) parts.Add("shortcuts " + string.Join(" ", s.Shortcuts.OrderByDescending(k => k.Value).Take(6).Select(k => k.Value > 1 ? $"{k.Key}×{k.Value}" : k.Key)));
        if (s.Words.Count > 0) parts.Add("clicked " + string.Join(" ", s.Words.OrderByDescending(k => k.Value).Take(5).Select(k => k.Value > 1 ? $"\"{k.Key}\"×{k.Value}" : $"\"{k.Key}\"")));
        return parts.Count == 0 ? head : head + "  | " + string.Join(", ", parts);
    }
}

/// <summary>One file of the recordings, as the trimmer sees it.</summary>
public sealed record RecordingFile(string Path, DateTime Day, DateTime At, long Bytes, bool IsPicture, bool IsTranscript);

/// <summary>The trimmer's rules (Job 4, R-18, R-39).</summary>
public static class TrimRules
{
    /// <summary>What goes: logs and pictures past their days, transcripts past theirs, then the oldest pictures (then the oldest of the rest) over the disk limit.</summary>
    public static IReadOnlyList<RecordingFile> ToDelete(IReadOnlyList<RecordingFile> files, DateTime today, int keepRecordingsDays, int keepTranscriptsDays, long diskLimitBytes)
    {
        var delete = new List<RecordingFile>();
        var keep = new List<RecordingFile>();
        foreach (var f in files)
        {
            var age = (today.Date - f.Day.Date).Days;
            var limit = f.IsTranscript ? keepTranscriptsDays : keepRecordingsDays;
            if (age >= limit) delete.Add(f); else keep.Add(f);
        }
        var total = keep.Sum(f => f.Bytes);
        if (total <= diskLimitBytes) return delete;
        foreach (var f in keep.Where(f => f.IsPicture).OrderBy(f => f.At))
        {
            if (total <= diskLimitBytes) break;
            delete.Add(f);
            total -= f.Bytes;
        }
        foreach (var f in keep.Where(f => !f.IsPicture).OrderBy(f => f.At))
        {
            if (total <= diskLimitBytes) break;
            if (f.Day.Date == today.Date) continue; // today's log is still being written
            delete.Add(f);
            total -= f.Bytes;
        }
        return delete;
    }
}

/// <summary>Times as the contract writes them (03b §0): local, <c>2026-11-21T09:30</c>; seconds and a bare date also read.</summary>
public static class Times
{
    private static readonly string[] Formats = ["yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss.fff"];

    public static bool TryParse(string? text, out DateTime t) =>
        DateTime.TryParseExact(text?.Trim(), Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out t);

    public static bool TryParseDate(string? text, out DateTime d) =>
        DateTime.TryParseExact(text?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);

    public static string Show(DateTime t) => t.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
}
