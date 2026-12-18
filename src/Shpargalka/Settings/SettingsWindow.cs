using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Shpargalka.Core.Keys;
using Shpargalka.Core.Model;
using Shpargalka.Core.Rules;
using Shpargalka.Images;
using Page = Shpargalka.Core.Model.Page;
using Shpargalka.Native;

namespace Shpargalka.Settings;

internal sealed class SettingsWindow : Window
{
    private const string ClaudeHint =
        "Tip: a program rule is more reliable than a window title, because titles keep changing (browser tabs, open files). Pick the program from the list, e.g. chrome, Code or Photoshop.";

    private readonly AppServices _s;
    private readonly ListBox _list = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent };
    private readonly ContentControl _editor = new();
    private readonly TextBlock _status = new() { Foreground = Brushes.IndianRed, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private StackPanel _bindingsPanel = new();
    private Sheet? _current;

    public SettingsWindow(AppServices services)
    {
        _s = services;
        Title = "Shpargalka — settings";
        Width = 1000; Height = 760; MinWidth = 760; MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ThemeMode = ThemeMode.System;
        Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(Tray.TrayIcon.MakeIcon(false).Handle, Int32Rect.Empty, null);
        AllowDrop = true;
        Drop += OnDrop;
        DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        PreviewKeyDown += OnPreviewKeyDown;
        Closed += (_, _) => { _s.Engine.CaptureMode = false; _s.ApplyNow(); };

        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
        root.ColumnDefinitions.Add(new ColumnDefinition());
        root.Children.Add(BuildLeft());
        var right = new ScrollViewer { Content = new StackPanel { Margin = new Thickness(24, 16, 24, 24), Children = { _editor, _status } } };
        Grid.SetColumn(right, 1);
        root.Children.Add(right);
        Content = root;

        _list.SelectionChanged += (_, _) => { if (_list.SelectedItem is ListBoxItem { Tag: Sheet sh }) ShowEditor(sh); };
        RefreshList(_s.Config.Sheets.FirstOrDefault());
    }

    // ───────────── ліва колонка ─────────────

    private UIElement BuildLeft()
    {
        var add = Btn("+ New cheat sheet", (_, _) => AddSheet());
        var up = Btn("↑", (_, _) => MoveSheet(-1)); up.ToolTip = "Move up (matters for rules: the first match wins)";
        var down = Btn("↓", (_, _) => MoveSheet(+1)); down.ToolTip = "Move down";
        var autostart = new CheckBox { Content = "Start with Windows", IsChecked = _s.Config.Autostart, Margin = new Thickness(0, 8, 0, 8) };
        autostart.Checked += (_, _) => _s.SetAutostart(true);
        autostart.Unchecked += (_, _) => _s.SetAutostart(false);
        var help = Btn("Help", (_, _) => new HelpWindow { Owner = this }.Show());

        var panel = new DockPanel { Margin = new Thickness(12), LastChildFill = true };
        var top = new StackPanel { Children = { add, new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 8), Children = { up, down } } } };
        DockPanel.SetDock(top, Dock.Top);
        var bottom = new StackPanel { Children = { autostart, help } };
        DockPanel.SetDock(bottom, Dock.Bottom);
        panel.Children.Add(top);
        panel.Children.Add(bottom);
        panel.Children.Add(_list);
        return new Border { Background = new SolidColorBrush(Color.FromArgb(18, 128, 128, 128)), Child = panel };
    }

    private void RefreshList(Sheet? select)
    {
        var conflicts = ConflictChecker.Find(_s.Config.Sheets);
        _list.Items.Clear();
        foreach (var sh in _s.Config.Sheets)
        {
            var bad = conflicts.Any(c => c.SheetId == sh.Id);
            _list.Items.Add(new ListBoxItem { Content = (bad ? "⚠ " : "") + sh.Name, Tag = sh, Padding = new Thickness(8, 6, 8, 6) });
        }
        var item = _list.Items.Cast<ListBoxItem>().FirstOrDefault(i => i.Tag == select);
        if (item is not null) _list.SelectedItem = item;
        else ShowEditor(null);
    }

    private void UpdateListLabels()
    {
        var conflicts = ConflictChecker.Find(_s.Config.Sheets);
        foreach (ListBoxItem i in _list.Items)
            if (i.Tag is Sheet sh) i.Content = (conflicts.Any(c => c.SheetId == sh.Id) ? "⚠ " : "") + sh.Name;
    }

    private Sheet AddSheet()
    {
        var n = _s.Config.Sheets.Count + 1;
        var sheet = new Sheet { Name = n == 1 ? "My cheat sheet" : $"Cheat sheet {n}" };
        _s.Config.Sheets.Add(sheet);
        _s.Changed();
        RefreshList(sheet);
        return sheet;
    }

    private void MoveSheet(int delta)
    {
        if (_current is null) return;
        var list = _s.Config.Sheets;
        var i = list.IndexOf(_current); var j = i + delta;
        if (i < 0 || j < 0 || j >= list.Count) return;
        (list[i], list[j]) = (list[j], list[i]);
        _s.Changed();
        RefreshList(_current);
    }

    // ───────────── редактор шпаргалки ─────────────

    private void ShowEditor(Sheet? sheet)
    {
        _current = sheet;
        _status.Text = "";
        if (sheet is null)
        {
            var add = Btn("+ Add your first cheat sheet", (_, _) => AddSheet());
            add.HorizontalAlignment = HorizontalAlignment.Left;
            _editor.Content = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "Add your first cheat sheet", FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) },
                    new TextBlock { Text = "A cheat sheet is a picture that pops up on top of everything when you press a hotkey.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) },
                    add,
                },
            };
            return;
        }

        var p = new StackPanel();
        p.Children.Add(Header("Name"));
        var name = new TextBox { Text = sheet.Name, FontSize = 15, MaxWidth = 420, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 300 };
        name.TextChanged += (_, _) => { sheet.Name = name.Text; UpdateListLabels(); _s.Changed(); };
        p.Children.Add(name);

        p.Children.Add(Header("Pages"));
        p.Children.Add(BuildPages(sheet));

        p.Children.Add(Header("Hotkeys"));
        _bindingsPanel = new StackPanel();
        p.Children.Add(_bindingsPanel);
        RebuildBindings(sheet);

        p.Children.Add(Header("When to show"));
        p.Children.Add(BuildRule(sheet));

        p.Children.Add(Header("Position on screen"));
        p.Children.Add(BuildPlacement(sheet));

        p.Children.Add(Header("Appearance"));
        p.Children.Add(BuildLook(sheet));

        p.Children.Add(Header("Peeks"));
        p.Children.Add(BuildStats(sheet));

        var del = Btn("Delete cheat sheet", (_, _) => DeleteSheet(sheet));
        del.HorizontalAlignment = HorizontalAlignment.Left;
        del.Margin = new Thickness(0, 28, 0, 0);
        p.Children.Add(del);
        _editor.Content = p;
    }

    private UIElement BuildPages(Sheet sheet)
    {
        var wrap = new WrapPanel();
        for (var i = 0; i < sheet.Pages.Count; i++) wrap.Children.Add(PageTile(sheet, i));
        var file = Btn("+ File", (_, _) => PickFiles(sheet));
        var paste = Btn("+ Paste (Ctrl+V)", (_, _) => PasteInto(sheet));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0), Children = { file, paste } };
        var hint = Hint("You can also drag image files straight into this window.");
        return new StackPanel { Children = { wrap, buttons, hint } };
    }

    private UIElement PageTile(Sheet sheet, int index)
    {
        var page = sheet.Pages[index];
        UIElement preview;
        try
        {
            preview = new Image { Source = _s.Images.Load(page, 300, 180), Stretch = Stretch.Uniform, Height = 90, Width = 150 };
        }
        catch (ImageLoadException e)
        {
            preview = new TextBlock { Text = e.Message, TextWrapping = TextWrapping.Wrap, Width = 150, Height = 90, FontSize = 11, Foreground = Brushes.IndianRed };
        }
        var left = Small("◀", "Move earlier", () => MovePage(sheet, index, -1));
        var crop = Small("✂", "Crop", () => CropPage(sheet, index));
        var remove = Small("×", "Remove page", () => RemovePage(sheet, index));
        var right = Small("▶", "Move later", () => MovePage(sheet, index, +1));
        return new Border
        {
            Margin = new Thickness(0, 0, 10, 10), Padding = new Thickness(6), CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(70, 128, 128, 128)),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = (index + 1).ToString(), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) },
                    preview,
                    new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0), Children = { left, crop, remove, right } },
                },
            },
        };
    }

    private void PickFiles(Sheet sheet)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Choose images", Multiselect = true,
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.gif;*.tif;*.tiff|All files|*.*",
        };
        if (dlg.ShowDialog(this) == true) ImportFiles(sheet, dlg.FileNames);
    }

    private void ImportFiles(Sheet sheet, IEnumerable<string> files)
    {
        var errors = new List<string>();
        foreach (var f in files)
        {
            try { sheet.Pages.Add(new Page { ImageFile = _s.Images.ImportFile(f) }); }
            catch (Exception e) when (e is ImageLoadException or IOException or UnauthorizedAccessException)
            { errors.Add($"{Path.GetFileName(f)}: {e.Message}"); }
        }
        _s.Changed();
        ShowEditor(sheet);
        _status.Text = string.Join("\n", errors);
    }

    private void PasteInto(Sheet sheet)
    {
        try
        {
            var name = _s.Images.ImportClipboard();
            if (name is null) { _status.Text = "There is no image on the clipboard."; return; }
            sheet.Pages.Add(new Page { ImageFile = name });
            _s.Changed();
            ShowEditor(sheet);
        }
        catch (Exception e) when (e is ImageLoadException or IOException or System.Runtime.InteropServices.COMException)
        {
            _status.Text = e.Message;
        }
    }

    private void MovePage(Sheet sheet, int i, int delta)
    {
        var j = i + delta;
        if (j < 0 || j >= sheet.Pages.Count) return;
        (sheet.Pages[i], sheet.Pages[j]) = (sheet.Pages[j], sheet.Pages[i]);
        _s.Changed();
        ShowEditor(sheet);
    }

    private void RemovePage(Sheet sheet, int i)
    {
        var page = sheet.Pages[i];
        sheet.Pages.RemoveAt(i);
        sheet.LastPage = Math.Clamp(sheet.LastPage, 0, Math.Max(0, sheet.Pages.Count - 1));
        _s.ApplyNow();
        _s.Images.Delete(page.ImageFile);
        ShowEditor(sheet);
    }

    private void CropPage(Sheet sheet, int i)
    {
        var page = sheet.Pages[i];
        var result = CropWindow.Edit(this, _s.Images, page);
        if (result is null) return;
        page.Crop = result.Value.Crop;
        _s.Changed();
        ShowEditor(sheet);
    }

    // ───────────── клавіші ─────────────

    private void RebuildBindings(Sheet sheet)
    {
        _bindingsPanel.Children.Clear();
        var conflicts = ConflictChecker.Find(_s.Config.Sheets).Where(c => c.SheetId == sheet.Id).ToList();
        for (var i = 0; i < sheet.Bindings.Count; i++)
        {
            var index = i;
            var b = sheet.Bindings[i];
            var box = new HotkeyBox(_s.Engine, b.Combo);
            box.Captured += combo => { sheet.Bindings[index] = b with { Combo = combo }; BindingsChanged(sheet); };
            var mode = new ComboBox { Width = 150, Margin = new Thickness(8, 0, 0, 0), ItemsSource = new[] { "hold", "toggle" }, SelectedIndex = b.Mode == HotkeyMode.Hold ? 0 : 1 };
            mode.SelectionChanged += (_, _) => { sheet.Bindings[index] = sheet.Bindings[index] with { Mode = mode.SelectedIndex == 0 ? HotkeyMode.Hold : HotkeyMode.Toggle }; BindingsChanged(sheet); };
            var remove = Small("×", "Remove hotkey", () => { sheet.Bindings.RemoveAt(index); BindingsChanged(sheet); });
            remove.Margin = new Thickness(8, 0, 0, 0);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0), Children = { box, mode, remove } };
            _bindingsPanel.Children.Add(row);
            var errs = conflicts.Where(c => c.BindingIndex == i).Select(c => c.Message).Distinct().ToList();
            box.SetError(errs.Count > 0);
            if (errs.Count > 0)
                _bindingsPanel.Children.Add(new TextBlock { Text = string.Join("; ", errs), Foreground = Brushes.IndianRed, Margin = new Thickness(2, 2, 0, 0) });
        }
        var add = Btn("+ hotkey", (_, _) => AddBinding(sheet));
        add.HorizontalAlignment = HorizontalAlignment.Left;
        add.Margin = new Thickness(0, 8, 0, 0);
        _bindingsPanel.Children.Add(add);
        _bindingsPanel.Children.Add(Hint("Hold: visible while you hold the keys. Toggle: press to show, press again to hide."));
    }

    private void AddBinding(Sheet sheet)
    {
        var box = new HotkeyBox(_s.Engine, null);
        box.Captured += combo =>
        {
            sheet.Bindings.Add(new Binding(combo, HotkeyMode.Hold));
            BindingsChanged(sheet);
        };
        box.Cancelled += () => RebuildBindings(sheet);
        _bindingsPanel.Children.Insert(_bindingsPanel.Children.Count - 2, new StackPanel { Margin = new Thickness(0, 4, 0, 0), Children = { box } });
        Dispatcher.BeginInvoke(box.StartCapture, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void BindingsChanged(Sheet sheet)
    {
        _s.Changed();
        Dispatcher.BeginInvoke(() => { RebuildBindings(sheet); UpdateListLabels(); });
    }

    // ───────────── правило ─────────────

    private UIElement BuildRule(Sheet sheet)
    {
        var always = new RadioButton { Content = "always", GroupName = "rule" + sheet.Id, IsChecked = sheet.Rule.IsAlways };
        var byRule = new RadioButton { Content = "only when the active window matches", GroupName = "rule" + sheet.Id, IsChecked = !sheet.Rule.IsAlways, Margin = new Thickness(0, 4, 0, 0) };
        var title = new TextBox { Text = sheet.Rule.TitleContains ?? "", Width = 300 };
        var proc = new ComboBox { IsEditable = true, Width = 300, Text = sheet.Rule.ProcessName ?? "", ItemsSource = RunningPrograms() };
        var fields = new StackPanel
        {
            Margin = new Thickness(24, 6, 0, 0),
            Children =
            {
                Row("window title contains:", title),
                Row("program:", proc),
                Hint(ClaudeHint),
            },
        };
        void Sync()
        {
            fields.IsEnabled = byRule.IsChecked == true;
            sheet.Rule = byRule.IsChecked == true ? new ShowRule(Clean(title.Text), Clean(proc.Text)) : ShowRule.Always;
            _s.Changed();
            RebuildBindings(sheet);
            UpdateListLabels();
        }
        fields.IsEnabled = byRule.IsChecked == true;
        always.Checked += (_, _) => Sync();
        byRule.Checked += (_, _) => Sync();
        title.TextChanged += (_, _) => Sync();
        proc.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => Sync()));
        proc.SelectionChanged += (_, _) => Dispatcher.BeginInvoke(Sync);
        return new StackPanel { Children = { always, byRule, fields } };
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static List<string> RunningPrograms()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            try { if (p.MainWindowHandle != 0 && !string.IsNullOrEmpty(p.ProcessName)) names.Add(p.ProcessName); }
            catch (InvalidOperationException) { }
            finally { p.Dispose(); }
        }
        names.Add("claude");
        return [.. names];
    }

    // ───────────── місце ─────────────

    private UIElement BuildPlacement(Sheet sheet)
    {
        var where = new TextBlock { Text = Describe(sheet.Placement), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        var place = Btn("Place on screen", (_, _) =>
        {
            if (sheet.Pages.Count == 0) { _status.Text = "Add an image first."; return; }
            var result = PlacementWindow.Edit(sheet, _s.Images);
            if (result is null) return;
            sheet.Placement = result;
            _s.Changed();
            where.Text = Describe(result);
        });
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { place, where } };
    }

    private static string Describe(Placement p)
    {
        var mons = Monitors.All();
        var m = Core.Geometry.PlacementMath.PickMonitor(p, mons);
        var idx = mons.ToList().IndexOf(m) + 1;
        return $"monitor {idx}{(m.IsPrimary ? " (primary)" : "")}: {p.W:P0} of screen width, {p.H:P0} of height";
    }

    // ───────────── вигляд ─────────────

    private UIElement BuildLook(Sheet sheet)
    {
        var label = new TextBlock { Width = 50, VerticalAlignment = VerticalAlignment.Center, Text = $"{sheet.Opacity:P0}" };
        var slider = new Slider { Minimum = 30, Maximum = 100, Value = Math.Round(sheet.Opacity * 100), Width = 260, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center };
        slider.ValueChanged += (_, _) => { sheet.Opacity = slider.Value / 100; label.Text = $"{sheet.Opacity:P0}"; _s.Changed(); };
        var through = new CheckBox { Content = "clicks pass through the cheat sheet", IsChecked = sheet.ClickThrough && !sheet.Movable, IsEnabled = !sheet.Movable };
        var movable = new CheckBox { Content = "can be moved with the mouse, resized with the wheel", IsChecked = sheet.Movable };
        var fade = new CheckBox { Content = "fade in and out", IsChecked = sheet.Fade };
        through.Checked += (_, _) => { sheet.ClickThrough = true; _s.Changed(); };
        through.Unchecked += (_, _) => { sheet.ClickThrough = false; _s.Changed(); };
        movable.Checked += (_, _) => { sheet.Movable = true; through.IsChecked = false; through.IsEnabled = false; _s.Changed(); };
        movable.Unchecked += (_, _) => { sheet.Movable = false; through.IsEnabled = true; through.IsChecked = sheet.ClickThrough = true; _s.Changed(); };
        fade.Checked += (_, _) => { sheet.Fade = true; _s.Changed(); };
        fade.Unchecked += (_, _) => { sheet.Fade = false; _s.Changed(); };
        return new StackPanel
        {
            Children =
            {
                Row("opacity:", new StackPanel { Orientation = Orientation.Horizontal, Children = { slider, label } }),
                through, movable, fade,
            },
        };
    }

    // ───────────── лічильник ─────────────

    private UIElement BuildStats(Sheet sheet)
    {
        var w = _s.Stats.Weekly(sheet.Id, DateOnly.FromDateTime(DateTime.Now));
        var text = new TextBlock { Text = $"this week {w[^1]}, last week {w[^2]}", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        var chart = new WeeksChart();
        chart.SetValues(w);
        var reset = Btn("Reset", (_, _) =>
        {
            if (MessageBox.Show(this, $"Reset the counter for “{sheet.Name}”?", "Shpargalka", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            _s.Stats.Reset(sheet.Id);
            ShowEditor(sheet);
        });
        reset.Margin = new Thickness(16, 0, 0, 0);
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { text, chart, reset } };
    }

    private void DeleteSheet(Sheet sheet)
    {
        if (MessageBox.Show(this, $"Delete “{sheet.Name}” together with its images?", "Shpargalka",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        var i = _s.Config.Sheets.IndexOf(sheet);
        _s.Config.Sheets.Remove(sheet);
        _s.ApplyNow();
        foreach (var p in sheet.Pages) _s.Images.Delete(p.ImageFile);
        _s.Stats.Reset(sheet.Id);
        var next = _s.Config.Sheets.Count == 0 ? null : _s.Config.Sheets[Math.Clamp(i, 0, _s.Config.Sheets.Count - 1)];
        RefreshList(next);
    }

    // ───────────── вставка і перетягування ─────────────

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.V || Keyboard.Modifiers != ModifierKeys.Control) return;
        if (Keyboard.FocusedElement is TextBox or ComboBox) return;
        e.Handled = true;
        PasteInto(_current ?? AddSheet());
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        var images = files.Where(ImageService.LooksLikeImage).ToList();
        if (images.Count == 0) { _status.Text = "These are not images."; return; }
        ImportFiles(_current ?? AddSheet(), images);
    }

    // ───────────── дрібниці ─────────────

    private static TextBlock Header(string text) =>
        new() { Text = text, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 22, 0, 8) };

    private static TextBlock Hint(string text) =>
        new() { Text = text, Opacity = 0.65, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };

    private static Button Btn(string text, RoutedEventHandler click)
    {
        var b = new Button { Content = text, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 6, 0) };
        b.Click += click;
        return b;
    }

    private static Button Small(string text, string tip, Action click)
    {
        var b = new Button { Content = text, ToolTip = tip, MinWidth = 30, Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(2, 0, 2, 0) };
        b.Click += (_, _) => click();
        return b;
    }

    private static UIElement Row(string label, UIElement control) =>
        new StackPanel
        {
            Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4),
            Children = { new TextBlock { Text = label, Width = 160, VerticalAlignment = VerticalAlignment.Center }, control },
        };
}
