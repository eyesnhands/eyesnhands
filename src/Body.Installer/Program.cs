using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Body.Launcher;

/// <summary>
/// The one installer (D-56): unpacks the body it carries into a temporary folder, runs the setup
/// program from there with the same arguments (<c>install</c> by default, or <c>uninstall</c>), and
/// cleans up. It needs nothing on the PC: it carries its own .NET, and so does the body.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        string? dir = null;
        try
        {
            using var self = File.OpenRead(Environment.ProcessPath!);
            var place = Payload.Find(self) ?? throw new InvalidDataException("it carries no body; download it again");
            dir = Path.Combine(Path.GetTempPath(), "eyesNhands-setup-" + Guid.NewGuid().ToString("N")[..12]);
            Payload.Extract(self, place, dir);
            var psi = new ProcessStartInfo(Path.Combine(dir, "eyesnhands-setup.exe")) { UseShellExecute = false, WorkingDirectory = dir };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var setup = Process.Start(psi)!;
            setup.WaitForExit();
            return setup.ExitCode;
        }
        catch (Exception ex)
        {
            MessageBox(IntPtr.Zero, "The eyesNhands installer could not start: " + ex.Message, "eyesNhands", 0x10);
            return 1;
        }
        finally
        {
            if (dir is not null) Payload.TryDelete(dir);
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(IntPtr owner, string text, string caption, uint type);
}
