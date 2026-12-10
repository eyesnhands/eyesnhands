namespace Body.Core;

/// <summary>
/// The argv of one <c>body</c> call, read directly (the console-tool habit of D-36): the verb, the
/// positional words in order, and <c>--name value</c> options. <c>--</c> ends the options.
/// </summary>
public sealed class ParsedArgs
{
    /// <summary>Options that take no value.</summary>
    public static readonly HashSet<string> Flags = new(StringComparer.Ordinal)
    {
        "list", "waiting", "no-words",
        // The installer's switches.
        "skip-admin-part", "delete-recordings", "keep-recordings", "freeze-in-settings", "skip-model", "quiet",
    };

    public string Verb { get; private init; } = "";
    public List<string> Positionals { get; } = [];
    public Dictionary<string, string?> Options { get; } = new(StringComparer.Ordinal);
    public string? Error { get; private set; }

    public string? this[int i] => i < Positionals.Count ? Positionals[i] : null;

    public static ParsedArgs Parse(IReadOnlyList<string> argv)
    {
        if (argv.Count == 0) return new ParsedArgs { Error = "no verb given; run 'body status'" };
        var p = new ParsedArgs { Verb = argv[0].Trim().ToLowerInvariant() };
        var endOfOptions = false;
        for (var i = 1; i < argv.Count; i++)
        {
            var a = argv[i];
            if (!endOfOptions && a == "--") { endOfOptions = true; continue; }
            if (!endOfOptions && a.StartsWith("--", StringComparison.Ordinal) && a.Length > 2)
            {
                var name = a[2..];
                string? value = null;
                var eq = name.IndexOf('=');
                if (eq >= 0) { value = name[(eq + 1)..]; name = name[..eq]; }
                name = name.ToLowerInvariant();
                if (value is null && !Flags.Contains(name))
                {
                    if (i + 1 >= argv.Count) { p.Error = $"--{name} needs a value"; return p; }
                    value = argv[++i];
                }
                if (p.Options.ContainsKey(name)) { p.Error = $"--{name} given twice"; return p; }
                p.Options[name] = value;
                continue;
            }
            p.Positionals.Add(a);
        }
        return p;
    }

    public bool Has(string name) => Options.ContainsKey(name);
    public string? Opt(string name) => Options.TryGetValue(name, out var v) ? v : null;

    /// <summary>The options present that are not in <paramref name="allowed"/>, for a clear bad-request.</summary>
    public string? UnknownOption(params string[] allowed)
    {
        foreach (var k in Options.Keys)
            if (Array.IndexOf(allowed, k) < 0) return k;
        return null;
    }

    public bool TryInt(string name, int min, int max, out int value, out string? error)
    {
        value = 0;
        error = null;
        var raw = Opt(name);
        if (raw is null) return false;
        if (!int.TryParse(raw, out value) || value < min || value > max)
        {
            error = $"--{name} must be a whole number from {min} to {max}";
            return false;
        }
        return true;
    }
}
