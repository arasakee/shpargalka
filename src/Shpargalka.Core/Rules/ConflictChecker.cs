using Shpargalka.Core.Keys;
using Shpargalka.Core.Model;

namespace Shpargalka.Core.Rules;

public sealed record Conflict(Guid SheetId, int BindingIndex, string Message);

public static class ConflictChecker
{
    public static IReadOnlyList<Conflict> Find(IReadOnlyList<Sheet> sheets)
    {
        var result = new List<Conflict>();
        var all = sheets.SelectMany(s => s.Bindings.Select((b, i) => (s, b, i))).ToList();
        foreach (var (s, b, i) in all)
        {
            var invalid = KeyComboValidator.Validate(b.Combo);
            if (invalid is not null) { result.Add(new(s.Id, i, invalid)); continue; }
            if (s.Bindings.Where((o, j) => j != i).Any(o => o.Combo == b.Combo))
            { result.Add(new(s.Id, i, "This hotkey is already in this cheat sheet")); continue; }
            foreach (var (o, ob, _) in all)
            {
                if (o == s || ob.Combo != b.Combo) continue;
                if (RuleKey(o.Rule) == RuleKey(s.Rule))
                { result.Add(new(s.Id, i, $"“{o.Name}” has the same hotkey and rule")); break; }
                if (ob.Mode != b.Mode)
                { result.Add(new(s.Id, i, $"“{o.Name}” uses this hotkey in a different mode")); break; }
            }
        }
        return result;
    }

    private static string RuleKey(ShowRule r) =>
        (r.TitleContains ?? "").Trim().ToLowerInvariant() + "\u0001" + SheetResolver.NormalizeProcess(r.ProcessName).ToLowerInvariant();
}
