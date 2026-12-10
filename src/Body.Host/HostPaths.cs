using System.Security.AccessControl;
using System.Security.Principal;
using Body.Core;

namespace Body.Host;

/// <summary>The places this host uses, resolved now (02 §1), and the guards on them (03 §9).</summary>
internal sealed class HostPaths
{
    public required string UserSid { get; init; }
    public required string InstallDir { get; init; }
    public required string DataRoot { get; init; }
    public required string WorkRoot { get; init; }
    public required string Notebook { get; init; }
    public required string PipeName { get; init; }
    public required bool Dev { get; init; }

    /// <summary>The speech models, in the install folder that only an admin can change (03 §9); a developer's copy keeps them under its root.</summary>
    public string ModelsDir => Places.DevRoot() is { } dev ? Path.Combine(dev, "models") : Path.Combine(InstallDir, "models");

    /// <summary>The ears worker: next to the host, or where a developer points it.</summary>
    public string EarsExe => Environment.GetEnvironmentVariable("EYESNHANDS_EARS") is { Length: > 0 } e ? e : Path.Combine(InstallDir, "eyesnhands-ears.exe");

    public string PrivateDir => Places.PrivateDir(DataRoot);
    public string PublicDir => Places.PublicDir(DataRoot);
    public string LogFile => Places.LogFile(DataRoot);

    public static HostPaths Resolve()
    {
        var sid = WindowsIdentity.GetCurrent().User!.Value;
        var dev = Places.DevRoot();
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new HostPaths
        {
            UserSid = sid,
            InstallDir = AppContext.BaseDirectory,
            DataRoot = Places.DataRoot(sid, programData, dev),
            WorkRoot = Places.WorkRoot(local, dev),
            Notebook = Places.Notebook(profile, dev),
            PipeName = Places.PipeName(sid, dev),
            Dev = dev is not null,
        };
    }

    /// <summary>
    /// Creates the folders. Installed, the private store is readable by SYSTEM and administrators only
    /// (so Claude Code, which runs without admin rights, cannot open the recordings: INV-16), and the
    /// public folder is readable by the owner but written by the host only.
    /// </summary>
    public void Prepare(IBodyLog? log)
    {
        Directory.CreateDirectory(PrivateDir);
        Directory.CreateDirectory(PublicDir);
        Directory.CreateDirectory(WorkRoot);
        if (Dev) return;
        try
        {
            StoreGuard.Private(PrivateDir);
            StoreGuard.Public(PublicDir, new SecurityIdentifier(UserSid));
        }
        catch (Exception ex)
        {
            log?.Error($"store: cannot set the folder guards ({ex.GetType().Name}); is the host running with admin rights?");
        }
    }

    public static bool IsElevated()
    {
        using var id = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }
}

/// <summary>
/// The guards on the store (03 §9, INV-16): the private store is readable by SYSTEM and administrators
/// only — Claude Code runs without admin rights and cannot open it; the public folder is readable by the
/// owner and written by the host.
/// </summary>
public static class StoreGuard
{
    private const InheritanceFlags Inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

    public static void Private(string dir)
    {
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var sec = new DirectorySecurity();
        sec.SetAccessRuleProtection(true, false);
        sec.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, Inherit, PropagationFlags.None, AccessControlType.Allow));
        sec.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, Inherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(dir).SetAccessControl(sec);
    }

    public static void Public(string dir, SecurityIdentifier owner)
    {
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var sec = new DirectorySecurity();
        sec.SetAccessRuleProtection(true, false);
        sec.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, Inherit, PropagationFlags.None, AccessControlType.Allow));
        sec.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, Inherit, PropagationFlags.None, AccessControlType.Allow));
        sec.AddAccessRule(new FileSystemAccessRule(owner, FileSystemRights.ReadAndExecute, Inherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(dir).SetAccessControl(sec);
    }
}
