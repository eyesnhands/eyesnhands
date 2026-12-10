using System.Runtime.InteropServices;
using Body.Core;

namespace Body.Host;

/// <summary>
/// The hands' Windows edge (03 §5): one input event at a time through SendInput, each tagged so the
/// listener can tell them apart and check it heard them (D-31). It remembers what it holds down so
/// that letting go is complete (INV-9).
/// </summary>
internal sealed unsafe class Hands : IHands
{
    private readonly object _lock = new();
    private readonly HashSet<int> _keysDown = [];
    private readonly HashSet<MouseButton> _buttonsDown = [];
    private readonly Action<bool, PointI> _ring;

    public Hands(Action<bool, PointI> ring) => _ring = ring;

    public void MoveTo(PointI p, int seq)
    {
        var vx = Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN);
        var vy = Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN);
        var vw = Math.Max(1, Native.GetSystemMetrics(Native.SM_CXVIRTUALSCREEN));
        var vh = Math.Max(1, Native.GetSystemMetrics(Native.SM_CYVIRTUALSCREEN));
        // Normalised absolute coordinates over the whole virtual desktop, aimed at the centre of the pixel.
        var dx = (int)Math.Round((p.X - vx + 0.5) * 65536.0 / vw);
        var dy = (int)Math.Round((p.Y - vy + 0.5) * 65536.0 / vh);
        Mouse(dx, dy, 0, Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_ABSOLUTE | Native.MOUSEEVENTF_VIRTUALDESK, seq);
    }

    public void Button(MouseButton button, bool down, int seq)
    {
        var flag = (button, down) switch
        {
            (MouseButton.Left, true) => Native.MOUSEEVENTF_LEFTDOWN,
            (MouseButton.Left, false) => Native.MOUSEEVENTF_LEFTUP,
            (MouseButton.Right, true) => Native.MOUSEEVENTF_RIGHTDOWN,
            (MouseButton.Right, false) => Native.MOUSEEVENTF_RIGHTUP,
            (MouseButton.Middle, true) => Native.MOUSEEVENTF_MIDDLEDOWN,
            _ => Native.MOUSEEVENTF_MIDDLEUP,
        };
        lock (_lock) { if (down) _buttonsDown.Add(button); else _buttonsDown.Remove(button); }
        Mouse(0, 0, 0, flag, seq);
    }

    public void Wheel(int delta, bool horizontal, int seq) =>
        Mouse(0, 0, unchecked((uint)delta), horizontal ? Native.MOUSEEVENTF_HWHEEL : Native.MOUSEEVENTF_WHEEL, seq);

    public void Key(int vk, bool down, int seq)
    {
        var flags = down ? 0u : Native.KEYEVENTF_KEYUP;
        if (KeyChord.IsExtended(vk)) flags |= Native.KEYEVENTF_EXTENDEDKEY;
        var scan = (ushort)Native.MapVirtualKey((uint)vk, 0);
        lock (_lock) { if (down) _keysDown.Add(vk); else _keysDown.Remove(vk); }
        Keyboard((ushort)vk, scan, flags, seq);
    }

    public void Unicode(char c, bool down, int seq) =>
        Keyboard(0, c, Native.KEYEVENTF_UNICODE | (down ? 0 : Native.KEYEVENTF_KEYUP), seq);

    /// <summary>Lets go of everything the hands hold, and of any modifier or button Windows still thinks is down.</summary>
    public void ReleaseAll()
    {
        int[] keys;
        MouseButton[] buttons;
        lock (_lock)
        {
            keys = [.. _keysDown];
            buttons = [.. _buttonsDown];
            _keysDown.Clear();
            _buttonsDown.Clear();
        }
        foreach (var vk in keys) Keyboard((ushort)vk, (ushort)Native.MapVirtualKey((uint)vk, 0), Native.KEYEVENTF_KEYUP | (KeyChord.IsExtended(vk) ? Native.KEYEVENTF_EXTENDEDKEY : 0), 0);
        foreach (var b in buttons) Button(b, false, 0);
    }

    /// <summary>At start (INV-9): a host that went down mid-click may have left a key or button held.</summary>
    public void ReleaseStuck()
    {
        int[] mods = [KeyChord.VkLShift, KeyChord.VkRShift, KeyChord.VkLControl, KeyChord.VkRControl, KeyChord.VkLMenu, KeyChord.VkRMenu, KeyChord.VkLWin, KeyChord.VkRWin];
        foreach (var vk in mods)
            if ((Native.GetAsyncKeyState(vk) & 0x8000) != 0) Keyboard((ushort)vk, (ushort)Native.MapVirtualKey((uint)vk, 0), Native.KEYEVENTF_KEYUP | (KeyChord.IsExtended(vk) ? Native.KEYEVENTF_EXTENDEDKEY : 0), 0);
        if ((Native.GetAsyncKeyState(0x01) & 0x8000) != 0) Mouse(0, 0, 0, Native.MOUSEEVENTF_LEFTUP, 0);
        if ((Native.GetAsyncKeyState(0x02) & 0x8000) != 0) Mouse(0, 0, 0, Native.MOUSEEVENTF_RIGHTUP, 0);
        if ((Native.GetAsyncKeyState(0x04) & 0x8000) != 0) Mouse(0, 0, 0, Native.MOUSEEVENTF_MIDDLEUP, 0);
    }

    public void Ring(bool show, PointI at) => _ring(show, at);

    public (int Vk, Mods Mods)? KeyFor(char c)
    {
        var fg = Native.GetForegroundWindow();
        var tid = fg == IntPtr.Zero ? 0 : Native.GetWindowThreadProcessId(fg, out _);
        var hkl = Native.GetKeyboardLayout(tid);
        var r = Native.VkKeyScanEx(c, hkl);
        if (r == -1) return null;
        var vk = r & 0xFF;
        var shift = (r >> 8) & 0xFF;
        if ((shift & ~0x7) != 0) return null; // Hankaku and other states: type it as a character instead
        var mods = Mods.None;
        if ((shift & 1) != 0) mods |= Mods.Shift;
        if ((shift & 2) != 0) mods |= Mods.Ctrl;
        if ((shift & 4) != 0) mods |= Mods.Alt;
        return (vk, mods);
    }

    private static void Mouse(int dx, int dy, uint data, uint flags, int seq)
    {
        var input = new Native.INPUT
        {
            type = Native.INPUT_MOUSE,
            u = new Native.InputUnion { mi = new Native.MOUSEINPUT { dx = dx, dy = dy, mouseData = data, dwFlags = flags, dwExtraInfo = new IntPtr(InputOrigin.Tag(seq)) } },
        };
        Native.SendInput(1, &input, Marshal.SizeOf<Native.INPUT>());
    }

    private static void Keyboard(ushort vk, ushort scan, uint flags, int seq)
    {
        var input = new Native.INPUT
        {
            type = Native.INPUT_KEYBOARD,
            u = new Native.InputUnion { ki = new Native.KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags, dwExtraInfo = new IntPtr(InputOrigin.Tag(seq)) } },
        };
        Native.SendInput(1, &input, Marshal.SizeOf<Native.INPUT>());
    }

    /// <summary>
    /// A harmless event for the listener check, with its own tag: a move to where the pointer already
    /// is. Not a relative move of nothing: Windows drops that before any listener sees it (found on the
    /// first real run, where every run then stopped as "cannot hear the keyboard").
    /// </summary>
    public static void ProbeEvent(int n)
    {
        Native.GetCursorPos(out var at);
        var vx = Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN);
        var vy = Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN);
        var vw = Math.Max(1, Native.GetSystemMetrics(Native.SM_CXVIRTUALSCREEN));
        var vh = Math.Max(1, Native.GetSystemMetrics(Native.SM_CYVIRTUALSCREEN));
        var input = new Native.INPUT
        {
            type = Native.INPUT_MOUSE,
            u = new Native.InputUnion
            {
                mi = new Native.MOUSEINPUT
                {
                    dx = (int)Math.Round((at.X - vx + 0.5) * 65536.0 / vw),
                    dy = (int)Math.Round((at.Y - vy + 0.5) * 65536.0 / vh),
                    dwFlags = Native.MOUSEEVENTF_MOVE | Native.MOUSEEVENTF_ABSOLUTE | Native.MOUSEEVENTF_VIRTUALDESK,
                    dwExtraInfo = new IntPtr(Listener.ProbeTag | (n & 0xFFFF)),
                },
            },
        };
        Native.SendInput(1, &input, Marshal.SizeOf<Native.INPUT>());
    }
}
