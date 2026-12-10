using System.Globalization;
using Body.Core;

namespace Body.Setup;

/// <summary>Where the installer puts things. All of it is read from this PC and this user (03 §11).</summary>
internal sealed record SetupPaths(string Payload, string InstallDir, string ClaudeHome, string Notebook, string WorkRoot)
{
    public static SetupPaths From(ParsedArgs a)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return new SetupPaths(
            Path.GetFullPath(a.Opt("payload") ?? AppContext.BaseDirectory),
            Path.GetFullPath(a.Opt("install-dir") ?? Path.Combine(programFiles, Places.ProductFolder)),
            Path.GetFullPath(a.Opt("claude-home") ?? Path.Combine(profile, ".claude")),
            Path.GetFullPath(a.Opt("notebook") ?? Places.Notebook(profile, null)),
            Path.GetDirectoryName(Places.WorkRoot(local, null))!);
    }
}

/// <summary>
/// <c>install</c> and <c>uninstall</c>, the owner's side (01 §2, E36). One admin prompt: the part that
/// needs admin rights runs in a second copy of this program and reports back line by line. If the
/// owner declines that prompt, nothing at all is installed or changed. The owner's own files — PATH,
/// the skill, the Claude Code settings, the notebook — are touched only once the body is in place.
/// </summary>
internal sealed class Installer(ISetupSystem sys, ISetupUi ui, string version)
{
    /// <summary>What a complete installer holds (D-56); only the speech model is fetched.</summary>
    public static readonly string[] PayloadNeeds =
    [
        "body.exe", "eyesnhands-host.exe", "eyesnhands-ears.exe", "eyesnhands-setup.exe", "sample-speech.wav",
        "THIRD-PARTY-NOTICES.txt", Path.Combine("skill", "eyesnhands", "SKILL.md"),
    ];

    public sealed record InstallOptions(bool SkipAdminPart, bool SkipModel, string? ModelSource, bool FreezeInSettings);

