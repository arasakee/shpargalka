using Shpargalka.Core.Model;

namespace Shpargalka.Core.Geometry;

public readonly record struct PixelRect(int X, int Y, int W, int H)
{
    public int Right => X + W;
    public int Bottom => Y + H;
    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
}

/// <summary>Монітор у фізичних пікселях.</summary>
public sealed record MonitorInfo(string Device, PixelRect Bounds, bool IsPrimary);

public static class PlacementMath
{
    public static MonitorInfo PickMonitor(Placement p, IReadOnlyList<MonitorInfo> monitors) =>
        monitors.FirstOrDefault(m => string.Equals(m.Device, p.MonitorDevice, StringComparison.OrdinalIgnoreCase))
        ?? Primary(monitors);

    public static MonitorInfo Primary(IReadOnlyList<MonitorInfo> monitors) =>
        monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors[0];

    public static MonitorInfo ContainingMonitor(PixelRect r, IReadOnlyList<MonitorInfo> monitors)
    {
        int cx = r.X + r.W / 2, cy = r.Y + r.H / 2;
        return monitors.FirstOrDefault(m => m.Bounds.Contains(cx, cy)) ?? Primary(monitors);
    }

    public static PixelRect ToPixels(Placement p, MonitorInfo m)
    {
        var b = m.Bounds;
        var w = Math.Clamp((int)Math.Round(p.W * b.W), 1, b.W);
        var h = Math.Clamp((int)Math.Round(p.H * b.H), 1, b.H);
        var x = Math.Clamp(b.X + (int)Math.Round(p.X * b.W), b.X, b.X + b.W - w);
        var y = Math.Clamp(b.Y + (int)Math.Round(p.Y * b.H), b.Y, b.Y + b.H - h);
        return new PixelRect(x, y, w, h);
    }

    public static Placement FromPixels(PixelRect r, MonitorInfo m)
    {
        var b = m.Bounds;
        return new Placement(m.Device,
            (double)(r.X - b.X) / b.W, (double)(r.Y - b.Y) / b.H, (double)r.W / b.W, (double)r.H / b.H);
    }

    /// <summary>Вписати картинку в прямокутник зі збереженням пропорцій, по центру.</summary>
    public static PixelRect FitInside(PixelRect box, int imgW, int imgH)
    {
        if (imgW <= 0 || imgH <= 0) return box;
        var scale = Math.Min((double)box.W / imgW, (double)box.H / imgH);
        var w = Math.Max(1, (int)Math.Round(imgW * scale));
        var h = Math.Max(1, (int)Math.Round(imgH * scale));
        return new PixelRect(box.X + (box.W - w) / 2, box.Y + (box.H - h) / 2, w, h);
    }

    public static CropRect ClampCrop(CropRect c, int imgW, int imgH)
    {
        var x = Math.Clamp(c.X, 0, imgW - 1);
        var y = Math.Clamp(c.Y, 0, imgH - 1);
        var w = Math.Clamp(c.W, 1, imgW - x);
        var h = Math.Clamp(c.H, 1, imgH - y);
        return new CropRect(x, y, w, h);
    }
}
