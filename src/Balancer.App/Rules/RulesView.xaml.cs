using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;

namespace Balancer.App.Rules;

/// <summary>The Rules page.</summary>
public partial class RulesView : UserControl
{
    public RulesView() => InitializeComponent();

    /// <summary>Lets a screen reader say why the program was not added.</summary>
    private void AnnounceNote(object sender, DataTransferEventArgs e)
    {
        if (ProgramNote.Text.Length > 0)
        {
            UIElementAutomationPeer.CreatePeerForElement(ProgramNote)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }
}
