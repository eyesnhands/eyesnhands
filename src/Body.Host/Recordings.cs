using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text;
using Body.Core;

namespace Body.Host;

/// <summary>
/// The recordings, in the private store (02 §1, INV-16): one folder per day with the activity log,
/// the pictures and (BL-3.1) the transcript. Append-only while recording; only <c>forget</c> and the
/// trimmer remove anything.
/// </summary>
internal sealed class RecordingStore : IRecordings
{
    private readonly string _root;
    private readonly object _lock = new();
    private byte[]? _lastThumb;

    public RecordingStore(string privateDir)
    {
        _root = Path.Combine(privateDir, "recordings");
        Directory.CreateDirectory(_root);
    }

    public string Root => _root;

    private string DayDir(DateTime day) => Path.Combine(_root, day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    private string LogFile(DateTime day) => Path.Combine(DayDir(day), "log.jsonl");
    private string PictureDir(DateTime day) => Path.Combine(DayDir(day), "pictures");

    public void Append(LogLine line)
    {
        lock (_lock)
        {
            Directory.CreateDirectory(DayDir(line.At));
            File.AppendAllText(LogFile(line.At), line.ToJson() + "\n", Encoding.UTF8);
        }
    }

    /// <summary>Keeps a picture of the window in use unless it shows no change from the last one kept (02 §9).</summary>
    public bool SavePicture(DateTime at, Bitmap shot)
    {
        var size = LookRules.Fit(shot.Width, shot.Height, 1920, 1200, int.MaxValue);
        using var small = Desktop.Shrink(shot, size);
        var thumb = Thumb(small);
        lock (_lock)
        {
            if (_lastThumb is not null && Same(_lastThumb, thumb)) return false;
            Directory.CreateDirectory(PictureDir(at));
            var file = Path.Combine(PictureDir(at), at.ToString("HHmmss-fff", CultureInfo.InvariantCulture) + ".jpg");
            var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using var p = new EncoderParameters(1);
            p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 85L);
            small.Save(file, codec, p);
            _lastThumb = thumb;
            return true;
        }
    }

    public void ForgetLastPicture() { lock (_lock) _lastThumb = null; }

