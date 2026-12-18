namespace Shpargalka.Core.Keys;

public static class KeyComboValidator
{
    public const string TypingKey = "A single letter or digit without Ctrl/Alt/Win would break typing";
    public const string Reserved = "Windows already uses this combination";
    public const string Paging = "Used for turning pages";
    public const string ModifierOnly = "Add a regular key to the modifier";

    private static readonly HashSet<string> ReservedCombos =
        ["Win+L", "Ctrl+Alt+Delete", "Ctrl+Shift+Escape", "Ctrl+Escape", "Alt+Tab", "Alt+F4", "Win+G", "Win+D", "Win+Tab"];

    private static readonly HashSet<int> SoloKeys = [Vk.CapsLock, Vk.Pause, Vk.ScrollLock, Vk.Insert, Vk.Apps];

    public static readonly KeyCombo PagePrev = new(Modifiers.Ctrl | Modifiers.Alt, Vk.Left);
    public static readonly KeyCombo PageNext = new(Modifiers.Ctrl | Modifiers.Alt, Vk.Right);

    /// <summary>null — комбінація годиться; інакше текст помилки для користувача.</summary>
    public static string? Validate(KeyCombo c)
    {
        if (Vk.ModifierOf(c.Vk) is not null) return ModifierOnly;
        if (ReservedCombos.Contains(c.ToString())) return Reserved;
        if (c == PagePrev || c == PageNext) return Paging;
        var strong = c.Mods & (Modifiers.Ctrl | Modifiers.Alt | Modifiers.Win);
        if (strong == Modifiers.None && !IsSoloKey(c.Vk)) return TypingKey;
        return null;
    }

    public static bool IsSoloKey(int vk) => vk is >= Vk.F1 and <= Vk.F24 || SoloKeys.Contains(vk);
}
