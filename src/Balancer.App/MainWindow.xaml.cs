using System.ComponentModel;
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
        Localizer.Current.PropertyChanged += UpdateVersion;
        Closed += (_, _) => Localizer.Current.PropertyChanged -= UpdateVersion;
        UpdateVersion(null, null);
    }

    private void UpdateVersion(object? sender, PropertyChangedEventArgs? e) => VersionText.Text = Localizer.Current.Format("Settings_Version", SettingsViewModel.Version);
}
