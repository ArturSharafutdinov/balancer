using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Balancer.App.Controls;

/// <summary>Places its children in columns. Rows with the same <see cref="Widths"/> form a table.</summary>
public sealed class TableRow : Panel
{
    public static readonly DependencyProperty WidthsProperty = DependencyProperty.Register(
        nameof(Widths), typeof(DoubleCollection), typeof(TableRow), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>The widths of the columns relative to each other.</summary>
    public DoubleCollection? Widths
    {
        get => (DoubleCollection?)GetValue(WidthsProperty);
        set => SetValue(WidthsProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double height = 0;
        ForEachCell(availableSize.Width, (cell, _, width) =>
        {
            cell.Measure(new Size(width, availableSize.Height));
            height = Math.Max(height, cell.DesiredSize.Height);
        });
        return new Size(0, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        ForEachCell(finalSize.Width, (cell, left, width) => cell.Arrange(new Rect(left, 0, width, finalSize.Height)));
        return finalSize;
    }

    private void ForEachCell(double total, Action<UIElement, double, double> action)
    {
        double sum = Widths?.Sum() ?? 0, left = 0;
        for (int i = 0; i < Math.Min(InternalChildren.Count, Widths?.Count ?? 0); i++)
        {
            double width = total * Widths![i] / sum;
            action(InternalChildren[i], left, width);
            left += width;
        }
    }
}
