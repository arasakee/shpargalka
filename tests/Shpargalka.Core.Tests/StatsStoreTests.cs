using Shpargalka.Core.Stats;

namespace Shpargalka.Core.Tests;

public class StatsStoreTests
{
    private static readonly DateOnly Thu = new(2026, 12, 17);
    private static readonly DateOnly Mon = new(2026, 12, 14);

    [Fact]
    public void Weekly_groups_by_monday()
    {
        using var t = new TempDir();
        var s = new StatsStore(t.Path); var id = Guid.NewGuid();
        s.Record(id, Mon); s.Record(id, Thu);
        var w = s.Weekly(id, Thu);
        Assert.Equal(8, w.Length);
        Assert.Equal(2, w[^1]);
        Assert.Equal(0, w[^2]);
    }

    [Fact]
    public void Weekly_previous_week_in_second_to_last()
    {
        using var t = new TempDir();
        var s = new StatsStore(t.Path); var id = Guid.NewGuid();
        s.Record(id, new DateOnly(2026, 12, 13)); // неділя попереднього тижня
        s.Record(id, new DateOnly(2026, 12, 7));  // понеділок попереднього тижня
        s.Record(id, new DateOnly(2026, 10, 1));  // поза 8 тижнями
        var w = s.Weekly(id, Thu);
        Assert.Equal(0, w[^1]);
        Assert.Equal(2, w[^2]);
        Assert.Equal(2, w.Sum());
    }

    [Fact]
    public void Weekly_is_per_sheet()
    {
        using var t = new TempDir();
        var s = new StatsStore(t.Path);
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        s.Record(a, Thu);
        Assert.Equal(0, s.Weekly(b, Thu).Sum());
    }

    [Fact]
    public void Reset_clears()
    {
        using var t = new TempDir();
        var s = new StatsStore(t.Path); var id = Guid.NewGuid();
        s.Record(id, Thu);
        s.Reset(id);
        Assert.Equal(0, s.Weekly(id, Thu).Sum());
        Assert.Equal(0, new StatsStore(t.Path).Weekly(id, Thu).Sum());
    }

    [Fact]
    public void Stats_survive_reload()
    {
        using var t = new TempDir();
        var id = Guid.NewGuid();
        var s = new StatsStore(t.Path);
        s.Record(id, Thu); s.Record(id, Thu);
        Assert.Equal(2, new StatsStore(t.Path).Weekly(id, Thu)[^1]);
    }

    [Fact]
    public void Broken_stats_file_starts_empty()
    {
        using var t = new TempDir();
        File.WriteAllText(Path.Combine(t.Path, "stats.json"), "[[[");
        var id = Guid.NewGuid();
        var s = new StatsStore(t.Path);
        Assert.Equal(0, s.Weekly(id, Thu).Sum());
        s.Record(id, Thu);
        Assert.Equal(1, new StatsStore(t.Path).Weekly(id, Thu)[^1]);
    }
}
