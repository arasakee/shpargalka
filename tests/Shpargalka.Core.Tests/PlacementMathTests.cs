using Shpargalka.Core.Geometry;
using Shpargalka.Core.Model;

namespace Shpargalka.Core.Tests;

public class PlacementMathTests
{
    private static readonly MonitorInfo Main = new(@"\\.\DISPLAY1", new PixelRect(0, 0, 1920, 1080), true);
    private static readonly MonitorInfo Ext = new(@"\\.\DISPLAY2", new PixelRect(1920, -200, 2560, 1440), false);

    [Fact]
    public void PickMonitor_by_device()
    {
        Assert.Same(Ext, PlacementMath.PickMonitor(new Placement(@"\\.\DISPLAY2", 0, 0, 1, 1), [Main, Ext]));
    }

    [Fact]
    public void PickMonitor_falls_back_to_primary_when_device_missing()
    {
        Assert.Same(Main, PlacementMath.PickMonitor(new Placement(@"\\.\DISPLAY9", 0, 0, 1, 1), [Ext, Main]));
        Assert.Same(Main, PlacementMath.PickMonitor(Placement.Default, [Ext, Main]));
    }

    [Fact]
    public void ToPixels_uses_monitor_offset()
    {
        var r = PlacementMath.ToPixels(new Placement(null, 0.5, 0.25, 0.25, 0.5), Ext);
        Assert.Equal(new PixelRect(1920 + 1280, -200 + 360, 640, 720), r);
    }

    [Fact]
    public void ToPixels_FromPixels_roundtrip()
    {
        var p = new Placement(@"\\.\DISPLAY2", 0.6, 0.05, 0.38, 0.6);
        var back = PlacementMath.FromPixels(PlacementMath.ToPixels(p, Ext), Ext);
        Assert.Equal(@"\\.\DISPLAY2", back.MonitorDevice);
        Assert.Equal(p.X, back.X, 3); Assert.Equal(p.Y, back.Y, 3);
        Assert.Equal(p.W, back.W, 3); Assert.Equal(p.H, back.H, 3);
    }

    [Fact]
    public void FitInside_wide_image_in_tall_box_is_centered_vertically()
    {
        var r = PlacementMath.FitInside(new PixelRect(100, 100, 400, 800), 1000, 500);
        Assert.Equal(new PixelRect(100, 400, 400, 200), r);
    }

    [Fact]
    public void FitInside_tall_image_in_wide_box_is_centered_horizontally()
    {
        var r = PlacementMath.FitInside(new PixelRect(0, 0, 800, 400), 100, 200);
        Assert.Equal(new PixelRect(300, 0, 200, 400), r);
    }

    [Fact]
    public void ClampCrop_keeps_inside_image()
    {
        Assert.Equal(new CropRect(0, 10, 100, 90), PlacementMath.ClampCrop(new CropRect(-20, 10, 500, 500), 100, 100));
        Assert.Equal(new CropRect(99, 99, 1, 1), PlacementMath.ClampCrop(new CropRect(150, 150, 10, 10), 100, 100));
    }

    [Fact]
    public void ContainingMonitor_uses_center_point()
    {
        var r = new PixelRect(1800, 100, 400, 300); // центр 2000 — на другому моніторі
        Assert.Same(Ext, PlacementMath.ContainingMonitor(r, [Main, Ext]));
        Assert.Same(Main, PlacementMath.ContainingMonitor(new PixelRect(-5000, 0, 10, 10), [Main, Ext]));
    }
}

public class PlacementClampTests
{
    private static readonly MonitorInfo Main = new(@"\\.\DISPLAY1", new PixelRect(0, 0, 1920, 1080), true);

    [Fact]
    public void ToPixels_keeps_offscreen_placement_inside_monitor()
    {
        var r = PlacementMath.ToPixels(new Placement(null, 1.5, -0.3, 0.5, 0.5), Main);
        Assert.True(r.X >= 0 && r.Right <= 1920 && r.Y >= 0 && r.Bottom <= 1080, r.ToString());
        Assert.Equal((960, 540), (r.W, r.H));
    }

    [Fact]
    public void ToPixels_limits_size_to_monitor()
    {
        var r = PlacementMath.ToPixels(new Placement(null, 0, 0, 3, -1), Main);
        Assert.Equal(new PixelRect(0, 0, 1920, 1), r);
    }
}
