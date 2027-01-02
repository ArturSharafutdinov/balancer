using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Balancer.Core.Rules;

namespace Balancer.App.Schedule;

/// <summary>Draws the hours of the grid: lines inside a row, or the labels above all rows.</summary>
public sealed class HourScale : FrameworkElement
{
    private const int Interval = 3 * 60;

    /// <summary>Whether to write the hours instead of drawing lines.</summary>
    public bool HasLabels { get; set; }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        for (int minute = 0; minute <= ScheduleDays.MinutesInDay; minute += Interval)
        {
            double x = ActualWidth * minute / ScheduleDays.MinutesInDay;
            if (HasLabels)
            {
                FormattedText label = new(
                    ScheduleWindow.Clock(minute), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface((FontFamily)FindResource("TextFont"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                    12, (Brush)FindResource("SecondaryTextBrush"), VisualTreeHelper.GetDpi(this).PixelsPerDip);
                drawingContext.DrawText(label, new Point(x - (label.Width / 2), 0));
            }
            else if (minute is > 0 and < ScheduleDays.MinutesInDay)
            {
                drawingContext.DrawRectangle((Brush)FindResource("SelectedBrush"), null, new Rect(Math.Round(x), 0, 1, ActualHeight));
            }
        }
    }
}
