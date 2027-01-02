using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Balancer.Core.Rules;

namespace Balancer.App.Schedule;

/// <summary>The Schedule page. It turns the mouse into times, and the view model decides what happens to the schedule.</summary>
public partial class ScheduleView : UserControl
{
    /// <summary>How close to an edge the mouse has to be to move only this edge.</summary>
    private const double EdgeWidth = 12;

    public ScheduleView() => InitializeComponent();

    private ScheduleViewModel Model => (ScheduleViewModel)DataContext;

    private static double MinuteAt(FrameworkElement track, MouseEventArgs e) => e.GetPosition(track).X / track.ActualWidth * ScheduleDays.MinutesInDay;

    private void OnPressed(object sender, MouseButtonEventArgs e)
    {
        FrameworkElement track = (FrameworkElement)sender;
        ScheduleDay day = (ScheduleDay)track.DataContext;
        double minute = MinuteAt(track, e), edge = EdgeWidth / track.ActualWidth * ScheduleDays.MinutesInDay;
        // Typed times are applied before anything else changes.
        Focus();
        if (day.Windows.FirstOrDefault(window => minute >= window.From && minute <= window.To) is { } pressed)
        {
            Model.BeginDrag(pressed, minute - pressed.From < edge ? DragPart.Start : pressed.To - minute < edge ? DragPart.End : DragPart.Whole, minute);
            FocusSelected();
        }
        else
        {
            Model.BeginDrag(day, minute);
        }

        track.CaptureMouse();
        // Otherwise the button under the mouse would take it over.
        e.Handled = true;
    }

    private void OnMoved(object sender, MouseEventArgs e)
    {
        if (((FrameworkElement)sender).IsMouseCaptured)
        {
            Model.DragTo(MinuteAt((FrameworkElement)sender, e));
        }
    }

    private void OnReleased(object sender, MouseButtonEventArgs e)
    {
        if (((FrameworkElement)sender).IsMouseCaptured)
        {
            ((FrameworkElement)sender).ReleaseMouseCapture();
            FocusSelected();
        }
    }

    private void OnCaptureLost(object sender, MouseEventArgs e) => Model.EndDrag();

    private void OnWindowFocused(object sender, KeyboardFocusChangedEventArgs e) => Model.Select((ScheduleWindow)((FrameworkElement)sender).DataContext);

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Delete)
        {
            Model.RemoveSelected();
            Focus();
            e.Handled = true;
        }
    }

    private void OnEditorLeft(object sender, KeyboardFocusChangedEventArgs e)
    {
        // Both times are applied together: while only one is typed, they may not fit each other.
        if (e.NewFocus != FromBox && e.NewFocus != ToBox)
        {
            Model.CommitTimes();
        }
    }

    private void OnEditorKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter && e.OriginalSource is TextBox)
        {
            Model.CommitTimes();
            e.Handled = true;
        }
    }

    /// <summary>A click beside the boxes finishes typing.</summary>
    private void OnBackgroundPressed(object sender, MouseButtonEventArgs e) => Focus();

    /// <summary>Lets the Delete key work on the period the mouse has just touched.</summary>
    private void FocusSelected()
    {
        if (Model.Selected is not { } window)
        {
            return;
        }

        // The button of a new period appears with the next layout.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (Model.Selected == window && Week.ItemContainerGenerator.ContainerFromItem(window.Day) is { } row)
            {
                FindButton(row, window)?.Focus();
            }
        });
    }

    private static Button? FindButton(DependencyObject parent, ScheduleWindow window)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if ((child is Button button && button.DataContext == window ? button : FindButton(child, window)) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
