using System.Text.Json;
using Shpargalka.Core.Model;

namespace Shpargalka.Core.Storage;

public sealed record LoadResult(AppConfig Config, string? BrokenBackupPath);

public sealed class ConfigStore(string dataDir)
{
    public string DataDir { get; } = dataDir;
    private string ConfigPath => Path.Combine(DataDir, "config.json");

    public LoadResult Load()
    {
        if (!File.Exists(ConfigPath)) return new LoadResult(new AppConfig(), null);
        try
        {
            var cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(ConfigPath), Json.Options)
                      ?? throw new JsonException("empty");
            Normalize(cfg);
            return new LoadResult(cfg, null);
        }
        catch (JsonException)
        {
            var backup = Path.Combine(DataDir, $"config.broken-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.Move(ConfigPath, backup, overwrite: true);
            return new LoadResult(new AppConfig(), backup);
        }
    }

    public void Save(AppConfig cfg) => Json.WriteAtomic(ConfigPath, JsonSerializer.Serialize(cfg, Json.Options));

    /// <summary>Приводить вручну зіпсовані частини до безпечних значень.</summary>
    private static void Normalize(AppConfig cfg)
    {
        cfg.Sheets ??= [];
        cfg.Sheets.RemoveAll(s => s is null);
        foreach (var s in cfg.Sheets)
        {
            if (s.Id == Guid.Empty) s.Id = Guid.NewGuid();
            s.Name ??= "Cheat sheet";
            s.Pages ??= [];
            s.Pages.RemoveAll(p => p is null || string.IsNullOrWhiteSpace(p.ImageFile));
            s.Bindings ??= [];
            s.Bindings.RemoveAll(b => b is null);
            s.Rule ??= ShowRule.Always;
            s.Placement ??= Placement.Default;
            s.Opacity = Math.Clamp(double.IsFinite(s.Opacity) ? s.Opacity : 0.85, 0.3, 1.0);
            s.LastPage = s.Pages.Count == 0 ? 0 : Math.Clamp(s.LastPage, 0, s.Pages.Count - 1);
        }
    }
}
