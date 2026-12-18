using Shpargalka.Core.Keys;
using Shpargalka.Core.Model;
using Shpargalka.Core.Storage;

namespace Shpargalka.Core.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "shpg-test-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
}

public class ConfigStoreTests
{
    private static KeyCombo K(string s) { Assert.True(KeyCombo.TryParse(s, out var c)); return c; }

    private static AppConfig Sample()
    {
        var sheet = new Sheet
        {
            Name = "Claude Code",
            Pages = [new Page { ImageFile = "a.png" }, new Page { ImageFile = "b.png", Crop = new CropRect(1, 2, 30, 40) }],
            Bindings = [new Binding(K("Alt+Q"), HotkeyMode.Hold), new Binding(K("F1"), HotkeyMode.Toggle)],
            Rule = new ShowRule("Claude Code", null),
            Placement = new Placement("\\\\.\\DISPLAY1", 0.1, 0.2, 0.3, 0.4),
            Opacity = 0.7, ClickThrough = false, Movable = true, Fade = false, LastPage = 1,
        };
        return new AppConfig { Autostart = true, Sheets = [sheet] };
    }

    [Fact]
    public void Save_then_Load_roundtrips()
    {
        using var t = new TempDir();
        var store = new ConfigStore(t.Path);
        var cfg = Sample();
        store.Save(cfg);
        var r = store.Load();
        Assert.Null(r.BrokenBackupPath);
        Assert.True(r.Config.Autostart);
        var a = cfg.Sheets[0]; var b = Assert.Single(r.Config.Sheets);
        Assert.Equal(a.Id, b.Id);
        Assert.Equal("Claude Code", b.Name);
        Assert.Equal(["a.png", "b.png"], b.Pages.Select(p => p.ImageFile));
        Assert.Null(b.Pages[0].Crop);
        Assert.Equal(new CropRect(1, 2, 30, 40), b.Pages[1].Crop);
        Assert.Equal(a.Bindings, b.Bindings);
        Assert.Equal(new ShowRule("Claude Code", null), b.Rule);
        Assert.Equal(a.Placement, b.Placement);
        Assert.Equal(0.7, b.Opacity);
        Assert.False(b.ClickThrough); Assert.True(b.Movable); Assert.False(b.Fade);
        Assert.Equal(1, b.LastPage);
    }

    [Fact]
    public void New_sheet_has_spec_defaults()
    {
        var s = new Sheet();
        Assert.Equal(0.85, s.Opacity);
        Assert.True(s.ClickThrough); Assert.False(s.Movable); Assert.True(s.Fade);
        Assert.Equal(new Placement(null, 0.60, 0.05, 0.38, 0.60), s.Placement);
        Assert.True(s.Rule.IsAlways);
        Assert.NotEqual(Guid.Empty, s.Id);
    }

    [Fact]
    public void Load_missing_file_returns_empty_config()
    {
        using var t = new TempDir();
        var r = new ConfigStore(t.Path).Load();
        Assert.Empty(r.Config.Sheets);
        Assert.Null(r.BrokenBackupPath);
    }

    [Fact]
    public void Load_broken_json_renames_and_returns_empty()
    {
        using var t = new TempDir();
        File.WriteAllText(Path.Combine(t.Path, "config.json"), "{ not json");
        var r = new ConfigStore(t.Path).Load();
        Assert.Empty(r.Config.Sheets);
        Assert.NotNull(r.BrokenBackupPath);
        Assert.True(File.Exists(r.BrokenBackupPath));
        Assert.StartsWith("config.broken-", Path.GetFileName(r.BrokenBackupPath));
        Assert.False(File.Exists(Path.Combine(t.Path, "config.json")));
    }

    [Fact]
    public void Load_skips_binding_with_unknown_key()
    {
        using var t = new TempDir();
        var store = new ConfigStore(t.Path);
        store.Save(Sample());
        var path = Path.Combine(t.Path, "config.json");
        File.WriteAllText(path, File.ReadAllText(path).Replace("\"Alt+Q\"", "\"Ctrl+Банан\""));
        var r = store.Load();
        Assert.Null(r.BrokenBackupPath);
        var b = Assert.Single(Assert.Single(r.Config.Sheets).Bindings);
        Assert.Equal("F1", b.Combo.ToString());
    }

    [Fact]
    public void Save_is_atomic_no_tmp_left()
    {
        using var t = new TempDir();
        var store = new ConfigStore(t.Path);
        store.Save(Sample());
        store.Save(Sample());
        Assert.Empty(Directory.GetFiles(t.Path, "*.tmp"));
        Assert.True(File.Exists(Path.Combine(t.Path, "config.json")));
    }

    [Fact]
    public void DataPaths_uses_exe_dir_when_writable()
    {
        using var exe = new TempDir(); using var app = new TempDir();
        var d = DataPaths.Resolve(exe.Path, app.Path);
        Assert.Equal(Path.Combine(exe.Path, "data"), d);
        Assert.True(Directory.Exists(Path.Combine(d, "images")));
    }

    [Fact]
    public void DataPaths_falls_back_when_exe_dir_not_writable()
    {
        using var app = new TempDir();
        var d = DataPaths.Resolve(@"Q:\nope\never", app.Path);
        Assert.Equal(Path.Combine(app.Path, "Shpargalka"), d);
        Assert.True(Directory.Exists(Path.Combine(d, "images")));
    }
}
