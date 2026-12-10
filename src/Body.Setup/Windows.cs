using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using Microsoft.Win32;

namespace Body.Setup;

/// <summary>
/// The sign-in task (Job 7; twin: the sign-in task of another of the owner's projects, with three changes: admin rights,
/// normal priority, and a program installed outside any repo). It starts the host at sign-in, checks
/// every minute and starts it again if it stopped, and allows one copy only.
/// </summary>
internal static class SignInTask
{
    public static string Xml(string userSid, string hostExe, DateTime now)
    {
        var dir = Path.GetDirectoryName(hostExe)!;
        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.4" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Author>eyesNhands</Author>
                <Description>Keeps the eyesNhands body host running in this Windows session, with admin rights, one copy only.</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{SecurityElement.Escape(userSid)}</UserId>
                </LogonTrigger>
                <TimeTrigger>
                  <Repetition>
                    <Interval>PT1M</Interval>
                    <StopAtDurationEnd>false</StopAtDurationEnd>
                  </Repetition>
                  <StartBoundary>{now:yyyy-MM-ddTHH:mm:ss}</StartBoundary>
                  <Enabled>true</Enabled>
                </TimeTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{SecurityElement.Escape(userSid)}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>true</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings>
                  <StopOnIdleEnd>false</StopOnIdleEnd>
                  <RestartOnIdle>false</RestartOnIdle>
                </IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>true</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <WakeToRun>false</WakeToRun>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>4</Priority>
                <RestartOnFailure>
                  <Interval>PT1M</Interval>
                  <Count>999</Count>
                </RestartOnFailure>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>"{SecurityElement.Escape(hostExe)}"</Command>
                  <WorkingDirectory>{SecurityElement.Escape(dir)}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;
    }

    public static void Register(string userSid, string hostExe, string taskName)
    {
        var file = Path.Combine(Path.GetTempPath(), $"eyesnhands-task-{Guid.NewGuid():N}.xml");
        File.WriteAllText(file, Xml(userSid, hostExe, DateTime.Now), Encoding.Unicode);
        try { Tool.Run("schtasks.exe", "/create", "/tn", taskName, "/xml", file, "/f"); }
        finally { File.Delete(file); }
    }

    public static bool Exists(string taskName) => Tool.TryRun("schtasks.exe", "/query", "/tn", taskName);
    public static void Start(string taskName) => Tool.TryRun("schtasks.exe", "/run", "/tn", taskName);
    public static void Delete(string taskName) => Tool.TryRun("schtasks.exe", "/delete", "/tn", taskName, "/f");
}

/// <summary>
/// The owner's PATH (not the machine's), so that <c>body</c> can be found by bare name, which allow
/// rules need (B-1). Only our own entry is added or taken away; everything else in it stays exactly
/// as it was, empty entries and all.
/// </summary>
internal static class UserPath
{
    public static bool Add(string dir) => Change(raw => With(raw, dir));
    public static bool Remove(string dir) => Change(raw => Without(raw, dir));

    internal static string? With(string raw, string dir) =>
        raw.Split(';').Any(p => Same(p, dir)) ? null : raw.Length == 0 ? dir : raw + ";" + dir;

    internal static string? Without(string raw, string dir)
    {
        var parts = raw.Split(';');
        return parts.Any(p => Same(p, dir)) ? string.Join(';', parts.Where(p => !Same(p, dir))) : null;
    }

    private static bool Same(string a, string b) =>
        a.Trim().Length > 0 && string.Equals(a.Trim().TrimEnd('\\'), b.Trim().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    private static bool Change(Func<string, string?> f)
    {
        using var env = Registry.CurrentUser.OpenSubKey("Environment", writable: true)!;
        var raw = env.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "";
        var kind = env.GetValueNames().Contains("Path", StringComparer.OrdinalIgnoreCase) ? env.GetValueKind("Path") : RegistryValueKind.ExpandString;
        var next = f(raw);
        if (next is null) return false;
        env.SetValue("Path", next, kind == RegistryValueKind.String ? RegistryValueKind.String : RegistryValueKind.ExpandString);
        Broadcast();
        return true;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);

    private static void Broadcast() => SendMessageTimeout(new IntPtr(0xffff), 0x1A, IntPtr.Zero, "Environment", 0x2, 3000, out _);
}

internal static class Tool
{
    public static void Run(string exe, params string[] args)
    {
        var (code, output) = Exec(exe, args);
        if (code != 0) throw new InvalidOperationException($"{Path.GetFileName(exe)} failed ({code}): {output.Trim()}");
    }

    public static bool TryRun(string exe, params string[] args) => Exec(exe, args).Code == 0;

    public static (int Code, string Output) Exec(string exe, params string[] args)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit(60_000);
        return (p.ExitCode, output);
    }
}
