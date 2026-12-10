using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Body.Core;
using Microsoft.Win32;

namespace Body.Setup;

/// <summary>
/// Everything the installer does to Windows itself, behind one seam, so that the install, update and
/// uninstall flows are tested without an admin prompt, a scheduled task or the owner's PATH.
/// </summary>
internal interface ISetupSystem
{
    string UserSid { get; }

    /// <summary>
    /// Runs this program again with admin rights: the one admin prompt (01 §2). Null when the owner
    /// declined it (E36). Each line the elevated copy writes to <paramref name="progressFile"/> reaches
    /// <paramref name="onLine"/> as it is written, so the setup window can follow it.
    /// </summary>
    int? RunElevated(IReadOnlyList<string> args, string progressFile, Action<string> onLine);

    bool AddToPath(string dir);
    bool RemoveFromPath(string dir);
    bool WaitForHost(TimeSpan timeout);

    // ── The admin part ──
    /// <summary>Stops the host and the ears worker that run from the install folder; with <paramref name="commandsToo"/>, its body commands as well.</summary>
    void StopBody(string installDir, bool commandsToo);
    void PauseSignInTask();
    void RegisterSignInTask(string userSid, string hostExe);
    void StartSignInTask();
    void DeleteSignInTask();
    void WriteUninstallEntry(string installDir, string version, long bytes);
    void RemoveUninstallEntry();
    /// <summary>Deletes a folder once the given processes (the setup program itself, run from inside it) have ended.</summary>
    void DeleteWhenFree(string dir, IReadOnlyList<int> waitFor);
}

/// <summary>The real Windows.</summary>
internal sealed class WindowsSystem : ISetupSystem
{
    public const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\eyesNhands";

    public string UserSid => WindowsIdentity.GetCurrent().User!.Value;

    public static bool IsElevated()
    {
        using var id = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }

    public int? RunElevated(IReadOnlyList<string> args, string progressFile, Action<string> onLine)
    {
        File.WriteAllText(progressFile, "");
        var psi = new ProcessStartInfo(Environment.ProcessPath!) { Arguments = string.Join(' ', args.Select(Quote)) };
        if (IsElevated())
        {
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
        }
        else
        {
            psi.UseShellExecute = true;
            psi.Verb = "runas";
            psi.WindowStyle = ProcessWindowStyle.Hidden;
        }
        Process p;
        try { p = Process.Start(psi)!; }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { return null; } // ERROR_CANCELLED: the prompt was declined
        using (p)
        using (var tail = new LineTail(progressFile))
        {
            while (!p.WaitForExit(200)) tail.Read(onLine);
            p.WaitForExit();
            tail.Read(onLine);
            tail.Flush(onLine);
            return p.ExitCode;
        }
    }

    internal static string Quote(string s) =>
        s.Length > 0 && s.IndexOfAny([' ', '"', '\t']) < 0 ? s : "\"" + s.Replace("\"", "\\\"") + "\"";

    public bool AddToPath(string dir) => UserPath.Add(dir);
    public bool RemoveFromPath(string dir) => UserPath.Remove(dir);

