using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using Body.Core;

namespace Body.Host;

internal enum RealKind { Key, Move, Button, Wheel }

/// <summary>One event from the owner's real keyboard or mouse, handed on by the listener.</summary>
internal readonly record struct RealInput(RealKind Kind, int Vk, bool Down, Mods Mods, int X, int Y, int Delta, bool Repeat, long Time);

/// <summary>
/// The listener (Job 1, 03 §6): every real key and mouse event, in every mode, for as long as the host
/// runs (INV-3). Its hook procedures answer Windows at once: they only classify, count, set flags and
/// queue — never a file, a picture or text (B-2). A dispatcher thread does the rest.
/// </summary>
internal sealed unsafe class Listener : IListenerControl, IDisposable
{
    public const long ProbeTag = 0xB0D2_0000L;

    private readonly Signals _signals;
    private readonly IBodyLog _log;
    private readonly Thread _thread;
    private readonly Thread _dispatcher;
    private readonly ConcurrentQueue<Action> _work = new();
    private readonly AutoResetEvent _workReady = new(false);
    private readonly ManualResetEventSlim _started = new();
    private readonly ManualResetEventSlim _restored = new();
    private uint _threadId;
    private IntPtr _kbHook, _msHook;
    private readonly Native.LowLevelProc _kbProc, _msProc;
    private readonly EscCounter _esc = new();
    private readonly GiveWayRule _giveWay = new();
    private volatile bool _quit;

    // What the hooks read; written from other threads as whole values.
    private volatile HotZone[] _hotZones = [];
    private volatile KeyChord?[] _chords = [null, null, null, null];
    private volatile int _probeHeard;
    private int _probeCounter;

    // Real modifier keys, tracked from real events only.
    private bool _ctrl, _alt, _shift, _win;
    private bool _swallowUp;
    private readonly HashSet<int> _swallowedKeys = [];

    /// <summary>When the listener last heard any event (Windows' tick count).</summary>
    public uint LastEventTick { get; private set; }
    /// <summary>Was the last key or button press the owner's own? (For menu entries: INV-1.)</summary>
    public bool LastPressWasReal { get; private set; } = true;

    public Action? OnKillSwitch { get; set; }
    public Action? OnRearm { get; set; }
    public Action<string>? OnChord { get; set; }
    public Action<string>? OnHotZone { get; set; }
    public Action<RealInput>? OnReal { get; set; }
    public Action? OnGiveWay { get; set; }
    /// <summary>The yes and no keys are answers (and do not reach the app in front) while a question shows or the run is paused.</summary>
    private bool YesNoLive => _signals.QuestionShowing || _signals.RunPaused;
    /// <summary>The pause key is live in Learn mode, or while paused.</summary>
    private bool PauseLive => _signals.PauseLive;
    /// <summary>When true, sent input is dropped because a window of the body that takes real input only is open.</summary>
    public volatile bool GuardSentInput;
    /// <summary>Real mouse moves are handed on while the watcher is on (it notes that the owner is there).</summary>
    private bool WantMoves => _signals.WatchingOn;

    public sealed record HotZone(int X, int Y, int Width, int Height, string Id)
    {
        public bool Contains(int x, int y) => x >= X && y >= Y && x < X + Width && y < Y + Height;
    }

    public Listener(Signals signals, IBodyLog log)
    {
        _signals = signals;
        _log = log;
        _kbProc = KeyboardProc;
        _msProc = MouseProc;
        _thread = new Thread(Loop) { IsBackground = true, Name = "eyesNhands listener", Priority = ThreadPriority.Highest };
        _dispatcher = new Thread(Dispatch) { IsBackground = true, Name = "eyesNhands listener dispatch", Priority = ThreadPriority.AboveNormal };
    }

    public void Start()
    {
        _dispatcher.Start();
        _thread.Start();
        _started.Wait(5000);
    }

    public void SetHotZones(IEnumerable<HotZone> zones) => _hotZones = [.. zones];

    /// <summary>The owner's keys from the settings (05 §2): yes, no, pause, re-arm.</summary>
    public void SetKeys(KeySettings keys) => _chords =
    [
        KeyChord.TryParse(keys.Yes, out var y) ? y : null,
        KeyChord.TryParse(keys.No, out var n) ? n : null,
        KeyChord.TryParse(keys.Pause, out var p) ? p : null,
        KeyChord.TryParse(keys.Rearm, out var r) ? r : null,
    ];

    // ───────────── the listener thread ─────────────

    private void Loop()
    {
        _threadId = Native.GetCurrentThreadId();
        Install();
        Native.PostThreadMessage(_threadId, Native.WM_APP + 9, IntPtr.Zero, IntPtr.Zero); // make sure the queue exists
        _started.Set();
        while (!_quit && Native.GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            if (msg.message == Native.WM_APP + 1)
            {
                Uninstall();
                Install();
                _restored.Set();
            }
        }
        Uninstall();
    }

