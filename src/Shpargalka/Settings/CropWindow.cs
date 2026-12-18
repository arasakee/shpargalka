using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Shpargalka.Core.Model;
using Shpargalka.Images;
using Page = Shpargalka.Core.Model.Page;

namespace Shpargalka.Settings;

/// <summary>Результат обрізання: Crop = null — без обрізання.</summary>
internal readonly record struct CropResult(CropRect? Crop);

internal sealed class CropWindow : Window
{
    private const double Handle = 12, MinSize = 10;
    private readonly int _imgW, _imgH;
    private readonly double _scale;                 // екранні одиниці на піксель оригіналу
    private readonly Canvas _canvas = new();
    private readonly Path _mask = new() { Fill = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), IsHitTestVisible = false };
    private readonly Rectangle _frame = new() { Stroke = Brushes.White, StrokeThickness = 2, StrokeDashArray = [4, 3], IsHitTestVisible = false };
    private readonly Rectangle[] _handles = new Rectangle[8];
    private readonly TextBlock _size = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
    private double _x, _y, _w, _h;                  // рамка в пікселях оригіналу
    private int _drag = -1;                          // 0..7 ручки, 8 — переміщення
    private Point _dragStart;
    private (double x, double y, double w, double h) _startRect;
    private CropResult? _result;

    private CropWindow(Window owner, ImageService images, Page page)
    {
        Owner = owner;
        Title = "Crop page";
        ThemeMode = ThemeMode.System;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var full = images.Load(new Page { ImageFile = page.ImageFile }, 4000, 4000);
        (_imgW, _imgH) = images.PixelSize(page.ImageFile);
        var area = SystemParameters.WorkArea;
        _scale = Math.Min(1.0, Math.Min((area.Width - 120) / _imgW, (area.Height - 200) / _imgH));
        var dispW = _imgW * _scale; var dispH = _imgH * _scale;

        _canvas.Width = dispW; _canvas.Height = dispH;
        _canvas.Background = Brushes.Black;
        _canvas.Children.Add(new Image { Source = full, Width = dispW, Height = dispH, Stretch = Stretch.Fill });
        _canvas.Children.Add(_mask);
        _canvas.Children.Add(_frame);
        for (var i = 0; i < 8; i++)
        {
            _handles[i] = new Rectangle { Width = Handle, Height = Handle, Fill = Brushes.White, Stroke = Brushes.Black, StrokeThickness = 1, IsHitTestVisible = false };
            _canvas.Children.Add(_handles[i]);
        }
        _canvas.MouseLeftButtonDown += OnDown;
        _canvas.MouseMove += OnMove;
        _canvas.MouseLeftButtonUp += (_, _) => { _drag = -1; _canvas.ReleaseMouseCapture(); };

        var c = page.Crop is { } pc ? Core.Geometry.PlacementMath.ClampCrop(pc, _imgW, _imgH) : new CropRect(0, 0, _imgW, _imgH);
        (_x, _y, _w, _h) = (c.X, c.Y, c.W, c.H);

        var apply = new Button { Content = "Apply", IsDefault = true, Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(6, 0, 0, 0) };
        apply.Click += (_, _) => Finish(Current());
        var cancel = new Button { Content = "Cancel", IsCancel = true, Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(6, 0, 0, 0) };
        var reset = new Button { Content = "Reset crop", Padding = new Thickness(14, 5, 14, 5) };
        reset.Click += (_, _) => { (_x, _y, _w, _h) = (0, 0, _imgW, _imgH); Redraw(); };
        var bar = new DockPanel { Margin = new Thickness(0, 12, 0, 0), LastChildFill = false };
        bar.Children.Add(_size);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Children = { reset, cancel, apply } };
        DockPanel.SetDock(buttons, Dock.Right);
        bar.Children.Add(buttons);
        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Children =
            {
                new TextBlock { Text = "Drag the frame or its handles. Enter applies, Esc cancels.", Opacity = 0.7, Margin = new Thickness(0, 0, 0, 10) },
                _canvas, bar,
            },
        };
        Redraw();
    }

    /// <summary>null — скасовано; CropResult(null) — без обрізання.</summary>
    public static CropResult? Edit(Window owner, ImageService images, Page page)
    {
        CropWindow w;
        try { w = new CropWindow(owner, images, page); }
        catch (ImageLoadException e) { MessageBox.Show(owner, e.Message, "Shpargalka"); return null; }
        w.ShowDialog();
        return w._result;
    }

    private CropResult Current()
    {
        var r = new CropRect((int)Math.Round(_x), (int)Math.Round(_y), (int)Math.Round(_w), (int)Math.Round(_h));
        return r.X == 0 && r.Y == 0 && r.W == _imgW && r.H == _imgH ? new CropResult(null) : new CropResult(r);
    }

    private void Finish(CropResult r) { _result = r; DialogResult = true; }

    private Point[] HandleCenters()
    {
        double l = _x * _scale, t = _y * _scale, r = (_x + _w) * _scale, b = (_y + _h) * _scale, cx = (l + r) / 2, cy = (t + b) / 2;
        return [new(l, t), new(cx, t), new(r, t), new(r, cy), new(r, b), new(cx, b), new(l, b), new(l, cy)];
    }

    private void Redraw()
    {
        double l = _x * _scale, t = _y * _scale, w = _w * _scale, h = _h * _scale;
        Canvas.SetLeft(_frame, l); Canvas.SetTop(_frame, t); _frame.Width = w; _frame.Height = h;
        _mask.Data = new CombinedGeometry(GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(0, 0, _canvas.Width, _canvas.Height)), new RectangleGeometry(new Rect(l, t, w, h)));
        var centers = HandleCenters();
        for (var i = 0; i < 8; i++) { Canvas.SetLeft(_handles[i], centers[i].X - Handle / 2); Canvas.SetTop(_handles[i], centers[i].Y - Handle / 2); }
        _size.Text = $"{Math.Round(_w)} × {Math.Round(_h)} pixels";
    }

    private int HitTest(Point p)
    {
        var centers = HandleCenters();
        for (var i = 0; i < 8; i++)
            if (Math.Abs(p.X - centers[i].X) <= Handle && Math.Abs(p.Y - centers[i].Y) <= Handle) return i;
        return new Rect(_x * _scale, _y * _scale, _w * _scale, _h * _scale).Contains(p) ? 8 : -1;
    }

    private static readonly Cursor[] HandleCursors =
        [Cursors.SizeNWSE, Cursors.SizeNS, Cursors.SizeNESW, Cursors.SizeWE, Cursors.SizeNWSE, Cursors.SizeNS, Cursors.SizeNESW, Cursors.SizeWE, Cursors.SizeAll];

    private void OnDown(object sender, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(_canvas);
        _drag = HitTest(p);
        if (_drag < 0) return;
        _dragStart = p;
        _startRect = (_x, _y, _w, _h);
        _canvas.CaptureMouse();
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        var p = e.GetPosition(_canvas);
        if (_drag < 0) { var hit = HitTest(p); _canvas.Cursor = hit < 0 ? Cursors.Arrow : HandleCursors[hit]; return; }
        double dx = (p.X - _dragStart.X) / _scale, dy = (p.Y - _dragStart.Y) / _scale;
        var (sx, sy, sw, sh) = _startRect;
        double l = sx, t = sy, r = sx + sw, b = sy + sh;
        if (_drag == 8)
        {
            l = Math.Clamp(sx + dx, 0, _imgW - sw); t = Math.Clamp(sy + dy, 0, _imgH - sh);
            r = l + sw; b = t + sh;
        }
        else
        {
            if (_drag is 0 or 6 or 7) l = Math.Clamp(sx + dx, 0, r - MinSize);
            if (_drag is 2 or 3 or 4) r = Math.Clamp(sx + sw + dx, l + MinSize, _imgW);
            if (_drag is 0 or 1 or 2) t = Math.Clamp(sy + dy, 0, b - MinSize);
            if (_drag is 4 or 5 or 6) b = Math.Clamp(sy + sh + dy, t + MinSize, _imgH);
        }
        (_x, _y, _w, _h) = (l, t, r - l, b - t);
        Redraw();
    }
}
