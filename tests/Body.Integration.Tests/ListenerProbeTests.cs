using System.Runtime.InteropServices;
using System.Text;
using Body.Core;
using Body.Host;

namespace Body.Integration;

/// <summary>
/// The kill switch's self-check (D-31) on the real desktop: the listener must hear its own probe, or every
/// run stops as "cannot hear the keyboard". The first real run on the owner's PC did exactly that: the
/// probe was a relative move of nothing, which Windows drops before any listener sees it.
/// </summary>
public sealed class ListenerProbeTests
{
    [Fact]
    public void The_listener_hears_its_own_probe_on_the_real_desktop()
    {
        // Sent input goes nowhere while the PC is locked; there is nothing to check then.
        if (!InputDesktopIsTheOwners()) return;

        using var listener = new Listener(new Signals(), new NoLog());
        listener.Start();
        Assert.True(listener.Probe());
        Assert.True(listener.Probe());
    }

    private sealed class NoLog : IBodyLog
    {
        public void Info(string line) { }
        public void Error(string line) { }
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetUserObjectInformation(IntPtr obj, int index, StringBuilder info, int length, out int needed);

    private static bool InputDesktopIsTheOwners()
    {
        var desk = OpenInputDesktop(0, false, 0x0001 /* DESKTOP_READOBJECTS */);
        if (desk == IntPtr.Zero) return false;
        try
        {
            var name = new StringBuilder(256);
            return GetUserObjectInformation(desk, 2 /* UOI_NAME */, name, name.Capacity * 2, out _) && name.ToString() == "Default";
        }
        finally { CloseDesktop(desk); }
    }
}
