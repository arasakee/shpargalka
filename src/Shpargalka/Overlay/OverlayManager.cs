using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Shpargalka.Core.Geometry;
using Shpargalka.Core.Keys;
using Shpargalka.Core.Model;
using Shpargalka.Native;

namespace Shpargalka.Overlay;

/// <summary>Виконує дії рушія клавіш на UI-потоці: показує, ховає, гортає шпаргалки.</summary>
internal sealed class OverlayManager
{
    private static readonly TimeSpan CountAfter = TimeSpan.FromMilliseconds(200);

    private readonly Func<Page, int, int, BitmapSource> _loadImage;
    private readonly Action<string> _notifyError;
    private readonly Action _save;
    private readonly Action<Guid> _countView;
    private readonly Dictionary<Guid, OverlayWindow> _windows = [];
    private readonly Dictionary<Guid, DispatcherTimer> _countTimers = [];
    private readonly HashSet<string> _reportedErrors = [];
    private readonly Dictionary<string, BitmapSource> _cache = [];
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private List<Sheet> _sheets = [];

    /// <param name="save">Зберегти конфіг без перезапуску (номер сторінки, нове місце).</param>
    /// <param name="countView">Шпаргалку дивились довше 200 мс.</param>
    public OverlayManager(Func<Page, int, int, BitmapSource> loadImage, Action<string> notifyError, Action save, Action<Guid> countView)
    {
        _loadImage = loadImage; _notifyError = notifyError; _save = save; _countView = countView;
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); _save(); };
    }

    public Guid? LastShown { get; private set; }

    public void Reload(AppConfig cfg)
    {
        foreach (var w in _windows.Values) w.Close();
        foreach (var t in _countTimers.Values) t.Stop();
        _windows.Clear();
        _countTimers.Clear();
        _cache.Clear();
        _sheets = cfg.Sheets;
        // Вікна і картинки готуються заздалегідь, щоб перший показ був миттєвим.
        foreach (var s in _sheets.Where(s => s.Pages.Count > 0))
        {
            Window(s);
            try { Load(s.Pages[Math.Clamp(s.LastPage, 0, s.Pages.Count - 1)], Box(s)); } catch { }
        }
    }

    public void Apply(IReadOnlyList<EngineAction> actions)
    {
        Trace.Write("apply " + string.Join(",", actions.Select(x => x.Kind)));
        foreach (var a in actions)
        {
            switch (a.Kind)
            {
                case ActionKind.Show: Show(a.SheetId); break;
                case ActionKind.Hide: Hide(a.SheetId); break;
                case ActionKind.HideAll: foreach (var id in _windows.Keys.ToList()) Hide(id); break;
                case ActionKind.NextPage: Turn(a.SheetId, +1); break;
                case ActionKind.PrevPage: Turn(a.SheetId, -1); break;
            }
        }
    }

    public bool IsVisible(Guid id) => _windows.TryGetValue(id, out var w) && w.IsVisible;

    private Sheet? Find(Guid id) => _sheets.FirstOrDefault(s => s.Id == id);

    private void Show(Guid id)
    {
        var sheet = Find(id);
        if (sheet is null || sheet.Pages.Count == 0) return;
        Render(sheet);
        Trace.Write($"shown visible={IsVisible(id)}");
        LastShown = id;
        if (!_countTimers.TryGetValue(id, out var t))
        {
            _countTimers[id] = t = new DispatcherTimer { Interval = CountAfter };
            t.Tick += (_, _) => { t.Stop(); if (IsVisible(id)) _countView(id); };
        }
        t.Stop();
        t.Start();
    }

    private void Hide(Guid id)
    {
        if (_countTimers.TryGetValue(id, out var t)) t.Stop();
        if (_windows.TryGetValue(id, out var w)) w.HideSheet();
    }

    private void Turn(Guid id, int delta)
    {
        var sheet = Find(id);
        if (sheet is null || sheet.Pages.Count < 2) return;
        sheet.LastPage = ((sheet.LastPage + delta) % sheet.Pages.Count + sheet.Pages.Count) % sheet.Pages.Count;
        if (IsVisible(id)) Render(sheet);
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void Render(Sheet sheet)
    {
        var w = Window(sheet);
        var index = Math.Clamp(sheet.LastPage, 0, sheet.Pages.Count - 1);
        var page = sheet.Pages[index];
        var box = Box(sheet);
        w.Fade = sheet.Fade;
        w.SetPages(sheet.Pages.Count, index);
        try
        {
            var bmp = Load(page, box);
            w.ShowImage(bmp, PlacementMath.FitInside(box, bmp.PixelWidth, bmp.PixelHeight), sheet.Opacity);
        }
        catch (Exception e)
        {
            w.ShowError(e.Message, box, sheet.Opacity);
            if (_reportedErrors.Add(page.ImageFile)) _notifyError(e.Message);
        }
    }

    private OverlayWindow Window(Sheet sheet)
    {
        if (_windows.TryGetValue(sheet.Id, out var w)) return w;
        w = new OverlayWindow(sheet.Id, sheet.Name, sheet.ClickThrough, sheet.Movable) { Fade = sheet.Fade };
        w.UserMoved += (_, rect) =>
        {
            sheet.Placement = PlacementMath.FromPixels(rect, PlacementMath.ContainingMonitor(rect, Monitors.All()));
            _save();
        };
        _windows[sheet.Id] = w;
        return w;
    }

    private static PixelRect Box(Sheet sheet) =>
        PlacementMath.ToPixels(sheet.Placement, PlacementMath.PickMonitor(sheet.Placement, Monitors.All()));

    private BitmapSource Load(Page page, PixelRect box)
    {
        var key = $"{page.ImageFile}|{page.Crop}|{box.W}x{box.H}";
        if (_cache.TryGetValue(key, out var bmp)) return bmp;
        bmp = _loadImage(page, box.W, box.H);
        _cache[key] = bmp;
        return bmp;
    }
}
