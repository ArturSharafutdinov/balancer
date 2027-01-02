using System.Windows;
using Balancer.App.Controls;
using Balancer.App.Localization;

namespace Balancer.App;

/// <summary>What to do with unsaved changes when the main window closes.</summary>
public enum UnsavedChoice
{
    Stay,
    Save,
    Discard,
}

/// <summary>Asks about unsaved changes before the main window closes. Closing the question leaves everything as it was.</summary>
public partial class UnsavedWindow : Window
{
    /// <param name="pages">The names of the pages with unsaved changes.</param>
    public UnsavedWindow(IEnumerable<string> pages)
    {
        InitializeComponent();
        Pages.Text = Localizer.Current.Format("Unsaved_Pages", string.Join(", ", pages));
        WindowLook.Apply(this);
        // WPF measures a window with a custom title bar before the frame is removed, which leaves an empty strip.
        SourceInitialized += (_, _) => InvalidateMeasure();
    }

    public UnsavedChoice Choice { get; private set; }

    public static UnsavedChoice Ask(Window owner, IEnumerable<string> pages)
    {
        UnsavedWindow window = new(pages) { Owner = owner };
        window.ShowDialog();
        return window.Choice;
    }

    private void OnSave(object sender, RoutedEventArgs e) => CloseWith(UnsavedChoice.Save);

    private void OnDiscard(object sender, RoutedEventArgs e) => CloseWith(UnsavedChoice.Discard);

    private void CloseWith(UnsavedChoice choice)
    {
        Choice = choice;
        Close();
    }
}
