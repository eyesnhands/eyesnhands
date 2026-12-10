using System.Globalization;
using System.Text.RegularExpressions;

namespace Body.Core;

/// <summary>A place named inside a look: <c>L42:613,208</c>, or <c>here</c> for where the pointer is (03b §0).</summary>
public sealed partial record PointRef(string? Look, int X, int Y)
{
    public bool IsHere => Look is null;

    public static PointRef Here { get; } = new(null, 0, 0);

    [GeneratedRegex(@"^(L\d+):(-?\d+),(-?\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    public static bool TryParse(string? text, out PointRef point, out string? error)
    {
        point = Here;
        error = null;
        if (string.IsNullOrWhiteSpace(text)) { error = "a point is needed, such as L42:613,208 or here"; return false; }
        var t = text.Trim();
        if (t.Equals("here", StringComparison.OrdinalIgnoreCase)) return true;
        var m = Pattern().Match(t);
        if (!m.Success) { error = $"'{t}' is not a point; write it as L42:613,208 (a look and a place in its picture) or here"; return false; }
        point = new PointRef(m.Groups[1].Value.ToUpperInvariant(),
            int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
            int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture));
        return true;
    }

    public override string ToString() => IsHere ? "here" : $"{Look}:{X},{Y}";
}

/// <summary>What one look covers: which part of which screen, how much it was shrunk, and the windows it showed.</summary>
public sealed class LookRecord
{
    public required string Id { get; init; }
    public required string RunId { get; init; }
    public required string Kind { get; init; }
    public required string File { get; init; }
    /// <summary>The part of the virtual desktop shown, in real pixels.</summary>
    public required RectI Region { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required int LayoutVersion { get; init; }
    public required int Epoch { get; init; }
    /// <summary>The visible top-level windows when the picture was taken, topmost first.</summary>
    public required IReadOnlyList<WindowInfo> Windows { get; init; }
    /// <summary>For a <c>window</c> look: the window it showed, where it was.</summary>
    public WindowInfo? ShownWindow { get; init; }
    public required DateTime TakenAt { get; init; }

    public double ScaleX => (double)Region.Width / Width;
    public double ScaleY => (double)Region.Height / Height;

    public bool InPicture(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    /// <summary>A place in the picture → the real screen position at the centre of that picture pixel.</summary>
    public PointI ToScreen(int x, int y) => new(
        Region.X + (int)Math.Floor((x + 0.5) * ScaleX),
        Region.Y + (int)Math.Floor((y + 0.5) * ScaleY));

    /// <summary>A real screen position → the place in this picture, or null when it is outside.</summary>
    public (int X, int Y)? ToPicture(PointI p)
    {
        if (!Region.Contains(p)) return null;
        var x = (int)Math.Floor((p.X - Region.X) / ScaleX);
        var y = (int)Math.Floor((p.Y - Region.Y) / ScaleY);
        return (Math.Clamp(x, 0, Width - 1), Math.Clamp(y, 0, Height - 1));
    }

    public string? PointName(PointI p) => ToPicture(p) is { } q ? $"{Id}:{q.X},{q.Y}" : null;

    /// <summary>The window that was under a real screen position when the picture was taken.</summary>
    public WindowInfo? WindowAt(PointI p) => Windows.FirstOrDefault(w => w.Rect.Contains(p));
}

/// <summary>Why a point can no longer be trusted (E5, E10).</summary>
public enum Staleness
{
    Fresh,
    ScreensChanged,
    GaveWayOrRearmed,
    WindowMoved,
    WindowClosed,
}

public static class LookRules
{
    /// <summary>
    /// A look goes stale when the window it showed moves, changes size or closes, when the screens
    /// change, after the run gave way, and after a re-arm (03b §5). The window checked is the one that
    /// was under the point named.
    /// </summary>
    public static Staleness Check(LookRecord look, PointI target, int layoutVersion, int epoch, Func<long, RectI?> currentRect)
    {
        if (look.LayoutVersion != layoutVersion) return Staleness.ScreensChanged;
        if (look.Epoch != epoch) return Staleness.GaveWayOrRearmed;
        var w = look.WindowAt(target);
        if (w is null) return Staleness.Fresh;
        var now = currentRect(w.Id);
        if (now is null) return Staleness.WindowClosed;
        return now.Value == w.Rect ? Staleness.Fresh : Staleness.WindowMoved;
    }

    /// <summary>The token cost Claude Code is charged for a picture: about (w ÷ 28) × (h ÷ 28) (B-1).</summary>
    public static int Tokens(int width, int height) =>
        (int)(Math.Ceiling(width / 28.0) * Math.Ceiling(height / 28.0));

    public const int MapMaxTokens = 800;
    public const int WindowMaxTokens = 1100;
    public const int WindowMaxWidth = 1280;
    public const int MapMaxWidth = 1568;
    public const int MaxHeight = 1568;
    public const int CloseWidth = 960;
    public const int CloseHeight = 720;

    /// <summary>
    /// The picture size for a region: never larger than the region, as large as the caps allow,
    /// keeping the shape.
    /// </summary>
    public static SizeI Fit(int srcW, int srcH, int maxW, int maxH, int maxTokens)
    {
        if (srcW <= 0 || srcH <= 0) return new SizeI(1, 1);
        double s = Math.Min(1.0, Math.Min((double)maxW / srcW, (double)maxH / srcH));
        // Shrink a little at a time until the token cap holds (the ceilings make it a step function).
        for (var guard = 0; guard < 400; guard++)
        {
            var w = Math.Max(1, (int)Math.Floor(srcW * s));
            var h = Math.Max(1, (int)Math.Floor(srcH * s));
            if (Tokens(w, h) <= maxTokens) return new SizeI(w, h);
            s *= 0.985;
        }
        return new SizeI(Math.Max(1, (int)(srcW * s)), Math.Max(1, (int)(srcH * s)));
    }

    public static SizeI FitFor(string kind, RectI region) => kind switch
    {
        Names.Map => Fit(region.Width, region.Height, MapMaxWidth, MaxHeight, MapMaxTokens),
        Names.Window => Fit(region.Width, region.Height, WindowMaxWidth, MaxHeight, WindowMaxTokens),
        _ => new SizeI(region.Width, region.Height),
    };
}

/// <summary>The looks of one run. Ids count up across the host's life (L1, L2, …).</summary>
public sealed class LookBook
{
    private readonly Dictionary<string, LookRecord> _looks = new(StringComparer.OrdinalIgnoreCase);

    public int Count => _looks.Count;
    public IEnumerable<LookRecord> All => _looks.Values;

    public void Add(LookRecord look) => _looks[look.Id] = look;

    public LookRecord? Find(string id) => _looks.TryGetValue(id, out var l) ? l : null;

    public LookRecord? Latest => _looks.Values.OrderByDescending(l => l.TakenAt).ThenByDescending(l => l.Id.Length).ThenByDescending(l => l.Id, StringComparer.Ordinal).FirstOrDefault();

    public void Clear() => _looks.Clear();
}
