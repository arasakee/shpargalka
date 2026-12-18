namespace Shpargalka.Core.Storage;

public static class DataPaths
{
    /// <summary>Тека даних: exeDir\data, якщо туди можна писати, інакше appDataDir\Shpargalka.</summary>
    public static string Resolve(string exeDir, string appDataDir)
    {
        var portable = Path.Combine(exeDir, "data");
        if (TryPrepare(portable)) return portable;
        var fallback = Path.Combine(appDataDir, "Shpargalka");
        Directory.CreateDirectory(Path.Combine(fallback, "images"));
        return fallback;
    }

    private static bool TryPrepare(string dir)
    {
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "images"));
            var probe = Path.Combine(dir, ".write-probe");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }
}
