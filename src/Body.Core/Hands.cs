namespace Body.Core;

/// <summary>The pace of each speed (03 §5, R-30). Starting values, tuned on this PC.</summary>
public sealed record Pace(string Name, int AcrossMs, int PauseBeforePressMs, double KeysPerSecond, int MaxStepPx, int StepMs)
{
    /// <summary>"A move across the screen": the distance the across-time is for.</summary>
    public const double AcrossPx = 2560;

    public static readonly Pace Watch = new(Names.Watch, 1000, 500, 8, 24, 10);
    public static readonly Pace Normal = new(Names.Normal, 330, 150, 20, 48, 8);
    public static readonly Pace Fast = new(Names.Fast, 150, 60, 60, 90, 4);

    public static Pace Of(string? speed) => speed switch
    {
        Names.Watch => Watch,
        Names.Fast => Fast,
        _ => Normal,
    };

    public int KeyIntervalMs => (int)Math.Round(1000.0 / KeysPerSecond);
}

/// <summary>One step of the pointer: where it goes, and how long after the previous step.</summary>
public readonly record struct GlideStep(int X, int Y, int DelayMs);

/// <summary>
/// How the pointer travels (D-9, D-59, R-41): from where it is to the target through the points in
/// between, on a slight curve, slowing near the target, in many small steps — never a jump.
/// </summary>
public static class GlidePlan
{
    public const int MinSteps = 12;

    public static IReadOnlyList<GlideStep> Plan(PointI from, PointI to, Pace pace, Random? random = null)
    {
        random ??= Random.Shared;
        var d = from.DistanceTo(to);
        if (d < 1) return [new GlideStep(to.X, to.Y, pace.StepMs)];

        // Duration grows with distance (a short hop is quicker than a sweep across the screen).
        var duration = pace.AcrossMs * (0.35 + 0.65 * Math.Sqrt(Math.Min(d, 4 * Pace.AcrossPx) / Pace.AcrossPx));
        var steps = Math.Max(MinSteps, (int)Math.Ceiling(duration / pace.StepMs));
        // Minimum-jerk peaks at 1.875× the average speed: add steps until the longest step is under the cap.
        steps = Math.Max(steps, (int)Math.Ceiling(1.9 * d / pace.MaxStepPx));

        // A slight curve: the control point sits 6–12 % of the distance off the straight line.
        var side = random.Next(2) == 0 ? -1 : 1;
        var bend = d * (0.06 + 0.06 * random.NextDouble()) * side;
        var nx = -(to.Y - from.Y) / d;
        var ny = (to.X - from.X) / d;
        var cx = (from.X + to.X) / 2.0 + nx * bend;
        var cy = (from.Y + to.Y) / 2.0 + ny * bend;

        var result = new List<GlideStep>(steps);
        var stepDelay = Math.Max(1, (int)Math.Round(duration / steps));
        int lastX = from.X, lastY = from.Y;
        for (var i = 1; i <= steps; i++)
        {
            var t = (double)i / steps;
            var s = MinimumJerk(t);
            var u = 1 - s;
            var x = u * u * from.X + 2 * u * s * cx + s * s * to.X;
            var y = u * u * from.Y + 2 * u * s * cy + s * s * to.Y;
            var px = i == steps ? to.X : (int)Math.Round(x);
            var py = i == steps ? to.Y : (int)Math.Round(y);
            if (px == lastX && py == lastY && i != steps) continue;
            result.Add(new GlideStep(px, py, stepDelay));
            lastX = px;
            lastY = py;
        }
        return Split(from, result, pace.MaxStepPx);
    }

    /// <summary>Breaks any step that is still longer than the cap (rounding on a bend) into smaller ones.</summary>
    private static IReadOnlyList<GlideStep> Split(PointI from, List<GlideStep> steps, int cap)
    {
        var output = new List<GlideStep>(steps.Count + 8);
        var prev = from;
        foreach (var s in steps)
        {
            var here = new PointI(s.X, s.Y);
            var len = prev.DistanceTo(here);
            if (len <= cap) { output.Add(s); prev = here; continue; }
            var parts = (int)Math.Ceiling(len / cap);
            for (var k = 1; k <= parts; k++)
            {
                var x = (int)Math.Round(prev.X + (here.X - prev.X) * (double)k / parts);
                var y = (int)Math.Round(prev.Y + (here.Y - prev.Y) * (double)k / parts);
                output.Add(new GlideStep(x, y, Math.Max(1, s.DelayMs / parts)));
            }
            prev = here;
        }
        return output;
    }

