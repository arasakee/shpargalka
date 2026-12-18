using System.Text.Json.Serialization;
using Shpargalka.Core.Keys;

namespace Shpargalka.Core.Model;

public enum HotkeyMode { Hold, Toggle }

public sealed record Binding(KeyCombo Combo, HotkeyMode Mode);

/// <summary>Коли показувати шпаргалку. Обидва поля порожні — «завжди».</summary>
public sealed record ShowRule(string? TitleContains, string? ProcessName)
{
    public static readonly ShowRule Always = new(null, null);

    [JsonIgnore]
    public bool IsAlways => string.IsNullOrWhiteSpace(TitleContains) && string.IsNullOrWhiteSpace(ProcessName);
}

/// <summary>Прямокутник обрізання в пікселях оригінальної картинки.</summary>
public sealed record CropRect(int X, int Y, int W, int H);

/// <summary>Місце шпаргалки: монітор і прямокутник у частках його розміру.</summary>
public sealed record Placement(string? MonitorDevice, double X, double Y, double W, double H)
{
    public static readonly Placement Default = new(null, 0.60, 0.05, 0.38, 0.60);
}

public sealed class Page
{
    public string ImageFile { get; set; } = "";
    public CropRect? Crop { get; set; }
}

public sealed class Sheet
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "New cheat sheet";
    public List<Page> Pages { get; set; } = [];
    public List<Binding> Bindings { get; set; } = [];
    public ShowRule Rule { get; set; } = ShowRule.Always;
    public Placement Placement { get; set; } = Placement.Default;
    public double Opacity { get; set; } = 0.85;
    public bool ClickThrough { get; set; } = true;
    public bool Movable { get; set; }
    public bool Fade { get; set; } = true;
    public int LastPage { get; set; }
}

public sealed class AppConfig
{
    public int Version { get; set; } = 1;
    public bool Autostart { get; set; }
    public List<Sheet> Sheets { get; set; } = [];
}
