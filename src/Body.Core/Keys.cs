namespace Body.Core;

[Flags]
public enum Mods
{
    None = 0,
    Ctrl = 1,
    Alt = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>
/// A key or a shortcut as Claude and the owner write it: <c>enter</c>, <c>ctrl+s</c>, <c>alt+tab</c>,
/// <c>win</c>, <c>ctrl+alt+y</c>. Turned into Windows virtual-key numbers here, as plain data, so the
/// edge that presses them stays thin.
/// </summary>
public sealed record KeyChord(Mods Mods, int Vk)
{
    public const int VkShift = 0x10, VkControl = 0x11, VkMenu = 0x12, VkEscape = 0x1B, VkLWin = 0x5B, VkRWin = 0x5C;
    public const int VkLShift = 0xA0, VkRShift = 0xA1, VkLControl = 0xA2, VkRControl = 0xA3, VkLMenu = 0xA4, VkRMenu = 0xA5;

    private static readonly Dictionary<string, int> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["enter"] = 0x0D, ["return"] = 0x0D, ["esc"] = 0x1B, ["escape"] = 0x1B, ["tab"] = 0x09,
        ["space"] = 0x20, ["backspace"] = 0x08, ["bksp"] = 0x08, ["delete"] = 0x2E, ["del"] = 0x2E,
        ["insert"] = 0x2D, ["ins"] = 0x2D, ["home"] = 0x24, ["end"] = 0x23,
        ["pageup"] = 0x21, ["pgup"] = 0x21, ["pagedown"] = 0x22, ["pgdn"] = 0x22,
        ["up"] = 0x26, ["down"] = 0x28, ["left"] = 0x25, ["right"] = 0x27,
        ["win"] = VkLWin, ["windows"] = VkLWin, ["menu"] = 0x5D, ["apps"] = 0x5D,
        ["printscreen"] = 0x2C, ["prtsc"] = 0x2C, ["capslock"] = 0x14, ["numlock"] = 0x90,
        ["scrolllock"] = 0x91, ["pause"] = 0x13, ["break"] = 0x13,
        ["ctrl"] = VkControl, ["control"] = VkControl, ["alt"] = VkMenu, ["shift"] = VkShift,
        ["minus"] = 0xBD, ["-"] = 0xBD, ["plus"] = 0xBB, ["equals"] = 0xBB, ["="] = 0xBB,
        ["comma"] = 0xBC, [","] = 0xBC, ["period"] = 0xBE, ["dot"] = 0xBE, ["."] = 0xBE,
        ["slash"] = 0xBF, ["/"] = 0xBF, ["backslash"] = 0xDC, ["\\"] = 0xDC,
        ["semicolon"] = 0xBA, [";"] = 0xBA, ["quote"] = 0xDE, ["'"] = 0xDE,
        ["backquote"] = 0xC0, ["grave"] = 0xC0, ["`"] = 0xC0,
        ["bracketleft"] = 0xDB, ["["] = 0xDB, ["bracketright"] = 0xDD, ["]"] = 0xDD,
        ["volumemute"] = 0xAD, ["volumedown"] = 0xAE, ["volumeup"] = 0xAF,
        ["medianext"] = 0xB0, ["mediaprev"] = 0xB1, ["mediastop"] = 0xB2, ["mediaplay"] = 0xB3, ["playpause"] = 0xB3,
        ["numpad0"] = 0x60, ["numpad1"] = 0x61, ["numpad2"] = 0x62, ["numpad3"] = 0x63, ["numpad4"] = 0x64,
        ["numpad5"] = 0x65, ["numpad6"] = 0x66, ["numpad7"] = 0x67, ["numpad8"] = 0x68, ["numpad9"] = 0x69,
        ["multiply"] = 0x6A, ["add"] = 0x6B, ["subtract"] = 0x6D, ["decimal"] = 0x6E, ["divide"] = 0x6F,
    };