    /// <summary>Minimum-jerk position profile: a hand's reach, smooth at both ends, slowest near the target.</summary>
    public static double MinimumJerk(double t) => t * t * t * (10 - 15 * t + 6 * t * t);

    public static double LongestStep(PointI from, IReadOnlyList<GlideStep> steps)
    {
        var prev = from;
        var max = 0.0;
        foreach (var s in steps)
        {
            var here = new PointI(s.X, s.Y);
            max = Math.Max(max, prev.DistanceTo(here));
            prev = here;
        }
        return max;
    }
}

/// <summary>
/// A traced path (D-134): a drag through three or more points follows them in order, along straight
/// lines between them, in small even steps — no bend and no slowing near each point, so a drawn line
/// lands where it was meant. The steps are short enough that the pointer never jumps (R-41).
/// </summary>
public static class PathPlan
{
    /// <summary>The most points one drag takes.</summary>
    public const int MaxPoints = 500;

    /// <summary>The length of one step along the path.</summary>
    public static int StepPx(Pace pace) => pace.Name switch { Names.Watch => 3, Names.Fast => 8, _ => 5 };

    /// <summary>The steps from <paramref name="points"/>[0] (where the pointer already is) through every later point.</summary>
    public static IReadOnlyList<GlideStep> Plan(IReadOnlyList<PointI> points, Pace pace)
    {
        var step = StepPx(pace);
        var result = new List<GlideStep>();
        int lastX = points.Count > 0 ? points[0].X : 0, lastY = points.Count > 0 ? points[0].Y : 0;
        for (var i = 1; i < points.Count; i++)
        {
            var a = points[i - 1];
            var b = points[i];
            var parts = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / step));
            for (var k = 1; k <= parts; k++)
            {
                var x = (int)Math.Round(a.X + (b.X - a.X) * (double)k / parts);
                var y = (int)Math.Round(a.Y + (b.Y - a.Y) * (double)k / parts);
                if (x == lastX && y == lastY) continue;
                result.Add(new GlideStep(x, y, pace.StepMs));
                lastX = x;
                lastY = y;
            }
        }
        return result;
    }
}

/// <summary>A mouse button as the contract names it.</summary>
public enum MouseButton { Left, Right, Middle }

/// <summary>One key event the hands send: a virtual key, or a Unicode character when the layout has no key for it.</summary>
public readonly record struct KeyStroke(int Vk, char Unicode, Mods Mods)
{
    public bool IsUnicode => Vk == 0;
}

/// <summary>How a text is typed key by key (D-9). The layout lookup is an edge, passed in.</summary>
public static class TypingPlan
{
    /// <summary>
    /// <paramref name="keyFor"/> answers the key and modifiers that produce a character on the
    /// keyboard layout in use, or null when there is none.
    /// </summary>
    public static IReadOnlyList<KeyStroke> Plan(string text, Func<char, (int Vk, Mods Mods)?> keyFor)
    {
        var list = new List<KeyStroke>(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\r') { if (i + 1 < text.Length && text[i + 1] == '\n') continue; list.Add(new KeyStroke(0x0D, '\0', Mods.None)); continue; }
            if (c == '\n') { list.Add(new KeyStroke(0x0D, '\0', Mods.None)); continue; }
            if (c == '\t') { list.Add(new KeyStroke(0x09, '\0', Mods.None)); continue; }
            if (char.IsSurrogate(c)) { list.Add(new KeyStroke(0, c, Mods.None)); continue; }
            var k = keyFor(c);
            list.Add(k is { } key && key.Vk != 0 ? new KeyStroke(key.Vk, c, key.Mods) : new KeyStroke(0, c, Mods.None));
        }
        return list;
    }

    /// <summary>The wait before each key: the pace, with a little unevenness, as a person types.</summary>
    public static int DelayMs(Pace pace, Random random) =>
        Math.Max(2, (int)Math.Round(pace.KeyIntervalMs * (0.75 + 0.5 * random.NextDouble())));
}
