using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Body.Core;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Body.Host;

/// <summary>
/// The text reader (D-29): Windows' own text recognition, on this PC, with no AI and no network. It
/// reads an area of the screen at true size and gives each word back in real screen pixels.
/// </summary>
internal sealed class TextReader : ITextReader
{
    private readonly IBodyLog _log;
    private readonly Lazy<OcrEngine?> _engine;

    public TextReader(IBodyLog log)
    {
        _log = log;
        _engine = new Lazy<OcrEngine?>(() =>
        {
            var e = OcrEngine.TryCreateFromUserProfileLanguages();
            if (e is null) _log.Error("text reader: Windows has no text recognition language installed");
            return e;
        });
    }

    public IReadOnlyList<TextLine> Read(RectI region)
    {
        if (_engine.Value is null || region.IsEmpty) return [];
        using var shot = Desktop.Grab(region);
        return ReadPicture(shot, region.X, region.Y);
    }

    /// <summary>Reads a picture whose top-left corner is at (<paramref name="originX"/>, <paramref name="originY"/>) on the screens.</summary>
    internal IReadOnlyList<TextLine> ReadPicture(Bitmap shot, int originX = 0, int originY = 0)
    {
        var engine = _engine.Value;
        if (engine is null) return [];
        var region = new RectI(originX, originY, shot.Width, shot.Height);
        var lines = new List<TextLine>();
        // Windows reads pictures up to a size limit: read wide areas in overlapping tiles.
        var max = (int)OcrEngine.MaxImageDimension;
        const int overlap = 240;
        var seen = new HashSet<(string, int, int)>();
        for (var x0 = 0; x0 < shot.Width; x0 += max - overlap)
        {
            for (var y0 = 0; y0 < shot.Height; y0 += max - overlap)
            {
                var w = Math.Min(max, shot.Width - x0);
                var h = Math.Min(max, shot.Height - y0);
                using var tile = shot.Clone(new Rectangle(x0, y0, w, h), PixelFormat.Format32bppArgb);
                foreach (var line in ReadTile(engine, tile, region.X + x0, region.Y + y0))
                {
                    var first = line.Words.Count > 0 ? line.Words[0].Rect : default;
                    if (seen.Add((line.Text, first.X / 6, first.Y / 6))) lines.Add(line);
                }
                if (y0 + h >= shot.Height) break;
            }
            if (x0 + Math.Min(max, shot.Width - x0) >= shot.Width) break;
        }
        return lines;
    }

    private IEnumerable<TextLine> ReadTile(OcrEngine engine, Bitmap tile, int offsetX, int offsetY)
    {
        OcrResult result;
        try
        {
            using var soft = ToSoftwareBitmap(tile);
            result = engine.RecognizeAsync(soft).AsTask().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _log.Error($"text reader: {ex.GetType().Name}");
            yield break;
        }
        foreach (var line in result.Lines)
        {
            var words = line.Words
                .Select(w => new TextWord(w.Text, new RectI(offsetX + (int)w.BoundingRect.X, offsetY + (int)w.BoundingRect.Y,
                    Math.Max(1, (int)Math.Ceiling(w.BoundingRect.Width)), Math.Max(1, (int)Math.Ceiling(w.BoundingRect.Height)))))
                .ToList();
            yield return new TextLine(line.Text, words);
        }
    }

    private static SoftwareBitmap ToSoftwareBitmap(Bitmap bmp)
    {
        var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var bytes = new byte[data.Stride * bmp.Height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            var soft = new SoftwareBitmap(BitmapPixelFormat.Bgra8, bmp.Width, bmp.Height, BitmapAlphaMode.Premultiplied);
            soft.CopyFromBuffer(bytes.AsBuffer());
            return soft;
        }
        finally { bmp.UnlockBits(data); }
    }
}
