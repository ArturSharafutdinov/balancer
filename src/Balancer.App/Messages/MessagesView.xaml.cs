using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace Balancer.App.Messages;

/// <summary>The Messages page.</summary>
public partial class MessagesView : UserControl
{
    public MessagesView() => InitializeComponent();

    /// <summary>A new message appears together with its line.</summary>
    private void OnEditorLoaded(object sender, RoutedEventArgs e) => FocusReason((StackPanel)sender);

    /// <summary>Moves the keyboard into a message that opens, and back to its line when it closes.</summary>
    private void OnEditorVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        StackPanel editor = (StackPanel)sender;
        if ((bool)e.NewValue)
        {
            FocusReason(editor);
        }
        else if (IsVisible && editor.DataContext is MessageItem { IsEditing: false })
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                // If another message has been opened, the keyboard is already there.
                if (Keyboard.FocusedElement is not UIElement { IsVisible: true } or Window)
                {
                    ((Button)editor.FindName("OpenButton")).Focus();
                }
            });
        }
    }

    private void FocusReason(StackPanel editor)
    {
        if (editor.DataContext is not MessageItem { NeedsFocus: true } item)
        {
            return;
        }

        item.NeedsFocus = false;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            TextBox reason = (TextBox)editor.FindName("ReasonBox");
            reason.Focus();
            reason.CaretIndex = reason.Text.Length;
            editor.BringIntoView();
        });
    }

    /// <summary>Another set is shown, or something is added at the top.</summary>
    private void ScrollToTop(object sender, RoutedEventArgs e) => (List?.Template.FindName("Scroll", List) as ScrollViewer)?.ScrollToTop();

    /// <summary>Lets a screen reader say what has happened.</summary>
    private void AnnounceNote(object sender, DataTransferEventArgs e) =>
        UIElementAutomationPeer.CreatePeerForElement(Note)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
}
