using Shpargalka.Core.Keys;
using Shpargalka.Core.Model;

namespace Shpargalka.Core.Tests;

public class HotkeyEngineTests
{
    private const int Q = 0x51, W = 0x57, F9 = 0x78, F1 = 0x70;
    private ForegroundInfo _fg = new("Блокнот", "notepad", false);
    private int _fgCalls;
    private readonly HotkeyEngine _e;

    public HotkeyEngineTests() => _e = new HotkeyEngine(() => { _fgCalls++; return _fg; });

    private static Binding B(string s, HotkeyMode m)
    { Assert.True(KeyCombo.TryParse(s, out var c)); return new Binding(c, m); }

    private static Sheet Sheet(string name, int pages, ShowRule? rule, params Binding[] bs) => new()
    {
        Name = name, Rule = rule ?? ShowRule.Always, Bindings = [.. bs],
        Pages = Enumerable.Range(0, pages).Select(i => new Page { ImageFile = $"{i}.png" }).ToList(),
    };

    private EngineResult Down(int vk) => _e.OnKey(new KeyEvent(vk, true));
    private EngineResult Up(int vk) => _e.OnKey(new KeyEvent(vk, false));

    private static void Is(EngineResult r, bool swallow, params (ActionKind, Guid)[] actions)
    {
        Assert.Equal(swallow, r.Swallow);
        Assert.Equal(actions.Select(a => new EngineAction(a.Item1, a.Item2)), r.Actions);
    }

    [Fact]
    public void Hold_shows_on_press_hides_on_release()
    {
        var s = Sheet("a", 1, null, B("Alt+Q", HotkeyMode.Hold));
        _e.SetConfig([s]);
        Is(Down(Vk.LAlt), false);
        Is(Down(Q), true, (ActionKind.Show, s.Id));
        Is(Up(Q), true, (ActionKind.Hide, s.Id));
        Is(Up(Vk.LAlt), false);
    }

    [Fact]
    public void Hold_autorepeat_produces_no_extra_actions_and_is_swallowed()
    {
        var s = Sheet("a", 1, null, B("Alt+Q", HotkeyMode.Hold));
        _e.SetConfig([s]);
        Down(Vk.LAlt); Down(Q);
        Is(Down(Q), true);
        Is(Down(Q), true);
        Is(Up(Q), true, (ActionKind.Hide, s.Id));
    }

    [Fact]
    public void Hold_modifier_released_first_hides_and_later_main_up_is_swallowed()
    {
        var s = Sheet("a", 1, null, B("Alt+Q", HotkeyMode.Hold));
        _e.SetConfig([s]);
        Down(Vk.LAlt); Down(Q);
        Is(Up(Vk.LAlt), false, (ActionKind.Hide, s.Id));
        Is(Down(Q), true);   // автоповтор після відпускання Alt — не «q» у програмі
        Is(Up(Q), true);
        Is(Down(Q), false);  // нове натискання без Alt — звичайна «q»
    }

    [Fact]
    public void Toggle_press_shows_second_press_hides_and_up_events_swallowed()
    {
        var s = Sheet("a", 1, null, B("F9", HotkeyMode.Toggle));
        _e.SetConfig([s]);
        Is(Down(F9), true, (ActionKind.Show, s.Id));
        Is(Up(F9), true);
        Is(Down(F9), true, (ActionKind.Hide, s.Id));
        Is(Up(F9), true);
    }

    [Fact]
    public void Toggle_autorepeat_does_not_flip()
    {
        var s = Sheet("a", 1, null, B("F9", HotkeyMode.Toggle));
        _e.SetConfig([s]);
        Is(Down(F9), true, (ActionKind.Show, s.Id));
        Is(Down(F9), true);
        Is(Down(F9), true);
        Is(Up(F9), true);
    }

    [Fact]
    public void Exact_modifiers_AltQ_does_not_fire_on_AltShiftQ()
    {
        var s = Sheet("a", 1, null, B("Alt+Q", HotkeyMode.Hold));
        _e.SetConfig([s]);
        Down(Vk.LAlt); Down(Vk.LShift);
        Is(Down(Q), false);
        Is(Up(Q), false);
    }

