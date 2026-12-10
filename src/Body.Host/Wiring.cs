using Body.Core;
using Body.Host.Ui;

namespace Body.Host;

/// <summary>
/// Connects the listener's real input to the engine's rules as backlog items land: giving way and the
/// owner's answers (BL-1.3), the pause key and the watcher (BL-2.1).
/// </summary>
internal static class Wiring
{
    public static void Connect(BodyEngine engine, Listener listener, HostUi ui, Desktop desktop, IBodyLog log)
    {
    }

    /// <summary>After the owner changed the settings page: the engine reads it again and the listener takes the new keys.</summary>
    public static void SettingsChanged(BodyEngine engine, Listener listener)
    {
        engine.ReloadSettings();
        listener.SetKeys(engine.Settings.Keys);
    }
}
