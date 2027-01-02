using System.Globalization;
using System.Windows;
using Balancer.App.Localization;
using Balancer.App.Messages;
using Balancer.App.Overview;
using Balancer.App.Popups;
using Balancer.App.Rules;
using Balancer.App.Settings;
using Balancer.Core.Commands;
using Balancer.Data;

namespace Balancer.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        string preferencesPath = Preferences.DefaultPath;
        Localizer.Current.Language = Language.Choose(Preferences.Load(preferencesPath).Language, CultureInfo.InstalledUICulture);

        if (e.Args is ["--prepare"])
        {
            Prepare(CreateMainWindow(preferencesPath, null));
            return;
        }

        Window? window = e.Args switch
        {
            [] => CreateMainWindow(preferencesPath, new SteamAutostart()),
            // The agent opens these two.
            ["--popup", "warning"] => await AgentPopups.CreateWarningAsync(AgentClient.Default, TimeProvider.System),
            ["--popup", "closed", "--reason", string reason] when Enum.TryParse(reason, out BlockReason value) => AgentPopups.CreateClosed(value, null),
            ["--popup", "closed", "--reason", string reason, "--program", string program] when Enum.TryParse(reason, out BlockReason value) => AgentPopups.CreateClosed(value, program),
            ["--sample", string name] => SamplePopups.Create(name),
            _ => null,
        };
        if (window is null)
        {
            Shutdown(2);
            return;
        }

        window.Show();
    }

    private static MainWindow CreateMainWindow(string preferencesPath, SteamAutostart? steam) => new(new MainViewModel(
        preferencesPath,
        new AgentRules(DataFolder.Database, AgentClient.Default, TimeProvider.System),
        new MessageLibrary(DataFolder.Database, AgentClient.Default),
        FileDialogs.Windows,
        steam));

    /// <summary>
    /// Opens the window outside the screen and closes it. The installer does this because the first start after
    /// an installation takes several seconds: Windows checks every new file when it is loaded.
    /// </summary>
    private static void Prepare(MainWindow window)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = window.Top = -32000;
        window.ShowInTaskbar = false;
        window.ShowActivated = false;
        window.ContentRendered += (_, _) => window.Close();
        window.Show();
    }
}
