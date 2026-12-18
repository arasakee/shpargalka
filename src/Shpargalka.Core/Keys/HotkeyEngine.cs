using System.Collections.Concurrent;
using Shpargalka.Core.Model;
using Shpargalka.Core.Rules;

namespace Shpargalka.Core.Keys;

/// <summary>
/// Машина станів гарячих клавіш. OnKey викликається лише з потоку хука;
/// SetConfig, MarkHidden, Paused, CaptureMode — з будь-якого потоку.
/// </summary>
/// <param name="isPhysicallyDown">Чи клавіша зараз справді натиснута (GetAsyncKeyState); прибирає модифікатори, чиє відпускання хук пропустив (Win+L, Ctrl+Alt+Del).</param>
public sealed class HotkeyEngine(Func<ForegroundInfo> foreground, Func<int, bool>? isPhysicallyDown = null)
{
    private sealed record Hold(Guid SheetId, int Vk, Modifiers Mods, int Pages);

    private volatile IReadOnlyList<Sheet> _sheets = [];
    private int _resetPending;
    private readonly ConcurrentQueue<Guid> _hidden = new();
    private volatile bool _paused, _capture;

    // Стан нижче належить потоку хука.
    private readonly HashSet<int> _down = [];
    private readonly HashSet<int> _ours = [];
    private readonly List<Hold> _holds = [];
    private readonly List<Guid> _visible = [];   // у порядку показу, останній — найсвіжіший

    public bool Paused { get => _paused; set => _paused = value; }
    public bool CaptureMode { get => _capture; set => _capture = value; }

    public void SetConfig(IReadOnlyList<Sheet> sheets)
    {
        _sheets = sheets.Where(s => s.Pages.Count > 0).Select(Snapshot).ToList();
        Interlocked.Exchange(ref _resetPending, 1);
    }

    public void MarkHidden(Guid sheetId) => _hidden.Enqueue(sheetId);

    /// <summary>Усе вже сховано ззовні (пауза): забути, що щось видно.</summary>
    public void ResetVisible() => Interlocked.Exchange(ref _resetPending, 1);

    public EngineResult OnKey(KeyEvent e)
    {
        var actions = new List<EngineAction>();
        if (Interlocked.Exchange(ref _resetPending, 0) == 1)
        {
            if (_visible.Count > 0) actions.Add(new EngineAction(ActionKind.HideAll, Guid.Empty));
            _visible.Clear();
            _holds.Clear();
        }
        while (_hidden.TryDequeue(out var id))
        {
            _visible.Remove(id);
            _holds.RemoveAll(h => h.SheetId == id);
        }
        return e.IsDown ? OnDown(e.Vk, actions) : OnUp(e.Vk, actions);
    }

    private EngineResult OnDown(int vk, List<EngineAction> actions)
    {
        if (isPhysicallyDown is not null && Vk.ModifierOf(vk) is null)
            _down.RemoveWhere(k => Vk.ModifierOf(k) is not null && !_ours.Contains(k) && !isPhysicallyDown(k));
        var repeat = !_down.Add(vk);
        if (_ours.Contains(vk)) return new EngineResult(true, false, actions);
        if (repeat || Vk.ModifierOf(vk) is not null || _paused || _capture) return Pass(actions);

        var mods = CurrentMods();
        var mask = (mods & (Modifiers.Alt | Modifiers.Win)) != 0;

        if (vk is Vk.Left or Vk.Right)
        {
            if (_holds.Count > 0 && _holds[^1].Pages > 1)
                return Page(vk, _holds[^1].SheetId, mask, actions);
            if (mods == (Modifiers.Ctrl | Modifiers.Alt))
            {
                var sheets = _sheets;
                var target = _visible.LastOrDefault(id => sheets.FirstOrDefault(s => s.Id == id)?.Pages.Count > 1);
                if (target != Guid.Empty) return Page(vk, target, true, actions);
            }
        }

        var combo = new KeyCombo(mods, vk);
        var candidates = new List<(Sheet, Binding)>();
        foreach (var s in _sheets)
            foreach (var b in s.Bindings)
                if (b.Combo == combo) { candidates.Add((s, b)); break; }
        if (candidates.Count == 0) return Pass(actions);

        var chosen = SheetResolver.Resolve(candidates, foreground());
        if (chosen is null) return Pass(actions);
        var (sheet, binding) = chosen.Value;

        _ours.Add(vk);
        if (binding.Mode == HotkeyMode.Hold)
        {
            Show(sheet.Id, actions);
            _holds.Add(new Hold(sheet.Id, vk, mods, sheet.Pages.Count));
        }
        else if (_visible.Contains(sheet.Id))
        {
            _visible.Remove(sheet.Id);
            actions.Add(new EngineAction(ActionKind.Hide, sheet.Id));
        }
        else Show(sheet.Id, actions);

        return new EngineResult(true, mask, actions);
    }

    private EngineResult OnUp(int vk, List<EngineAction> actions)
    {
        _down.Remove(vk);
        var ours = _ours.Remove(vk);

        var mod = Vk.ModifierOf(vk);
        var stillMods = CurrentMods();
        for (var i = 0; i < _holds.Count; i++)
        {
            var h = _holds[i];
            var released = h.Vk == vk || (mod is { } m && h.Mods.HasFlag(m) && !stillMods.HasFlag(m));
            if (!released) continue;
            _holds.RemoveAt(i--);
            if (_visible.Remove(h.SheetId)) actions.Add(new EngineAction(ActionKind.Hide, h.SheetId));
        }
        return new EngineResult(ours, false, actions);
    }

    private EngineResult Page(int vk, Guid sheetId, bool mask, List<EngineAction> actions)
    {
        _ours.Add(vk);
        actions.Add(new EngineAction(vk == Vk.Right ? ActionKind.NextPage : ActionKind.PrevPage, sheetId));
        return new EngineResult(true, mask, actions);
    }

    private void Show(Guid id, List<EngineAction> actions)
    {
        _visible.Remove(id);
        _visible.Add(id);
        actions.Add(new EngineAction(ActionKind.Show, id));
    }

    private Modifiers CurrentMods()
    {
        var m = Modifiers.None;
        foreach (var vk in _down) if (Vk.ModifierOf(vk) is { } x) m |= x;
        return m;
    }

    private static EngineResult Pass(List<EngineAction> actions) => new(false, false, actions);

    private static Sheet Snapshot(Sheet s) => new()
    {
        Id = s.Id, Name = s.Name, Rule = s.Rule, Placement = s.Placement,
        Pages = [.. s.Pages], Bindings = [.. s.Bindings.Where(b => KeyComboValidator.Validate(b.Combo) is null)],
        Opacity = s.Opacity, ClickThrough = s.ClickThrough, Movable = s.Movable, Fade = s.Fade, LastPage = s.LastPage,
    };
}
