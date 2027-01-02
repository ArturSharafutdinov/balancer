using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Balancer.App.Localization;
using Balancer.Core.Timeline;

namespace Balancer.App.Controls;

/// <summary>Draws the part of the day around the current time: open hours, game sessions and the current moment.</summary>
public sealed class DayTimeline : FrameworkElement
{
    public static readonly DependencyProperty ContentProperty = DependencyProperty.Register(
        nameof(Content), typeof(TimelineContent), typeof(DayTimeline), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BarHeightProperty = DependencyProperty.Register(
        nameof(BarHeight), typeof(double), typeof(DayTimeline), new FrameworkPropertyMetadata(36.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private const double BarTop = 20, LabelGap = 12, SessionRadius = 7;

    private readonly ToolTip _tip = new() { Placement = PlacementMode.Relative };

    public DayTimeline() => _tip.PlacementTarget = this;

    public TimelineContent? Content
    {
        get => (TimelineContent?)GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    public double BarHeight
    {
        get => (double)GetValue(BarHeightProperty);
        set => SetValue(BarHeightProperty, value);
    }

    private double BarBottom => BarTop + BarHeight;

    private double SessionInset => Math.Round(BarHeight / 9);

    /// <summary>Returns the session at a point, or null.</summary>
    public TimelineSpan? SessionAt(Point point)
    {
        if (Content is not { } content || ActualWidth <= 0 || point.Y < BarTop || point.Y > BarBottom)
        {
            return null;
        }

        TimelineScale scale = Scale(content);
        return content.Sessions.LastOrDefault(session => point.X >= scale.Position(session.Start) * ActualWidth && point.X <= scale.Position(session.End) * ActualWidth);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new PicturePeer(this);

    protected override Size MeasureOverride(Size availableSize) => new(0, BarHeight + 64);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        Point point = e.GetPosition(this);
        if (SessionAt(point) is not { } session)
        {
            _tip.IsOpen = false;
            return;
        }

        // A short session has no room for its name.
        _tip.Content = $"{session.Name}, {Localizer.Time(session.Start)} – {Localizer.Time(session.End)}";
        _tip.HorizontalOffset = point.X + 12;
        _tip.VerticalOffset = BarBottom + 4;
        _tip.IsOpen = true;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _tip.IsOpen = false;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (Content is not { } content || ActualWidth <= 0)
        {
            return;
        }

        // Without a background the element would not notice the mouse between the drawn shapes.
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        TimelineScale scale = Scale(content);
        Brush text = this.Brush("TextBrush"), secondary = this.Brush("SecondaryTextBrush");
        double X(DateTime time) => scale.Position(time) * ActualWidth;
        Rect Bar(double from, double to, double inset = 0) => new(new Point(from, BarTop + inset), new Point(Math.Max(from, to), BarBottom - inset));

        drawingContext.DrawRoundedRectangle(this.Brush("WindowBrush"), null, Bar(0, ActualWidth), 12, 12);
        foreach (TimelineSpan open in content.Open)
        {
            Rect area = Bar(X(open.Start), X(open.End));
            drawingContext.DrawRoundedRectangle(this.Brush("OpenHoursBrush"), null, area, 12, 12);
            if (content.Sessions.Count == 0 && !content.NamesHours)
            {
                DrawLabel(drawingContext, $"{Localizer.Time(open.Start)} – {Localizer.Time(open.End)}", text, area, 12);
            }
        }

        double now = X(content.Now);
        foreach (TimelineSpan session in content.Sessions)
        {
            Rect area = Bar(X(session.Start), X(session.End), SessionInset), shape = area;
            // A session that still runs has no right edge: it touches the current moment.
            shape.Width += session.End >= content.Now ? SessionRadius : 0;
            drawingContext.PushClip(new RectangleGeometry(area));
            drawingContext.DrawRoundedRectangle(this.Brush("AccentBrush"), null, shape, SessionRadius, SessionRadius);
            drawingContext.Pop();
            DrawLabel(drawingContext, session.Name, this.Brush("OnAccentBrush"), area, BarHeight > 40 ? 12 : 6);
        }

        if (content.NamesHours)
        {
            NameHours(drawingContext, content, X, Bar);
        }
        else if (content.IsBlockedAfterNow)
        {
            DrawLabel(drawingContext, Localizer.Current["Timeline_Blocked"], secondary, Bar(now, ActualWidth), 12);
        }

        foreach (TimelineTick tick in scale.Ticks())
        {
            double x = Math.Min(Math.Round(X(tick.Time)), ActualWidth - 1);
            drawingContext.DrawRectangle(tick.IsLabelled ? secondary : this.Brush("TickBrush"), null, new Rect(x, BarBottom + 6, 1, tick.IsLabelled ? 16 : 6));
            if (tick.IsLabelled)
            {
                FormattedText label = this.Label(Localizer.Time(tick.Time), secondary);
                drawingContext.DrawText(label, new Point(this.Fit(x - (label.Width / 2), label), BarBottom + 27));
            }
        }

        DrawMarks(drawingContext, content, X);
        drawingContext.DrawRectangle(text, null, new Rect(Math.Clamp(Math.Round(now) - 1, 0, ActualWidth - 2), BarTop - 3, 2, BarHeight + 12));
    }

    private static TimelineScale Scale(TimelineContent content)
    {
        TimeSpan blocked = content.IsBlockedAfterNow ? TimeSpan.FromHours(2.5) : TimeSpan.Zero;
        return TimelineScale.Fit(content.Now, [.. content.Open, .. content.Sessions], blocked > content.TimeAfterNow ? blocked : content.TimeAfterNow, content.Day);
    }

    /// <summary>Writes into the bar what is allowed from now on and what is blocked.</summary>
    private void NameHours(DrawingContext drawing, TimelineContent content, Func<DateTime, double> position, Func<double, double, double, Rect> bar)
    {
        string allowed = Localizer.Current["Timeline_Allowed"], blocked = Localizer.Current["Timeline_Blocked"];
        double now = position(content.Now), end = 0;
        foreach (TimelineSpan open in content.Open)
        {
            double start = position(open.Start);
            // Right before the hours the mark with the unlock time says enough.
            if (now < end || now > start)
            {
                DrawLabel(drawing, blocked, this.Brush("SecondaryTextBrush"), bar(end, start, 0), 12, isWhole: true);
            }

            end = position(open.End);
            if (open.End > content.Now)
            {
                double warning = content.Warning is { } mark && mark.Time < open.End ? position(mark.Time) : end;
                DrawLabel(drawing, allowed, this.Brush("TextBrush"), bar(Math.Max(start, now), warning, 0), 12, isWhole: true);
            }
        }

        DrawLabel(drawing, blocked, this.Brush("SecondaryTextBrush"), bar(Math.Max(end, now), ActualWidth, 0), 12, isWhole: true);
    }

    /// <summary>Writes the times above the bar. If there is no room for all, the current time and the next event stay.</summary>
    private void DrawMarks(DrawingContext drawing, TimelineContent content, Func<DateTime, double> position)
    {
        Brush secondary = this.Brush("SecondaryTextBrush");
        double first = ActualWidth + LabelGap, end = double.NegativeInfinity;
        foreach (TimelineMark mark in content.Events)
        {
            FormattedText label = this.Label(mark.Text, secondary);
            double left = this.Fit(position(mark.Time), label);
            if (left < end + LabelGap)
            {
                continue;
            }

            drawing.DrawText(label, new Point(left, 0));
            (first, end) = (Math.Min(first, left), left + label.Width);
        }

        FormattedText now = this.Label(Localizer.Current.Format("Timeline_Now", Localizer.Time(content.Now)), this.Brush("TextBrush"));
        double nowLeft = Math.Max(0, Math.Min(this.Fit(position(content.Now) - (now.Width / 2), now), first - LabelGap - now.Width));
        drawing.DrawText(now, new Point(nowLeft, 0));

        if (content.Warning is { } warning)
        {
            double x = Math.Round(position(warning.Time));
            FormattedText label = this.Label(warning.Text, secondary);
            double left = Math.Min(x, first - LabelGap) - label.Width;
            drawing.DrawRectangle(secondary, null, new Rect(x, BarTop - 3, 1, BarHeight + 3));
            if (left >= nowLeft + now.Width + LabelGap)
            {
                drawing.DrawText(label, new Point(left, 0));
            }
        }
    }

    private void DrawLabel(DrawingContext drawing, string value, Brush brush, Rect area, double padding, bool isWhole = false)
    {
        double width = area.Width - (2 * padding);
        if (width < 16 || value.Length == 0)
        {
            return;
        }

        FormattedText label = this.Label(value, brush);
        if (isWhole && label.Width > width)
        {
            return;
        }

        label.MaxTextWidth = width;
        label.MaxLineCount = 1;
        label.Trimming = TextTrimming.CharacterEllipsis;
        drawing.DrawText(label, new Point(area.X + padding, area.Y + ((area.Height - label.Height) / 2)));
    }
}
