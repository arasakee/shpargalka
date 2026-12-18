using System.Security.Cryptography;
using System.Text;

namespace Shpargalka.Tray;

/// <summary>Одна копія на теку даних; повторний запуск відкриває налаштування першої.</summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _signal;
    private readonly RegisteredWaitHandle _wait;

    private SingleInstance(Mutex m, EventWaitHandle e, Action onSignal)
    {
        _mutex = m; _signal = e;
        _wait = ThreadPool.RegisterWaitForSingleObject(e, (_, _) => onSignal(), null, -1, false);
    }

    public static SingleInstance? TryStart(string dataDir, Action onSignal)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dataDir.ToLowerInvariant())))[..12];
        var mutex = new Mutex(true, $"Local\\Shpargalka.{key}.Single", out var created);
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, $"Local\\Shpargalka.{key}.Show");
        if (created) return new SingleInstance(mutex, signal, onSignal);
        signal.Set();
        mutex.Dispose(); signal.Dispose();
        return null;
    }

    public void Dispose()
    {
        _wait.Unregister(null);
        _signal.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
