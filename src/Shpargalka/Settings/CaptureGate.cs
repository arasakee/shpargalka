using Shpargalka.Core.Keys;

namespace Shpargalka.Settings;

/// <summary>Режим запису клавіш має одного власника: поле, що втратило фокус, не вимикає запис іншого.</summary>
internal static class CaptureGate
{
    private static object? _owner;

    public static void Begin(HotkeyEngine engine, object owner) { _owner = owner; engine.CaptureMode = true; }

    public static void End(HotkeyEngine engine, object owner)
    {
        if (!ReferenceEquals(_owner, owner)) return;
        _owner = null;
        engine.CaptureMode = false;
    }
}
