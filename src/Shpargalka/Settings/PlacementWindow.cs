using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Shpargalka.Core.Geometry;
using Shpargalka.Core.Model;
using Shpargalka.Images;
using Shpargalka.Native;

namespace Shpargalka.Settings;

/// <summary>Розставляння шпаргалки мишкою: затемнення на всіх моніторах, рамка з кутовими ручками.</summary>
internal sealed class PlacementWindow : Window
{
    private const double HandleDip = 16, MinWidthPx = 60;

    private sealed class Session
    {
        public PixelRect Rect;
        public double Aspect;
        public BitmapSource Bitmap = null!;
        public double Opacity;
        public readonly List<PlacementWindow> Windows = [];
        public bool? Result;
        public int Drag = -1;              // 0..3 кути (TL, TR, BR, BL), 4 — переміщення
        public Win32.POINT DragStart;
        public PixelRect StartRect;
        public void RedrawAll() { foreach (var w in Windows) w.Redraw(); }
    }

    private readonly Session _s;
    private readonly MonitorInfo _mon;
    private readonly Canvas _canvas = new();
    private readonly Rectangle _frame = new() { Stroke = Brushes.White, StrokeThickness = 2, IsHitTestVisible = false };
    private readonly Rectangle[] _handles = new Rectangle[4];

