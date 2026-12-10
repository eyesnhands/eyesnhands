using System.Reflection;
using Body.Core;

namespace Body.Setup;

/// <summary>
/// <c>eyesnhands-setup install</c> (the default) and <c>eyesnhands-setup uninstall</c> (01 §2, E36).
/// It shows the setup window (U10); with <c>--quiet</c> it writes plain lines instead, for a script.
/// The one installer carries it and runs it; the install folder keeps a copy for uninstalling.
/// Exit codes: 0 done, 1 not done (declined, incomplete or failed), 2 wrong arguments, 3 cancelled.
/// </summary>
internal static class Program
{
    public static string Version =>
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    [STAThread]
    private static int Main(string[] args)
    {
        var a = ParsedArgs.Parse(args.Length == 0 ? ["install"] : args);
        var sys = new WindowsSystem();
        try
        {
            switch (a.Error is null ? a.Verb : "")
            {
                case "elevated-install":
                {
                    var o = Elevated.InstallFrom(a, Version);
                    using var progress = new Progress(a.Opt("progress"));
                    return Elevated.Install(o, sys, ModelSetup.ForThisPc(o.InstallDir, a.Opt("model-source")), progress);
                }
                case "elevated-uninstall":
                {
                    using var progress = new Progress(a.Opt("progress"));
                    return Elevated.Uninstall(Elevated.UninstallFrom(a), sys, progress);
                }
                case "install":
                case "uninstall":
                {
                    // A stray word is refused, not ignored (a folder name with a space that lost its quotes, say).
                    if (a.Positionals.Count > 0) return Usage($"unexpected '{a.Positionals[0]}'");
                    // One setup at a time: two would work on the same folder (a double-click, say).
                    using var one = new Mutex(initiallyOwned: true, @"Local\eyesNhands-setup", out var first);
                    if (!first) return AlreadyRunning(a.Has("quiet"));
                    return a.Has("quiet") ? RunQuiet(a, sys) : RunWindow(a, sys);
                }
                default:
                    return Usage(a.Error ?? $"unknown command '{a.Verb}'");
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"eyesNhands setup failed: {ex.Message}");
            return 1;
        }
    }

    private static int Run(ParsedArgs a, ISetupUi ui, ISetupSystem sys)
    {
        var paths = SetupPaths.From(a);
        var installer = new Installer(sys, ui, Version);
        if (a.Verb == "uninstall")
        {
            bool? delete = a.Has("delete-recordings") ? true : a.Has("keep-recordings") ? false : null;
            return installer.Uninstall(paths, delete, a.Has("skip-admin-part"));
        }
        return installer.Install(paths, new Installer.InstallOptions(a.Has("skip-admin-part"), a.Has("skip-model"), a.Opt("model-source"), a.Has("freeze-in-settings")));
    }

    private static int RunQuiet(ParsedArgs a, ISetupSystem sys)
    {
        ConsoleUi.UseParentConsole();
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine(a.Verb == "uninstall" ? SetupWords.RemovingTitle : SetupWords.Title);
        var code = Run(a, new ConsoleUi(Console.Out, canAsk: false), sys);
        if (a.Verb == "install") Console.WriteLine(SetupWords.FixedLine);
        return code;
    }

    private static int RunWindow(ParsedArgs a, ISetupSystem sys)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var form = new SetupForm(removing: a.Verb == "uninstall");
        var code = 1;
        form.Shown += (_, _) => new Thread(() =>
        {
            try { code = Run(a, form, sys); }
            catch (Exception ex) { form.Finish(false, [$"eyesNhands setup failed: {ex.Message}"]); }
        }) { IsBackground = true, Name = "setup" }.Start();
        Application.Run(form);
        return code;
    }

    private static int AlreadyRunning(bool quiet)
    {
        const string words = "eyesNhands setup is already running.";
        if (quiet) { ConsoleUi.UseParentConsole(); Console.Error.WriteLine(words); }
        else MessageBox.Show(words, "eyesNhands", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return 1;
    }

    private static int Usage(string why)
    {
        ConsoleUi.UseParentConsole();
        Console.Error.WriteLine(why);
        Console.Error.WriteLine("usage: eyesnhands-setup [install] [--quiet] | uninstall [--quiet] [--delete-recordings|--keep-recordings]");
        return 2;
    }
}