    [Fact]
    public void Right_side_modifiers_count()
    {
        var s = Sheet("a", 1, null, B("Ctrl+Q", HotkeyMode.Hold));
        _e.SetConfig([s]);
        Down(Vk.RCtrl);
        Is(Down(Q), true, (ActionKind.Show, s.Id));
    }

    [Fact]
    public void No_matching_sheet_passes_key_through_down_and_up()
    {
        var s = Sheet("cc", 1, new ShowRule("Claude Code", null), B("Alt+Q", HotkeyMode.Hold));
        _e.SetConfig([s]);
        Down(Vk.LAlt);
        Is(Down(Q), false);
        Is(Down(Q), false);
        Is(Up(Q), false);
    }

    [Fact]
    public void Foreground_is_read_only_when_a_binding_matches()
    {
        _e.SetConfig([Sheet("a", 1, null, B("Alt+Q", HotkeyMode.Hold))]);
        Down(0x41); Up(0x41); Down(Vk.LAlt); Down(W); Up(W);
        Assert.Equal(0, _fgCalls);
        Down(Q);
        Assert.Equal(1, _fgCalls);
    }

    [Fact]
    public void Alt_combo_requests_mask_key()
    {
        _e.SetConfig([Sheet("a", 1, null, B("Alt+Q", HotkeyMode.Hold))]);
        Down(Vk.LAlt);
        Assert.True(Down(Q).NeedMaskKey);
    }

    [Fact]
    public void Win_combo_requests_mask_key()
    {
        _e.SetConfig([Sheet("a", 1, null, B("Win+Q", HotkeyMode.Hold))]);
        Down(Vk.LWin);
        Assert.True(Down(Q).NeedMaskKey);
    }

    [Fact]
    public void F1_does_not_request_mask_key()
    {
        _e.SetConfig([Sheet("a", 1, null, B("F1", HotkeyMode.Hold))]);
        var r = Down(F1);
        Assert.True(r.Swallow);
        Assert.False(r.NeedMaskKey);
    }

    [Fact]
    public void Arrows_page_only_while_hold_active_and_multi_page()
    {
        var s = Sheet("a", 3, null, B("Alt+Q", HotkeyMode.Hold));
        _e.SetConfig([s]);
        Down(Vk.LAlt); Down(Q);
        Is(Down(Vk.Right), true, (ActionKind.NextPage, s.Id));
        Is(Up(Vk.Right), true);
        Is(Down(Vk.Left), true, (ActionKind.PrevPage, s.Id));
        Is(Up(Vk.Left), true);
        Up(Q);
        Is(Down(Vk.Right), false);
        Is(Up(Vk.Right), false);
    }

    [Fact]
    public void Arrows_pass_when_sheet_single_page()
    {
        _e.SetConfig([Sheet("a", 1, null, B("Alt+Q", HotkeyMode.Hold))]);
        Down(Vk.LAlt); Down(Q);
        Is(Down(Vk.Right), false);
    }

    [Fact]
    public void Arrows_pass_when_nothing_visible()
    {
        _e.SetConfig([Sheet("a", 3, null, B("F9", HotkeyMode.Toggle))]);
        Is(Down(Vk.Right), false);
        Is(Up(Vk.Right), false);
    }

    [Fact]
    public void Plain_arrows_do_not_page_toggle_sheet()
    {
        var s = Sheet("a", 3, null, B("F9", HotkeyMode.Toggle));
        _e.SetConfig([s]);
        Down(F9); Up(F9);
        Is(Down(Vk.Right), false);
    }

