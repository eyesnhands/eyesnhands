using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Body.Core;
using Body.Host.Ui;
using Microsoft.Win32;

namespace Body.Host;

internal static class Program
{
    public static string Version =>
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";

    private static readonly ManualResetEventSlim Quit = new();

    private static int Main(string[] args)
    {
        Native.SetProcessDpiAwarenessContext(Native.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        Native.timeBeginPeriod(1);
        var paths = HostPaths.Resolve();

        // One copy only (Job 7): a second start simply leaves.
        using var single = new Mutex(true, @"Local\" + paths.PipeName, out var first);
        if (!first) return 0;

        if (QuitMarker.SaysStayDown(paths)) return 0;

        paths.Prepare(null);
        var log = new HostLog(paths.LogFile);
        log.Info($"host {Version} starting; admin rights: {HostPaths.IsElevated()}; developer copy: {paths.Dev}");
        if (!paths.Dev) paths.Prepare(log);

        var store = new FileStore(paths);
        var recordings = new RecordingStore(paths.PrivateDir);
        var work = new WorkFolder(paths.WorkRoot);
        var desktop = new Desktop(log);
        var signals = new Signals();

        // The listener first: the kill switch listens whenever the host runs (INV-3).
        var listener = new Listener(signals, log);
        listener.Start();

        var uiRef = new UiThreadRef();
        HostUi? ui = null;
        BodyEngine? engine = null;
        var uiThread = new UiThread(() => ui = new HostUi(uiRef, () => MenuEntries(engine!, paths, log)).Build());
        uiRef.Thread = uiThread;
        uiThread.Start();

        var hands = new Hands((show, at) => ui!.Ring(show, at));
        var reader = new TextReader(log);
        var earsLink = new EarsLink();
        hands.ReleaseStuck();

        engine = new BodyEngine(new EngineEdges
        {
            Desktop = desktop,
            Ui = ui!,
            Store = store,
            Work = work,
            Log = log,
            Power = new Power(uiThread.Post),
            Hands = hands,
            Listener = listener,
            Signals = signals,
            Reader = reader,
            Recordings = recordings,
            Ears = earsLink,
        }, new BodyPaths(paths.Notebook, paths.WorkRoot, paths.DataRoot), Version);

        engine.Start();
        work.ClearLeftovers(engine.StateSnapshot().Run?.Id);

        // The owner's real keys and clicks reach the engine through the listener only (INV-1).
        listener.SetKeys(engine.Settings.Keys);
        listener.OnKillSwitch = () => engine.KillSwitch();
        listener.OnRearm = () => engine.Rearm();
        listener.OnHotZone = id =>
        {
            switch (id)
            {
                case "light-handle": ui!.ShowMenuAtPointer(); break;
                case "card-yes": engine.OwnerSaid("yes"); break;
                case "card-no": engine.OwnerSaid("no"); break;
            }
        };
        listener.OnChord = chord =>
        {
            if (chord is "yes" or "no") engine.OwnerSaid(chord);
            else if (chord == "pause") engine.PauseKey();
        };
        listener.OnGiveWay = () => engine.GiveWay();
        ui!.LastClickWasReal = () => listener.LastPressWasReal;
        WordsWindowOpener = () => ui.ShowWords(listener);
        RoutinesWindowOpener = () => ui.ShowRoutines(engine);
        OwnerUi = ui;
        ui.ZonesChanged = zones => listener.SetHotZones(zones.Select(z => new Listener.HotZone(z.Rect.X, z.Rect.Y, z.Rect.Width, z.Rect.Height, z.Id)));
        Wiring.Connect(engine, listener, ui, desktop, log);

        // The ears worker (Job 3): started with the host, at a lower priority.
        var ears = new EarsHost(engine, log, Path.GetDirectoryName(paths.EarsExe)!, paths.ModelsDir, engine.WordListPrompt);
        earsLink.Target = ears;
        ears.Start();
        ui.WordsSource = engine;

        // The watcher (Job 2): real input only, from the listener.
        var watcher = new WatcherHost(recordings, engine, desktop, reader, signals, log);
        var lastTouch = 0L;
        listener.OnReal = e =>
        {
            watcher.OnReal(e);
            // In an away session the owner's real input restarts the five quiet minutes (R-9).
            if (signals.AwayOn && Environment.TickCount64 - lastTouch > 500)
            {
                lastTouch = Environment.TickCount64;
                engine.OwnerTouched();
            }
        };
        watcher.Start();

        // Windows locking, signing out or restarting ends an away session as blocked (E40).
        SystemEvents.SessionSwitch += (_, e) =>
        {
            if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionLogoff) engine.SessionLocked();
        };

        // The listener's minute check (03 §6, E8).
        using var minute = new System.Threading.Timer(_ =>
        {
            try
            {
                var lii = new Native.LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<Native.LASTINPUTINFO>() };
                if (!Native.GetLastInputInfo(ref lii)) return;
                var nowTick = Native.GetTickCount();
                var now64 = Environment.TickCount64;
                var windowsLast = now64 - (uint)(nowTick - lii.dwTime);
                var listenerLast = now64 - (uint)(nowTick - listener.LastEventTick);
                engine.MinuteCheck(windowsLast, listenerLast, Desktop.SessionLocked() == true);
            }
            catch (Exception ex) { log.Error($"minute check: {ex.GetType().Name}"); }
        }, null, 60_000, 60_000);

        PipeServer server;
        try
        {
            server = new PipeServer(paths.PipeName, paths.UserSid, engine.HandleAsync, log);
            server.Start();
        }
        catch (Exception ex)
        {
            log.Error($"channel: cannot open ({ex.Message}); leaving");
            uiThread.Quit();
            return 1;
        }

        using var tick = new System.Threading.Timer(_ =>
        {
            try { engine.Tick(); } catch (Exception ex) { log.Error($"tick: {ex.GetType().Name}: {ex.Message}"); }
        }, null, 5_000, 5_000);

        SystemEvents.DisplaySettingsChanged += (_, _) => engine.ScreensMayHaveChanged();
        SystemEvents.SessionEnding += (_, _) =>
        {
            engine.SessionLocked();
            Quit.Set();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Quit.Set();

        using var settingsWatch = WatchSettings(paths, () => Wiring.SettingsChanged(engine, listener), log);

        log.Info($"host ready; mode {engine.Mode}");
        Quit.Wait();

        // Shutdown order (03c): the hands let go first, the listener stops last.
        log.Info("host stopping");
        signals.StopNow = true;
        hands.ReleaseAll();
        server.Dispose();
        ears.Dispose();
        watcher.Dispose();
        uiThread.Quit();
        listener.Dispose();
        uiThread.Join(TimeSpan.FromSeconds(3));
        log.Info("host stopped");
        return 0;
    }

    private static FileSystemWatcher? WatchSettings(HostPaths paths, Action changed, IBodyLog log)
    {
        try
        {
            var w = new FileSystemWatcher(paths.PublicDir, "settings.json") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName };
            var debounce = new System.Threading.Timer(_ => changed());
            w.Changed += (_, _) => debounce.Change(500, Timeout.Infinite);
            w.Created += (_, _) => debounce.Change(500, Timeout.Infinite);
            w.Renamed += (_, _) => debounce.Change(500, Timeout.Infinite);
            w.EnableRaisingEvents = true;
            return w;
        }
        catch (Exception ex)
        {
            log.Error($"settings: cannot watch for changes ({ex.GetType().Name})");
            return null;
        }
    }

