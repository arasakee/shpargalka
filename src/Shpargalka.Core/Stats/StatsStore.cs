using System.Globalization;
using System.Text.Json;
using Shpargalka.Core.Storage;

namespace Shpargalka.Core.Stats;

/// <summary>Скільки разів відкривали кожну шпаргалку, по днях.</summary>
public sealed class StatsStore
{
    private readonly string _path;
    private readonly object _lock = new();
    private readonly Dictionary<Guid, Dictionary<string, int>> _data;

    public StatsStore(string dataDir)
    {
        _path = Path.Combine(dataDir, "stats.json");
        _data = LoadFile(_path);
    }

    private static Dictionary<Guid, Dictionary<string, int>> LoadFile(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<Dictionary<Guid, Dictionary<string, int>>>(File.ReadAllText(path)) ?? [];
        }
        catch (JsonException) { }
        return [];
    }

    public void Record(Guid sheetId, DateOnly day)
    {
        lock (_lock)
        {
            if (!_data.TryGetValue(sheetId, out var days)) _data[sheetId] = days = [];
            var key = Key(day);
            days[key] = days.GetValueOrDefault(key) + 1;
            Save();
        }
    }

    /// <summary>Лічильники за тижні (з понеділка), від найстаршого до поточного.</summary>
    public int[] Weekly(Guid sheetId, DateOnly today, int weeks = 8)
    {
        var result = new int[weeks];
        lock (_lock)
        {
            if (!_data.TryGetValue(sheetId, out var days)) return result;
            var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            var first = monday.AddDays(-7 * (weeks - 1));
            foreach (var (k, n) in days)
            {
                if (!DateOnly.TryParseExact(k, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) continue;
                if (d < first || d > today) continue;
                result[(d.DayNumber - first.DayNumber) / 7] += n;
            }
        }
        return result;
    }

    public void Reset(Guid sheetId)
    {
        lock (_lock) { _data.Remove(sheetId); Save(); }
    }

    private static string Key(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private void Save() => Json.WriteAtomic(_path, JsonSerializer.Serialize(_data));
}
