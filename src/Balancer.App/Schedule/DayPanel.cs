using System.Windows;
using System.Windows.Controls;
using Balancer.Core.Rules;

namespace Balancer.App.Schedule;

/// <summary>Places the periods of one day according to their times. The width of the panel is the whole day.</summary>
public sealed class DayPanel : Panel
{
    public static readonly DependencyProperty FromProperty = DependencyProperty.RegisterAttached(
        "From", typeof(int), typeof(DayPanel), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsParentMeasure | FrameworkPropertyMetadataOptions.AffectsParentArrange));

    public static readonly DependencyProperty ToProperty = DependencyProperty.RegisterAttached(
        "To", typeof(int), typeof(DayPanel), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsParentMeasure | FrameworkPropertyMetadataOptions.AffectsParentArrange));

    public static int GetFrom(UIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (int)element.GetValue(FromProperty);
    }

    public static void SetFrom(UIElement element, int value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(FromProperty, value);
    }

    public static int GetTo(UIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (int)element.GetValue(ToProperty);
    }

    public static void SetTo(UIElement element, int value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(ToProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(Place(child, availableSize).Size);
        }

        return default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            child.Arrange(Place(child, finalSize));
        }

        return finalSize;
    }

    private static Rect Place(UIElement child, Size size)
    {
        int from = GetFrom(child), to = GetTo(child);
        return new Rect(size.Width * from / ScheduleDays.MinutesInDay, 0, size.Width * Math.Max(0, to - from) / ScheduleDays.MinutesInDay, size.Height);
    }
}

/// <summary>Centers its content, and hides it if it does not fit. Half of a time would be misleading.</summary>
public sealed class HideIfNarrow : Decorator
{
    public HideIfNarrow() => ClipToBounds = true;

    protected override Size MeasureOverride(Size constraint)
    {
        Child?.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return default;
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        if (Child is { } child)
        {
            Size size = child.DesiredSize;
            double left = (arrangeSize.Width - size.Width) / 2;
            // Outside the bounds the content is clipped away.
            child.Arrange(new Rect(new Point(left >= 0 ? left : arrangeSize.Width, (arrangeSize.Height - size.Height) / 2), size));
        }

        return arrangeSize;
    }
}
