using System.Runtime.InteropServices;
using Shpargalka.Core.Geometry;

namespace Shpargalka.Native;

internal static class Monitors
{
    public static IReadOnlyList<MonitorInfo> All()
    {
        var list = new List<MonitorInfo>();
        Win32.EnumDisplayMonitors(0, 0, (nint h, nint _, ref Win32.RECT _, nint _) =>
        {
            var mi = new Win32.MONITORINFOEX { cbSize = Marshal.SizeOf<Win32.MONITORINFOEX>(), szDevice = "" };
            if (Win32.GetMonitorInfo(h, ref mi))
            {
                var r = mi.rcMonitor;
                list.Add(new MonitorInfo(mi.szDevice, new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top),
                    (mi.dwFlags & Win32.MONITORINFOF_PRIMARY) != 0));
            }
            return true;
        }, 0);
        if (list.Count == 0) list.Add(new MonitorInfo("", new PixelRect(0, 0, 1920, 1080), true));
        return list;
    }
}
