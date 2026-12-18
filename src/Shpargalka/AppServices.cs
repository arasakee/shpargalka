using System.Windows.Threading;
using Shpargalka.Core.Keys;
using Shpargalka.Core.Model;
using Shpargalka.Core.Stats;
using Shpargalka.Core.Storage;
using Shpargalka.Images;
using Shpargalka.Overlay;
using Shpargalka.Tray;

namespace Shpargalka;

/// <summary>Усе, що потрібно вікнам налаштувань. Зміни зберігаються і застосовуються одразу (з паузою 300 мс).</summary>
internal sealed class AppServices
{
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(300) };

    public required AppConfig Config { get; init; }
    public required ConfigStore Store { get; init; }
    public required HotkeyEngine Engine { get; init; }
    public required OverlayManager Overlay { get; init; }
    public required ImageService Images { get; init; }
    public required StatsStore Stats { get; init; }
    public required Action<string> ShowError { get; init; }
    public required bool TestMode { get; init; }

    public AppServices() => _debounce.Tick += (_, _) => ApplyNow();

    public void Changed()
    {
        _debounce.Stop();
        _debounce.Start();
    }

    public void ApplyNow()
    {
        _debounce.Stop();
        try { Store.Save(Config); }
        catch (Exception e) { ShowError("Could not save settings: " + e.Message); }
        Engine.SetConfig(Config.Sheets);
        Overlay.Reload(Config);
    }

    /// <summary>Лише зберегти (без перезапуску вікон шпаргалок), напр. для номера сторінки.</summary>
    public void SaveQuietly()
    {
        try { Store.Save(Config); }
        catch (Exception e) { ShowError("Could not save settings: " + e.Message); }
    }

    public void SetAutostart(bool enabled)
    {
        Config.Autostart = enabled;
        if (!TestMode && Environment.ProcessPath is { } exe)
        {
            try { Autostart.Apply(enabled, exe); }
            catch (Exception e) { ShowError("Could not change autostart: " + e.Message); }
        }
        Changed();
    }
}
