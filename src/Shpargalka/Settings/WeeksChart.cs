using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Shpargalka.Settings;

/// <summary>Маленька діаграма підглядань за 8 тижнів; поточний тиждень виділено.</summary>
internal sealed class WeeksChart : FrameworkElement
{
    private int[] _values = new int[8];

    public WeeksChart() { Width = 176; Height = 44; ToolTip = "Peeks per week, this week on the right"; }

    public void SetValues(int[] values) { _values = values; InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        var max = Math.Max(1, _values.DefaultIfEmpty(0).Max());
        var n = Math.Max(1, _values.Length);
        var gap = 4.0; var barW = (ActualWidth - gap * (n - 1)) / n; var chartH = ActualHeight - 2;
        var dim = new SolidColorBrush(Color.FromRgb(170, 185, 230));
        var accent = new SolidColorBrush(Color.FromRgb(79, 124, 255));
        for (var i = 0; i < n; i++)
        {
            var h = Math.Max(2, chartH * _values[i] / max);
            dc.DrawRoundedRectangle(i == n - 1 ? accent : dim, null,
                new Rect(i * (barW + gap), ActualHeight - h, barW, h), 2, 2);
        }
    }
}
