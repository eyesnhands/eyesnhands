using System.Globalization;
using System.Runtime.InteropServices;

namespace Body.Setup;

/// <summary>
/// What setup reads about this PC (01 §2, 03 §11): the screens and their scaling, the keyboard layout,
/// the language, and whether Windows' text reader has a language here. It is shown, never stored: the
/// host reads it all again at every start, so nothing about any PC is built into the installer.
/// </summary>
internal static class ThisPc
{
    public static string Describe()
    {
        var parts = new List<string>();
        try
        {
            var screens = Screen.AllScreens;
            parts.Add($"{screens.Length} screen{(screens.Length == 1 ? "" : "s")} (" +
                      string.Join(", ", screens.Select(s => $"{s.Bounds.Width}×{s.Bounds.Height} at {ScaleOf(s)}%")) + ")");
        }
        catch (Exception) { parts.Add("screens: not readable now"); }
        try { parts.Add("keyboard " + InputLanguage.CurrentInputLanguage.LayoutName); } catch (Exception) { }
        parts.Add("language " + CultureInfo.CurrentUICulture.Name);
        parts.Add("text reader " + TextReaderLanguages());
        return "This PC: " + string.Join(" · ", parts);
    }

    private static int ScaleOf(Screen s)
    {
        try
        {
            var centre = new Point(s.Bounds.Left + s.Bounds.Width / 2, s.Bounds.Top + s.Bounds.Height / 2);
            var monitor = MonitorFromPoint(centre, 2);
            if (GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0) return (int)Math.Round(dpi * 100 / 96.0);
        }
        catch (Exception) { }
        return 100;
    }

    /// <summary>Finding words on the screen needs a text recognition language in Windows.</summary>
    private static string TextReaderLanguages()
    {
        try
        {
            var langs = Windows.Media.Ocr.OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag).ToList();
            if (langs.Count == 0) return "none (finding words on the screen needs a Windows language with text recognition)";
            return Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages() is null
                ? "none for your languages (" + string.Join(", ", langs) + " installed)"
                : string.Join(", ", langs);
        }
        catch (Exception) { return "unknown"; }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Point pt, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);
}
