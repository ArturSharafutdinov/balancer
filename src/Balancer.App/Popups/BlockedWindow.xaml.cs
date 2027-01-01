using System.Windows;
using Balancer.App.Controls;

namespace Balancer.App.Popups;

/// <summary>Explains why Steam was closed, suggests something else to do and shows when it unlocks.</summary>
public partial class BlockedWindow : Window
{
    public BlockedWindow(BlockedViewModel model)
    {
        DataContext = model;
        InitializeComponent();
        WindowLook.Apply(this);
        // WPF measures a window with a custom title bar before the frame is removed, which leaves an empty strip.
        SourceInitialized += (_, _) => InvalidateMeasure();
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
