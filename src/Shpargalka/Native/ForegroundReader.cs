using System.IO;
using System.Collections.Concurrent;
using System.Text;
using Shpargalka.Core.Keys;

namespace Shpargalka.Native;

internal static class ForegroundReader
{
    private static readonly ConcurrentDictionary<uint, string> ProcessNames = new();
    private static readonly uint OwnPid = (uint)Environment.ProcessId;

    public static ForegroundInfo Read()
    {
        var hwnd = Win32.GetForegroundWindow();
        if (hwnd == 0) return new ForegroundInfo("", "", false);
        // InternalGetWindowText не надсилає вікну повідомлень: зависла програма не гальмує клавіатуру.
        var sb = new StringBuilder(512);
        Win32.InternalGetWindowText(hwnd, sb, sb.Capacity);
        Win32.GetWindowThreadProcessId(hwnd, out var pid);
        return new ForegroundInfo(sb.ToString(), ProcessName(pid), pid == OwnPid);
    }

    public static string ProcessName(uint pid)
    {
        if (ProcessNames.TryGetValue(pid, out var cached)) return cached;
        var name = "";
        var h = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h != 0)
        {
            var size = 1024; var sb = new StringBuilder(size);
            if (Win32.QueryFullProcessImageName(h, 0, sb, ref size)) name = Path.GetFileNameWithoutExtension(sb.ToString());
            Win32.CloseHandle(h);
        }
        if (ProcessNames.Count > 500) ProcessNames.Clear();
        ProcessNames[pid] = name;
        return name;
    }
}
