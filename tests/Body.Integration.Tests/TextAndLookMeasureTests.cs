using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text;
using Body.Core;
using Body.Host;
using Body.Tests;

namespace Body.Integration;

/// <summary>
/// Build checks C-8 (the text reader on small text) and C-1's first half (how far a window look can
/// shrink and stay readable), on a window drawn the way Windows draws its own: Segoe UI at 9 point,
/// at 100 % and at 150 % scaling. With EYESNHANDS_SNAPSHOT_DIR set, the pictures and the numbers are
/// written there for a person (or Claude) to look at.
/// </summary>
public sealed class TextAndLookMeasureTests
{
    private static readonly string? Out = Environment.GetEnvironmentVariable("EYESNHANDS_SNAPSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static readonly string[] Menu = ["File", "Home", "Insert", "Draw", "Page Layout", "Formulas", "Data", "Review", "View", "Help"];
    private static readonly string[] Folders = ["Inbox", "Drafts", "Sent Items", "Deleted Items", "Archive", "Conversation History", "Junk Email", "Outbox", "Search Folders"];
    private static readonly string[] People = ["Bluebell Logistics", "Harbour Print", "Greenfield Builders", "Apex Supplies", "Riverside Dental", "Oakwood Joinery", "Northwind Traders"];
    private static readonly string[] States = ["Paid", "Overdue", "Sent", "Draft", "Disputed"];

    /// <summary>Draws a maximised app window. Returns the words drawn at 9 point and at 8 point.</summary>
    private static Bitmap Window(int width, int height, float scale, List<string> nine, List<string> eight)
    {
        var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        int Px(double v) => (int)Math.Round(v * scale);
        using var ui = new Font("Segoe UI", 12f * scale, FontStyle.Regular, GraphicsUnit.Pixel);       // 9 pt at 96 dpi
        using var small = new Font("Segoe UI", 32f / 3f * scale, FontStyle.Regular, GraphicsUnit.Pixel); // 8 pt
        var bar = Color.FromArgb(32, 32, 32);
        var pane = Color.FromArgb(243, 243, 243);

        void Text(string s, Font f, int x, int y, Color fore, Color back, List<string> into)
        {
            TextRenderer.DrawText(g, s, f, new Point(x, y), fore, back, TextFormatFlags.NoPadding);
            into.AddRange(s.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        using (var b = new SolidBrush(bar)) g.FillRectangle(b, 0, 0, width, Px(32));
        Text("Quarterly report — Excel", ui, Px(12), Px(8), Color.White, bar, nine);
        var x = Px(12);
        foreach (var m in Menu)
        {
            Text(m, ui, x, Px(42), Color.Black, Color.White, nine);
            x += TextRenderer.MeasureText(m, ui, Size.Empty, TextFormatFlags.NoPadding).Width + Px(18);
        }
        using (var b = new SolidBrush(pane)) g.FillRectangle(b, 0, Px(68), Px(220), height - Px(68));
        var y = Px(80);
        foreach (var f in Folders)
        {
            Text(f, ui, Px(16), y, Color.Black, pane, nine);
            y += Px(26);
        }
        var row = 0;
        for (y = Px(80); y < height - Px(60); y += Px(24), row++)
        {
            var cells = new[]
            {
                $"INV-{20431 + row}", People[row % People.Length], $"{(row % 28) + 1:00}/11/2026",
                $"£{1245 + row * 37:N0}.00", States[row % States.Length], $"Due in {(row % 9) + 2} days",
            };
            var cx = Px(240);
            foreach (var c in cells)
            {
                if (cx > width - Px(160)) break;
                Text(c, ui, cx, y, Color.Black, Color.White, nine);
                cx += Px(190);
            }
        }
        using (var b = new SolidBrush(pane)) g.FillRectangle(b, 0, height - Px(26), width, Px(26));
        Text("Ready   Average: 412.5   Count: 24   Sum: 9,900.00   Zoom 100%", small, Px(12), height - Px(21), Color.FromArgb(60, 60, 60), pane, eight);
        return bmp;
    }

    private static string Clean(string w) => w.Trim('.', ',', ':', ';', '(', ')', '—', '-').ToLowerInvariant();

    /// <summary>The share of the drawn words that the reader gave back exactly.</summary>
    private static double Score(IEnumerable<string> drawn, IEnumerable<TextLine> read)
    {
        var got = read.SelectMany(l => l.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Select(Clean).Where(w => w.Length > 0).GroupBy(w => w).ToDictionary(g => g.Key, g => g.Count());
        var want = drawn.Select(Clean).Where(w => w.Length > 0).ToList();
        var hit = 0;
        foreach (var w in want)
            if (got.TryGetValue(w, out var n) && n > 0) { got[w] = n - 1; hit++; }
        return want.Count == 0 ? 1 : (double)hit / want.Count;
    }

    private static List<string> Misses(IEnumerable<string> drawn, IEnumerable<TextLine> read)
    {
        var got = read.SelectMany(l => l.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Select(Clean).Where(w => w.Length > 0).GroupBy(w => w).ToDictionary(g => g.Key, g => g.Count());
        var missed = new List<string>();
        foreach (var w in drawn.Select(Clean).Where(w => w.Length > 0))
            if (got.TryGetValue(w, out var n) && n > 0) got[w] = n - 1;
            else missed.Add(w);
        return missed;
    }

    private static readonly StringBuilder Notes = new();

    private static void Note(string line)
    {
        lock (Notes)
        {
            Notes.AppendLine(line);
            if (Out is not null) File.WriteAllText(Path.Combine(Out, "measurements.txt"), Notes.ToString());
        }
    }

    [Theory]
    [InlineData(1920, 1080, 1.0f)]
    [InlineData(2560, 1440, 1.5f)]
    public void The_text_reader_reads_9_point_interface_text_at_true_size(int width, int height, float scale)
    {
        var reader = new Body.Host.TextReader(new ListLog());
        using var probe = new Bitmap(10, 10);
        if (Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages() is null) return; // no text recognition language here
        reader.ReadPicture(probe); // warm up
        var nine = new List<string>();
        var eight = new List<string>();
        using var window = Window(width, height, scale, nine, eight);
        var sw = Stopwatch.StartNew();
        var lines = reader.ReadPicture(window);
        sw.Stop();
        // Plain words (labels, menus, names) are what find mostly aims at; codes and amounts are scored apart.
        var plain = nine.Where(w => w.All(char.IsLetter)).ToList();
        var codes = nine.Where(w => w.StartsWith("INV-", StringComparison.Ordinal)).Distinct().ToList();
        var money = nine.Where(w => w.StartsWith('£')).Distinct().ToList();
        var plainScore = Score(plain, lines);
        var codesFound = codes.Count(c => FindRules.Match(lines, c).Count > 0) / (double)Math.Max(1, codes.Count);
        var moneyFound = money.Count(c => FindRules.Match(lines, c).Count > 0) / (double)Math.Max(1, money.Count);
        Note($"C-8 {width}×{height} at {scale * 100:0}%: whole window read in {sw.Elapsed.TotalSeconds:0.00} s; " +
             $"plain 9-point words read exactly {plainScore:P1} ({plain.Count}); all 9-point words {Score(nine, lines):P1}; 8-point words {Score(eight, lines):P1}; " +
             $"find locates {codesFound:P0} of the invoice codes and {moneyFound:P0} of the amounts");
        Note("   misread or missing: " + string.Join(", ", Misses(nine, lines).GroupBy(w => w).OrderByDescending(g => g.Count()).Take(12).Select(g => $"{g.Key}×{g.Count()}")));
        Note("   amounts as read: " + string.Join(" | ", lines.Select(l => l.Text).Where(t => t.Contains(",2", StringComparison.Ordinal) || t.Contains(".00", StringComparison.Ordinal)).Take(8)));
        if (Out is not null) window.Save(Path.Combine(Out, $"c8-{width}x{height}.png"), ImageFormat.Png);
        Assert.True(plainScore >= 0.95, $"only {plainScore:P1} of the plain 9-point words were read");
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5), $"a whole window took {sw.Elapsed.TotalSeconds:0.0} s");
    }

    /// <summary>
    /// C-1, read blind: a maximised 150 % window full of made-up words and numbers nobody has seen,
    /// shrunk as a window look is. Its true text goes to a separate file, to be opened only after the
    /// picture has been read.
    /// </summary>
    [Fact]
    public void A_window_of_unknown_words_for_reading_blind()
    {
        if (Out is null) return;
        var rnd = new Random(Environment.TickCount);
        const string cons = "bcdfghjklmnprstvwz", vows = "aeiou";
        string Word(int syllables) => string.Concat(Enumerable.Range(0, syllables).Select(_ => $"{cons[rnd.Next(cons.Length)]}{vows[rnd.Next(vows.Length)]}"));
        string Cap(string w) => char.ToUpperInvariant(w[0]) + w[1..];
        var truth = new StringBuilder();
        using var bmp = new Bitmap(2560, 1440, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.White);
            using var ui = new Font("Segoe UI", 18f, FontStyle.Regular, GraphicsUnit.Pixel); // 9 pt at 150 %
            var menu = Enumerable.Range(0, 9).Select(_ => Cap(Word(2 + rnd.Next(2)))).ToList();
            var x = 18;
            foreach (var m in menu)
            {
                TextRenderer.DrawText(g, m, ui, new Point(x, 20), Color.Black, Color.White, TextFormatFlags.NoPadding);
                x += TextRenderer.MeasureText(m, ui, Size.Empty, TextFormatFlags.NoPadding).Width + 27;
            }
            truth.AppendLine("menu: " + string.Join("  ", menu));
            for (var row = 0; row < 36; row++)
            {
                var cells = new[]
                {
                    $"{Word(1).ToUpperInvariant()}-{rnd.Next(10000, 99999)}", $"{Cap(Word(2))} {Cap(Word(3))}", $"{rnd.Next(1, 29):00}/{rnd.Next(1, 13):00}/20{rnd.Next(20, 30)}",
                    $"£{rnd.Next(100, 9999):N0}.{rnd.Next(0, 100):00}", Cap(Word(2)), $"{Cap(Word(1))} {rnd.Next(2, 40)} {Word(2)}",
                };
                var cx = 60;
                foreach (var c in cells)
                {
                    TextRenderer.DrawText(g, c, ui, new Point(cx, 70 + row * 36), Color.Black, Color.White, TextFormatFlags.NoPadding);
                    cx += 300;
                }
                truth.AppendLine($"row {row + 1}: " + string.Join(" | ", cells));
            }
        }
        var fit = LookRules.FitFor(Names.Window, new RectI(0, 0, 2560, 1440));
        using (var look = Desktop.Shrink(bmp, fit)) look.Save(Path.Combine(Out, "blind-look.png"), ImageFormat.Png);
        using (var three = Desktop.Shrink(bmp, new SizeI(2560 / 3, 1440 / 3))) three.Save(Path.Combine(Out, "blind-3x.png"), ImageFormat.Png);
        using (var four = Desktop.Shrink(bmp, new SizeI(2560 / 4, 1440 / 4))) four.Save(Path.Combine(Out, "blind-4x.png"), ImageFormat.Png);
        File.WriteAllText(Path.Combine(Out, "blind-truth.txt"), truth.ToString());
    }

    [Fact]
    public void Window_looks_of_a_maximised_150_percent_window_at_each_shrink()
    {
        if (Out is null) return; // pictures for a person to judge; nothing to assert without one
        var reader = new Body.Host.TextReader(new ListLog());
        var nine = new List<string>();
        using var window = Window(2560, 1440, 1.5f, nine, []);
        var fit = LookRules.FitFor(Names.Window, new RectI(0, 0, 2560, 1440));
        var sizes = new List<(string Name, SizeI Size)> { ($"window-look-{fit.Width}x{fit.Height}", fit) };
        foreach (var factor in new[] { 1.5, 2.0, 2.5, 3.0 })
            sizes.Add(($"shrink-{factor:0.0}x", new SizeI((int)(2560 / factor), (int)(1440 / factor))));
        foreach (var (name, size) in sizes)
        {
            using var shrunk = Desktop.Shrink(window, size);
            shrunk.Save(Path.Combine(Out, $"c1-{name}.png"), ImageFormat.Png);
            var score = Score(nine, reader.ReadPicture(shrunk));
            Note($"C-1 {name}: {size.Width}×{size.Height}, {2560.0 / size.Width:0.00}× smaller, {LookRules.Tokens(size.Width, size.Height)} tokens; the text reader still reads {score:P0} of the 9-point words");
        }
    }
}
