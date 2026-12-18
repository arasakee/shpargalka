using System.Globalization;

namespace Shpargalka.Core.Keys;

[Flags]
public enum Modifiers { None = 0, Ctrl = 1, Alt = 2, Shift = 4, Win = 8 }

/// <summary>Віртуальні коди клавіш Windows, які потрібні програмі.</summary>
public static class Vk
{
    public const int Backspace = 0x08, Tab = 0x09, Enter = 0x0D;
    public const int Shift = 0x10, Ctrl = 0x11, Alt = 0x12, Pause = 0x13, CapsLock = 0x14;
    public const int Escape = 0x1B, Space = 0x20;
    public const int Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28;
    public const int Insert = 0x2D, Delete = 0x2E;
    public const int LWin = 0x5B, RWin = 0x5C, Apps = 0x5D;
    public const int F1 = 0x70, F24 = 0x87;
    public const int ScrollLock = 0x91;
    public const int LShift = 0xA0, RShift = 0xA1, LCtrl = 0xA2, RCtrl = 0xA3, LAlt = 0xA4, RAlt = 0xA5;
    public const int MaskKey = 0xE8;

    public static Modifiers? ModifierOf(int vk) => vk switch
    {
        Shift or LShift or RShift => Modifiers.Shift,
        Ctrl or LCtrl or RCtrl => Modifiers.Ctrl,
        Alt or LAlt or RAlt => Modifiers.Alt,
        LWin or RWin => Modifiers.Win,
        _ => null,
    };

    public static bool IsLetterOrDigit(int vk) => vk is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A;
}

public readonly record struct KeyCombo(Modifiers Mods, int Vk)
{
    private static readonly Dictionary<string, int> NameToVk = BuildNames();
    private static readonly Dictionary<int, string> VkToName = NameToVk
        .GroupBy(kv => kv.Value).ToDictionary(g => g.Key, g => g.First().Key);

    private static readonly (Modifiers Mod, string Name)[] ModNames =
        [(Modifiers.Ctrl, "Ctrl"), (Modifiers.Alt, "Alt"), (Modifiers.Shift, "Shift"), (Modifiers.Win, "Win")];

    private static Dictionary<string, int> BuildNames()
    {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var c = 'A'; c <= 'Z'; c++) d[c.ToString()] = c;
        for (var c = '0'; c <= '9'; c++) d[c.ToString()] = c;
        for (var i = 1; i <= 24; i++) d["F" + i] = Keys.Vk.F1 + i - 1;
        for (var i = 0; i <= 9; i++) d["Num" + i] = 0x60 + i;
        d["CapsLock"] = Keys.Vk.CapsLock; d["Pause"] = Keys.Vk.Pause; d["ScrollLock"] = Keys.Vk.ScrollLock;
        d["Insert"] = Keys.Vk.Insert; d["Apps"] = Keys.Vk.Apps; d["Escape"] = Keys.Vk.Escape;
        d["Delete"] = Keys.Vk.Delete; d["Tab"] = Keys.Vk.Tab; d["Space"] = Keys.Vk.Space;
        d["Enter"] = Keys.Vk.Enter; d["Backspace"] = Keys.Vk.Backspace; d["PrintScreen"] = 0x2C;
        d["Left"] = Keys.Vk.Left; d["Right"] = Keys.Vk.Right; d["Up"] = Keys.Vk.Up; d["Down"] = Keys.Vk.Down;
        d["Home"] = 0x24; d["End"] = 0x23; d["PageUp"] = 0x21; d["PageDown"] = 0x22;
        d["`"] = 0xC0; d["-"] = 0xBD; d["="] = 0xBB; d["["] = 0xDB; d["]"] = 0xDD;
        d[";"] = 0xBA; d["'"] = 0xDE; d[","] = 0xBC; d["."] = 0xBE; d["/"] = 0xBF; d["\\"] = 0xDC;
        return d;
    }

    public static string KeyName(int vk) => VkToName.TryGetValue(vk, out var n) ? n : $"VK{vk:X2}";

    public static bool TryParse(string? s, out KeyCombo combo)
    {
        combo = default;
        if (string.IsNullOrWhiteSpace(s)) return false;
        var parts = s.Split('+');
        var mods = Modifiers.None;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var m = ModNames.FirstOrDefault(x => string.Equals(x.Name, parts[i].Trim(), StringComparison.OrdinalIgnoreCase));
            if (m.Name is null || mods.HasFlag(m.Mod)) return false;
            mods |= m.Mod;
        }
        var key = parts[^1].Trim();
        if (key.Length == 0) return false;
        if (ModNames.Any(x => string.Equals(x.Name, key, StringComparison.OrdinalIgnoreCase))) return false;
        int vk;
        if (NameToVk.TryGetValue(key, out var known)) vk = known;
        else if (key.Length == 4 && key.StartsWith("VK", StringComparison.OrdinalIgnoreCase)
                 && int.TryParse(key.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex)) vk = hex;
        else return false;
        combo = new KeyCombo(mods, vk);
        return true;
    }

    public override string ToString()
    {
        var mods = Mods;
        var parts = ModNames.Where(m => mods.HasFlag(m.Mod)).Select(m => m.Name).ToList();
        parts.Add(KeyName(Vk));
        return string.Join("+", parts);
    }
}
