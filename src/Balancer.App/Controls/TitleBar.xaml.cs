using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Balancer.App.Localization;

namespace Balancer.App.Controls;

/// <summary>The title bar with the logo. In a window that cannot be resized it has only the close button.</summary>
public partial class TitleBar : UserControl
{
    public TitleBar()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    public double LogoHeight
    {
        get => Logo.Height;
        set => Logo.Height = value;
    }

    public Thickness LogoMargin
    {
        get => Logo.Margin;
        set => Logo.Margin = value;
    }

    private Window Owner => Window.GetWindow(this)!;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        if (Owner.ResizeMode is ResizeMode.NoResize)
        {
            MinimizeButton.Visibility = MaximizeButton.Visibility = Visibility.Collapsed;
            return;
        }

        Owner.StateChanged += (_, _) => UpdateMaximizeButton();
        UpdateMaximizeButton();
    }

    private void UpdateMaximizeButton()
    {
        bool isMaximized = Owner.WindowState is WindowState.Maximized;
        MaximizeButton.Tag = FindResource(isMaximized ? "RestoreGlyph" : "MaximizeGlyph");
        BindingOperations.SetBinding(MaximizeButton, AutomationProperties.NameProperty,
            new Binding(isMaximized ? "[App_Restore]" : "[App_Maximize]") { Source = Localizer.Current, Mode = BindingMode.OneWay });
    }

    private void OnClose(object sender, RoutedEventArgs e) => Owner.Close();

    private void OnMinimize(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(Owner);

    private void OnMaximize(object sender, RoutedEventArgs e)
    {
        if (Owner.WindowState is WindowState.Maximized)
        {
            SystemCommands.RestoreWindow(Owner);
        }
        else
        {
            SystemCommands.MaximizeWindow(Owner);
        }
    }
}
