using System.Collections;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;

namespace Balancer.App.Controls;

/// <summary>
/// Gives a list its items and keeps the elements of those that have not changed. If a whole list is replaced,
/// WPF takes new items for the old ones they are equal to, and screen readers lose these lines.
/// </summary>
public static class StableItems
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.RegisterAttached(
        "Source", typeof(IEnumerable), typeof(StableItems), new PropertyMetadata(null, OnSourceChanged));

    public static IEnumerable? GetSource(ItemsControl list)
    {
        ArgumentNullException.ThrowIfNull(list);
        return (IEnumerable?)list.GetValue(SourceProperty);
    }

    public static void SetSource(ItemsControl list, IEnumerable? value)
    {
        ArgumentNullException.ThrowIfNull(list);
        list.SetValue(SourceProperty, value);
    }

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ItemsControl list = (ItemsControl)d;
        if (list.ItemsSource is not ObservableCollection<object> shown)
        {
            list.ItemsSource = shown = [];
        }

        int count = 0;
        foreach (object item in (IEnumerable?)e.NewValue ?? Array.Empty<object>())
        {
            int old = count;
            while (old < shown.Count && !shown[old].Equals(item))
            {
                old++;
            }

            if (old == shown.Count)
            {
                shown.Insert(count, item);
            }
            else
            {
                for (; old > count; old--)
                {
                    shown.RemoveAt(count);
                }
            }

            count++;
        }

        while (shown.Count > count)
        {
            shown.RemoveAt(count);
        }
    }
}
