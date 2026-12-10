using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Body.Core;

using Body.Setup;

namespace Body.Integration;

/// <summary>
/// BL-6.1 — install, update and uninstall, with Windows itself (the admin prompt, the scheduled task,
/// the PATH, the list of apps) replaced by a stand-in, on folders in a temporary place.
/// </summary>
public sealed class InstallerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "eyesnhands-installer-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeSystem _sys = new();
    private readonly FakeUi _ui = new();

    public InstallerTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        foreach (var f in Directory.EnumerateFiles(_dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        try { Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string P(params string[] parts) => Path.Combine([_dir, .. parts]);

    private SetupPaths Paths(string payload) => new(payload, P("Program Files", "eyesNhands"), P("home", ".claude"), P("home", "eyesNhands", "notebook"), P("local", "eyesNhands"));

    /// <summary>A payload with every file a complete installer holds; the skill has the two blanks the installer fills.</summary>
    private string Payload(string name = "payload", string marker = "new")
    {
        var dir = P(name);
        foreach (var need in Installer.PayloadNeeds)
        {
            var f = Path.Combine(dir, need);
            Directory.CreateDirectory(Path.GetDirectoryName(f)!);
            File.WriteAllText(f, need.EndsWith("SKILL.md") ? "---\nname: eyesnhands\ncommand: \"{{BODY_EXE}}\"\n---\nThis skill is version {{VERSION}}.\n" : marker + ":" + need);
        }
        return dir;
    }

    // ───────────────────────────── the owner's side ─────────────────────────────

    [Fact]
    public void Given_the_admin_prompt_is_declined_then_nothing_is_installed()
    {
        _sys.Elevated = (_, _) => null;
        var p = Paths(Payload());
        var code = new Installer(_sys, _ui, "1.0.0").Install(p, new Installer.InstallOptions(false, false, null, false));

        Assert.Equal(1, code);
        Assert.Equal([SetupWords.Declined], _ui.Final);
        Assert.False(Directory.Exists(p.InstallDir));
        Assert.False(Directory.Exists(p.ClaudeHome));
        Assert.False(Directory.Exists(p.Notebook));
        Assert.Empty(_sys.PathAdded);
    }

    [Fact]
    public void The_owners_files_are_left_alone_when_the_body_could_not_be_put_in_place()
    {
        _sys.Elevated = (_, onLine) => { onLine("@failed the disk is full"); return 1; };
        var p = Paths(Payload());
        var code = new Installer(_sys, _ui, "1.0.0").Install(p, new Installer.InstallOptions(false, false, null, false));

        Assert.Equal(1, code);
        Assert.StartsWith("The body could not be installed, so nothing was changed", _ui.Final[0]);
        Assert.False(Directory.Exists(p.ClaudeHome));
        Assert.False(Directory.Exists(p.Notebook));
        Assert.Empty(_sys.PathAdded);
    }

    [Fact]
    public void An_incomplete_installer_installs_nothing()
    {
        var payload = Payload();
        File.Delete(Path.Combine(payload, "eyesnhands-ears.exe"));
        var code = new Installer(_sys, _ui, "1.0.0").Install(Paths(payload), new Installer.InstallOptions(false, false, null, false));
        Assert.Equal(1, code);
        Assert.Contains("eyesnhands-ears.exe is missing", _ui.Final[0]);
        Assert.Equal(0, _sys.ElevatedRuns);
    }

    [Fact]
    public void Once_the_body_is_in_place_the_skill_hooks_allow_rules_and_notebook_are_set_up_and_it_says_ready()
    {
        _sys.Elevated = (args, onLine) =>
        {
            Assert.Equal("elevated-install", args[0]);
            onLine("@body");
            onLine("@fetch 312000000 574041195 large-v3-turbo-q5_0");
            onLine("@test ggml-small-q5_1.bin");
            onLine("ggml-small-q5_1.bin: 3.2× as fast as speech, on the Cpu runtime.");
            onLine("@ears Small");
            onLine("@task");
            return 0;
        };
        var p = Paths(Payload());
        var code = new Installer(_sys, _ui, "1.0.0").Install(p, new Installer.InstallOptions(false, false, null, false));

        Assert.Equal(0, code);
        var skill = File.ReadAllText(Path.Combine(p.ClaudeHome, "skills", "eyesnhands", "SKILL.md"));
        Assert.Contains("This skill is version 1.0.0.", skill);
        Assert.Contains(p.InstallDir.Replace('\\', '/') + "/body.exe", skill);
        var settings = JsonNode.Parse(File.ReadAllText(Path.Combine(p.ClaudeHome, "settings.json")))!.AsObject();
        Assert.Contains("Bash(body *)", settings["permissions"]!["allow"]!.ToJsonString());
        Assert.Contains("session-start", settings["hooks"]!["SessionStart"]!.ToJsonString());
        Assert.True(File.Exists(Path.Combine(p.Notebook, "INDEX.md")));
        Assert.Equal([p.InstallDir], _sys.PathAdded);
        Assert.Equal([SetupWords.Smaller, SetupWords.Ready, "Open a new Claude Code window (or restart VS Code) so that it finds the body command."], _ui.Final);
        Assert.Contains((Row.Ears, RowState.Done), _ui.Rows);
        Assert.Equal((312000000L, 574041195L), _ui.LastFetch);
        Assert.Contains(_ui.Details, d => d.StartsWith("This PC: ", StringComparison.Ordinal));
    }

    [Fact]
    public void When_Claude_Codes_part_fails_the_body_and_ears_still_finish_and_the_owner_is_told_to_run_it_again()
    {
        var p = Paths(Payload());
        Directory.CreateDirectory(p.ClaudeHome);
        File.WriteAllText(Path.Combine(p.ClaudeHome, "settings.json"), "[\"not an object\"]");
        var afterTheFailure = new List<string>();
        _sys.Elevated = (_, onLine) =>
        {
            onLine("@body");
            foreach (var l in new[] { "@test ggml-small-q5_1.bin", "@ears Small", "@task" }) { onLine(l); afterTheFailure.Add(l); }
            return 0;
        };
        var code = new Installer(_sys, _ui, "1.0.0").Install(p, new Installer.InstallOptions(false, false, null, false));

        Assert.Equal(1, code);
        Assert.Equal(3, afterTheFailure.Count);
        Assert.Contains((Row.Claude, RowState.Failed), _ui.Rows);
        Assert.Contains((Row.Ears, RowState.Done), _ui.Rows);
        Assert.Single(_ui.Final);
        Assert.Contains("is not a JSON object", _ui.Final[0]);
        Assert.EndsWith("run this installer again to finish.", _ui.Final[0]);
        Assert.Equal("[\"not an object\"]", File.ReadAllText(Path.Combine(p.ClaudeHome, "settings.json")));
    }

    [Fact]
    public void Given_the_speech_model_cannot_be_fetched_then_the_install_finishes_without_the_ears()
    {
        _sys.Elevated = (_, onLine) => { onLine("@body"); onLine("@ears NotFetched"); onLine("@task"); return 0; };
        var p = Paths(Payload());
        var code = new Installer(_sys, _ui, "1.0.0").Install(p, new Installer.InstallOptions(false, false, null, false));
        Assert.Equal(0, code);
        Assert.Equal(SetupWords.NotFetched, _ui.Final[0]);
        Assert.Equal(SetupWords.TypeHint, _ui.Final[1]);
        Assert.Contains((Row.Ears, RowState.Failed), _ui.Rows);
        Assert.True(File.Exists(Path.Combine(p.ClaudeHome, "skills", "eyesnhands", "SKILL.md")));
    }

    [Fact]
    public void The_outcome_words_follow_U10()
    {
        Assert.Equal([SetupWords.Ready], Installer.FinalWords(EarsOutcome.Large, true, false));
        Assert.Equal([SetupWords.Ready], Installer.FinalWords(EarsOutcome.Kept, true, false));
        Assert.Equal([SetupWords.Smaller, SetupWords.Ready], Installer.FinalWords(EarsOutcome.Small, true, false));
        Assert.Equal([SetupWords.TooSlow, SetupWords.Ready], Installer.FinalWords(EarsOutcome.TooSlow, true, false));
        Assert.Equal([SetupWords.NotFetched, SetupWords.TypeHint], Installer.FinalWords(EarsOutcome.NotFetched, true, false));
        Assert.Equal([SetupWords.Cancelled, SetupWords.TypeHint], Installer.FinalWords(EarsOutcome.Cancelled, true, false));
        Assert.StartsWith("The body host was installed but does not answer yet", Installer.FinalWords(EarsOutcome.Large, false, false)[0]);
        Assert.Equal("Ready. In Claude Code, type: You have control of my PC: …", SetupWords.Ready);
        Assert.Equal("Nothing is watched or heard until you turn Learn on.", SetupWords.FixedLine);
    }

    [Theory]
    [InlineData(@"C:\Tools;;C:\Other")]
    [InlineData(@"C:\Tools;")]
    [InlineData("")]
    [InlineData(@"%USERPROFILE%\bin;C:\Tools")]
    public void Only_our_entry_is_added_to_the_owners_PATH_and_taking_it_away_leaves_it_exactly_as_it_was(string before)
    {
        const string dir = @"C:\Program Files\eyesNhands";
        var with = UserPath.With(before, dir);
        Assert.NotNull(with);
        Assert.Null(UserPath.With(with!, dir + @"\"));                 // already there: nothing changes
        Assert.Equal(before, UserPath.Without(with!, dir));
        Assert.Null(UserPath.Without(before, dir));                     // not there: nothing changes
    }

    // ───────────────────────────── the admin part: install and update ─────────────────────────────

    private static readonly byte[] LargeBytes = Encoding.ASCII.GetBytes("pretend large model");
    private static readonly byte[] SmallBytes = Encoding.ASCII.GetBytes("pretend small model");
    private static readonly ModelCheck.Model FakeLarge = new("large-v3-turbo-q5_0", "large.bin", LargeBytes.Length, Sha(LargeBytes), "https://example.invalid/large");
    private static readonly ModelCheck.Model FakeSmall = new("small-q5_1", "small.bin", SmallBytes.Length, Sha(SmallBytes), "https://example.invalid/small");

    private static string Sha(byte[] b) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b)).ToLowerInvariant();

    private sealed class Models
    {
        public int Fetches;
        public readonly List<(string Model, bool OnlyProcessor)> Timed = [];
        public Func<ModelCheck.Model, byte[]?> Bytes = m => m == FakeLarge ? LargeBytes : SmallBytes;
        public Func<string, bool, ModelSetup.Speed?> Speed = (_, _) => new ModelSetup.Speed(4.3, "Vulkan", false);
        public Action? DuringFetch;

        public ModelSetup Setup() => new((m, to, progress, ct) =>
        {
            Fetches++;
            DuringFetch?.Invoke();
            ct.ThrowIfCancellationRequested();
            var b = Bytes(m) ?? throw new HttpRequestException("no network");
            File.WriteAllBytes(to, b);
            progress(b.Length, b.Length);
        }, (file, onlyProcessor) => { Timed.Add((Path.GetFileName(file), onlyProcessor)); return Speed(file, onlyProcessor); }, FakeLarge, FakeSmall);
    }

    private ModelSetup.Outcome RunModels(Models m, CancellationToken ct = default) =>
        m.Setup().Run(P("models"), _ => { }, (_, _, _) => { }, _ => { }, ct);

    private JsonObject Choice() => JsonNode.Parse(File.ReadAllText(P("models", "model.json")))!.AsObject();

    [Fact]
    public void A_PC_that_runs_the_large_model_twice_as_fast_as_speech_keeps_it()
    {
        var m = new Models();
        var o = RunModels(m);
        Assert.Equal(EarsOutcome.Large, o.Code);
        Assert.False(o.EarsOff);
        Assert.Equal("large.bin", Choice()["file"]!.GetValue<string>());
        Assert.Equal(1, m.Fetches);
        Assert.False(File.Exists(P("models", "small.bin")));
    }

    [Fact]
    public void Given_no_graphics_chip_the_engine_can_use_then_setup_times_the_processor_and_keeps_the_smaller_model()
    {
        // The engine falls back to the processor by itself: large 0.68×, small 3.2× (this PC's processor, C-13).
        var m = new Models { Speed = (f, _) => new ModelSetup.Speed(f.EndsWith("large.bin") ? 0.68 : 3.2, "Cpu", false) };
        var o = RunModels(m);
        Assert.Equal(EarsOutcome.Small, o.Code);
        Assert.False(o.EarsOff);
        Assert.Equal("small.bin", Choice()["file"]!.GetValue<string>());
        Assert.False(File.Exists(P("models", "large.bin")));
        Assert.False(Choice()["processorOnly"]!.GetValue<bool>());
    }

    [Fact]
    public void When_the_graphics_chip_fails_the_speed_test_it_is_timed_again_on_the_processor_and_the_ears_keep_to_it()
    {
        var m = new Models { Speed = (f, onlyProcessor) => onlyProcessor ? new ModelSetup.Speed(f.EndsWith("large.bin") ? 0.68 : 3.2, "Cpu", true) : null };
        var o = RunModels(m);
        Assert.Equal(EarsOutcome.Small, o.Code);
        Assert.Equal([("large.bin", false), ("large.bin", true), ("small.bin", false), ("small.bin", true)], m.Timed);
        Assert.True(Choice()["processorOnly"]!.GetValue<bool>());
    }

    [Fact]
    public void Too_slow_for_either_model_sets_the_ears_off_and_says_so()
    {
        var m = new Models { Speed = (f, _) => new ModelSetup.Speed(f.EndsWith("large.bin") ? 0.3 : 0.7, "Cpu", false) };
        var o = RunModels(m);
        Assert.Equal(EarsOutcome.TooSlow, o.Code);
        Assert.True(o.EarsOff);
        Assert.Equal([SetupWords.TooSlow, SetupWords.Ready], Installer.FinalWords(o.Code, true, false));
    }

    [Fact]
    public void A_model_that_cannot_be_fetched_is_tried_again_then_the_ears_wait_for_the_next_install()
    {
        var m = new Models { Bytes = _ => null };
        var o = RunModels(m);
        Assert.Equal(EarsOutcome.NotFetched, o.Code);
        Assert.False(o.EarsOff);
        Assert.Equal(4, m.Fetches); // each model twice (E57: setup tries again)
        Assert.False(File.Exists(P("models", "model.json")));
    }

    [Fact]
    public void A_model_that_does_not_match_its_fingerprint_is_never_kept()
    {
        var m = new Models { Bytes = _ => Encoding.ASCII.GetBytes("something else") };
        var o = RunModels(m);
        Assert.Equal(EarsOutcome.NotFetched, o.Code);
        Assert.Empty(Directory.GetFiles(P("models")));
    }

    [Fact]
    public void Cancel_stops_the_ears_and_keeps_what_was_already_fetched()
    {
        using var cts = new CancellationTokenSource();
        var m = new Models { Speed = (_, _) => new ModelSetup.Speed(1.5, "Vulkan", false) };
        m.DuringFetch = () => { if (m.Fetches == 2) cts.Cancel(); };
        var o = RunModels(m, cts.Token);
        Assert.Equal(EarsOutcome.Cancelled, o.Code);
        Assert.True(File.Exists(P("models", "large.bin")));
        Assert.False(File.Exists(P("models", "model.json")));
    }

    [Fact]
    public void The_real_speed_test_runs_on_the_graphics_chip_and_again_on_the_processor_only()
    {
        if (!File.Exists(EarsWorkerTests.TinyModel)) return; // the developer's model cache; on other PCs setup itself is the check
        var onChip = ModelSetup.SpeedTest(EarsWorkerTests.EarsExe, EarsWorkerTests.TinyModel, EarsWorkerTests.Sample, onlyProcessor: false);
        var onProcessor = ModelSetup.SpeedTest(EarsWorkerTests.EarsExe, EarsWorkerTests.TinyModel, EarsWorkerTests.Sample, onlyProcessor: true);
        Assert.NotNull(onChip);
        Assert.NotNull(onProcessor);
        Assert.True(onChip!.Times > 0);
        Assert.Equal("Cpu", onProcessor!.Runtime);
        Assert.True(onProcessor.OnlyProcessor);

        // The whole choice, with the tiny model standing in for both: it keeps up easily.
        var tiny = new ModelCheck.Model("large-v3-turbo-q5_0", Path.GetFileName(EarsWorkerTests.TinyModel), new FileInfo(EarsWorkerTests.TinyModel).Length, ModelCheck.Sha256Of(EarsWorkerTests.TinyModel), "https://example.invalid/");
        var setup = new ModelSetup((m, to, progress, ct) => File.Copy(EarsWorkerTests.TinyModel, to, overwrite: true),
            (model, cpu) => ModelSetup.SpeedTest(EarsWorkerTests.EarsExe, model, EarsWorkerTests.Sample, cpu), tiny, tiny with { Name = "small-q5_1" });
        var said = new List<string>();
        var o = setup.Run(P("models"), said.Add, (_, _, _) => { }, _ => { }, CancellationToken.None);
        Assert.True(o.Code is EarsOutcome.Large or EarsOutcome.Small, string.Join(" | ", said));
        Assert.Contains(said, s => s.Contains("× as fast as speech", StringComparison.Ordinal));
    }

    /// <summary>The owner's state, as an earlier install and its use left it.</summary>
    private (string Install, string Data) EarlierInstall()
    {
        var install = P("Program Files", "eyesNhands");
        foreach (var f in Installer.PayloadNeeds) { Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(install, f))!); File.WriteAllText(Path.Combine(install, f), "old:" + f); }
        File.WriteAllText(Path.Combine(install, "gone-in-the-new-version.dll"), "old");
        Directory.CreateDirectory(Path.Combine(install, "models"));
        File.WriteAllBytes(Path.Combine(install, "models", "small.bin"), SmallBytes);
        File.WriteAllText(Path.Combine(install, "models", "model.json"), new JsonObject { ["name"] = FakeSmall.Name, ["file"] = FakeSmall.File, ["sha256"] = FakeSmall.Sha256 }.ToJsonString());

        var data = P("ProgramData", "eyesNhands", "S-1-5-21-1-2-3-1001");
        Directory.CreateDirectory(Path.Combine(data, "private", "recordings", "2026-11-25"));
        File.WriteAllText(Path.Combine(data, "private", "state.json"), "{\"stopped\":true,\"jobs\":{\"inbox-triage\":{\"trust\":\"earned\"}}}");
        File.WriteAllText(Path.Combine(data, "private", "recordings", "2026-11-25", "log.jsonl"), "{}");
        File.WriteAllText(Path.Combine(data, "private", "recordings", "2026-11-25", "transcript.jsonl"), "{}");
        Directory.CreateDirectory(Path.Combine(data, "public"));
        File.WriteAllText(Path.Combine(data, "public", "settings.json"), "{\"looksPerRun\":60}");
        return (install, data);
    }

    private static Dictionary<string, string> Snapshot(string dir) =>
        Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).ToDictionary(f => Path.GetRelativePath(dir, f), File.ReadAllText);

    [Fact]
    public void Running_a_newer_installer_keeps_stopped_trust_recordings_settings_and_a_matching_model()
    {
        var (install, data) = EarlierInstall();
        var before = Snapshot(data);
        var modelBefore = File.GetLastWriteTimeUtc(Path.Combine(install, "models", "small.bin"));
        var progressFile = P("progress.txt");
        var models = new Models();
        using var progress = new Progress(progressFile);

        var code = Elevated.Install(new Elevated.InstallOptions(Payload(), install, data, "S-1-5-21-1-2-3-1001", "1.1.0", false), _sys, models.Setup(), progress);

        Assert.Equal(0, code);
        Assert.Equal(before, Snapshot(data));                         // Stopped, trust, recordings and settings untouched
        Assert.Equal(0, models.Fetches);                               // the model whose fingerprint matches is kept
        Assert.Equal(modelBefore, File.GetLastWriteTimeUtc(Path.Combine(install, "models", "small.bin")));
        Assert.Equal("new:body.exe", File.ReadAllText(Path.Combine(install, "body.exe")));
        Assert.False(File.Exists(Path.Combine(install, "gone-in-the-new-version.dll")));
        var lines = File.ReadAllLines(progressFile);
        Assert.Equal(["@body", "@ears Kept", "@task"], lines.Where(l => l.StartsWith('@')).ToArray());
        Assert.Equal(["pause task", "stop body", "uninstall entry 1.1.0", "register task", "start task"], _sys.Calls);
    }

    [Fact]
    public void A_body_command_still_running_in_a_session_is_replaced_all_the_same()
    {
        var (install, data) = EarlierInstall();
        // A running program is open for reading and may be renamed, but not overwritten.
        using (new FileStream(Path.Combine(install, "body.exe"), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
        {
            using var progress = new Progress(null);
            var code = Elevated.Install(new Elevated.InstallOptions(Payload(), install, data, "S-1", "1.1.0", true), _sys, new Models().Setup(), progress);
            Assert.Equal(0, code);
            Assert.Equal("new:body.exe", File.ReadAllText(Path.Combine(install, "body.exe")));
        }
    }

    [Fact]
    public void A_folder_that_is_not_an_eyesNhands_folder_is_never_written_into()
    {
        var install = P("somewhere");
        Directory.CreateDirectory(install);
        File.WriteAllText(Path.Combine(install, "important.txt"), "mine");
        var progressFile = P("progress.txt");
        using var progress = new Progress(progressFile);
        var code = Elevated.Install(new Elevated.InstallOptions(Payload(), install, P("data"), "S-1", "1.0.0", true), _sys, new Models().Setup(), progress);
        Assert.Equal(1, code);
        Assert.Equal(["important.txt"], Directory.GetFiles(install).Select(Path.GetFileName));
        Assert.Empty(_sys.Calls);
        Assert.Contains(File.ReadAllLines(progressFile), l => l.StartsWith("@failed ", StringComparison.Ordinal));
    }

    [Fact]
    public void Cancel_before_the_body_is_in_place_changes_nothing()
    {
        var progressFile = P("progress.txt");
        File.WriteAllText(progressFile, "");
        File.WriteAllText(Progress.CancelFile(progressFile), "");
        using var progress = new Progress(progressFile);
        var code = Elevated.Install(new Elevated.InstallOptions(Payload(), P("Program Files", "eyesNhands"), P("data"), "S-1", "1.0.0", false), _sys, new Models().Setup(), progress);
        Assert.Equal(Elevated.CancelledBeforeBody, code);
        Assert.False(Directory.Exists(P("Program Files", "eyesNhands")));
        Assert.Empty(_sys.Calls);
    }

    [Fact]
    public void A_PC_too_slow_for_the_ears_has_them_set_to_off_in_its_settings()
    {
        var install = P("Program Files", "eyesNhands");
        var data = P("data");
        var models = new Models { Speed = (_, _) => new ModelSetup.Speed(0.4, "Cpu", false) };
        using var progress = new Progress(null);
        Assert.Equal(0, Elevated.Install(new Elevated.InstallOptions(Payload(), install, data, "S-1", "1.0.0", false), _sys, models.Setup(), progress));
        var settings = BodySettings.FromJson(File.ReadAllText(Places.SettingsFile(data)), out _);
        Assert.Equal(Names.Off, settings.Ears);
    }

    // ───────────────────────────── uninstall ─────────────────────────────

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Uninstall_removes_everything_and_the_speech_model_asks_about_the_recordings_and_leaves_the_notebook(bool deleteRecordings)
    {
        var (install, data) = EarlierInstall();
        var p = Paths(Payload()) with { InstallDir = install };
        // The owner's side as an install left it.
        Notebook.Ensure(p.Notebook);
        File.WriteAllText(Path.Combine(p.Notebook, "owner", "profile", "name.md"), "the owner's own fact");
        ClaudeConfig.InstallSkill(Path.Combine(p.Payload, "skill", "eyesnhands"), p.ClaudeHome, install, "1.0.0");
        Directory.CreateDirectory(p.ClaudeHome);
        File.WriteAllText(Path.Combine(p.ClaudeHome, "settings.json"), "{\"model\":\"opus\"}");
        ClaudeConfig.Apply(Path.Combine(p.ClaudeHome, "settings.json"), s => ClaudeConfig.AddBody(s, install));
        Directory.CreateDirectory(Path.Combine(p.WorkRoot, "work", "R-1"));

        _ui.DeleteRecordings = deleteRecordings;
        _sys.Elevated = (args, _) =>
        {
            Assert.Equal("elevated-uninstall", args[0]);
            Assert.Equal(deleteRecordings, args.Contains("--delete-recordings"));
            using var progress = new Progress(null);
            return Elevated.Uninstall(new Elevated.UninstallOptions(install, data, deleteRecordings, []), _sys, progress);
        };
        var code = new Installer(_sys, _ui, "1.0.0").Uninstall(p, deleteRecordings: null, skipAdminPart: false);

        Assert.Equal(0, code);
        Assert.True(_ui.Asked);
        Assert.False(Directory.Exists(install));                       // the program and the speech model
        Assert.False(Directory.Exists(Path.Combine(p.ClaudeHome, "skills", "eyesnhands")));
        Assert.Equal("{\"model\":\"opus\"}", JsonNode.Parse(File.ReadAllText(Path.Combine(p.ClaudeHome, "settings.json")))!.ToJsonString());
        Assert.False(Directory.Exists(p.WorkRoot));
        Assert.Equal("the owner's own fact", File.ReadAllText(Path.Combine(p.Notebook, "owner", "profile", "name.md")));
        Assert.Contains($"The notebook is still at {p.Notebook}.", _ui.Final);
        Assert.Equal([install], _sys.Unpath);
        Assert.Equal(["delete task", "stop body and commands", "remove uninstall entry"], _sys.Calls);
        if (deleteRecordings)
        {
            Assert.False(Directory.Exists(data));
            Assert.False(Directory.Exists(Path.GetDirectoryName(data)));
            Assert.Contains("The recordings were deleted, transcripts included.", _ui.Final);
        }
        else
        {
            var left = Directory.EnumerateFiles(data, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(data, f)).Order().ToList();
            Assert.Equal([Path.Combine("private", "recordings", "2026-11-25", "log.jsonl"), Path.Combine("private", "recordings", "2026-11-25", "transcript.jsonl")], left);
            Assert.Contains("The recordings were kept, transcripts included.", _ui.Final);
        }
    }

    [Fact]
    public void A_Claude_Code_settings_file_that_the_install_created_goes_with_the_uninstall()
    {
        var p = Paths(Payload());
        _sys.Elevated = (args, onLine) => { if (args[0] == "elevated-install") { onLine("@body"); onLine("@ears Large"); } return 0; };
        var installer = new Installer(_sys, _ui, "1.0.0");
        Assert.Equal(0, installer.Install(p, new Installer.InstallOptions(false, false, null, false)));
        Assert.True(File.Exists(Path.Combine(p.ClaudeHome, "settings.json")));
        Assert.Equal(0, installer.Uninstall(p, deleteRecordings: false, skipAdminPart: false));
        Assert.False(File.Exists(Path.Combine(p.ClaudeHome, "settings.json")));
        Assert.False(File.Exists(Path.Combine(p.ClaudeHome, "settings.json.before-eyesnhands")));
    }

    [Fact]
    public void Given_the_admin_prompt_is_declined_at_uninstall_then_nothing_is_removed()
    {
        var (install, _) = EarlierInstall();
        _sys.Elevated = (_, _) => null;
        var p = Paths(Payload()) with { InstallDir = install };
        Assert.Equal(1, new Installer(_sys, _ui, "1.0.0").Uninstall(p, deleteRecordings: false, skipAdminPart: false));
        Assert.Equal([SetupWords.DeclinedRemove], _ui.Final);
        Assert.True(File.Exists(Path.Combine(install, "body.exe")));
        Assert.Empty(_sys.Unpath);
    }

    [Fact]
    public void An_uninstall_run_from_inside_the_install_folder_deletes_it_once_setup_has_ended()
    {
        var (install, data) = EarlierInstall();
        using var progress = new Progress(null);
        Assert.Equal(0, Elevated.Uninstall(new Elevated.UninstallOptions(install, data, true, [111, 222]), _sys, progress));
        Assert.True(Directory.Exists(install));
        Assert.Equal((install, new[] { 111, 222 }), _sys.DeletedWhenFree);
    }

    // ───────────────────────────── the one installer ─────────────────────────────

    private string ZipOf(Dictionary<string, string> files)
    {
        var zip = P("payload.zip");
        using var z = ZipFile.Open(zip, ZipArchiveMode.Create);
        foreach (var (name, text) in files)
        {
            using var w = new StreamWriter(z.CreateEntry(name).Open());
            w.Write(text);
        }
        return zip;
    }

    [Fact]
    public void The_installer_finds_and_unpacks_the_body_it_carries()
    {
        var zip = ZipOf(new() { ["eyesnhands-setup.exe"] = "setup", ["skill/eyesnhands/SKILL.md"] = "skill", ["runtimes/vulkan/win-x64/whisper.dll"] = "engine" });
        var installer = P("eyesNhands-installer.exe");
        using (var output = File.Create(installer))
        using (var program = new MemoryStream(Encoding.ASCII.GetBytes(new string('M', 5000))))
        using (var z = File.OpenRead(zip))
            Body.Launcher.Payload.Append(output, program, z);

        using var file = File.OpenRead(installer);
        var place = Body.Launcher.Payload.Find(file);
        Assert.NotNull(place);
        Assert.Equal(5000, place!.Value.Offset);
        var to = P("unpacked");
        Body.Launcher.Payload.Extract(file, place.Value, to);
        Assert.Equal("setup", File.ReadAllText(Path.Combine(to, "eyesnhands-setup.exe")));
        Assert.Equal("skill", File.ReadAllText(Path.Combine(to, "skill", "eyesnhands", "SKILL.md")));
        Assert.Equal("engine", File.ReadAllText(Path.Combine(to, "runtimes", "vulkan", "win-x64", "whisper.dll")));
    }

    [Fact]
    public void A_file_that_carries_no_body_or_a_damaged_one_is_refused()
    {
        using (var plain = new MemoryStream(Encoding.ASCII.GetBytes(new string('M', 100))))
            Assert.Null(Body.Launcher.Payload.Find(plain));
        var bytes = new byte[200];
        BitConverter.GetBytes(50L).CopyTo(bytes, 176);   // claims the zip starts at 50…
        BitConverter.GetBytes(10L).CopyTo(bytes, 184);   // …and is 10 long: it does not reach the trailer
        Body.Launcher.Payload.Mark.CopyTo(bytes, 192);
        using var damaged = new MemoryStream(bytes);
        Assert.Null(Body.Launcher.Payload.Find(damaged));
    }

    [Fact]
    public void A_zip_entry_that_points_outside_the_folder_is_refused()
    {
        var zip = ZipOf(new() { ["../outside.txt"] = "x" });
        var installer = P("bad.exe");
        using (var output = File.Create(installer))
        using (var program = new MemoryStream([1, 2, 3]))
        using (var z = File.OpenRead(zip))
            Body.Launcher.Payload.Append(output, program, z);
        using var file = File.OpenRead(installer);
        Assert.Throws<InvalidDataException>(() => Body.Launcher.Payload.Extract(file, Body.Launcher.Payload.Find(file)!.Value, P("unpacked")));
        Assert.False(File.Exists(P("outside.txt")));
    }

    // ───────────────────────────── U10, the setup window ─────────────────────────────

    [Fact]
    public void The_setup_window_shows_its_rows_the_fetch_the_outcome_and_the_fixed_line()
    {
        Exception? failed = null;
        var t = new Thread(() =>
        {
            try
            {
                using var form = new SetupForm(removing: false);
                ISetupUi ui = form;
                form.CreateControl();
                ui.Show(Row.Body, RowState.Done);
                ui.Show(Row.Claude, RowState.Done);
                ui.Show(Row.Ears, RowState.Working);
                ui.Fetching(312_000_000, 574_041_195);
                ui.Detail("This PC: 2 screens (2560×1440 at 125%, 1920×1080 at 100%) · keyboard United Kingdom · language en-GB");
                var texts = form.Controls.Cast<Control>().Select(c => c.Text).ToList();
                Assert.Contains(SetupWords.Title, texts);
                Assert.Contains(SetupWords.FixedLine, texts);
                Assert.Contains(SetupWords.EarsSub, texts);
                Assert.Contains("312 / 574 MB", texts);
                Assert.Contains("Cancel", texts);
                Snapshot(form, "u10-fetching.png");

                ui.Show(Row.Ears, RowState.Done, "The ears: the smaller speech model");
                ui.Finish(true, Installer.FinalWords(EarsOutcome.Small, true, false));
                texts = form.Controls.Cast<Control>().Select(c => c.Text).ToList();
                Assert.Contains(SetupWords.Smaller + Environment.NewLine + SetupWords.Ready, texts);
                Assert.Contains("Close", texts);
                Snapshot(form, "u10-done.png");
            }
            catch (Exception ex) { failed = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (failed is not null) throw new Xunit.Sdk.XunitException(failed.ToString());
    }

    /// <summary>A picture of the window, drawn off the screen, when a developer asks for one.</summary>
    private static void Snapshot(Form form, string name)
    {
        if (Environment.GetEnvironmentVariable("EYESNHANDS_SNAPSHOT_DIR") is not { Length: > 0 } dir) return;
        // Shown far off the screens, so every label has its window and draws.
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-20000, -20000);
        form.ShowInTaskbar = false;
        form.Show();
        Application.DoEvents();
        using var bmp = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
        bmp.Save(Path.Combine(dir, name), System.Drawing.Imaging.ImageFormat.Png);
    }

    // ───────────────────────────── the notices and the version ─────────────────────────────

    private static string RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "claude-body.sln"))) dir = dir.Parent;
        return Path.Combine([dir!.FullName, .. parts]);
    }

    [Fact]
    public void The_third_party_notices_list_each_bundled_part_and_the_speech_model_with_its_copyright_and_licence()
    {
        var notices = File.ReadAllText(RepoFile("install", "THIRD-PARTY-NOTICES.txt"));
        // Each part the build's notices check lets through, with its copyright and licence (B-6).
        (string Part, string Copyright, string Licence)[] parts =
        [
            (".NET (the runtime, and the Windows Desktop runtime with Windows Forms)", "Copyright (c) .NET Foundation and Contributors", "MIT License"),
            ("Microsoft.Extensions.AI.Abstractions.dll", "© Microsoft Corporation", "MIT License"),
            ("System.Numerics.Tensors.dll", "© Microsoft Corporation", "MIT License"),
            ("Microsoft.Windows.SDK.NET.dll", "Copyright (c) Microsoft Corporation", "https://aka.ms/WinSDKLicenseURL"),
            ("WinRT.Runtime.dll", "Copyright (c) Microsoft Corporation", "MIT License"),
            ("Whisper.net 1.9.1", "Copyright (c) 2024 sandrohanea", "MIT License"),
            ("ggml-vulkan-whisper.dll", "Copyright (c) 2023-2024 The ggml authors", "MIT License"),
            ("ggml-cpu-whisper.dll", "Copyright (c) 2023-2024 The ggml authors", "MIT License"),
            ("NAudio.Core.dll, NAudio.Wasapi.dll", "Copyright (c) Mark Heath", "MIT License"),
            ("The Whisper speech models", "Copyright (c) 2022 OpenAI", "MIT License"),
        ];
        foreach (var (part, copyright, licence) in parts)
        {
            var at = notices.IndexOf(part, StringComparison.Ordinal);
            Assert.True(at >= 0, $"the notices do not name {part}");
            var next = notices.IndexOf("\n\n\n", at, StringComparison.Ordinal);
            var section = notices[at..(next < 0 ? notices.Length : next)];
            Assert.Contains(copyright, section);
            Assert.Contains(licence, section);
        }
        Assert.Contains("THIRD-PARTY-NOTICES-dotnet.txt", notices);
        Assert.Contains(ModelCheck.Large.File, notices);
        Assert.Contains(ModelCheck.Small.File, notices);
    }

    /// <summary>
    /// The skill's header must be real YAML: Claude Code ignores a header it cannot read, and with it the
    /// triggers and the freeze hook (found by build check C-3: an unquoted description holding ": ").
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_skill_header_is_valid_YAML_with_its_triggers_and_its_freeze_hook(bool asInstalled)
    {
        var text = File.ReadAllText(RepoFile("skill", "eyesnhands", "SKILL.md"));
        if (asInstalled)
        {
            var home = P("installed", ".claude");
            ClaudeConfig.InstallSkill(Path.GetDirectoryName(RepoFile("skill", "eyesnhands", "SKILL.md"))!, home, @"C:\Program Files\eyesNhands", "1.0.0");
            text = File.ReadAllText(Path.Combine(home, "skills", "eyesnhands", "SKILL.md"));
        }
        var header = System.Text.RegularExpressions.Regex.Match(text, "^---\r?\n(.*?)\r?\n---\r?\n", System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.True(header.Success, "the skill has no header");
        var yaml = new YamlDotNet.RepresentationModel.YamlStream();
        yaml.Load(new StringReader(header.Groups[1].Value));
        var root = (YamlDotNet.RepresentationModel.YamlMappingNode)yaml.Documents[0].RootNode;

        Assert.Equal("eyesnhands", root["name"].ToString());
        var description = root["description"].ToString();
        foreach (var trigger in new[] { "You have control of my PC: …", "start learning", "I am going out until 16:00", "I'm back" })
            Assert.Contains(trigger, description);
        var group = (YamlDotNet.RepresentationModel.YamlMappingNode)((YamlDotNet.RepresentationModel.YamlSequenceNode)((YamlDotNet.RepresentationModel.YamlMappingNode)root["hooks"])["PreToolUse"])[0];
        Assert.Equal("*", group["matcher"].ToString());
        var hook = (YamlDotNet.RepresentationModel.YamlMappingNode)((YamlDotNet.RepresentationModel.YamlSequenceNode)group["hooks"])[0];
        Assert.Equal(asInstalled ? "C:/Program Files/eyesNhands/body.exe" : "{{BODY_EXE}}", hook["command"].ToString());
        Assert.Equal(["hook", "pretool"], ((YamlDotNet.RepresentationModel.YamlSequenceNode)hook["args"]).Select(n => n.ToString()));
    }

    [Fact]
    public void The_skill_carries_its_version_and_tells_the_owner_when_the_host_differs()
    {
        var skill = File.ReadAllText(RepoFile("skill", "eyesnhands", "SKILL.md"));
        Assert.Contains("This skill is version **{{VERSION}}**", skill);
        Assert.Contains("If `host` in the answer is a different version", skill);
    }

    // ───────────────────────────── stand-ins ─────────────────────────────

    private sealed class FakeSystem : ISetupSystem
    {
        public Func<IReadOnlyList<string>, Action<string>, int?> Elevated = (_, onLine) => { onLine("@body"); onLine("@ears Large"); return 0; };
        public int ElevatedRuns;
        public readonly List<string> PathAdded = [];
        public readonly List<string> Unpath = [];
        public readonly List<string> Calls = [];
        public (string, int[])? DeletedWhenFree;

        public string UserSid => "S-1-5-21-1-2-3-1001";

        public int? RunElevated(IReadOnlyList<string> args, string progressFile, Action<string> onLine)
        {
            ElevatedRuns++;
            return Elevated(args, onLine);
        }

        public bool AddToPath(string dir) { PathAdded.Add(dir); return true; }
        public bool RemoveFromPath(string dir) { Unpath.Add(dir); return true; }
        public bool WaitForHost(TimeSpan timeout) => true;
        public void StopBody(string installDir, bool commandsToo) { if (Calls.LastOrDefault() is not ("stop body" or "stop body and commands")) Calls.Add(commandsToo ? "stop body and commands" : "stop body"); }
        public void PauseSignInTask() => Calls.Add("pause task");
        public void RegisterSignInTask(string userSid, string hostExe) => Calls.Add("register task");
        public void StartSignInTask() => Calls.Add("start task");
        public void DeleteSignInTask() => Calls.Add("delete task");
        public void WriteUninstallEntry(string installDir, string version, long bytes) => Calls.Add("uninstall entry " + version);
        public void RemoveUninstallEntry() => Calls.Add("remove uninstall entry");
        public void DeleteWhenFree(string dir, IReadOnlyList<int> waitFor) => DeletedWhenFree = (dir, waitFor.ToArray());
    }

    private sealed class FakeUi : ISetupUi
    {
        public readonly List<(Row, RowState)> Rows = [];
        public readonly List<string> Details = [];
        public List<string> Final = [];
        public (long, long) LastFetch;
        public bool DeleteRecordings;
        public bool Asked;

        public Action? OnCancel { set { } }
        public void Show(Row row, RowState state, string? text = null) => Rows.Add((row, state));
        public void Fetching(long done, long total) => LastFetch = (done, total);
        public void Detail(string line) => Details.Add(line);
        public void Finish(bool ok, IReadOnlyList<string> lines) => Final = [.. lines];
        public bool AskDeleteRecordings() { Asked = true; return DeleteRecordings; }
    }
}
