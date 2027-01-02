using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;

namespace Balancer.App.Settings;

/// <summary>The Settings page.</summary>
public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private void AnnounceNote(object sender, DataTransferEventArgs e) =>
        UIElementAutomationPeer.CreatePeerForElement((UIElement)sender)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
}
