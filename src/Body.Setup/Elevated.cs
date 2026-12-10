using Body.Core;

namespace Body.Setup;

/// <summary>
/// The part behind the one admin prompt (01 §2): the install folder, the speech model, the sign-in
/// task and the entry in Windows' list of apps. It reports to the setup window through the progress
/// file. It never touches the owner's own files; the owner's side does that once <c>@body</c> arrives.
/// </summary>
internal static class Elevated
{
    /// <summary>Exit code: the owner pressed Cancel before anything was changed.</summary>
    public const int CancelledBeforeBody = 3;

    public sealed record InstallOptions(string Payload, string InstallDir, string DataRoot, string UserSid, string Version, bool SkipModel);

    public sealed record UninstallOptions(string InstallDir, string DataRoot, bool DeleteRecordings, IReadOnlyList<int> RunningFromInside);

    public static InstallOptions InstallFrom(ParsedArgs a, string version)
    {
        var sid = a.Opt("sid")!;
        return new InstallOptions(a.Opt("payload")!, a.Opt("install-dir")!, DataRootOf(sid), sid, version, a.Has("skip-model"));
    }

    public static UninstallOptions UninstallFrom(ParsedArgs a)
    {
        var installDir = a.Opt("install-dir")!;
        var inside = new List<int>();
        // The setup program cannot delete the folder it runs from while it runs: then the folder goes once both copies have ended.
        if (InstallFolder.IsUnder(Environment.ProcessPath!, installDir))
        {
            inside.Add(Environment.ProcessId);
            if (int.TryParse(a.Opt("parent"), out var parent)) inside.Add(parent);
        }
        return new UninstallOptions(installDir, DataRootOf(a.Opt("sid")!), a.Has("delete-recordings"), inside);
    }

    private static string DataRootOf(string sid) =>
        Places.DataRoot(sid, Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), null);

    public static int Install(InstallOptions o, ISetupSystem sys, ModelSetup models, Progress progress)
    {
        var bodyInPlace = false;
        try
        {
            if (progress.CancelRequested) return CancelledBeforeBody;
            if (!InstallFolder.Same(o.Payload, o.InstallDir)) InstallFolder.CheckIsOursOrEmpty(o.InstallDir);

            // An update: the host lets go of everything and stops; its state stays where it is (03 §11).
            sys.PauseSignInTask();
            sys.StopBody(o.InstallDir, commandsToo: false);
            if (!InstallFolder.Same(o.Payload, o.InstallDir))
                InstallFolder.Mirror(o.Payload, o.InstallDir, keep: ["models"], stopAgain: () => sys.StopBody(o.InstallDir, commandsToo: false));
            Directory.CreateDirectory(o.DataRoot);
            sys.WriteUninstallEntry(o.InstallDir, o.Version, InstallFolder.Size(o.InstallDir));
            bodyInPlace = true;
            progress.Line("@body");

            // The ears (U10, D-50): fetch, check and time the speech model; nothing about this PC is assumed.
            if (!o.SkipModel)
            {
                var outcome = models.Run(Path.Combine(o.InstallDir, "models"), progress.Line,
                    (name, done, total) => progress.Line($"@fetch {done} {total} {name}"),
                    name => progress.Line($"@test {name}"),
                    progress.Token);
                if (outcome.EarsOff) SetEarsOff(o.DataRoot);
                progress.Line($"@ears {outcome.Code}");
            }

            sys.RegisterSignInTask(o.UserSid, Path.Combine(o.InstallDir, "eyesnhands-host.exe"));
            sys.StartSignInTask();
            progress.Line("@task");
            return 0;
        }
        catch (Exception ex)
        {
            progress.Line("@failed " + ex.Message);
            // Whatever went wrong after the body was in place, the host is started again.
            if (bodyInPlace)
            {
                try
                {
                    sys.RegisterSignInTask(o.UserSid, Path.Combine(o.InstallDir, "eyesnhands-host.exe"));
                    sys.StartSignInTask();
                }
                catch (Exception) { }
            }
            return 1;
        }
    }

    /// <summary>E58: a PC too slow for either model has the ears set to off; the owner can still turn them on.</summary>
    internal static void SetEarsOff(string dataRoot)
    {
        var file = Places.SettingsFile(dataRoot);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var current = File.Exists(file) ? File.ReadAllText(file) : "";
        var settings = BodySettings.FromJson(current, out _) with { Ears = Names.Off };
        File.WriteAllText(file, settings.ToJson());
    }

    public static int Uninstall(UninstallOptions o, ISetupSystem sys, Progress progress)
    {
        try
        {
            sys.DeleteSignInTask();
            sys.StopBody(o.InstallDir, commandsToo: true);
            if (Directory.Exists(o.DataRoot))
            {
                // E36: the recordings, transcripts included, stay unless the owner said to delete them.
                var keep = o.DeleteRecordings ? null : Path.Combine(Places.PrivateDir(o.DataRoot), "recordings");
                DeleteExcept(o.DataRoot, keep);
                var parent = Path.GetDirectoryName(o.DataRoot);
                if (parent is not null && Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any()) Directory.Delete(parent);
            }
            sys.RemoveUninstallEntry();
            InstallFolder.Remove(o.InstallDir, sys, o.RunningFromInside);
            progress.Line("@removed");
            return 0;
        }
        catch (Exception ex)
        {
            progress.Line("@failed " + ex.Message);
            return 1;
        }
    }

    /// <summary>Deletes a folder tree, leaving one sub-folder (the kept recordings) and the folders leading to it.</summary>
    internal static void DeleteExcept(string dir, string? keep)
    {
        if (keep is not null && !Directory.Exists(keep)) keep = null;
        if (keep is null) { Directory.Delete(dir, recursive: true); return; }
        foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
        foreach (var d in Directory.GetDirectories(dir))
        {
            if (string.Equals(Path.GetFullPath(d), Path.GetFullPath(keep), StringComparison.OrdinalIgnoreCase)) continue;
            if (Path.GetFullPath(keep).StartsWith(Path.GetFullPath(d) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) DeleteExcept(d, keep);
            else Directory.Delete(d, recursive: true);
        }
    }
}
