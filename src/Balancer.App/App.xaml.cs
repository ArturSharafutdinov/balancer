using System.Globalization;
using System.Windows;
using Balancer.App.Localization;
using Balancer.App.Popups;
using Balancer.App.Settings;

namespace Balancer.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        string preferencesPath = Preferences.DefaultPath;
        Localizer.Current.Language = Language.Choose(Preferences.Load(preferencesPath).Language, CultureInfo.InstalledUICulture);

        Window window = e.Args is ["--popup", string name, ..] ? SamplePopups.Create(name) : new MainWindow(new SettingsViewModel(preferencesPath));
        window.Show();
    }
}
