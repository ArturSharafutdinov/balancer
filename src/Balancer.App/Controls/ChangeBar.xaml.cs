using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Balancer.App.Controls;

/// <summary>Shows at the bottom of a page what changes and when, with the buttons to save, undo or cancel it.</summary>
public partial class ChangeBar : ItemsControl
{
    public ChangeBar() => InitializeComponent();

    /// <summary>Lets a screen reader say the new line.</summary>
    private void Announce(object sender, RoutedEventArgs e) =>
        UIElementAutomationPeer.CreatePeerForElement((UIElement)sender)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
}