    /// <summary>The light's menu (U8). Entries are added by each backlog item as it lands.</summary>
    private static IReadOnlyList<MenuEntry> MenuEntries(BodyEngine engine, HostPaths paths, IBodyLog log) =>
    [
        new("Re-arm", () => engine.Rearm(), Visible: () => engine.IsStopped),
        new("-", () => { }, Visible: () => engine.IsStopped),
        new("Start watching", () => engine.LearnStart(byOwner: true), Visible: () => !engine.IsStopped && !engine.LearnIsOn),
        new("Stop watching", () => engine.LearnStop(), Visible: () => !engine.IsStopped && engine.LearnIsOn),
        new("Pause watching and hearing", () => engine.PauseKey(), Visible: () => !engine.IsStopped && engine.LearnIsOn && !engine.WatchPaused),
        new("Carry on watching and hearing", () => engine.PauseKey(), Visible: () => !engine.IsStopped && engine.WatchPaused),
        new("Ears on", () => engine.SetEarsByOwner(true), Visible: () => !engine.IsStopped && !engine.EarsOn),
        new("Ears off", () => engine.SetEarsByOwner(false), Visible: () => !engine.IsStopped && engine.EarsOn),
        new("Show the words", () => WordsWindowOpener?.Invoke()),
        new("Routines", () => RoutinesWindowOpener?.Invoke()),
        new("-", () => { }),
        new("Open the notebook", () =>
        {
            if (Directory.Exists(paths.Notebook)) Process.Start(new ProcessStartInfo("explorer.exe", $"\"{paths.Notebook}\"") { UseShellExecute = true });
        }),
        new("Settings", () => OpenSettings(paths, log)),
        new("-", () => { }),
        new("Quit eyesNhands (Esc three times stops listening)", () =>
        {
            var ok = MessageBox.Show(
                "Quit eyesNhands until you sign in again?\n\nWhile it is off, Esc three times does nothing and Claude has no eyes or hands.",
                "eyesNhands", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2,
                MessageBoxOptions.DefaultDesktopOnly);
            if (ok != DialogResult.OK) return;
            log.Info("the owner quit the host from the menu");
            QuitMarker.Write(paths);
            Quit.Set();
        }),
    ];

