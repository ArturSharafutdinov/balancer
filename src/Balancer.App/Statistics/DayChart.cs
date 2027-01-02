using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using Balancer.App.Controls;

namespace Balancer.App.Statistics;

/// <summary>A day of the chart.</summary>
/// <param name="Name">The text under the bar, or empty.</param>
/// <param name="Value">The text above the bar, or empty.</param>
/// <param name="Date">The date in words.</param>
/// <param name="Time">The time played in words, or null if the day is still ahead.</param>
/// <param name="Share">How full the bar is, from 0 to 1.</param>
/// <param name="IsToday">Whether it is the current day.</param>
public sealed record ChartDay(string Name, string Value, string Date, string? Time, double Share, bool IsToday);

/// <summary>What the chart shows.</summary>
/// <param name="Days">The days from left to right.</param>
/// <param name="ShowsTips">Whether pointing at a day shows its date and time. Without it, every bar has its value above.</param>
public sealed record ChartContent(IReadOnlyList<ChartDay> Days, bool ShowsTips)
{
    /// <summary>The chart in words, for screen readers.</summary>
    public string Text => string.Join(". ", Days.Where(day => day.Time is not null).Select(day => $"{day.Date}: {day.Time}"));
}

/// <summary>Draws the time played per day as bars.</summary>
public sealed class DayChart : FrameworkElement
{
    public static readonly DependencyProperty ContentProperty = DependencyProperty.Register(
        nameof(Content), typeof(ChartContent), typeof(DayChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (chart, _) => ((DayChart)chart)._pointed = null));

    private const double BarTop = 20, BarHeight = 128, LabelTop = 156, TipTop = -12, TipHeight = 28;

    private int? _pointed;

    public ChartContent? Content
    {
        get => (ChartContent?)GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    /// <summary>The day under the mouse.</summary>
    public ChartDay? Pointed => _pointed is { } index ? Content?.Days[index] : null;

    /// <summary>Shows the tip for the day at a position, or hides it.</summary>
    public void PointAt(double? x)
    {
        int? index = x is { } left && Content is { ShowsTips: true } content && ActualWidth > 0 ? Math.Clamp((int)(left / ActualWidth * content.Days.Count), 0, content.Days.Count - 1) : null;
        if (index != _pointed)
        {
            _pointed = index;
            InvalidateVisual();
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new PicturePeer(this);

    protected override Size MeasureOverride(Size availableSize) => new(0, LabelTop + 16);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        PointAt(e.GetPosition(this).X);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        PointAt(null);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (Content is not { } content || ActualWidth <= 0)
        {
            return;
        }

        // The whole column reacts to the mouse, not only the bar.
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        Brush text = this.Brush("TextBrush"), secondary = this.Brush("SecondaryTextBrush");
        double column = ActualWidth / content.Days.Count;
        (double width, double radius, double inset) = content.ShowsTips ? (Math.Min(24, column - 4), 8, 3) : (56, 12, 5);
        for (int i = 0; i < content.Days.Count; i++)
        {
            ChartDay day = content.Days[i];
            double center = (i + 0.5) * column;
            Rect bar = new(Math.Round(center - (width / 2)), BarTop, width, BarHeight);
            drawingContext.DrawRoundedRectangle(this.Brush(i == _pointed ? "ControlHoverBrush" : "WindowBrush"), null, bar, radius, radius);
            if (day.Share > 0)
            {
                // Even a few minutes must be visible.
                double height = Math.Max(4, day.Share * (BarHeight - (2 * inset)));
                double corner = Math.Min(radius - inset, height / 2);
                drawingContext.DrawRoundedRectangle(this.Brush("AccentBrush"), null, new Rect(bar.X + inset, bar.Bottom - inset - height, width - (2 * inset), height), corner, corner);
            }

            DrawCentered(drawingContext, this.Label(day.Value, text), center, 0);
            DrawCentered(drawingContext, this.Label(day.Name, day.IsToday ? text : secondary, day.IsToday), center, LabelTop);
        }

        if (Pointed is { Time: { } time } pointed)
        {
            DrawTip(drawingContext, this.Label(pointed.Date, secondary), this.Label(time, text, isStrong: true), (_pointed!.Value + 0.5) * column);
        }
    }

    private void DrawCentered(DrawingContext drawing, FormattedText label, double center, double top) => drawing.DrawText(label, new Point(this.Fit(center - (label.Width / 2), label), top));

    private void DrawTip(DrawingContext drawing, FormattedText date, FormattedText time, double center)
    {
        const double padding = 12, gap = 10;
        double width = date.Width + time.Width + gap + (2 * padding), left = Math.Clamp(center - (width / 2), 0, Math.Max(0, ActualWidth - width));
        Rect area = new(Math.Round(left) + 0.5, TipTop + 0.5, Math.Ceiling(width), TipHeight);
        drawing.DrawRoundedRectangle(this.Brush("ControlBrush"), new Pen(this.Brush("TickBrush"), 1), area, 8, 8);
        double top = area.Y + ((area.Height - date.Height) / 2);
        drawing.DrawText(date, new Point(area.X + padding, top));
        drawing.DrawText(time, new Point(area.X + padding + date.Width + gap, top));
    }
}
