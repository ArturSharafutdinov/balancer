using System.Windows;
using Balancer.App.Controls;
using Balancer.App.Localization;
using Balancer.App.Settings;

namespace Balancer.App;

public partial class MainWindow : Window
{
    public MainWindow(SettingsViewModel settings)
    {
        DataContext = settings;
        InitializeComponent();
        WindowLook.Apply(this);
        // A maximized window extends past the screen by the width of its frame.
        StateChanged += (_, _) => Root.Margin = WindowState is WindowState.Maximized ? SystemParameters.WindowResizeBorderThickness : default;
        Localizer.Current.PropertyChanged += (_, _) => UpdateVersion();
        UpdateVersion();
    }

    private void UpdateVersion() => VersionText.Text = Localizer.Current.Format("Settings_Version", SettingsViewModel.Version);
}
