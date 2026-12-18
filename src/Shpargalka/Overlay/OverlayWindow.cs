using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Shpargalka.Core.Geometry;
using Shpargalka.Native;

namespace Shpargalka.Overlay;

/// <summary>Вікно однієї шпаргалки: поверх усіх, без фокусу, за бажанням прозоре для миші.</summary>
internal sealed class OverlayWindow : Window
{
    private const int WM_EXITSIZEMOVE = 0x0232, WM_MOUSEWHEEL = 0x020A;
    private static readonly Duration FadeTime = new(TimeSpan.FromMilliseconds(150));

    private readonly Image _image = new() { Stretch = Stretch.Uniform };
    private readonly Border _error;
    private readonly TextBlock _errorText = new()
    {
        Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, FontSize = 16, Margin = new Thickness(16),
        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center,
    };
    private readonly StackPanel _dots = new()
    {
        Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 8), IsHitTestVisible = false,
    };
    private readonly nint _hwnd;
    private readonly DispatcherTimer _wheelSettle = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private PixelRect _rect;
    private double _targetOpacity = 1;
    private int _fadeVersion;

    public Guid SheetId { get; }
    public bool ClickThrough { get; }
    public bool Movable { get; }
    public bool Fade { get; set; }

    /// <summary>Користувач пересунув або змінив розмір (лише в режимі «можна рухати»).</summary>
    public event Action<OverlayWindow, PixelRect>? UserMoved;

    public OverlayWindow(Guid sheetId, string name, bool clickThrough, bool movable)
    {
        SheetId = sheetId;
        Movable = movable;
        ClickThrough = clickThrough && !movable;
        Title = "Shpargalka.Overlay:" + name;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowActivated = false;
        ShowInTaskbar = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        _error = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(230, 60, 60, 60)), CornerRadius = new CornerRadius(8),
            Child = _errorText, Visibility = Visibility.Collapsed,
        };
        // Майже невидимий фон потрібен, щоб у режимі «можна рухати» мишка «чіпляла» все вікно.
        var root = new Grid { Background = movable ? new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) : Brushes.Transparent };
        root.Children.Add(_image);
        root.Children.Add(_error);
        root.Children.Add(_dots);
        Content = root;
        _wheelSettle.Tick += (_, _) => { _wheelSettle.Stop(); UserMoved?.Invoke(this, _rect); };
        SourceInitialized += (_, _) => ApplyStyles();
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
    }

    public nint Handle => _hwnd;
    public PixelRect Rect => _rect;

    private void ApplyStyles()
    {
        var h = new WindowInteropHelper(this).Handle;
        var ex = (long)Win32.GetWindowLongPtr(h, Win32.GWL_EXSTYLE);
        ex |= Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_LAYERED;
        if (ClickThrough) ex |= Win32.WS_EX_TRANSPARENT;
        Win32.SetWindowLongPtr(h, Win32.GWL_EXSTYLE, (nint)ex);
        HwndSource.FromHwnd(h)?.AddHook(WndProc);
    }

    private nint WndProc(nint hwnd, int msg, nint w, nint l, ref bool handled)
    {
        switch (msg)
        {
            case Win32.WM_MOUSEACTIVATE:
                handled = true;
                return Win32.MA_NOACTIVATE;
            case Win32.WM_NCHITTEST when Movable:
                handled = true;
                return Win32.HTCAPTION;
            case WM_EXITSIZEMOVE when Movable:
                if (Win32.GetWindowRect(_hwnd, out var r))
                {
                    _rect = new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
                    UserMoved?.Invoke(this, _rect);
                }
                break;
            case WM_MOUSEWHEEL when Movable:
                handled = true;
                Zoom((short)((long)w >> 16), (short)((long)l & 0xFFFF), (short)(((long)l >> 16) & 0xFFFF));
                return 0;
            case Win32.WM_DPICHANGED:
                Dispatcher.BeginInvoke(Place, DispatcherPriority.Render);
                break;
        }
        return 0;
    }

    /// <summary>Коліщатко: ±10 % відносно курсора.</summary>
    private void Zoom(int delta, int cx, int cy)
    {
        var f = delta > 0 ? 1.1 : 1 / 1.1;
        var mon = PlacementMath.ContainingMonitor(_rect, Monitors.All()).Bounds;
        var w = Math.Clamp(_rect.W * f, mon.W * 0.10, mon.W * 1.0);
        var k = w / _rect.W;
        var h = _rect.H * k;
        var x = cx - (cx - _rect.X) * k;
        var y = cy - (cy - _rect.Y) * k;
        _rect = new PixelRect((int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(w), (int)Math.Round(h));
        Place();
        _wheelSettle.Stop();
        _wheelSettle.Start();
    }

    public void SetPages(int count, int index)
    {
        _dots.Children.Clear();
        if (count < 2) return;
        for (var i = 0; i < count; i++)
            _dots.Children.Add(new Ellipse
            {
                Width = 9, Height = 9, Margin = new Thickness(3, 0, 3, 0),
                Fill = i == index ? Brushes.White : new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)),
                Stroke = new SolidColorBrush(Color.FromArgb(160, 0, 0, 0)), StrokeThickness = 1,
            });
    }

    public void ShowImage(BitmapSource bmp, PixelRect rect, double opacity)
    {
        _image.Source = bmp;
        _image.Visibility = Visibility.Visible;
        _error.Visibility = Visibility.Collapsed;
        ShowAt(rect, opacity);
    }

    public void ShowError(string text, PixelRect rect, double opacity)
    {
        _image.Source = null;
        _image.Visibility = Visibility.Collapsed;
        _errorText.Text = text;
        _error.Visibility = Visibility.Visible;
        ShowAt(rect, Math.Max(opacity, 0.9));
    }

    private void ShowAt(PixelRect rect, double opacity)
    {
        _rect = rect;
        _targetOpacity = opacity;
        _fadeVersion++;
        var wasVisible = IsVisible;
        Place();
        if (!Fade)
        {
            BeginAnimation(OpacityProperty, null);
            Opacity = opacity;
            if (!wasVisible) Show();
        }
        else
        {
            var from = wasVisible ? Opacity : 0;
            BeginAnimation(OpacityProperty, null);
            Opacity = from;
            if (!wasVisible) Show();
            BeginAnimation(OpacityProperty, new DoubleAnimation(from, opacity, FadeTime));
        }
        Place();
    }

    public void MoveTo(PixelRect rect) { _rect = rect; Place(); }

    private void Place() =>
        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, _rect.X, _rect.Y, _rect.W, _rect.H, Win32.SWP_NOACTIVATE | Win32.SWP_NOOWNERZORDER);

    public void HideSheet()
    {
        if (!IsVisible) return;
        if (!Fade) { BeginAnimation(OpacityProperty, null); Hide(); return; }
        var version = ++_fadeVersion;
        var anim = new DoubleAnimation(Opacity, 0, FadeTime);
        anim.Completed += (_, _) =>
        {
            if (version != _fadeVersion) return;   // поки зникала, її знову показали
            BeginAnimation(OpacityProperty, null);
            Hide();
            Opacity = _targetOpacity;
        };
        BeginAnimation(OpacityProperty, anim);
    }
}