    [Fact]
    public void CtrlAlt_arrows_page_last_visible_multi_page_sheet()
    {
        var a = Sheet("a", 3, null, B("F9", HotkeyMode.Toggle));
        var b = Sheet("b", 2, null, B("F1", HotkeyMode.Toggle));
        var c = Sheet("c", 1, null, B("Alt+Q", HotkeyMode.Toggle));
        _e.SetConfig([a, b, c]);
        Down(F9); Up(F9); Down(F1); Up(F1);
        Down(Vk.LAlt); Down(Q); Up(Q); Up(Vk.LAlt);   // c — одна сторінка, гортати не можна
        Down(Vk.LCtrl); Down(Vk.LAlt);
        var r = Down(Vk.Right);
        Is(r, true, (ActionKind.NextPage, b.Id));
        Assert.True(r.NeedMaskKey);
        Is(Up(Vk.Right), true);
        Is(Down(Vk.Left), true, (ActionKind.PrevPage, b.Id));
    }

    [Fact]
    public void CtrlAlt_arrows_pass_when_none_visible()
    {
        _e.SetConfig([Sheet("a", 3, null, B("F9", HotkeyMode.Toggle))]);
        Down(Vk.LCtrl); Down(Vk.LAlt);
        Is(Down(Vk.Right), false);
        Is(Up(Vk.Right), false);
    }

    [Fact]
    public void MarkHidden_removes_sheet_from_visible()
    {
        var s = Sheet("a", 3, null, B("F9", HotkeyMode.Toggle));
        _e.SetConfig([s]);
        Down(F9); Up(F9);
        _e.MarkHidden(s.Id);
        Is(Down(F9), true, (ActionKind.Show, s.Id));
    }

    [Fact]
    public void Paused_passes_everything()
    {
        _e.SetConfig([Sheet("a", 1, null, B("F9", HotkeyMode.Toggle))]);
        _e.Paused = true;
        Is(Down(F9), false);
        Is(Up(F9), false);
    }

    [Fact]
    public void CaptureMode_passes_everything()
    {
        _e.SetConfig([Sheet("a", 1, null, B("Alt+Q", HotkeyMode.Hold))]);
        _e.CaptureMode = true;
        Down(Vk.LAlt);
        Is(Down(Q), false);
        Is(Up(Q), false);
    }

    [Fact]
    public void Modifier_state_is_tracked_while_paused()
    {
        var s = Sheet("a", 1, null, B("Alt+Q", HotkeyMode.Hold));
        _e.SetConfig([s]);
        _e.Paused = true;
        Down(Vk.LAlt);
        _e.Paused = false;
        Is(Down(Q), true, (ActionKind.Show, s.Id));
    }

    [Fact]
    public void OwnSettings_foreground_picks_always_sheet()
    {
        var cc = Sheet("cc", 1, new ShowRule("Shpargalka", null), B("Alt+Q", HotkeyMode.Hold));
        var always = Sheet("always", 1, null, B("Alt+Q", HotkeyMode.Hold));
        _e.SetConfig([cc, always]);
        _fg = new ForegroundInfo("Shpargalka — settings", "Shpargalka", true);
        Down(Vk.LAlt);
        Is(Down(Q), true, (ActionKind.Show, always.Id));
    }

    [Fact]
    public void Rule_sheet_chosen_for_matching_window()
    {
        var cc = Sheet("cc", 1, new ShowRule("Claude Code", null), B("Alt+Q", HotkeyMode.Hold));
        var always = Sheet("always", 1, null, B("Alt+Q", HotkeyMode.Hold));
        _e.SetConfig([always, cc]);
        _fg = new ForegroundInfo("✳ Claude Code", "WindowsTerminal", false);
        Down(Vk.LAlt);
        Is(Down(Q), true, (ActionKind.Show, cc.Id));
    }

    [Fact]
    public void CapsLock_hold_is_swallowed_both_ways()
    {
        var s = Sheet("a", 1, null, B("CapsLock", HotkeyMode.Hold));
        _e.SetConfig([s]);
        Is(Down(Vk.CapsLock), true, (ActionKind.Show, s.Id));
        Is(Down(Vk.CapsLock), true);
        Is(Up(Vk.CapsLock), true, (ActionKind.Hide, s.Id));
    }

