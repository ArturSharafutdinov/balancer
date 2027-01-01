using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Balancer.App.Localization;
using Balancer.Core.Timeline;

namespace Balancer.App.Controls;

/// <summary>What the timeline shows.</summary>
/// <param name="Now">The current time.</param>
/// <param name="Open">Hours when playing is allowed.</param>
/// <param name="Sessions">Game sessions.</param>
/// <param name="IsBlockedAfterNow">Whether to label the rest of the day as blocked.</param>
public sealed record TimelineContent(DateTime Now, IReadOnlyList<TimelineSpan> Open, IReadOnlyList<TimelineSpan> Sessions, bool IsBlockedAfterNow = false);

/// <summary>Draws the part of the day around the current time: open hours, game sessions and the current moment.</summary>
public sealed class DayTimeline : FrameworkElement
{
    public static readonly DependencyProperty ContentProperty = DependencyProperty.Register(
        nameof(Content), typeof(TimelineContent), typeof(DayTimeline), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double BarTop = 20, BarHeight = 36, SessionInset = 4, TickTop = 62, LabelTop = 83;

    public TimelineContent? Content
    {
        get => (TimelineContent?)GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(0, 100);

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (Content is not { } content || ActualWidth <= 0)
        {
            return;
        }

        TimelineSpan[] spans = [.. content.Open, .. content.Sessions];
        TimelineScale scale = TimelineScale.Fit(content.Now, spans, content.IsBlockedAfterNow ? TimeSpan.FromHours(2.5) : default);
        Brush text = Find("TextBrush"), secondary = Find("SecondaryTextBrush");
        double X(DateTime time) => scale.Position(time) * ActualWidth;

        drawingContext.DrawRoundedRectangle(Find("WindowBrush"), null, new Rect(0, BarTop, ActualWidth, BarHeight), 12, 12);
        foreach (TimelineSpan open in content.Open)
        {
            Rect area = new(new Point(X(open.Start), BarTop), new Point(X(open.End), BarTop + BarHeight));
            drawingContext.DrawRoundedRectangle(Find("OpenHoursBrush"), null, area, 12, 12);
            if (content.Sessions.Count == 0)
            {
                DrawLabel(drawingContext, $"{Localizer.Time(open.Start)} – {Localizer.Time(open.End)}", text, area, 12);
            }
        }

        foreach (TimelineSpan session in content.Sessions)
        {
            Rect area = new(new Point(X(session.Start), BarTop + SessionInset), new Point(X(session.End), BarTop + BarHeight - SessionInset));
            drawingContext.DrawRoundedRectangle(Find("AccentBrush"), null, area, 7, 7);
            DrawLabel(drawingContext, session.Name, Find("OnAccentBrush"), area, 6);
        }

        double now = X(content.Now);
        if (content.IsBlockedAfterNow)
        {
            DrawLabel(drawingContext, Localizer.Current["Timeline_Blocked"], secondary, new Rect(new Point(now, BarTop), new Point(ActualWidth, BarTop + BarHeight)), 12);
        }

        foreach (TimelineTick tick in scale.Ticks())
        {
            double x = Math.Min(Math.Round(X(tick.Time)), ActualWidth - 1);
            drawingContext.DrawRectangle(tick.IsLabelled ? secondary : Find("TickBrush"), null, new Rect(x, TickTop, 1, tick.IsLabelled ? 16 : 6));
            if (tick.IsLabelled)
            {
                DrawCentered(drawingContext, Localizer.Time(tick.Time), secondary, x, LabelTop);
            }
        }

        drawingContext.DrawRectangle(text, null, new Rect(Math.Clamp(Math.Round(now) - 1, 0, ActualWidth - 2), BarTop - 3, 2, BarHeight + 12));
        DrawCentered(drawingContext, Localizer.Current.Format("Timeline_Now", Localizer.Time(content.Now)), text, now, 0);
    }

    private void DrawCentered(DrawingContext drawing, string value, Brush brush, double center, double top)
    {
        FormattedText label = Label(value, brush);
        drawing.DrawText(label, new Point(Math.Clamp(center - (label.Width / 2), 0, Math.Max(0, ActualWidth - label.Width)), top));
    }

    private void DrawLabel(DrawingContext drawing, string value, Brush brush, Rect area, double padding)
    {
        double width = area.Width - (2 * padding);
        if (width < 16 || value.Length == 0)
        {
            return;
        }

        FormattedText label = Label(value, brush);
        label.MaxTextWidth = width;
        label.MaxLineCount = 1;
        label.Trimming = TextTrimming.CharacterEllipsis;
        drawing.DrawText(label, new Point(area.X + padding, area.Y + ((area.Height - label.Height) / 2)));
    }

    private FormattedText Label(string value, Brush brush) => new(
        value, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface((FontFamily)FindResource("TextFont"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
        12, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private Brush Find(string key) => (Brush)FindResource(key);
}
