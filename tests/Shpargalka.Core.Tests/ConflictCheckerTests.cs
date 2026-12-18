using Shpargalka.Core.Keys;
using Shpargalka.Core.Model;
using Shpargalka.Core.Rules;

namespace Shpargalka.Core.Tests;

public class ConflictCheckerTests
{
    private static Binding B(string s, HotkeyMode m = HotkeyMode.Hold)
    { Assert.True(KeyCombo.TryParse(s, out var c)); return new Binding(c, m); }

    [Fact]
    public void Invalid_combo_reports_validator_text()
    {
        var s = new Sheet { Bindings = [B("Win+L")] };
        var c = Assert.Single(ConflictChecker.Find([s]));
        Assert.Equal((s.Id, 0, KeyComboValidator.Reserved), (c.SheetId, c.BindingIndex, c.Message));
    }

    [Fact]
    public void Same_combo_twice_in_one_sheet()
    {
        var s = new Sheet { Bindings = [B("Alt+Q"), B("Alt+Q", HotkeyMode.Toggle)] };
        var cs = ConflictChecker.Find([s]);
        Assert.Equal(2, cs.Count);
        Assert.All(cs, c => Assert.Equal("This hotkey is already in this cheat sheet", c.Message));
    }

    [Fact]
    public void Same_combo_same_rule_in_two_sheets_flags_both()
    {
        var a = new Sheet { Name = "A", Bindings = [B("Alt+Q")] };
        var b = new Sheet { Name = "B", Bindings = [B("Alt+Q")] };
        var cs = ConflictChecker.Find([a, b]);
        Assert.Contains(cs, c => c.SheetId == a.Id && c.Message == "“B” has the same hotkey and rule");
        Assert.Contains(cs, c => c.SheetId == b.Id && c.Message == "“A” has the same hotkey and rule");
    }

    [Fact]
    public void Rule_comparison_ignores_case_and_exe()
    {
        var a = new Sheet { Name = "A", Rule = new ShowRule("Claude Code", "WindowsTerminal.exe"), Bindings = [B("Alt+Q")] };
        var b = new Sheet { Name = "B", Rule = new ShowRule(" claude code ", "windowsterminal"), Bindings = [B("Alt+Q")] };
        Assert.Equal(2, ConflictChecker.Find([a, b]).Count);
    }

    [Fact]
    public void Same_combo_different_mode_in_two_sheets()
    {
        var a = new Sheet { Name = "A", Rule = new ShowRule("x", null), Bindings = [B("Alt+Q")] };
        var b = new Sheet { Name = "B", Bindings = [B("Alt+Q", HotkeyMode.Toggle)] };
        var cs = ConflictChecker.Find([a, b]);
        Assert.Contains(cs, c => c.SheetId == a.Id && c.Message == "“B” uses this hotkey in a different mode");
        Assert.Contains(cs, c => c.SheetId == b.Id && c.Message == "“A” uses this hotkey in a different mode");
    }

    [Fact]
    public void Different_rules_same_key_is_not_conflict()
    {
        var a = new Sheet { Name = "A", Rule = new ShowRule("Claude Code", null), Bindings = [B("Alt+Q")] };
        var b = new Sheet { Name = "B", Bindings = [B("Alt+Q")] };
        Assert.Empty(ConflictChecker.Find([a, b]));
    }
}
