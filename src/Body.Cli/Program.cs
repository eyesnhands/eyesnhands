using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json.Nodes;
using Body.Core;

namespace Body.Cli;

/// <summary>
/// The body command (03b §0): carries the request to the body host and prints its answer, one line
/// of JSON, exit code 0 only on <c>ok</c>. It has no rules of its own. <c>host start</c> and the two
/// hooks are the only things it does by itself.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h" or "/?" or "help")
        {
            Console.Error.WriteLine(Usage);
            return Print(Answer.Bad("usage: body <verb> [arguments]; see body --help"));
        }

        var verb = args[0].ToLowerInvariant();
        if (verb == "hook") return Hooks.Run(args);
        if (verb == "host" && args.Length == 2 && args[1].Equals("start", StringComparison.OrdinalIgnoreCase)) return Print(HostStarter.Start());

        var answer = Channel.Send(args, connectTimeoutMs: 3000)
                     ?? Answer.NoHost("the body host is not running; run 'body host start' once");
        return Print(answer);
    }

    internal static int Print(Answer a)
    {
        var stdout = Console.OpenStandardOutput();
        var bytes = Encoding.ASCII.GetBytes(a.ToLine() + Environment.NewLine);
        stdout.Write(bytes);
        stdout.Flush();
        return a.IsOk ? 0 : 1;
    }

    private const string Usage = """
        body <verb> [arguments]   one line of JSON back; exit code 0 only when status is ok

          status                                  the mode, the run, the screens
          host start                              start the body host if it is down
          begin --mode action --task "<words>"    open a run
          end --result done|parked|failed [--note "<one line>"]
          look [map|window|close] [--at <point>]  a picture to view; points are named in looks: L42:613,208
          find "<words>" [--in <look>]            where those words are in a look
          move|click|drag|scroll|type|press …     the hands (inside a run)
          confirm --kind <kind> --step "<words>"  ask the owner before a step that matters
          wait | notify "<text>" [--waiting]
          hear [--last <s>] [--wait-quiet <s>]
          learn … | study … | job … | away …

        The whole contract: docs/features/eyes-n-hands/03b-command-contract.md
        """;
}

/// <summary>The private channel, from the command's side.</summary>
internal static class Channel
{
    public static string PipeName() => Places.PipeName(WindowsIdentity.GetCurrent().User!.Value, Places.DevRoot());

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern bool WaitNamedPipe(string name, uint timeoutMs);

    /// <summary>False at once when no host has the channel open, so a dead host costs no waiting.</summary>
    private static bool ChannelExists(string name)
    {
        if (WaitNamedPipe(@"\\.\pipe\" + name, 1)) return true;
        return System.Runtime.InteropServices.Marshal.GetLastWin32Error() != 2; // 2: no such pipe
    }

    /// <summary>Sends one request; null when the host does not answer the connection.</summary>
    public static Answer? Send(IReadOnlyList<string> argv, int connectTimeoutMs)
    {
        var name = PipeName();
        if (!ChannelExists(name)) return null;
        using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.None);
        try { pipe.Connect(connectTimeoutMs); }
        catch (TimeoutException) { return null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return Answer.NoHost("the body host's channel refused this program"); }

        var req = new JsonObject
        {
            ["argv"] = new JsonArray(argv.Select(a => (JsonNode)JsonValue.Create(a)!).ToArray()),
            ["cwd"] = Environment.CurrentDirectory,
            ["pid"] = Environment.ProcessId,
        };
        try
        {
            var bytes = Encoding.UTF8.GetBytes(OneLineJson.Write(req) + "\n");
            pipe.Write(bytes);
            pipe.Flush();
            var line = ReadLine(pipe);
            if (line is null) return Answer.NoHost("the body host closed the channel without an answer");
            return Answer.Parse(line);
        }
        catch (IOException) { return Answer.NoHost("the body host went away during the request"); }
        catch (FormatException) { return Answer.NoHost("the body host gave an answer that is not JSON"); }
        catch (System.Text.Json.JsonException) { return Answer.NoHost("the body host gave an answer that is not JSON"); }
    }

    private static string? ReadLine(Stream s)
    {
        var buf = new MemoryStream();
        var one = new byte[8192];
        while (true)
        {
            var n = s.Read(one, 0, one.Length);
            if (n == 0) return buf.Length == 0 ? null : Encoding.UTF8.GetString(buf.ToArray());
            var nl = Array.IndexOf(one, (byte)'\n', 0, n);
            if (nl >= 0)
            {
                buf.Write(one, 0, nl);
                return Encoding.UTF8.GetString(buf.ToArray());
            }
            buf.Write(one, 0, n);
        }
    }
}

/// <summary><c>body host start</c>: starts the host through its sign-in task and waits until it answers (03b §3).</summary>
internal static class HostStarter
{
    public static Answer Start()
    {
        if (Channel.Send(["status"], connectTimeoutMs: 1500) is { } running && running.Status != Status.NoHost)
            return Answer.Ok().With("started", false);

        RemoveQuitMarker();
        string how;
        if (RunSignInTask()) how = "task";
        else if (StartNextToMe()) how = "direct";
        else return Answer.NoHost("the body host could not be started: neither its sign-in task nor its program was found; run the installer again");

        var until = DateTime.UtcNow.AddSeconds(25);
        while (DateTime.UtcNow < until)
        {
            Thread.Sleep(400);
            if (Channel.Send(["status"], connectTimeoutMs: 800) is { } a && a.Status != Status.NoHost)
                return Answer.Ok().With("started", true).With("via", how);
        }
        return Answer.NoHost("the body host was started but does not answer; see its log");
    }

    private static void RemoveQuitMarker()
    {
        var dev = Places.DevRoot();
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var marker = Path.Combine(Path.GetDirectoryName(Places.WorkRoot(local, dev))!, "quit-until-sign-in");
        try { if (File.Exists(marker)) File.Delete(marker); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private static bool RunSignInTask()
    {
        if (Places.DevRoot() is not null) return false;
        try
        {
            using var p = Process.Start(new ProcessStartInfo("schtasks.exe", $"/run /tn \"{Places.SignInTask}\"")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            });
            if (p is null) return false;
            p.WaitForExit(15_000);
            return p.ExitCode == 0;
        }
        catch (Exception) { return false; }
    }

    private static bool StartNextToMe()
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "eyesnhands-host.exe");
        if (!File.Exists(exe)) return false;
        try
        {
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = AppContext.BaseDirectory });
            return true;
        }
        catch (Exception) { return false; }
    }
}