    private static readonly HashSet<int> Extended = [0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2C, 0x2D, 0x2E, 0x5B, 0x5C, 0x5D, 0x6F, 0x90, VkRControl, VkRMenu];

    public static bool IsExtended(int vk) => Extended.Contains(vk);

    public static bool TryParse(string? text, out KeyChord chord)
    {
        chord = new KeyChord(Mods.None, 0);
        if (string.IsNullOrWhiteSpace(text)) return false;
        var raw = text.Trim();
        // "ctrl++" means ctrl and the plus key.
        var parts = raw.EndsWith("++", StringComparison.Ordinal)
            ? [.. raw[..^2].Split('+', StringSplitOptions.TrimEntries), "plus"]
            : raw.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Any(string.IsNullOrEmpty)) return false;

        var mods = Mods.None;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var m = ModOf(parts[i]);
            if (m == Mods.None || (mods & m) != 0) return false;
            mods |= m;
        }
        var last = parts[^1];
        if (!TryVk(last, out var vk)) return false;
        // "ctrl+shift" style: the last part is itself a modifier, pressed as the key.
        chord = new KeyChord(mods, vk);
        return true;
    }

    private static Mods ModOf(string s) => s.ToLowerInvariant() switch
    {
        "ctrl" or "control" => Mods.Ctrl,
        "alt" => Mods.Alt,
        "shift" => Mods.Shift,
        "win" or "windows" or "meta" or "cmd" => Mods.Win,
        _ => Mods.None,
    };

    private static bool TryVk(string s, out int vk)
    {
        if (Named.TryGetValue(s, out vk)) return true;
        if (s.Length == 1)
        {
            var c = char.ToUpperInvariant(s[0]);
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') { vk = c; return true; }
        }
        if ((s[0] is 'f' or 'F') && int.TryParse(s.AsSpan(1), out var n) && n is >= 1 and <= 24) { vk = 0x70 + n - 1; return true; }
        vk = 0;
        return false;
    }

    /// <summary>The virtual keys to hold, in press order (modifiers first), then the key itself.</summary>
    public IEnumerable<int> ModifierVks()
    {
        if (Mods.HasFlag(Mods.Ctrl)) yield return VkLControl;
        if (Mods.HasFlag(Mods.Alt)) yield return VkLMenu;
        if (Mods.HasFlag(Mods.Shift)) yield return VkLShift;
        if (Mods.HasFlag(Mods.Win)) yield return VkLWin;
    }

    /// <summary>True when a held set of modifiers and a key press match this chord exactly.</summary>
    public bool Matches(Mods held, int vk) => held == Mods && Vk == vk;

    public override string ToString()
    {
        var parts = new List<string>();
        if (Mods.HasFlag(Mods.Ctrl)) parts.Add("Ctrl");
        if (Mods.HasFlag(Mods.Alt)) parts.Add("Alt");
        if (Mods.HasFlag(Mods.Shift)) parts.Add("Shift");
        if (Mods.HasFlag(Mods.Win)) parts.Add("Win");
        parts.Add(VkName(Vk));
        return string.Join("+", parts);
    }

    private static string VkName(int vk) => vk switch
    {
        >= 0x41 and <= 0x5A or >= 0x30 and <= 0x39 => ((char)vk).ToString(),
        >= 0x70 and <= 0x87 => "F" + (vk - 0x6F),
        _ => Named.FirstOrDefault(kv => kv.Value == vk && kv.Key.Length > 1).Key is { } k
            ? char.ToUpperInvariant(k[0]) + k[1..]
            : $"0x{vk:X2}",
    };

    /// <summary>Is this virtual key one of the modifier keys, and which?</summary>
    public static Mods ModOfVk(int vk) => vk switch
    {
        VkControl or VkLControl or VkRControl => Mods.Ctrl,
        VkMenu or VkLMenu or VkRMenu => Mods.Alt,
        VkShift or VkLShift or VkRShift => Mods.Shift,
        VkLWin or VkRWin => Mods.Win,
        _ => Mods.None,
    };
}