    public static Action? WordsWindowOpener;
    /// <summary>U8 *Routines* opens U11 (D-137; it replaced the *Jobs and trust* notice).</summary>
    public static Action? RoutinesWindowOpener;
    public static IOwnerUi? OwnerUi;

    /// <summary>The settings page opens in Notepad with the host's rights, so only the owner, by a real click, can change it.</summary>
    private static void OpenSettings(HostPaths paths, IBodyLog log)
    {
        var file = Places.SettingsFile(paths.DataRoot);
        try { Process.Start(new ProcessStartInfo("notepad.exe", $"\"{file}\"") { UseShellExecute = false }); }
        catch (Exception ex) { log.Error($"settings: cannot open the editor ({ex.GetType().Name})"); }
    }
}

/// <summary>
/// "Quit" means until the next sign-in, although the sign-in task checks every minute: a marker in the
/// owner's folder says so. <c>body host start</c> removes it.
/// </summary>
internal static class QuitMarker
{
    public static string File(HostPaths paths) => Path.Combine(Path.GetDirectoryName(paths.WorkRoot)!, "quit-until-sign-in");

    public static void Write(HostPaths paths)
    {
        try { System.IO.File.WriteAllText(File(paths), DateTime.UtcNow.ToString("O")); } catch (IOException) { }
    }

    public static bool SaysStayDown(HostPaths paths)
    {
        var f = File(paths);
        if (!System.IO.File.Exists(f)) return false;
        try
        {
            var quitAt = DateTime.Parse(System.IO.File.ReadAllText(f).Trim(), null, System.Globalization.DateTimeStyles.RoundtripKind);
            var signIn = SignInTime();
            if (signIn is { } s && quitAt > s) return true;
            if (signIn is null && DateTime.UtcNow - quitAt < TimeSpan.FromHours(12)) return true;
            System.IO.File.Delete(f);
        }
        catch (Exception) { try { System.IO.File.Delete(f); } catch (IOException) { } }
        return false;
    }

    [DllImport("wtsapi32.dll")]
    private static extern bool WTSQuerySessionInformation(IntPtr server, int session, int infoClass, out IntPtr buffer, out int bytes);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);

    /// <summary>When the owner signed in to this Windows session (WTSSessionInfo → LogonTime).</summary>
    private static DateTime? SignInTime()
    {
        const int WTSSessionInfo = 24;
        if (!WTSQuerySessionInformation(IntPtr.Zero, -1, WTSSessionInfo, out var buf, out var bytes) || buf == IntPtr.Zero) return null;
        try
        {
            if (bytes < 216) return null;
            var logon = Marshal.ReadInt64(buf, 200);
            if (logon <= 0) return null;
            var t = DateTime.FromFileTimeUtc(logon);
            return t > DateTime.UtcNow.AddYears(-1) && t <= DateTime.UtcNow.AddMinutes(5) ? t : null;
        }
        finally { WTSFreeMemory(buf); }
    }
}

/// <summary>The engine's way to the ears worker, set once the ears host exists (they need each other).</summary>
internal sealed class EarsLink : IEars
{
    public IEars? Target { get; set; }
    public void Send(System.Text.Json.Nodes.JsonObject command) => Target?.Send(command);
}
