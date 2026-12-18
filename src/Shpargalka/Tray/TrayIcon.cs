using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Shpargalka.Tray;

internal sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _pause;
    private readonly Icon _normal = MakeIcon(false), _paused = MakeIcon(true);

    public event Action? SettingsRequested, HelpRequested, ExitRequested;
    public event Action<bool>? PauseChanged;

    public TrayIcon()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Settings", null, (_, _) => SettingsRequested?.Invoke());
        _pause = new ToolStripMenuItem("Pause") { CheckOnClick = true };
        _pause.CheckedChanged += (_, _) => { SetPaused(_pause.Checked); PauseChanged?.Invoke(_pause.Checked); };
        menu.Items.Add(_pause);
        menu.Items.Add("Help", null, (_, _) => HelpRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke());
        _icon = new NotifyIcon { Text = "Shpargalka", Icon = _normal, ContextMenuStrip = menu, Visible = true };
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) SettingsRequested?.Invoke(); };
    }

    private void SetPaused(bool paused)
    {
        _icon.Icon = paused ? _paused : _normal;
        _icon.Text = paused ? "Shpargalka (paused)" : "Shpargalka";
    }

    public void ShowError(string message) =>
        _icon.ShowBalloonTip(6000, "Shpargalka", message, ToolTipIcon.Warning);

    public void ShowInfo(string message) =>
        _icon.ShowBalloonTip(4000, "Shpargalka", message, ToolTipIcon.Info);

    /// <summary>Значок «Ш» малюється кодом, щоб не тягнути файли ресурсів.</summary>
    public static Icon MakeIcon(bool paused, int size = 32)
    {
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var r = size / 5f;
            using var path = new GraphicsPath();
            path.AddArc(0, 0, r * 2, r * 2, 180, 90);
            path.AddArc(size - r * 2 - 1, 0, r * 2, r * 2, 270, 90);
            path.AddArc(size - r * 2 - 1, size - r * 2 - 1, r * 2, r * 2, 0, 90);
            path.AddArc(0, size - r * 2 - 1, r * 2, r * 2, 90, 90);
            path.CloseFigure();
            using var fill = new SolidBrush(paused ? Color.FromArgb(128, 128, 128) : Color.FromArgb(79, 124, 255));
            g.FillPath(fill, path);
            using var font = new Font("Segoe UI", size * 0.55f, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel);
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("S", font, Brushes.White, new RectangleF(0, 1, size, size), fmt);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