    private PlacementWindow(Session s, MonitorInfo mon)
    {
        _s = s; _mon = mon;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0));
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        Title = "Shpargalka — placement";
        // Картинка — заливка рамки, тож завжди точно її розміру.
        _frame.Fill = new ImageBrush(s.Bitmap) { Stretch = Stretch.Fill, Opacity = s.Opacity };
        _canvas.Children.Add(_frame);
        for (var i = 0; i < 4; i++)
        {
            _handles[i] = new Rectangle { Width = HandleDip, Height = HandleDip, Fill = Brushes.White, Stroke = Brushes.Black, IsHitTestVisible = false };
            _canvas.Children.Add(_handles[i]);
        }

        var save = new Button { Content = "Save (Enter)", Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
        save.Click += (_, _) => Finish(true);
        var cancel = new Button { Content = "Cancel (Esc)", Padding = new Thickness(14, 6, 14, 6) };
        cancel.Click += (_, _) => Finish(false);
        var bar = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(220, 30, 30, 30)), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 14, 10),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 40),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new TextBlock { Text = "Drag the cheat sheet with the mouse; the corners resize it. You can drag it to another monitor.", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) },
                    save, cancel,
                },
            },
        };
        Content = new Grid { Children = { _canvas, bar } };

        SourceInitialized += (_, _) =>
        {
            var b = _mon.Bounds;
            Win32.SetWindowPos(new WindowInteropHelper(this).Handle, Win32.HWND_TOPMOST, b.X, b.Y, b.W, b.H, Win32.SWP_NOACTIVATE);
        };
        DpiChanged += (_, _) => Redraw();
        Loaded += (_, _) => Redraw();
        _canvas.Background = Brushes.Transparent;
        MouseLeftButtonDown += OnDown;
        MouseMove += OnMove;
        MouseLeftButtonUp += (_, _) => { _s.Drag = -1; ReleaseMouseCapture(); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { Finish(true); e.Handled = true; }
            else if (e.Key == Key.Escape) { Finish(false); e.Handled = true; }
        };
    }

    /// <summary>Нове місце або null, якщо скасовано.</summary>
    public static Placement? Edit(Sheet sheet, ImageService images)
    {
        if (sheet.Pages.Count == 0) return null;
        var mons = Monitors.All();
        var s = new Session { Opacity = sheet.Opacity };
        try { s.Bitmap = images.Load(sheet.Pages[0], 2400, 2400); }
        catch (ImageLoadException e) { MessageBox.Show(e.Message, "Shpargalka"); return null; }
        s.Aspect = (double)s.Bitmap.PixelWidth / s.Bitmap.PixelHeight;
        var box = PlacementMath.ToPixels(sheet.Placement, PlacementMath.PickMonitor(sheet.Placement, mons));
        s.Rect = PlacementMath.FitInside(box, s.Bitmap.PixelWidth, s.Bitmap.PixelHeight);

        foreach (var m in mons) s.Windows.Add(new PlacementWindow(s, m));
        foreach (var w in s.Windows) w.Show();
        var main = s.Windows.First(w => w._mon == PlacementMath.ContainingMonitor(s.Rect, mons));
        main.Activate();
        main.Focus();

        var frame = new DispatcherFrame();
        foreach (var w in s.Windows) w.Closed += (_, _) => { s.Result ??= false; frame.Continue = false; };
        void Watch() { if (s.Result is not null) frame.Continue = false; }
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(50), DispatcherPriority.Input, (_, _) => Watch(), Dispatcher.CurrentDispatcher);
        Dispatcher.PushFrame(frame);
        timer.Stop();
        foreach (var w in s.Windows.ToList()) if (w.IsLoaded) w.Close();

        if (s.Result != true) return null;
        return PlacementMath.FromPixels(s.Rect, PlacementMath.ContainingMonitor(s.Rect, mons));
    }

    private void Finish(bool ok) => _s.Result ??= ok;

    private double Dpi => VisualTreeHelper.GetDpi(this).DpiScaleX;

    private void Redraw()
    {
        var d = Dpi;
        double l = (_s.Rect.X - _mon.Bounds.X) / d, t = (_s.Rect.Y - _mon.Bounds.Y) / d, w = _s.Rect.W / d, h = _s.Rect.H / d;
        Canvas.SetLeft(_frame, l); Canvas.SetTop(_frame, t); _frame.Width = w; _frame.Height = h;
        Point[] corners = [new(l, t), new(l + w, t), new(l + w, t + h), new(l, t + h)];
        for (var i = 0; i < 4; i++)
        {
            Canvas.SetLeft(_handles[i], corners[i].X - HandleDip / 2);
            Canvas.SetTop(_handles[i], corners[i].Y - HandleDip / 2);
        }
    }

    private int HitTest(Win32.POINT p)
    {
        var r = _s.Rect; var tol = HandleDip * Dpi;
        (int x, int y)[] corners = [(r.X, r.Y), (r.Right, r.Y), (r.Right, r.Bottom), (r.X, r.Bottom)];
        for (var i = 0; i < 4; i++)
            if (Math.Abs(p.X - corners[i].x) <= tol && Math.Abs(p.Y - corners[i].y) <= tol) return i;
        return r.Contains(p.X, p.Y) ? 4 : -1;
    }

    private static readonly Cursor[] Cursorsx = [Cursors.SizeNWSE, Cursors.SizeNESW, Cursors.SizeNWSE, Cursors.SizeNESW, Cursors.SizeAll];

    private void OnDown(object sender, MouseButtonEventArgs e)
    {
        Win32.GetCursorPos(out var p);
        _s.Drag = HitTest(p);
        if (_s.Drag < 0) return;
        _s.DragStart = p;
        _s.StartRect = _s.Rect;
        CaptureMouse();
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        Win32.GetCursorPos(out var p);
        if (_s.Drag < 0) { var hit = HitTest(p); Cursor = hit < 0 ? Cursors.Arrow : Cursorsx[hit]; return; }
        var r0 = _s.StartRect;
        if (_s.Drag == 4)
        {
            _s.Rect = r0 with { X = r0.X + p.X - _s.DragStart.X, Y = r0.Y + p.Y - _s.DragStart.Y };
        }
        else
        {
            // Протилежний кут стоїть на місці; пропорції картинки зберігаються.
            (int ax, int ay) = _s.Drag switch { 0 => (r0.Right, r0.Bottom), 1 => (r0.X, r0.Bottom), 2 => (r0.X, r0.Y), _ => (r0.Right, r0.Y) };
            var wFromX = Math.Abs(p.X - ax);
            var wFromY = Math.Abs(p.Y - ay) * _s.Aspect;
            // Береться вісь, по якій мишка зрушила сильніше.
            var w = Math.Max(MinWidthPx, Math.Abs(wFromX - r0.W) >= Math.Abs(wFromY - r0.W) ? wFromX : wFromY);
            var h = w / _s.Aspect;
            var x = _s.Drag is 0 or 3 ? ax - w : ax;
            var y = _s.Drag is 0 or 1 ? ay - h : ay;
            _s.Rect = new PixelRect((int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(w), (int)Math.Round(h));
        }
        _s.RedrawAll();
    }
}
