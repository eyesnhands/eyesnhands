using System.Globalization;
using System.Text;

namespace Body.Core;

/// <summary>
/// Study sessions (BL-2.2, 01 §10): the full log of a stretch, and recorded pictures one at a time,
/// within the picture limit (R-22). What Claude writes from them goes in the notebook, by the skill.
/// </summary>
public sealed partial class BodyEngine
{
    private int _handOut;

    partial void StudyMoreImpl(ParsedArgs a, ref Answer? result)
    {
        result = a[0] switch
        {
            "detail" => StudyDetail(a),
            "picture" => StudyPicture(a),
            _ => null,
        };
    }

    private Answer? NeedsStudyLocked() =>
        _state.Study is null ? Answer.Refused(Reason.NoRun).With("message", "no study session is open; run 'body study begin' first") : null;

    private Answer StudyDetail(ParsedArgs a)
    {
        if (a.UnknownOption("from", "to", "no-words") is { } bad) return Answer.Bad($"study detail does not take --{bad}");
        if (!Times.TryParse(a.Opt("from"), out var from) || !Times.TryParse(a.Opt("to"), out var to))
            return Answer.Bad("usage: body study detail --from 2026-11-21T09:30 --to 2026-11-21T10:30 [--no-words]");
        if (to <= from) return Answer.Bad("--to must be after --from");
        StudyState study;
        lock (_gate)
        {
            if (NeedsStudyLocked() is { } no) return no;
            study = _state.Study!;
        }
        var lines = _e.Recordings.Read(from, to);
        var answer = Answer.Ok();
        string text;
        string? merged = null;
        StudyDetailWords(study, from, to, lines, a.Has("no-words"), answer, ref merged);
        text = merged ?? StudyRules.Detail(lines);
        var file = Path.Combine(StudyDir(study.Id), $"detail-{Interlocked.Increment(ref _handOut)}.txt");
        var header = $"# Full log {Times.Show(from)} to {Times.Show(to)} — study {study.Id}\n\n";
        File.WriteAllText(file, header + (lines.Count == 0 && merged is null ? "(nothing was recorded in this stretch)\n" : text), new UTF8Encoding(false));
        return answer.With("log", file).With("lines", lines.Count);
    }

    /// <summary>The words of the stretch merged in by time (BL-3.3) plug in here.</summary>
    partial void StudyDetailWordsImpl(StudyState study, DateTime from, DateTime to, IReadOnlyList<LogLine> lines, bool noWords, Answer answer, ref string? merged);
    private void StudyDetailWords(StudyState study, DateTime from, DateTime to, IReadOnlyList<LogLine> lines, bool noWords, Answer answer, ref string? merged) =>
        StudyDetailWordsImpl(study, from, to, lines, noWords, answer, ref merged);

    private Answer StudyPicture(ParsedArgs a)
    {
        if (a.UnknownOption("at") is { } bad) return Answer.Bad($"study picture does not take --{bad}");
        if (!Times.TryParse(a.Opt("at"), out var at)) return Answer.Bad("usage: body study picture --at 2026-11-21T09:41");
        StudyState study;
        lock (_gate)
        {
            if (NeedsStudyLocked() is { } no) return no;
            study = _state.Study!;
            // The picture limit is a lock (R-22, INV-15): no picture is handed out beyond it (E25).
            if (study.PicturesUsed >= study.PicturesLimit)
                return Answer.Of(Status.LimitReached).With("picturesUsed", study.PicturesUsed).With("picturesLimit", study.PicturesLimit);
        }
        var chosen = StudyRules.Nearest(_e.Recordings.Pictures(at.AddMinutes(-10), at.AddMinutes(10)), at);
        if (chosen is null) return Answer.Of(Status.NotFound).With("message", "no picture was kept within ten minutes of that time");
        var source = _e.Recordings.PictureSize(chosen.Value.File);
        var size = StudyRules.ShrinkFor(source);
        var file = Path.Combine(StudyDir(study.Id), $"picture-{Interlocked.Increment(ref _handOut)}.png");
        _e.Recordings.CopyShrunk(chosen.Value.File, file, size);
        lock (_gate)
        {
            if (_state.Study?.Id != study.Id) return Answer.Refused(Reason.NoRun);
            _state.Study.PicturesUsed++;
            SaveLocked();
            return Answer.Ok()
                .With("file", file)
                .With("at", chosen.Value.At.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture))
                .With("width", size.Width).With("height", size.Height)
                .With("tokens", LookRules.Tokens(size.Width, size.Height))
                .With("picturesUsed", _state.Study.PicturesUsed)
                .With("picturesLimit", _state.Study.PicturesLimit);
        }
    }
}

/// <summary>The study session's plain rules (unit-tested).</summary>
public static class StudyRules
{
    /// <summary>A study picture is shrunk as a window look is: at most 1 280 wide and about 1 100 tokens.</summary>
    public static SizeI ShrinkFor(SizeI source) => LookRules.Fit(source.Width, source.Height, LookRules.WindowMaxWidth, LookRules.MaxHeight, LookRules.WindowMaxTokens);

    /// <summary>The picture nearest the time asked, preferring one at or just before it (it shows what was on the screen then).</summary>
    public static (DateTime At, string File)? Nearest(IReadOnlyList<(DateTime At, string File)> pictures, DateTime at)
    {
        if (pictures.Count == 0) return null;
        var before = pictures.Where(p => p.At <= at).OrderByDescending(p => p.At).FirstOrDefault();
        var after = pictures.Where(p => p.At > at).OrderBy(p => p.At).FirstOrDefault();
        if (before.File is null) return after;
        if (after.File is null) return before;
        return at - before.At <= (after.At - at) * 3 ? before : after;
    }

    /// <summary>The full log of a stretch, one event per line, as 02 §9 shows it.</summary>
    public static string Detail(IEnumerable<LogLine> lines)
    {
        var sb = new StringBuilder();
        string app = "";
        foreach (var l in lines.OrderBy(l => l.At))
        {
            sb.Append(l.At.ToString("HH:mm:ss", CultureInfo.InvariantCulture)).Append("  ").Append(l.Kind.PadRight(9));
            switch (l.Kind)
            {
                case LogLine.Focus:
                    app = l.Get("app");
                    sb.Append(app).Append(" — ").Append(l.Get("title"));
                    break;
                case LogLine.Click:
                    var words = l.Get("words");
                    sb.Append(app).Append(" — ").Append(words.Length > 0 ? $"\"{words}\"" : $"{l.Get("button")} at {l.Get("x")},{l.Get("y")}");
                    if (words.Length > 0 && l.Get("button") != "left") sb.Append(" (").Append(l.Get("button")).Append(')');
                    break;
                case LogLine.Shortcut:
                    sb.Append(l.Get("keys"));
                    break;
                case LogLine.Typing:
                    sb.Append(l.Int("keys")).Append(" keys in ").Append(Math.Max(1, (int)Math.Round(l.Int("ms") / 1000.0))).Append(" s");
                    break;
                case LogLine.Scroll:
                    var n = l.Int("notches");
                    var horizontal = l.Fields["horizontal"] is not null;
                    sb.Append(horizontal ? (n < 0 ? "left " : "right ") : (n < 0 ? "down " : "up ")).Append(Math.Abs(n));
                    break;
                case LogLine.MicOn:
                case LogLine.MicOff:
                    sb.Append(l.Get("app"));
                    break;
                case LogLine.Missed:
                    sb.Append(l.Int("seconds")).Append(" s of speech not written");
                    break;
            }
            sb.Append('\n');
        }
        return sb.ToString();
    }
}
