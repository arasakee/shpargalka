using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Shpargalka.Core.Keys;

namespace Shpargalka.Settings;

/// <summary>Поле запису гарячої клавіші: клік → «Press a combination…» → натискання записується.</summary>
internal sealed class HotkeyBox : Border
{
    private readonly TextBlock _text = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
    private static readonly Brush NormalBack = new SolidColorBrush(Color.FromArgb(28, 128, 128, 128));
    private static readonly Brush CaptureBack = new SolidColorBrush(Color.FromArgb(70, 255, 196, 0));
    private readonly HotkeyEngine _engine;
    private KeyCombo? _combo;
    private bool _capturing;

    public event Action<KeyCombo>? Captured;
    public event Action? Cancelled;

    public HotkeyBox(HotkeyEngine engine, KeyCombo? combo)
    {
        _engine = engine;
        _combo = combo;
        Focusable = true;
        MinWidth = 170; Height = 32;
        CornerRadius = new CornerRadius(4);
        BorderThickness = new Thickness(1);
        Background = NormalBack;
        Cursor = Cursors.Hand;
        Child = _text;
        ToolTip = "Click, then press a key combination. Esc cancels.";
        SetNormalBorder();
        Show();
        MouseLeftButtonDown += (_, e) => { StartCapture(); e.Handled = true; };
        PreviewKeyDown += OnKeyDown;
        LostKeyboardFocus += (_, _) => { if (_capturing) StopCapture(cancelled: true); };
    }

    public void SetError(bool error)
    {
        if (error) { BorderBrush = Brushes.IndianRed; BorderThickness = new Thickness(2); }
        else SetNormalBorder();
    }

    private void SetNormalBorder() { BorderBrush = new SolidColorBrush(Color.FromArgb(110, 128, 128, 128)); BorderThickness = new Thickness(1); }

    public void StartCapture()
    {
        _capturing = true;
        Focus();
        CaptureGate.Begin(_engine, this);
        Keyboard.Focus(this);
        _text.Text = "Press a combination…";
        _text.FontStyle = FontStyles.Italic;
        Background = CaptureBack;
    }

    private void StopCapture(bool cancelled)
    {
        _capturing = false;
        CaptureGate.End(_engine, this);
        Background = NormalBack;
        Show();
        if (cancelled) Cancelled?.Invoke();
    }

    private void Show()
    {
        _text.FontStyle = FontStyles.Normal;
        _text.Text = _combo?.ToString() ?? "— not set —";
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (!_capturing) return;
        e.Handled = true;
        var key = e.Key switch { Key.System => e.SystemKey, Key.ImeProcessed => e.ImeProcessedKey, _ => e.Key };
        var vk = KeyInterop.VirtualKeyFromKey(key);
        var mods = CurrentMods();
        if (Vk.ModifierOf(vk) is not null)
        {
            _text.Text = mods == Modifiers.None ? "Press a combination…" : new KeyCombo(mods, 0).ToString()[..^5] + "+…";
            return;
        }
        if (key == Key.Escape && mods == Modifiers.None) { StopCapture(cancelled: true); return; }
        _combo = new KeyCombo(mods, vk);
        StopCapture(cancelled: false);
        Captured?.Invoke(_combo.Value);
    }

    private static Modifiers CurrentMods()
    {
        var m = Modifiers.None;
        var k = Keyboard.Modifiers;
        if (k.HasFlag(ModifierKeys.Control)) m |= Modifiers.Ctrl;
        if (k.HasFlag(ModifierKeys.Alt)) m |= Modifiers.Alt;
        if (k.HasFlag(ModifierKeys.Shift)) m |= Modifiers.Shift;
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) m |= Modifiers.Win;
        return m;
    }
}
