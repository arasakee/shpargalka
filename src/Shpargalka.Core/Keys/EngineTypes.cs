namespace Shpargalka.Core.Keys;

/// <summary>Подія клавіатури з хука (свої синтетичні натискання хук відкидає раніше).</summary>
public readonly record struct KeyEvent(int Vk, bool IsDown);

/// <summary>Активне вікно в момент натискання.</summary>
public sealed record ForegroundInfo(string Title, string ProcessName, bool IsOwnSettings);

public enum ActionKind { Show, Hide, NextPage, PrevPage, HideAll }

public readonly record struct EngineAction(ActionKind Kind, Guid SheetId);

public readonly record struct EngineResult(bool Swallow, bool NeedMaskKey, IReadOnlyList<EngineAction> Actions)
{
    public static readonly EngineResult Pass = new(false, false, []);
}
