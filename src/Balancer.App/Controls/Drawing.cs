using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;

namespace Balancer.App.Controls;

/// <summary>Lets screen readers find a control that draws itself. Its name says what it shows.</summary>
internal sealed class PicturePeer(FrameworkElement owner) : FrameworkElementAutomationPeer(owner)
{
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

    protected override string GetClassNameCore() => Owner.GetType().Name;
}

/// <summary>Helps controls that draw themselves to use the colours and the font of the theme.</summary>
internal static class Drawing
{
    public static Brush Brush(this FrameworkElement element, string key) => (Brush)element.FindResource(key);

    /// <summary>Creates a small text in one line.</summary>
    public static FormattedText Label(this FrameworkElement element, string value, Brush brush, bool isStrong = false) => new(
        value, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
        new Typeface((FontFamily)element.FindResource("TextFont"), FontStyles.Normal, isStrong ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
        12, brush, VisualTreeHelper.GetDpi(element).PixelsPerDip);

    /// <summary>Moves a label inside the element.</summary>
    public static double Fit(this FrameworkElement element, double left, FormattedText label) => Math.Clamp(left, 0, Math.Max(0, element.ActualWidth - label.Width));
}
