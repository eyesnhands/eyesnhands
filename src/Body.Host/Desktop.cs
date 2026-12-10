using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using Body.Core;

namespace Body.Host;

/// <summary>
/// The eyes' Windows edge: screens and their scaling, windows, the pointer, and pictures. The host is
/// per-monitor DPI aware, so every number here is a real pixel (03 §4, B-2).
/// </summary>
internal sealed class Desktop : IDesktop
{
    private readonly int _ownPid = Environment.ProcessId;
    private readonly IBodyLog _log;

    public Desktop(IBodyLog log) => _log = log;

    public ScreenLayout ReadScreens()
    {
        var raw = new List<(RectI, int, bool, string)>();
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref Native.RECT clip, IntPtr data) =>
        {
            var info = new Native.MONITORINFOEX { cbSize = Marshal.SizeOf<Native.MONITORINFOEX>() };
            if (Native.GetMonitorInfo(hMon, ref info))
            {
                var scale = 100;
                if (Native.GetDpiForMonitor(hMon, 0, out var dx, out _) == 0) scale = (int)Math.Round(dx * 100.0 / 96.0);
                var r = info.rcMonitor;
                raw.Add((new RectI(r.Left, r.Top, r.Width, r.Height), scale, (info.dwFlags & Native.MONITORINFOF_PRIMARY) != 0, info.szDevice));
            }
            return true;
        }, IntPtr.Zero);
        if (raw.Count == 0)
        {
            // No answer from Windows (it happens briefly while screens change): fall back to the virtual screen.
            var vb = new RectI(Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN), Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN),
                Native.GetSystemMetrics(Native.SM_CXVIRTUALSCREEN), Native.GetSystemMetrics(Native.SM_CYVIRTUALSCREEN));
            raw.Add((vb, 100, true, "virtual"));
        }
        return ScreenLayout.Numbered(raw);
    }

    public WindowInfo? Foreground()
    {
        var h = Native.GetForegroundWindow();
        if (h == IntPtr.Zero) return null;
        var root = Native.GetAncestor(h, Native.GA_ROOT);
        if (root != IntPtr.Zero) h = root;
        return Describe(h);
    }

    public IReadOnlyList<WindowInfo> VisibleWindows()
    {
        var list = new List<WindowInfo>();
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
            if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            var w = Describe(h);
            if (w is null || w.IsBody || w.Rect.IsEmpty) return true;
            list.Add(w);
            return true;
        }, IntPtr.Zero);
        return list;
    }

    public RectI? WindowRect(long id)
    {
        var h = new IntPtr(id);
        if (!Native.IsWindow(h) || !Native.IsWindowVisible(h) || Native.IsIconic(h)) return null;
        return RectOf(h);
    }

    public PointI Pointer()
    {
        Native.GetCursorPos(out var p);
        return new PointI(p.X, p.Y);
    }

    public PointI? Caret()
    {
        var fg = Native.GetForegroundWindow();
        if (fg == IntPtr.Zero) return null;
        var tid = Native.GetWindowThreadProcessId(fg, out _);
        var info = new Native.GUITHREADINFO { cbSize = Marshal.SizeOf<Native.GUITHREADINFO>() };
        if (!Native.GetGUIThreadInfo(tid, ref info) || info.hwndCaret == IntPtr.Zero) return null;
        var p = new Native.POINT { X = info.rcCaret.Left, Y = info.rcCaret.Bottom };
        if (!Native.ClientToScreen(info.hwndCaret, ref p)) return null;
        return new PointI(p.X, p.Y);
    }

    /// <summary>A peek (03b §6): wait for the area to stop changing, then keep it at true size.</summary>
    public void Peek(RectI region, string file, int maxWaitMs)
    {
        var until = Environment.TickCount64 + maxWaitMs;
        Thread.Sleep(90);
        var last = Grab(region);
        var lastHash = Hash(last);
        try
        {
            while (Environment.TickCount64 < until)
            {
                Thread.Sleep(90);
                var next = Grab(region);
                var nextHash = Hash(next);
                last.Dispose();
                last = next;
                if (nextHash == lastHash) break;
                lastHash = nextHash;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            last.Save(file, ImageFormat.Png);
        }
        finally { last.Dispose(); }
    }

    private static long Hash(Bitmap b)
    {
        var data = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            unsafe
            {
                long h = 1469598103934665603;
                var basePtr = (byte*)data.Scan0;
                for (var y = 0; y < b.Height; y += 2)
                {
                    var row = (ulong*)(basePtr + (long)y * data.Stride);
                    for (var x = 0; x < b.Width / 2; x += 3) h = (h ^ (long)row[x]) * 1099511628211;
                }
                return h;
            }
        }
        finally { b.UnlockBits(data); }
    }

    /// <summary>
    /// False while Windows shows the lock screen or its own admin prompt (E4). The lock screen runs on
    /// the normal desktop since Windows 10, so the session's lock flag is checked as well as which
    /// desktop has the input.
    /// </summary>
    public bool InputDesktopIsOurs()
    {
        if (SessionLocked() == true) return false;
        var d = Native.OpenInputDesktop(0, false, Native.DESKTOP_READOBJECTS);
        if (d == IntPtr.Zero) return false;
        try
        {
            var sb = new StringBuilder(256);
            if (!Native.GetUserObjectInformation(d, Native.UOI_NAME, sb, sb.Capacity * 2, out _)
                || !sb.ToString().Equals("Default", StringComparison.OrdinalIgnoreCase)) return false;
        }
        finally { Native.CloseDesktop(d); }
        var fg = Native.GetForegroundWindow();
        if (fg != IntPtr.Zero)
        {
            Native.GetWindowThreadProcessId(fg, out var pid);
            var app = AppName(pid);
            if (app is "lockapp" or "logonui" or "consent") return false;
        }
        return true;
    }

    [DllImport("wtsapi32.dll")]
    private static extern bool WTSQuerySessionInformation(IntPtr server, int session, int infoClass, out IntPtr buffer, out int bytes);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);

    /// <summary>
    /// Is this Windows session locked? WTSSessionInfoEx, level 1: SessionFlags is 0 when locked and 1
    /// when unlocked on Windows 10 and later; null when Windows does not say.
    /// </summary>
    internal static bool? SessionLocked()
    {
        const int WTSSessionInfoEx = 25;
        if (!WTSQuerySessionInformation(IntPtr.Zero, -1, WTSSessionInfoEx, out var buf, out var bytes) || buf == IntPtr.Zero) return null;
        try
        {
            if (bytes < 20 || Marshal.ReadInt32(buf, 0) != 1) return null;
            return Marshal.ReadInt32(buf, 16) switch { 0 => true, 1 => false, _ => null };
        }
        finally { WTSFreeMemory(buf); }
    }

    internal WindowInfo? Describe(IntPtr h)
    {
        if (!Native.IsWindow(h)) return null;
        Native.GetWindowThreadProcessId(h, out var pid);
        var len = Native.GetWindowTextLength(h);
        var sb = new StringBuilder(Math.Max(len + 1, 2));
        Native.GetWindowText(h, sb, sb.Capacity);
        return new WindowInfo(h.ToInt64(), AppName(pid), sb.ToString(), RectOf(h), IsBody: pid == _ownPid);
    }

    private static RectI RectOf(IntPtr h)
    {
        if (Native.DwmGetWindowAttribute(h, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out Native.RECT r, Marshal.SizeOf<Native.RECT>()) != 0)
            Native.GetWindowRect(h, out r);
        return new RectI(r.Left, r.Top, r.Width, r.Height);
    }

    private static readonly Dictionary<uint, (string Name, long Stamp)> AppCache = [];

    /// <summary>The program's name, as the contract shows it: lower case, no ".exe".</summary>
    internal static string AppName(uint pid)
    {
        var now = Environment.TickCount64;
        lock (AppCache)
        {
            if (AppCache.TryGetValue(pid, out var c) && now - c.Stamp < 10_000) return c.Name;
        }
        var name = "unknown";
        var h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h != IntPtr.Zero)
        {
            try
            {
                var sb = new StringBuilder(1024);
                var size = sb.Capacity;
                if (Native.QueryFullProcessImageName(h, 0, sb, ref size)) name = Path.GetFileNameWithoutExtension(sb.ToString()).ToLowerInvariant();
            }
            finally { Native.CloseHandle(h); }
        }
        else
        {
            try { name = Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant(); } catch (ArgumentException) { } catch (InvalidOperationException) { }
        }
        lock (AppCache) AppCache[pid] = (name, now);
        return name;
    }

    // ───────────── pictures ─────────────

    public SnapResult Snap(RectI region, SizeI size, (int X, int Y)? pointerInPicture, string file, long? window)
    {
        using var full = Grab(region);
        var blank = IsBlank(full);
        Bitmap? replacement = null;
        if (blank)
        {
            Thread.Sleep(150);
            replacement = Grab(region);
            blank = IsBlank(replacement);
            if (blank && window is { } w)
            {
                replacement.Dispose();
                replacement = GrabWindow(new IntPtr(w), region);
                blank = replacement is null || IsBlank(replacement);
            }
            if (blank) _log.Info("look: the picture came out black after a retry");
        }
        var source = replacement ?? full;
        try
        {
            using var output = Shrink(source, size);
            if (pointerInPicture is { } pp) DrawPointer(output, pp.X, pp.Y);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            output.Save(file, ImageFormat.Png);
        }
        finally { replacement?.Dispose(); }
        return new SnapResult(blank);
    }

    /// <summary>Copies a part of the virtual desktop, in real pixels, as Windows composes it.</summary>
    internal static Bitmap Grab(RectI r)
    {
        var screen = Native.GetDC(IntPtr.Zero);
        var mem = Native.CreateCompatibleDC(screen);
        var hbmp = Native.CreateCompatibleBitmap(screen, r.Width, r.Height);
        var old = Native.SelectObject(mem, hbmp);
        try
        {
            Native.BitBlt(mem, 0, 0, r.Width, r.Height, screen, r.X, r.Y, Native.SRCCOPY | Native.CAPTUREBLT);
            Native.SelectObject(mem, old);
            return Image.FromHbitmap(hbmp);
        }
        finally
        {
            Native.DeleteObject(hbmp);
            Native.DeleteDC(mem);
            Native.ReleaseDC(IntPtr.Zero, screen);
        }
    }

    /// <summary>The window's own rendering (for windows the screen copy shows black), cut to the region.</summary>
    private static Bitmap? GrabWindow(IntPtr hwnd, RectI region)
    {
        if (!Native.GetWindowRect(hwnd, out var wr) || wr.Width <= 0 || wr.Height <= 0) return null;
        using var whole = new Bitmap(wr.Width, wr.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(whole))
        {
            var hdc = g.GetHdc();
            try { if (!Native.PrintWindow(hwnd, hdc, Native.PW_RENDERFULLCONTENT)) return null; }
            finally { g.ReleaseHdc(hdc); }
        }
        var cut = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(cut))
            g.DrawImage(whole, new Rectangle(0, 0, region.Width, region.Height),
                new Rectangle(region.X - wr.Left, region.Y - wr.Top, region.Width, region.Height), GraphicsUnit.Pixel);
        return cut;
    }

    /// <summary>A picture is blank when nearly every sampled pixel is pure black (C-12).</summary>
    internal static bool IsBlank(Bitmap b)
    {
        var data = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int samples = 0, black = 0;
            var stepX = Math.Max(1, b.Width / 64);
            var stepY = Math.Max(1, b.Height / 64);
            unsafe
            {
                var basePtr = (byte*)data.Scan0;
                for (var y = 0; y < b.Height; y += stepY)
                {
                    var row = (uint*)(basePtr + (long)y * data.Stride);
                    for (var x = 0; x < b.Width; x += stepX)
                    {
                        samples++;
                        if ((row[x] & 0x00FFFFFF) == 0) black++;
                    }
                }
            }
            return samples > 0 && black >= samples * 0.995;
        }
        finally { b.UnlockBits(data); }
    }

    internal static Bitmap Shrink(Bitmap source, SizeI size)
    {
        var output = new Bitmap(size.Width, size.Height, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(output);
        if (size.Width == source.Width && size.Height == source.Height)
        {
            g.DrawImageUnscaled(source, 0, 0);
            return output;
        }
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.SmoothingMode = SmoothingMode.HighQuality;
        using var attrs = new ImageAttributes();
        attrs.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(source, new Rectangle(0, 0, size.Width, size.Height), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attrs);
        return output;
    }

    /// <summary>The pointer, drawn in at a size that stays visible however much the picture was shrunk.</summary>
    internal static void DrawPointer(Bitmap b, int x, int y)
    {
        using var g = Graphics.FromImage(b);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        PointF[] arrow =
        [
            new(x, y), new(x, y + 17), new(x + 4.5f, y + 13), new(x + 8f, y + 20.5f),
            new(x + 11f, y + 19f), new(x + 7.5f, y + 12f), new(x + 13f, y + 12f),
        ];
        using var fill = new SolidBrush(Color.White);
        using var edge = new Pen(Color.Black, 1.6f) { LineJoin = LineJoin.Round };
        g.FillPolygon(fill, arrow);
        g.DrawPolygon(edge, arrow);
        using var ring = new Pen(Color.FromArgb(220, 255, 40, 40), 2f);
        g.DrawEllipse(ring, x - 7, y - 7, 14, 14);
    }
}

/// <summary>Keeps the PC and its screens awake while a run is open (C-7).</summary>
internal sealed class Power : IPower
{
    private readonly Action<Action> _onUiThread;

    public Power(Action<Action> onUiThread) => _onUiThread = onUiThread;

    public void KeepAwake(bool on) => _onUiThread(() =>
        Native.SetThreadExecutionState(on
            ? Native.ES_CONTINUOUS | Native.ES_SYSTEM_REQUIRED | Native.ES_DISPLAY_REQUIRED
            : Native.ES_CONTINUOUS));
}
