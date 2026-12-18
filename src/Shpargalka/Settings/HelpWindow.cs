using System.Windows;
using System.Windows.Controls;

namespace Shpargalka.Settings;

internal sealed class HelpWindow : Window
{
    private const string Text = """
How to use

1. Click “+ New cheat sheet”, give it a name and add an image: with “+ File”, by dragging a file into the window, or with Ctrl+V (a screenshot or a copied picture).
2. Add a hotkey: click “+ hotkey”, then press the combination you want. “hold” shows the sheet while you hold the keys; “toggle” shows it on the first press and hides it on the next.
3. “Place on screen”: drag the sheet to where it should appear and resize it by the corners. Enter saves, Esc cancels.
4. A sheet with several pages turns with ← → while you hold its hotkey, or with Ctrl+Alt+← / →.
5. “When to show → only when the active window matches”: one hotkey can show different sheets in different programs.

Windows limits

• Sheets do not show over games in exclusive full screen. Borderless window mode works.
• Hotkeys do not work over programs running as administrator unless Shpargalka runs as administrator too.
• On another computer Windows may say “Unknown publisher”: click “More info” → “Run anyway”.

The “S” icon next to the clock: left click opens settings, right click opens the menu (pause, exit).
""";

    public HelpWindow()
    {
        Title = "Shpargalka — help";
        Width = 620; Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ThemeMode = ThemeMode.System;
        Content = new ScrollViewer
        {
            Padding = new Thickness(20),
            Content = new TextBlock { Text = Text, TextWrapping = TextWrapping.Wrap, FontSize = 14, LineHeight = 22 },
        };
    }
}
