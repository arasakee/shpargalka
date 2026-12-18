using Shpargalka.Core.Keys;
using Shpargalka.Core.Model;
using Shpargalka.Core.Rules;

namespace Shpargalka.Core.Tests;

public class SheetResolverTests
{
    private static readonly Binding AltQ = new(new KeyCombo(Modifiers.Alt, 0x51), HotkeyMode.Hold);
    private static Sheet S(string name, ShowRule rule) => new() { Name = name, Rule = rule, Bindings = [AltQ] };
    private static ForegroundInfo Fg(string title, string proc, bool own = false) => new(title, proc, own);
    private static Sheet? R(ForegroundInfo fg, params Sheet[] sheets) =>
        SheetResolver.Resolve(sheets.Select(s => (s, AltQ)).ToList(), fg)?.Sheet;

    [Fact]
    public void Rule_match_beats_always()
    {
        var always = S("always", ShowRule.Always);
        var cc = S("cc", new ShowRule("Claude Code", null));
        Assert.Same(cc, R(Fg("✳ Claude Code — work", "WindowsTerminal"), always, cc));
    }

    [Fact]
    public void Title_match_is_case_insensitive()
    {
        var cc = S("cc", new ShowRule("claude code", null));
        Assert.Same(cc, R(Fg("CLAUDE CODE", "x"), cc));
    }

    [Fact]
    public void Process_name_ignores_exe_suffix()
    {
        var ps = S("ps", new ShowRule(null, "Photoshop.exe"));
        Assert.Same(ps, R(Fg("Untitled", "photoshop"), ps));
        var ps2 = S("ps2", new ShowRule(null, "photoshop"));
        Assert.Same(ps2, R(Fg("Untitled", "Photoshop.exe"), ps2));
    }

    [Fact]
    public void Both_parts_must_match()
    {
        var s = S("s", new ShowRule("Claude Code", "WindowsTerminal"));
        Assert.Null(R(Fg("Claude Code", "notepad"), s));
        Assert.Same(s, R(Fg("Claude Code", "WindowsTerminal"), s));
    }

    [Fact]
    public void No_match_and_no_always_returns_null()
    {
        Assert.Null(R(Fg("Блокнот", "notepad"), S("cc", new ShowRule("Claude Code", null))));
    }

    [Fact]
    public void Own_settings_uses_always()
    {
        var always = S("always", ShowRule.Always);
        var cc = S("cc", new ShowRule("Shpargalka", null));
        Assert.Same(always, R(Fg("Shpargalka — settings", "Shpargalka", own: true), cc, always));
    }

    [Fact]
    public void First_matching_in_list_order_wins()
    {
        var a = S("a", new ShowRule("Code", null));
        var b = S("b", new ShowRule("Claude", null));
        Assert.Same(a, R(Fg("Claude Code", "x"), a, b));
    }

    [Fact]
    public void Resolve_returns_binding_of_chosen_sheet()
    {
        var toggle = new Binding(AltQ.Combo, HotkeyMode.Toggle);
        var s = new Sheet { Bindings = [toggle] };
        var r = SheetResolver.Resolve([(s, toggle)], Fg("x", "y"));
        Assert.Equal(HotkeyMode.Toggle, r!.Value.Binding.Mode);
    }
}