    public int Install(SetupPaths p, InstallOptions o)
    {
        ui.Show(Row.Body, RowState.Working);
        ui.Detail(ThisPc.Describe());
        foreach (var need in PayloadNeeds)
        {
            if (File.Exists(Path.Combine(p.Payload, need))) continue;
            ui.Show(Row.Body, RowState.Failed);
            ui.Finish(false, [$"The installer is incomplete: {need} is missing. Nothing was installed."]);
            return 1;
        }

        var bodyInPlace = false;
        var ownersPartDone = false;
        var pathChanged = false;
        EarsOutcome? ears = null;
        string? failed = null;
        string? ownersPartFailed = null;

        // Runs while the admin part goes on fetching and timing the speech model. If it fails, that part
        // is still followed to its end, so the window shows how the ears ended, and then says what failed.
        void OwnersPart()
        {
            if (ownersPartDone) return;
            ownersPartDone = true;
            ui.Show(Row.Claude, RowState.Working);
            try
            {
                pathChanged = sys.AddToPath(p.InstallDir);
                ClaudeConfig.InstallSkill(Path.Combine(p.Payload, "skill", "eyesnhands"), p.ClaudeHome, p.InstallDir, version);
                ClaudeConfig.Apply(Path.Combine(p.ClaudeHome, "settings.json"), s =>
                {
                    ClaudeConfig.AddBody(s, p.InstallDir);
                    // C-3's fallback, only when asked: the freeze as a hook in the user settings (every session).
                    return o.FreezeInSettings ? ClaudeConfig.AddFreezeHook(s, p.InstallDir) : ClaudeConfig.RemoveFreezeHook(s);
                });
                ui.Detail(Notebook.Ensure(p.Notebook));
                ui.Show(Row.Claude, RowState.Done);
            }
            catch (Exception e)
            {
                ownersPartFailed = e.Message;
                ui.Show(Row.Claude, RowState.Failed);
            }
        }

        void OnLine(string line)
        {
            var (tag, rest) = Split(line);
            switch (tag)
            {
                case "@body":
                    bodyInPlace = true;
                    ui.Show(Row.Body, RowState.Done);
                    OwnersPart();
                    ui.Show(Row.Ears, o.SkipModel ? RowState.Skipped : RowState.Working);
                    break;
                case "@fetch":
                    var f = rest.Split(' ');
                    if (f.Length >= 2 && long.TryParse(f[0], CultureInfo.InvariantCulture, out var done) && long.TryParse(f[1], CultureInfo.InvariantCulture, out var total))
                    {
                        ui.Show(Row.Ears, RowState.Working, SetupWords.EarsRow);
                        ui.Fetching(done, total);
                    }
                    break;
                case "@test":
                    ui.Show(Row.Ears, RowState.Working, SetupWords.EarsTesting);
                    break;
                case "@ears":
                    if (Enum.TryParse<EarsOutcome>(rest, out var e)) ears = e;
                    break;
                case "@failed":
                    failed = rest;
                    break;
                case "@task":
                    break;
                default:
                    ui.Detail(line);
                    break;
            }
        }

        if (o.SkipAdminPart)
        {
            // The developer's way to set up only the owner's part, against a body built elsewhere.
            ui.Show(Row.Body, RowState.Skipped);
            OwnersPart();
            ui.Show(Row.Ears, RowState.Skipped);
        }
        else
        {
            var progress = Path.Combine(Path.GetTempPath(), $"eyesnhands-setup-{Guid.NewGuid():N}.progress");
            ui.OnCancel = () => { try { File.WriteAllText(Progress.CancelFile(progress), ""); } catch (IOException) { } };
            var args = new List<string> { "elevated-install", "--payload", p.Payload, "--install-dir", p.InstallDir, "--sid", sys.UserSid, "--progress", progress };
            if (o.SkipModel) args.Add("--skip-model");
            if (o.ModelSource is { } src) { args.Add("--model-source"); args.Add(Path.GetFullPath(src)); }
            int? code;
            try { code = sys.RunElevated(args, progress, OnLine); }
            finally
            {
                ui.OnCancel = null;
                foreach (var f in new[] { progress, Progress.CancelFile(progress) }) try { File.Delete(f); } catch (IOException) { }
            }

            if (code is null)
            {
                ui.Show(Row.Body, RowState.Failed);
                ui.Finish(false, [SetupWords.Declined]);
                return 1;
            }
            if (code == Elevated.CancelledBeforeBody)
            {
                ui.Show(Row.Body, RowState.Skipped);
                ui.Finish(false, ["Cancelled. Nothing was installed."]);
                return 3;
            }
            if (code != 0)
            {
                if (!bodyInPlace)
                {
                    ui.Show(Row.Body, RowState.Failed);
                    ui.Finish(false, ["The body could not be installed, so nothing was changed." + (failed is null ? "" : $" ({failed})")]);
                }
                else
                {
                    ui.Show(Row.Ears, RowState.Failed);
                    ui.Finish(false, ["The body could not be set up completely" + (failed is null ? "" : $" ({failed})") + ". Run this installer again."]);
                }
                return 1;
            }
            OwnersPart();
        }

        ui.Show(Row.Ears, ears switch
        {
            EarsOutcome.Kept or EarsOutcome.Large or EarsOutcome.Small => RowState.Done,
            EarsOutcome.TooSlow or EarsOutcome.NotFetched => RowState.Failed,
            _ => RowState.Skipped,
        }, ears switch
        {
            EarsOutcome.Kept => "The ears: the speech model already here",
            EarsOutcome.Large => "The ears: the large speech model",
            EarsOutcome.Small => "The ears: the smaller speech model",
            EarsOutcome.TooSlow => "The ears: off, this PC is too slow for them",
            EarsOutcome.NotFetched => "The ears: the speech model could not be fetched",
            _ => "The ears: not set up this time",
        });
        if (ownersPartFailed is not null)
        {
            ui.Finish(false, [SetupWords.ClaudeFailed(ownersPartFailed)]);
            return 1;
        }
        var hostAnswers = o.SkipAdminPart || sys.WaitForHost(TimeSpan.FromSeconds(30));
        ui.Finish(true, FinalWords(ears, hostAnswers, pathChanged));
        return 0;
    }

