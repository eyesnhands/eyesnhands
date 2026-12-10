namespace Body.Core;

/// <summary>A point in real screen pixels (the virtual desktop, physical pixels).</summary>
public readonly record struct PointI(int X, int Y)
{
    public double DistanceTo(PointI o) => Math.Sqrt(((double)X - o.X) * (X - o.X) + ((double)Y - o.Y) * (Y - o.Y));
    public override string ToString() => $"{X},{Y}";
}

public readonly record struct SizeI(int Width, int Height);

/// <summary>A rectangle in real screen pixels. Right and bottom are exclusive.</summary>
public readonly record struct RectI(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public bool IsEmpty => Width <= 0 || Height <= 0;
    public PointI Center => new(X + Width / 2, Y + Height / 2);

    public bool Contains(PointI p) => p.X >= X && p.X < Right && p.Y >= Y && p.Y < Bottom;

    public RectI Intersect(RectI o)
    {
        var x1 = Math.Max(X, o.X);
        var y1 = Math.Max(Y, o.Y);
        var x2 = Math.Min(Right, o.Right);
        var y2 = Math.Min(Bottom, o.Bottom);
        return x2 <= x1 || y2 <= y1 ? default : new RectI(x1, y1, x2 - x1, y2 - y1);
    }

    public static RectI Union(IEnumerable<RectI> rects)
    {
        int x1 = int.MaxValue, y1 = int.MaxValue, x2 = int.MinValue, y2 = int.MinValue;
        foreach (var r in rects)
        {
            x1 = Math.Min(x1, r.X); y1 = Math.Min(y1, r.Y);
            x2 = Math.Max(x2, r.Right); y2 = Math.Max(y2, r.Bottom);
        }
        return x1 == int.MaxValue ? default : new RectI(x1, y1, x2 - x1, y2 - y1);
    }

    /// <summary>A rectangle of the given size centred on <paramref name="c"/>, pushed inside <paramref name="bounds"/>.</summary>
    public static RectI CenteredWithin(PointI c, int width, int height, RectI bounds)
    {
        width = Math.Min(width, bounds.Width);
        height = Math.Min(height, bounds.Height);
        var x = Math.Clamp(c.X - width / 2, bounds.X, bounds.Right - width);
        var y = Math.Clamp(c.Y - height / 2, bounds.Y, bounds.Bottom - height);
        return new RectI(x, y, width, height);
    }

    public override string ToString() => $"{X},{Y} {Width}x{Height}";
}

/// <summary>One screen as Windows reports it, in real pixels, with its own scaling (03 §4).</summary>
public sealed record ScreenInfo(int Id, RectI Bounds, int Scale, bool Main, string DeviceName);

/// <summary>The screens as read now. The fingerprint changes when any screen is added, removed, moved,
/// resized or rescaled, which makes every earlier look stale (E10).</summary>
public sealed record ScreenLayout(IReadOnlyList<ScreenInfo> Screens)
{
    public RectI VirtualBounds => RectI.Union(Screens.Select(s => s.Bounds));

    public string Fingerprint => string.Join(";", Screens
        .OrderBy(s => s.DeviceName, StringComparer.Ordinal)
        .Select(s => $"{s.DeviceName}@{s.Bounds}x{s.Scale}{(s.Main ? "m" : "")}"));

    public ScreenInfo? ScreenAt(PointI p) => Screens.FirstOrDefault(s => s.Bounds.Contains(p));

    /// <summary>The screen holding most of <paramref name="r"/>, or the main one.</summary>
    public ScreenInfo ScreenFor(RectI r)
    {
        ScreenInfo? best = null;
        long bestArea = -1;
        foreach (var s in Screens)
        {
            var i = s.Bounds.Intersect(r);
            long area = (long)i.Width * i.Height;
            if (area > bestArea) { best = s; bestArea = area; }
        }
        return bestArea > 0 && best is not null ? best : Main;
    }

    public ScreenInfo Main => Screens.FirstOrDefault(s => s.Main) ?? Screens[0];

    /// <summary>Screens numbered as status shows them: the main one first, then left to right.</summary>
    public static ScreenLayout Numbered(IEnumerable<(RectI Bounds, int Scale, bool Main, string Device)> raw)
    {
        var ordered = raw
            .OrderByDescending(r => r.Main)
            .ThenBy(r => r.Bounds.X)
            .ThenBy(r => r.Bounds.Y)
            .Select((r, i) => new ScreenInfo(i + 1, r.Bounds, r.Scale, r.Main, r.Device))
            .ToList();
        return new ScreenLayout(ordered);
    }
}

/// <summary>A top-level window as the eyes see it. <see cref="Id"/> is the window handle.</summary>
public sealed record WindowInfo(long Id, string App, string Title, RectI Rect, bool IsBody = false, bool Elevated = false);