    [Fact]
    public void Two_holds_release_independently()
    {
        var a = Sheet("a", 1, null, B("F1", HotkeyMode.Hold));
        var b = Sheet("b", 1, null, B("F9", HotkeyMode.Hold));
        _e.SetConfig([a, b]);
        Down(F1); Down(F9);
        Is(Up(F1), true, (ActionKind.Hide, a.Id));
        Is(Up(F9), true, (ActionKind.Hide, b.Id));
    }

    [Fact]
    public void SetConfig_while_visible_emits_HideAll()
    {
        var s = Sheet("a", 1, null, B("F9", HotkeyMode.Toggle));
        _e.SetConfig([s]);
        Down(F9); Up(F9);
        _e.SetConfig([s]);
        var r = Down(0x41);
        Is(r, false, (ActionKind.HideAll, Guid.Empty));
        Is(Down(F9), true, (ActionKind.Show, s.Id));
    }

    [Fact]
    public void SetConfig_snapshot_is_not_affected_by_later_edits()
    {
        var s = Sheet("a", 1, null, B("F9", HotkeyMode.Toggle));
        _e.SetConfig([s]);
        s.Bindings.Clear();
        Is(Down(F9), true, (ActionKind.Show, s.Id));
    }
}

public class HotkeyEngineReviewFixTests
{
    private const int Q = 0x51, F9 = 0x78;
    private static readonly ForegroundInfo Fg = new("Блокнот", "notepad", false);

    private static Sheet Sheet(int pages, params (string combo, HotkeyMode mode)[] bs) => new()
    {
        Bindings = bs.Select(b => { Assert.True(KeyCombo.TryParse(b.combo, out var c)); return new Binding(c, b.mode); }).ToList(),
        Pages = Enumerable.Range(0, pages).Select(i => new Page { ImageFile = $"{i}.png" }).ToList(),
    };

    [Fact]
    public void Invalid_binding_from_config_is_ignored()
    {
        var e = new HotkeyEngine(() => Fg);
        e.SetConfig([Sheet(1, ("Q", HotkeyMode.Hold))]);
        var r = e.OnKey(new KeyEvent(Q, true));
        Assert.False(r.Swallow);
        Assert.Empty(r.Actions);
    }

    [Fact]
    public void Sheet_without_pages_does_not_swallow_its_key()
    {
        var e = new HotkeyEngine(() => Fg);
        e.SetConfig([Sheet(0, ("F9", HotkeyMode.Toggle))]);
        Assert.False(e.OnKey(new KeyEvent(F9, true)).Swallow);
    }

    [Fact]
    public void Stale_modifier_is_dropped_when_not_physically_down()
    {
        var physical = new HashSet<int>();
        var e = new HotkeyEngine(() => Fg, vk => physical.Contains(vk));
        var s = Sheet(1, ("Alt+Q", HotkeyMode.Hold));
        e.SetConfig([s]);
        physical.Add(Vk.LWin); e.OnKey(new KeyEvent(Vk.LWin, true));
        physical.Remove(Vk.LWin);                 // Win+L: відпускання Win хук не побачив
        physical.Add(Vk.LAlt); e.OnKey(new KeyEvent(Vk.LAlt, true));
        var r = e.OnKey(new KeyEvent(Q, true));
        Assert.True(r.Swallow);
        Assert.Equal([new EngineAction(ActionKind.Show, s.Id)], r.Actions);
    }

    [Fact]
    public void ResetVisible_after_pause_makes_next_toggle_show()
    {
        var e = new HotkeyEngine(() => Fg);
        var s = Sheet(1, ("F9", HotkeyMode.Toggle));
        e.SetConfig([s]);
        e.OnKey(new KeyEvent(F9, true)); e.OnKey(new KeyEvent(F9, false));
        e.ResetVisible();                         // пауза сховала все
        var r = e.OnKey(new KeyEvent(F9, true));
        Assert.Contains(new EngineAction(ActionKind.Show, s.Id), r.Actions);
    }
}