    /// <summary>U10's outcome, from how the ears ended and whether the host answers.</summary>
    internal static List<string> FinalWords(EarsOutcome? ears, bool hostAnswers, bool pathChanged)
    {
        var lines = new List<string>();
        switch (ears)
        {
            case EarsOutcome.Small: lines.Add(SetupWords.Smaller); break;
            case EarsOutcome.TooSlow: lines.Add(SetupWords.TooSlow); break;
            case EarsOutcome.NotFetched: lines.Add(SetupWords.NotFetched); break;
            case EarsOutcome.Cancelled: lines.Add(SetupWords.Cancelled); break;
        }
        var eyesAndHandsSaid = ears is EarsOutcome.NotFetched or EarsOutcome.Cancelled;
        if (!hostAnswers)
            lines.Add("The body host was installed but does not answer yet; it starts at your next sign-in, or run 'body host start'.");
        else lines.Add(eyesAndHandsSaid ? SetupWords.TypeHint : SetupWords.Ready);
        if (pathChanged) lines.Add("Open a new Claude Code window (or restart VS Code) so that it finds the body command.");
        return lines;
    }

    private static (string Tag, string Text) Split(string line)
    {
        if (!line.StartsWith('@')) return ("", line);
        var space = line.IndexOf(' ');
        return space < 0 ? (line, "") : (line[..space], line[(space + 1)..]);
    }

    // ───────────────────────────── uninstall ─────────────────────────────

    public int Uninstall(SetupPaths p, bool? deleteRecordings, bool skipAdminPart)
    {
        var delete = deleteRecordings ?? ui.AskDeleteRecordings();
        ui.Show(Row.Body, RowState.Working);
        if (!skipAdminPart)
        {
            var progress = Path.Combine(Path.GetTempPath(), $"eyesnhands-setup-{Guid.NewGuid():N}.progress");
            string? failed = null;
            var args = new List<string> { "elevated-uninstall", "--install-dir", p.InstallDir, "--sid", sys.UserSid, "--progress", progress, "--parent", Environment.ProcessId.ToString(CultureInfo.InvariantCulture) };
            if (delete) args.Add("--delete-recordings");
            int? code;
            try { code = sys.RunElevated(args, progress, line => { if (line.StartsWith("@failed ", StringComparison.Ordinal)) failed = line[8..]; else if (!line.StartsWith('@')) ui.Detail(line); }); }
            finally { try { File.Delete(progress); } catch (IOException) { } }
            if (code is null)
            {
                ui.Show(Row.Body, RowState.Failed);
                ui.Finish(false, [SetupWords.DeclinedRemove]);
                return 1;
            }
            if (code != 0)
            {
                ui.Show(Row.Body, RowState.Failed);
                ui.Finish(false, ["The body could not be removed completely" + (failed is null ? "." : $" ({failed}).") + " Run the uninstall again."]);
                return 1;
            }
        }
        ui.Show(Row.Body, RowState.Done);

        ui.Show(Row.Claude, RowState.Working);
        sys.RemoveFromPath(p.InstallDir);
        ClaudeConfig.RemoveSkill(p.ClaudeHome);
        var settingsFile = Path.Combine(p.ClaudeHome, "settings.json");
        if (File.Exists(settingsFile))
        {
            ClaudeConfig.Apply(settingsFile, ClaudeConfig.RemoveBody, keepFirstCopy: false);
            // A settings file that the install created, and that is now empty, goes too.
            if (!File.Exists(settingsFile + ".before-eyesnhands") && File.ReadAllText(settingsFile).Trim() == "{}")
                ClaudeConfig.WhenFree(settingsFile, () => File.Delete(settingsFile));
        }
        try { if (Directory.Exists(p.WorkRoot)) Directory.Delete(p.WorkRoot, recursive: true); } catch (Exception) { }
        ui.Show(Row.Claude, RowState.Done);

        ui.Finish(true,
        [
            "eyesNhands is removed: the program, the speech model, the sign-in task, the PATH entry, the allow rules, the skill and its hooks.",
            delete ? "The recordings were deleted, transcripts included." : "The recordings were kept, transcripts included.",
            $"The notebook is still at {p.Notebook}.",
        ]);
        return 0;
    }
}