    /// <summary>A 32×32 grey thumbnail: two pictures are the same when they differ by under two levels on average.</summary>
    private static byte[] Thumb(Bitmap b)
    {
        using var t = new Bitmap(32, 32, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(t))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.DrawImage(b, 0, 0, 32, 32);
        }
        var bytes = new byte[32 * 32];
        for (var y = 0; y < 32; y++)
            for (var x = 0; x < 32; x++)
            {
                var c = t.GetPixel(x, y);
                bytes[y * 32 + x] = (byte)((c.R * 30 + c.G * 59 + c.B * 11) / 100);
            }
        return bytes;
    }

    private static bool Same(byte[] a, byte[] b)
    {
        long diff = 0;
        for (var i = 0; i < a.Length; i++) diff += Math.Abs(a[i] - b[i]);
        return diff / (double)a.Length < 2.0;
    }

    public IReadOnlyList<DateTime> Days()
    {
        if (!Directory.Exists(_root)) return [];
        return Directory.GetDirectories(_root)
            .Select(d => DateTime.TryParseExact(Path.GetFileName(d), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : (DateTime?)null)
            .Where(d => d is not null && File.Exists(LogFile(d.Value)))
            .Select(d => d!.Value)
            .OrderBy(d => d)
            .ToList();
    }

    public IReadOnlyList<LogLine> Read(DateTime from, DateTime to)
    {
        var lines = new List<LogLine>();
        lock (_lock)
        {
            for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
            {
                var f = LogFile(day);
                if (!File.Exists(f)) continue;
                foreach (var text in File.ReadAllLines(f, Encoding.UTF8))
                    if (LogLine.Parse(text) is { } l && l.At >= from && l.At <= to) lines.Add(l);
            }
        }
        return lines.OrderBy(l => l.At).ToList();
    }

    public IReadOnlyList<(DateTime At, string File)> Pictures(DateTime from, DateTime to)
    {
        var list = new List<(DateTime, string)>();
        for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
        {
            var dir = PictureDir(day);
            if (!Directory.Exists(dir)) continue;
            foreach (var f in Directory.GetFiles(dir, "*.jpg"))
            {
                if (!DateTime.TryParseExact(Path.GetFileNameWithoutExtension(f), "HHmmss-fff", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) continue;
                var at = day.Date + t.TimeOfDay;
                if (at >= from && at <= to) list.Add((at, f));
            }
        }
        return list.OrderBy(p => p.Item1).ToList();
    }

    /// <summary><c>learn forget</c>: the stretch goes for good — its log lines and its pictures.</summary>
    public (int Lines, int Pictures) Forget(DateTime from, DateTime to)
    {
        int lines = 0, pictures = 0;
        lock (_lock)
        {
            for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
            {
                var f = LogFile(day);
                if (File.Exists(f))
                {
                    var keep = new List<string>();
                    foreach (var text in File.ReadAllLines(f, Encoding.UTF8))
                    {
                        if (LogLine.Parse(text) is { } l && l.At >= from && l.At <= to) { lines++; continue; }
                        keep.Add(text);
                    }
                    FileStore.WriteAtomic(f, keep.Count == 0 ? "" : string.Join("\n", keep) + "\n");
                }
            }
            foreach (var (_, file) in Pictures(from, to))
            {
                File.Delete(file);
                pictures++;
            }
            _lastThumb = null;
        }
        return (lines, pictures);
    }

    public IReadOnlyList<RecordingFile> Files()
    {
        var list = new List<RecordingFile>();
        foreach (var day in Directory.Exists(_root) ? Directory.GetDirectories(_root) : [])
        {
            if (!DateTime.TryParseExact(Path.GetFileName(day), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) continue;
            foreach (var f in Directory.GetFiles(day, "*", SearchOption.AllDirectories))
            {
                var info = new FileInfo(f);
                var isPicture = f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase);
                var isTranscript = Path.GetFileName(f).StartsWith("transcript", StringComparison.OrdinalIgnoreCase);
                var at = isPicture && DateTime.TryParseExact(Path.GetFileNameWithoutExtension(f), "HHmmss-fff", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
                    ? d.Date + t.TimeOfDay
                    : d.Date;
                list.Add(new RecordingFile(f, d, at, info.Length, isPicture, isTranscript));
            }
        }
        return list;
    }

    private string TranscriptFile(DateTime day) => Path.Combine(DayDir(day), "transcript.jsonl");

    /// <summary>The transcript (02 §9): words only, never sound (INV-19).</summary>
    public void AppendTranscript(TranscriptLine line)
    {
        lock (_lock)
        {
            Directory.CreateDirectory(DayDir(line.At));
            File.AppendAllText(TranscriptFile(line.At), line.ToJson() + "\n", Encoding.UTF8);
        }
    }

    public IReadOnlyList<TranscriptLine> ReadTranscript(DateTime from, DateTime to)
    {
        var lines = new List<TranscriptLine>();
        lock (_lock)
        {
            for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
            {
                var f = TranscriptFile(day);
                if (!File.Exists(f)) continue;
                foreach (var text in File.ReadAllLines(f, Encoding.UTF8))
                    if (TranscriptLine.Parse(text) is { } l && l.At >= from && l.At <= to) lines.Add(l);
            }
        }
        return lines.OrderBy(l => l.At).ToList();
    }

    public int ForgetTranscript(DateTime from, DateTime to)
    {
        var n = 0;
        lock (_lock)
        {
            for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
            {
                var f = TranscriptFile(day);
                if (!File.Exists(f)) continue;
                var keep = new List<string>();
                foreach (var text in File.ReadAllLines(f, Encoding.UTF8))
                {
                    if (TranscriptLine.Parse(text) is { } l && l.At < to && l.Until > from) { n++; continue; }
                    keep.Add(text);
                }
                FileStore.WriteAtomic(f, keep.Count == 0 ? "" : string.Join("\n", keep) + "\n");
            }
        }
        return n;
    }

    public SizeI PictureSize(string file)
    {
        using var img = Image.FromFile(file);
        return new SizeI(img.Width, img.Height);
    }

    public void CopyShrunk(string from, string to, SizeI size)
    {
        using var src = new Bitmap(from);
        using var small = Desktop.Shrink(src, size);
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        small.Save(to, ImageFormat.Png);
    }

    public void Delete(RecordingFile file)
    {
        lock (_lock)
        {
            File.Delete(file.Path);
            var dir = Path.GetDirectoryName(file.Path)!;
            // Remove day folders that are left empty.
            while (dir.StartsWith(_root, StringComparison.OrdinalIgnoreCase) && !string.Equals(dir, _root, StringComparison.OrdinalIgnoreCase)
                   && Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
            {
                Directory.Delete(dir);
                dir = Path.GetDirectoryName(dir)!;
            }
        }
    }
}
