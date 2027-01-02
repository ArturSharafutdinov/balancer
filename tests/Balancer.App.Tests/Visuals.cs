using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Balancer.App.Tests;

/// <summary>Looks into a window the way a person does: by its texts and buttons.</summary>
internal static class Visuals
{
    public static IEnumerable<T> Find<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is T found)
            {
                yield return found;
            }

            foreach (T nested in Find<T>(child))
            {
                yield return nested;
            }
        }
    }

    public static IEnumerable<string> Texts(DependencyObject parent) => Find<TextBlock>(parent).Select(t => t.Text);

    public static void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
}