    public bool WaitForHost(TimeSpan timeout)
    {
        var name = Places.PipeName(UserSid, null);
        var until = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < until)
        {
            try
            {
                using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut);
                pipe.Connect(1000);
                var bytes = Encoding.UTF8.GetBytes("{\"argv\":[\"status\"],\"pid\":0}\n");
                pipe.Write(bytes);
                var buf = new byte[4096];
                if (pipe.Read(buf, 0, buf.Length) > 0) return true;
            }
            catch (Exception) { Thread.Sleep(500); }
        }
        return false;
    }

    public void StopBody(string installDir, bool commandsToo)
    {
        var session = Process.GetCurrentProcess().SessionId;
        var names = commandsToo ? new[] { "eyesnhands-host", "eyesnhands-ears", "body" } : ["eyesnhands-host", "eyesnhands-ears"];
        foreach (var name in names)
        {
            foreach (var p in Process.GetProcessesByName(name))
            {
                try
                {
                    if (p.SessionId != session || p.Id == Environment.ProcessId) continue;
                    // Only ours: a program of the same name elsewhere is left alone.
                    var exe = p.MainModule?.FileName;
                    if (exe is null || !InstallFolder.IsUnder(exe, installDir)) continue;
                    p.Kill();
                    p.WaitForExit(5000);
                }
                catch (Exception) { }
                finally { p.Dispose(); }
            }
        }
    }

    public void PauseSignInTask()
    {
        if (!SignInTask.Exists(Places.SignInTask)) return;
        Tool.TryRun("schtasks.exe", "/end", "/tn", Places.SignInTask);
        Tool.TryRun("schtasks.exe", "/change", "/tn", Places.SignInTask, "/disable");
    }

    public void RegisterSignInTask(string userSid, string hostExe) => SignInTask.Register(userSid, hostExe, Places.SignInTask);
    public void StartSignInTask() => SignInTask.Start(Places.SignInTask);
    public void DeleteSignInTask() => SignInTask.Delete(Places.SignInTask);

    /// <summary>The entry in Windows' list of installed apps, so it can also be removed from Settings.</summary>
    public void WriteUninstallEntry(string installDir, string version, long bytes)
    {
        using var k = Registry.LocalMachine.CreateSubKey(UninstallKey, writable: true);
        var setup = Path.Combine(installDir, "eyesnhands-setup.exe");
        k.SetValue("DisplayName", "eyesNhands");
        k.SetValue("DisplayVersion", version);
        k.SetValue("Publisher", "eyesNhands");
        k.SetValue("DisplayIcon", Path.Combine(installDir, "eyesnhands-host.exe"));
        k.SetValue("InstallLocation", installDir);
        k.SetValue("UninstallString", $"\"{setup}\" uninstall");
        k.SetValue("QuietUninstallString", $"\"{setup}\" uninstall --quiet --keep-recordings");
        k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));
        k.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, bytes / 1024), RegistryValueKind.DWord);
        k.SetValue("NoModify", 1, RegistryValueKind.DWord);
        k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    public void RemoveUninstallEntry()
    {
        try { Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, throwOnMissingSubKey: false); } catch (Exception) { }
    }

    public void DeleteWhenFree(string dir, IReadOnlyList<int> waitFor)
    {
        // Windows PowerShell is on every Windows PC; it waits for the setup program to end, then deletes.
        var ids = string.Join(',', waitFor.Distinct());
        var literal = dir.Replace("'", "''");
        var script = $"try {{ Wait-Process -Id {ids} -Timeout 900 -ErrorAction SilentlyContinue }} catch {{ }}; " +
                     $"Start-Sleep -Milliseconds 500; Remove-Item -LiteralPath '{literal}' -Recurse -Force -ErrorAction SilentlyContinue";
        var psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-WindowStyle", "Hidden", "-Command", script }) psi.ArgumentList.Add(a);
        Process.Start(psi)?.Dispose();
    }
}

/// <summary>Reads the lines another process appends to a file, as they arrive; a half-written line waits for its end.</summary>
internal sealed class LineTail(string file) : IDisposable
{
    private FileStream? _stream;
    private readonly List<byte> _partial = [];

    public void Read(Action<string> onLine)
    {
        try { _stream ??= new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }
        catch (IOException) { return; }
        var buf = new byte[8192];
        int n;
        while ((n = _stream.Read(buf, 0, buf.Length)) > 0)
        {
            for (var i = 0; i < n; i++)
            {
                if (buf[i] == (byte)'\n') Emit(onLine);
                else _partial.Add(buf[i]);
            }
        }
    }

    public void Flush(Action<string> onLine)
    {
        if (_partial.Count > 0) Emit(onLine);
    }

    private void Emit(Action<string> onLine)
    {
        var line = Encoding.UTF8.GetString([.. _partial]).TrimEnd('\r');
        _partial.Clear();
        if (line.Length > 0) onLine(line);
    }

    public void Dispose() => _stream?.Dispose();
}

/// <summary>
/// The admin part's side of the progress file: lines for the setup window, and the Cancel the owner
/// pressed there (a file beside it, because the window cannot reach into an admin process).
/// </summary>
internal sealed class Progress : IDisposable
{
    private readonly string? _file;
    private readonly CancellationTokenSource _cts = new();
    private readonly System.Threading.Timer? _poll;
    private readonly Lock _lock = new();

    public Progress(string? file)
    {
        _file = file;
        if (file is not null)
            _poll = new System.Threading.Timer(_ => { if (File.Exists(CancelFile(file))) try { _cts.Cancel(); } catch (ObjectDisposedException) { } }, null, 0, 300);
    }

    public static string CancelFile(string progressFile) => progressFile + ".cancel";

    public CancellationToken Token => _cts.Token;
    public bool CancelRequested => _cts.IsCancellationRequested || (_file is not null && File.Exists(CancelFile(_file)));

