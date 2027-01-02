using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using Balancer.App.Localization;
using Microsoft.Win32;

namespace Balancer.App.Rules;

/// <summary>The Rules page.</summary>
public partial class RulesView : UserControl
{
    public RulesView() => InitializeComponent();

    /// <summary>Asks for a program to block. Returns null if the user closes the dialog.</summary>
    public static string? PickProgram()
    {
        OpenFileDialog dialog = new() { Title = Localizer.Current["Rules_AddProgram"], Filter = Localizer.Current["Rules_ProgramFilter"] + "|*.exe" };
        return dialog.ShowDialog() is true ? dialog.FileName : null;
    }

    /// <summary>Lets a screen reader say why the program was not added.</summary>
    private void AnnounceNote(object sender, DataTransferEventArgs e)
    {
        if (ProgramNote.Text.Length > 0)
        {
            UIElementAutomationPeer.CreatePeerForElement(ProgramNote)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }
}