    private void Install()
    {
        var module = Native.GetModuleHandle(null);
        _kbHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _kbProc, module, 0);
        _msHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, _msProc, module, 0);
        if (_kbHook == IntPtr.Zero || _msHook == IntPtr.Zero)
            _log.Error($"listener: could not install the hooks (error {Marshal.GetLastWin32Error()})");
        else
            _log.Info("listener: hooks installed");
    }

    private void Uninstall()
    {
        if (_kbHook != IntPtr.Zero) Native.UnhookWindowsHookEx(_kbHook);
        if (_msHook != IntPtr.Zero) Native.UnhookWindowsHookEx(_msHook);
        _kbHook = _msHook = IntPtr.Zero;
    }

    private void Queue(Action a)
    {
        _work.Enqueue(a);
        _workReady.Set();
    }

    private void Dispatch()
    {
        while (!_quit)
        {
            _workReady.WaitOne(250);
            while (_work.TryDequeue(out var a))
            {
                try { a(); }
                catch (Exception ex) { _log.Error($"listener dispatch: {ex.GetType().Name}: {ex.Message}"); }
            }
        }
    }

    private Mods HeldMods() => (_ctrl ? Mods.Ctrl : 0) | (_alt ? Mods.Alt : 0) | (_shift ? Mods.Shift : 0) | (_win ? Mods.Win : 0);

    // ───────────── the hook procedures: fast, no slow work (B-2) ─────────────

    private IntPtr KeyboardProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code < 0) return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        var k = (Native.KBDLLHOOKSTRUCT*)lParam;
        LastEventTick = k->time;
        var msg = (int)wParam;
        var down = msg is Native.WM_KEYDOWN or Native.WM_SYSKEYDOWN;
        var injected = !InputOrigin.IsReal((k->flags & Native.LLKHF_INJECTED) != 0, (k->flags & Native.LLKHF_LOWER_IL_INJECTED) != 0);
        var vk = (int)k->vkCode;

        if (injected)
        {
            var extra = k->dwExtraInfo.ToInt64();
            if (InputOrigin.IsOurs(extra))
            {
                var seq = InputOrigin.SeqOf(extra);
                if (seq != 0) _signals.HeardSeq = seq;
            }
            if (down) LastPressWasReal = false;
            // While Stopped, input sent by any program is dropped (D-30, INV-2).
            if (_signals.Stopped || GuardSentInput || SentAtGuarded(true, 0, 0)) return 1;
            return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        // Real input from here on.
        var modOf = KeyChord.ModOfVk(vk);
        if (modOf != Mods.None)
        {
            switch (modOf)
            {
                case Mods.Ctrl: _ctrl = down; break;
                case Mods.Alt: _alt = down; break;
                case Mods.Shift: _shift = down; break;
                case Mods.Win: _win = down; break;
            }
        }
        if (down) LastPressWasReal = true;

        if (vk == KeyChord.VkEscape && _esc.OnEsc(down, k->time))
        {
            // Stop the hands before their next event: the flag is set right here, in the hook (R-5).
            _signals.StopNow = true;
            Queue(() => OnKillSwitch?.Invoke());
        }

        var repeat = false;
        if (down && modOf == Mods.None)
        {
            if (_swallowedKeys.Contains(vk)) return 1; // a held chord key repeating
            var held = HeldMods();
            var chords = _chords;
            if (chords[3] is { } rearm && rearm.Matches(held, vk) && _signals.Stopped)
            {
                _swallowedKeys.Add(vk);
                Queue(() => OnRearm?.Invoke());
                return 1;
            }
            if (YesNoLive && chords[0] is { } yes && yes.Matches(held, vk)) { _swallowedKeys.Add(vk); Queue(() => OnChord?.Invoke("yes")); return 1; }
            if (YesNoLive && chords[1] is { } no && no.Matches(held, vk)) { _swallowedKeys.Add(vk); Queue(() => OnChord?.Invoke("no")); return 1; }
            if (PauseLive && chords[2] is { } pause && pause.Matches(held, vk)) { _swallowedKeys.Add(vk); Queue(() => OnChord?.Invoke("pause")); return 1; }
        }
        else if (!down && _swallowedKeys.Remove(vk))
        {
            // The key-up of a chord whose key-down was swallowed is swallowed too, so no app sees half a key.
            return 1;
        }

        // The owner pressed a key during a run: give way (R-8). The flag stops the hands before their next event.
        if (down && GiveWayRule.OnPress(_signals)) TriggerGiveWay();

        var ev = new RealInput(RealKind.Key, vk, down, HeldMods(), 0, 0, 0, repeat, k->time);
        if (OnReal is not null) Queue(() => OnReal?.Invoke(ev));
        return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private IntPtr MouseProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code < 0) return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        var m = (Native.MSLLHOOKSTRUCT*)lParam;
        LastEventTick = m->time;
        var msg = (int)wParam;
        var injected = !InputOrigin.IsReal((m->flags & Native.LLMHF_INJECTED) != 0, (m->flags & Native.LLMHF_LOWER_IL_INJECTED) != 0);
        var isDown = msg is Native.WM_LBUTTONDOWN or Native.WM_RBUTTONDOWN or Native.WM_MBUTTONDOWN or Native.WM_XBUTTONDOWN;
        var isUp = msg is Native.WM_LBUTTONUP or Native.WM_RBUTTONUP or Native.WM_MBUTTONUP or Native.WM_XBUTTONUP;

        if (injected)
        {
            var extra = m->dwExtraInfo.ToInt64();
            if ((extra & InputOrigin.TagMask) == ProbeTag) _probeHeard = (int)(extra & 0xFFFF);
            else if (InputOrigin.IsOurs(extra))
            {
                var seq = InputOrigin.SeqOf(extra);
                if (seq != 0) _signals.HeardSeq = seq;
            }
            if (isDown) LastPressWasReal = false;
            if (_signals.Stopped || GuardSentInput || SentAtGuarded(false, m->pt.X, m->pt.Y)) return 1;
            // A sent click on the body's own controls is swallowed and ignored (INV-1).
            if ((isDown || isUp) && InHotZone(m->pt.X, m->pt.Y) is not null) return 1;
            return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        if (isDown) LastPressWasReal = true;
        if (msg == Native.WM_LBUTTONDOWN && InHotZone(m->pt.X, m->pt.Y) is { } zone)
        {
            _swallowUp = true;
            var id = zone.Id;
            Queue(() => OnHotZone?.Invoke(id));
            return 1;
        }
        if (msg == Native.WM_LBUTTONUP && _swallowUp)
        {
            _swallowUp = false;
            return 1;
        }

        // The owner clicked, turned the wheel, or moved the mouse more than a nudge during a run: give way (R-8).
        if ((isDown || msg is Native.WM_MOUSEWHEEL or Native.WM_MOUSEHWHEEL) && GiveWayRule.OnPress(_signals)) TriggerGiveWay();
        else if (msg == Native.WM_MOUSEMOVE && _giveWay.OnMove(_signals, m->pt.X, m->pt.Y, m->time)) TriggerGiveWay();

        if (OnReal is not null)
        {
            RealInput? ev = msg switch
            {
                Native.WM_MOUSEMOVE when WantMoves => new RealInput(RealKind.Move, 0, false, HeldMods(), m->pt.X, m->pt.Y, 0, false, m->time),
                Native.WM_MOUSEWHEEL or Native.WM_MOUSEHWHEEL => new RealInput(RealKind.Wheel, msg == Native.WM_MOUSEHWHEEL ? 1 : 0, false, HeldMods(), m->pt.X, m->pt.Y, (short)(m->mouseData >> 16), false, m->time),
                _ when isDown || isUp => new RealInput(RealKind.Button, msg, isDown, HeldMods(), m->pt.X, m->pt.Y, 0, false, m->time),
                _ => null,
            };
            if (ev is { } e) Queue(() => OnReal?.Invoke(e));
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private void TriggerGiveWay()
    {
        if (_signals.GiveWayNow) return;
        _signals.GiveWayNow = true;
        Queue(() => OnGiveWay?.Invoke());
    }

    private volatile IntPtr _guarded;

    /// <summary>A window of the body that takes real input only (U9): sent keys while it is in front, and sent clicks on it, are dropped.</summary>
    public void GuardWindow(IntPtr hwnd) => _guarded = hwnd;

    private bool SentAtGuarded(bool keyboard, int x, int y)
    {
        var g = _guarded;
        if (g == IntPtr.Zero) return false;
        if (keyboard) return Native.GetForegroundWindow() == g;
        return Native.GetWindowRect(g, out var r) && x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom;
    }

    private HotZone? InHotZone(int x, int y)
    {
        foreach (var z in _hotZones) if (z.Contains(x, y)) return z;
        return null;
    }

    // ───────────── health (D-31) ─────────────

    public bool Probe()
    {
        var n = Interlocked.Increment(ref _probeCounter) & 0xFFFF;
        if (n == 0) n = Interlocked.Increment(ref _probeCounter) & 0xFFFF;
        Hands.ProbeEvent(n);
        var until = Environment.TickCount64 + ListenerHealth.HearWithinMs;
        while (Environment.TickCount64 < until)
        {
            if (_probeHeard == n) return true;
            Thread.Sleep(5);
        }
        return _probeHeard == n;
    }

    public bool Restore()
    {
        _restored.Reset();
        Native.PostThreadMessage(_threadId, Native.WM_APP + 1, IntPtr.Zero, IntPtr.Zero);
        var ok = _restored.Wait(2000);
        _log.Info(ok ? "listener: restored" : "listener: could not be restored");
        return ok;
    }

    public void Dispose()
    {
        _quit = true;
        Native.PostThreadMessage(_threadId, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        _workReady.Set();
        _thread.Join(2000);
        _dispatcher.Join(2000);
    }
}
