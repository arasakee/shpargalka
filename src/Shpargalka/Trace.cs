using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;

namespace Shpargalka;

/// <summary>Журнал для діагностики; вмикається змінною середовища SHPG_TRACE=1.</summary>
internal static class Trace
{
    private static readonly bool Enabled = Environment.GetEnvironmentVariable("SHPG_TRACE") == "1";
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static readonly BlockingCollection<string> Queue = [];
    private static string? _path;

    public static void Start(string dataDir)
    {
        if (!Enabled) return;
        _path = Path.Combine(dataDir, "trace.log");
        new Thread(() => { foreach (var line in Queue.GetConsumingEnumerable()) File.AppendAllText(_path, line + "\n"); })
        { IsBackground = true }.Start();
    }

    public static void Write(string text)
    {
        if (Enabled) Queue.Add($"{Clock.ElapsedMilliseconds,7} [{Environment.CurrentManagedThreadId}] {text}");
    }
}
