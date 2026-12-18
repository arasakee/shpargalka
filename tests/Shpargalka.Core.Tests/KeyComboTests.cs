using Shpargalka.Core.Keys;

namespace Shpargalka.Core.Tests;

public class KeyComboTests
{
    [Theory]
    [InlineData("Ctrl+Alt+Q")]
    [InlineData("F1")]
    [InlineData("Shift+Win+F12")]
    [InlineData("CapsLock")]
    [InlineData("Ctrl+Num5")]
    [InlineData("Alt+/")]
    public void Parse_and_format_roundtrip(string s)
    {
        Assert.True(KeyCombo.TryParse(s, out var c));
        Assert.Equal(s, c.ToString());
    }

    [Fact]
    public void Parse_normalizes_modifier_order()
    {
        Assert.True(KeyCombo.TryParse("Win+Shift+F12", out var c));
        Assert.Equal(Modifiers.Shift | Modifiers.Win, c.Mods);
        Assert.Equal("Shift+Win+F12", c.ToString());
    }

    [Theory]
    [InlineData("Ctrl+")]
    [InlineData("Банан")]
    [InlineData("")]
    [InlineData("Ctrl+Банан")]
    [InlineData("Q+Ctrl")]
    public void Parse_rejects_garbage(string s)
    {
        Assert.False(KeyCombo.TryParse(s, out _));
    }

    [Fact]
    public void Parse_maps_letter_to_vk()
    {
        Assert.True(KeyCombo.TryParse("Alt+Q", out var c));
        Assert.Equal(Modifiers.Alt, c.Mods);
        Assert.Equal(0x51, c.Vk);
    }

    private static KeyCombo P(string s) { Assert.True(KeyCombo.TryParse(s, out var c)); return c; }

    [Theory]
    [InlineData("Q")]
    [InlineData("Shift+Q")]
    [InlineData("5")]
    [InlineData("Space")]
    [InlineData("Shift+Left")]
    public void Validate_rejects_typing_keys(string s)
    {
        Assert.Equal("A single letter or digit without Ctrl/Alt/Win would break typing", KeyComboValidator.Validate(P(s)));
    }

    [Theory]
    [InlineData("F1")]
    [InlineData("CapsLock")]
    [InlineData("Shift+F2")]
    [InlineData("Alt+Q")]
    [InlineData("Ctrl+Shift+1")]
    [InlineData("Pause")]
    public void Validate_accepts(string s)
    {
        Assert.Null(KeyComboValidator.Validate(P(s)));
    }

    [Theory]
    [InlineData("Win+L")]
    [InlineData("Ctrl+Alt+Delete")]
    [InlineData("Alt+Tab")]
    [InlineData("Alt+F4")]
    [InlineData("Ctrl+Shift+Escape")]
    [InlineData("Win+G")]
    public void Validate_rejects_windows_reserved(string s)
    {
        Assert.Equal("Windows already uses this combination", KeyComboValidator.Validate(P(s)));
    }

    [Theory]
    [InlineData("Ctrl+Alt+Left")]
    [InlineData("Ctrl+Alt+Right")]
    public void Validate_rejects_paging_keys(string s)
    {
        Assert.Equal("Used for turning pages", KeyComboValidator.Validate(P(s)));
    }

    [Fact]
    public void Validate_rejects_modifier_as_main_key()
    {
        Assert.Equal("Add a regular key to the modifier",
            KeyComboValidator.Validate(new KeyCombo(Modifiers.Ctrl, Vk.LWin)));
    }

    [Theory]
    [InlineData(Vk.LCtrl, Modifiers.Ctrl)]
    [InlineData(Vk.RAlt, Modifiers.Alt)]
    [InlineData(Vk.Shift, Modifiers.Shift)]
    [InlineData(Vk.RWin, Modifiers.Win)]
    public void ModifierOf_maps_left_right(int vk, Modifiers m)
    {
        Assert.Equal(m, Vk.ModifierOf(vk));
    }

    [Fact]
    public void ModifierOf_returns_null_for_letter()
    {
        Assert.Null(Vk.ModifierOf(0x51));
    }
}