    public void Line(string line)
    {
        if (_file is null) return;
        lock (_lock)
        {
            try
            {
                using var s = new FileStream(_file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                s.Write(Encoding.UTF8.GetBytes(line.Replace('\r', ' ').Replace('\n', ' ') + "\n"));
            }
            catch (IOException) { }
        }
    }

    public void Dispose()
    {
        _poll?.Dispose();
        _cts.Dispose();
    }
}

/// <summary>
/// The install folder: only an admin can change it (03 §9). An update replaces what changed, even a
/// body command that a Claude Code session is still running, and leaves the speech models (03 §11).
/// </summary>
internal static class InstallFolder
{
    /// <summary>What marks a folder as an eyesNhands install folder.</summary>
    private static readonly string[] Marks = ["eyesnhands-host.exe", "eyesnhands-setup.exe"];

    public static bool IsUnder(string path, string dir)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    public static bool Same(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);

    /// <summary>A folder that has things in it but is not ours is never written into or deleted.</summary>
    public static void CheckIsOursOrEmpty(string dir)
    {
        if (!Directory.Exists(dir) || !Directory.EnumerateFileSystemEntries(dir).Any()) return;
        if (Marks.Any(m => File.Exists(Path.Combine(dir, m)))) return;
        throw new InvalidOperationException($"{dir} is not empty and is not an eyesNhands folder, so it was left as it is");
    }

    /// <summary>Makes <paramref name="to"/> hold exactly what <paramref name="from"/> holds, keeping the top-level folders named in <paramref name="keep"/>.</summary>
    public static void Mirror(string from, string to, IReadOnlyCollection<string> keep, Action stopAgain)
    {
        CheckIsOursOrEmpty(to);
        Directory.CreateDirectory(to);
        SweepOld(to);
        foreach (var f in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var dest = Path.Combine(to, Path.GetRelativePath(from, f));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            CopyReplacing(f, dest, stopAgain);
        }
        foreach (var f in Directory.EnumerateFiles(to, "*", SearchOption.AllDirectories).ToList())
        {
            var rel = Path.GetRelativePath(to, f);
            if (keep.Contains(rel.Split(Path.DirectorySeparatorChar)[0], StringComparer.OrdinalIgnoreCase)) continue;
            if (IsOld(f) || !File.Exists(Path.Combine(from, rel))) DeleteOrDefer(f);
        }
        foreach (var d in Directory.EnumerateDirectories(to, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length).ToList())
        {
            if (keep.Contains(Path.GetRelativePath(to, d).Split(Path.DirectorySeparatorChar)[0], StringComparer.OrdinalIgnoreCase)) continue;
            try { if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static bool IsOld(string file) => Path.GetFileName(file).Contains(".eyesnhands-old-", StringComparison.OrdinalIgnoreCase);

    /// <summary>A file in use cannot be overwritten, but it can be renamed: the new one takes its place, the old one goes when it is free.</summary>
    private static void CopyReplacing(string from, string to, Action stopAgain)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                File.Copy(from, to, overwrite: true);
                return;
            }
            catch (IOException) when (attempt < 3)
            {
                stopAgain();
                Thread.Sleep(300);
            }
            catch (Exception ex) when ((ex is IOException or UnauthorizedAccessException) && File.Exists(to))
            {
                var old = to + ".eyesnhands-old-" + Guid.NewGuid().ToString("N")[..8];
                File.Move(to, old);
                File.Copy(from, to, overwrite: true);
                DeleteOrDefer(old);
                return;
            }
        }
    }

    /// <summary>Old files that were still in use at the last update.</summary>
    private static void SweepOld(string dir)
    {
        foreach (var f in Directory.EnumerateFiles(dir, "*.eyesnhands-old-*", SearchOption.AllDirectories).ToList())
            try { File.Delete(f); } catch (Exception) { }
    }

    public static void DeleteOrDefer(string file)
    {
        try { File.Delete(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MoveFileEx(file, null, MoveFileDelayUntilReboot);
        }
    }

    public static long Size(string dir) =>
        Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) : 0;

    /// <summary>Removes the install folder, the speech models with it; if the setup program runs from inside it, once it has ended.</summary>
    public static void Remove(string dir, ISetupSystem sys, IReadOnlyList<int> runningFromInside)
    {
        if (!Directory.Exists(dir)) return;
        CheckIsOursOrEmpty(dir);
        if (runningFromInside.Count > 0)
        {
            sys.DeleteWhenFree(dir, runningFromInside);
            return;
        }
        try { Directory.Delete(dir, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).ToList()) DeleteOrDefer(f);
            try { Directory.Delete(dir, recursive: true); } catch (Exception) { MoveFileEx(dir, null, MoveFileDelayUntilReboot); }
        }
    }

    private const int MoveFileDelayUntilReboot = 0x4;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool MoveFileEx(string existing, string? replacement, int flags);
}
