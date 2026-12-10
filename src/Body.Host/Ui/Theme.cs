using Body.Core;
using Microsoft.Win32;

namespace Body.Host.Ui;

/// <summary>Colours follow the light or dark setting of Windows; each state has its own colour and word (05 §1).</summary>
internal static class Theme
{
    public static bool Dark
    {
        get
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
            }
            catch (Exception) { return false; }
        }
    }

    public static Color Back => Dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(250, 250, 250);
    public static Color Fore => Dark ? Color.FromArgb(240, 240, 240) : Color.FromArgb(24, 24, 24);
    public static Color Subtle => Dark ? Color.FromArgb(170, 170, 170) : Color.FromArgb(90, 90, 90);
    public static Color Edge => Dark ? Color.FromArgb(80, 80, 80) : Color.FromArgb(200, 200, 200);

    public static readonly Color Grey = Color.FromArgb(134, 142, 150);
    public static readonly Color Red = Color.FromArgb(224, 49, 49);
    public static readonly Color Green = Color.FromArgb(47, 158, 68);
    public static readonly Color Amber = Color.FromArgb(240, 140, 0);
    public static readonly Color Purple = Color.FromArgb(112, 72, 232);
    public static readonly Color StopRed = Color.FromArgb(201, 42, 42);

    public static Color DotOf(LightState s) => s switch
    {
        LightState.Ready => Grey,
        LightState.LearnWatching or LightState.LearnPaused => Red,
        LightState.Action => Green,
        LightState.Interaction or LightState.Waiting or LightState.GaveWay => Amber,
        LightState.Autonomous => Purple,
        LightState.Stopped or LightState.Fault => StopRed,
        _ => Grey,
    };

    public static Font UiFont(float size, FontStyle style = FontStyle.Regular) => new("Segoe UI", size, style, GraphicsUnit.Point);
}
