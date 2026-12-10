using System.Security.Cryptography;
using System.Text;

namespace Body.Core;

/// <summary>
/// Where things live (02 §1), worked out at every start from the user and the machine, never fixed
/// to one PC (D-56). The command and the host both use this so they always agree. Setting
/// <see cref="RootEnv"/> puts a developer's copy entirely under one folder, with its own channel.
/// </summary>
public static class Places
{
    public const string RootEnv = "EYESNHANDS_ROOT";
    public const string ProductFolder = "eyesNhands";

    public static string? DevRoot()
    {
        var root = Environment.GetEnvironmentVariable(RootEnv);
        return string.IsNullOrWhiteSpace(root) ? null : Path.GetFullPath(root.Trim());
    }

    public static string PipeName(string userSid, string? devRoot) =>
        devRoot is null ? $"eyesnhands-{userSid}" : $"eyesnhands-dev-{Hash(devRoot)}";

    public static string DataRoot(string userSid, string programData, string? devRoot) =>
        devRoot is null ? Path.Combine(programData, ProductFolder, userSid) : Path.Combine(devRoot, "data");

    public static string PrivateDir(string dataRoot) => Path.Combine(dataRoot, "private");
    public static string PublicDir(string dataRoot) => Path.Combine(dataRoot, "public");
    public static string PublicStateFile(string dataRoot) => Path.Combine(PublicDir(dataRoot), "state.json");
    public static string SettingsFile(string dataRoot) => Path.Combine(PublicDir(dataRoot), "settings.json");
    public static string LogFile(string dataRoot) => Path.Combine(PublicDir(dataRoot), "host.log");

    public static string WorkRoot(string localAppData, string? devRoot) =>
        devRoot is null ? Path.Combine(localAppData, ProductFolder, "work") : Path.Combine(devRoot, "work");

    public static string Notebook(string userProfile, string? devRoot) =>
        devRoot is null ? Path.Combine(userProfile, ProductFolder, "notebook") : Path.Combine(devRoot, "notebook");

    /// <summary>The name of the sign-in task that keeps the host alive (Job 7).</summary>
    public const string SignInTask = "eyesNhands body host";

    private static string Hash(string path)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(path.TrimEnd('\\', '/').ToLowerInvariant()));
        return Convert.ToHexString(bytes, 0, 6).ToLowerInvariant();
    }
}
