using Shpargalka.Core.Keys;
using Shpargalka.Core.Model;

namespace Shpargalka.Core.Rules;

public static class SheetResolver
{
    /// <summary>
    /// Кандидати йдуть у порядку списку шпаргалок. Спершу перша з підхожим правилом
    /// (не для власного вікна налаштувань), потім перша «завжди», інакше null.
    /// </summary>
    public static (Sheet Sheet, Binding Binding)? Resolve(IReadOnlyList<(Sheet sheet, Binding binding)> candidates, ForegroundInfo fg)
    {
        if (!fg.IsOwnSettings)
            foreach (var c in candidates)
                if (!c.sheet.Rule.IsAlways && Matches(c.sheet.Rule, fg)) return (c.sheet, c.binding);
        foreach (var c in candidates)
            if (c.sheet.Rule.IsAlways) return (c.sheet, c.binding);
        return null;
    }

    public static bool Matches(ShowRule r, ForegroundInfo fg)
    {
        if (!string.IsNullOrWhiteSpace(r.TitleContains)
            && !(fg.Title ?? "").Contains(r.TitleContains.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrWhiteSpace(r.ProcessName)
            && !string.Equals(NormalizeProcess(r.ProcessName), NormalizeProcess(fg.ProcessName), StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    public static string NormalizeProcess(string? name)
    {
        var n = (name ?? "").Trim();
        return n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n[..^4] : n;
    }
}
