using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Balancer.App.Controls;
using Balancer.App.Localization;
using Balancer.App.Settings;

namespace Balancer.App.Tests;

public sealed class SettingsTests : IDisposable
{
    private static readonly Language s_russian = Language.All.Single(l => l.Code == "ru");
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "balancer-tests-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_folder, "app.json");

    public void Dispose()
    {
        Localizer.Current.Language = Language.English;
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void SelectedLanguage_AppliesAndIsSavedAtOnce()
    {
        new SettingsViewModel(FilePath).SelectedLanguage = s_russian;

        Assert.Equal(s_russian, Localizer.Current.Language);
        Assert.Equal("ru", Preferences.Load(FilePath).Language);
    }

    [Fact]
    public void SelectedLanguage_IgnoresEmptyAndSameValue()
    {
        // A list without a selection passes null.
        SettingsViewModel settings = new(FilePath) { SelectedLanguage = null! };
        settings.SelectedLanguage = Language.English;

        Assert.Equal(Language.English, settings.SelectedLanguage);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Window_SwitchesLanguageFromList() => Sta.Run(() =>
    {
        MainWindow window = new(new SettingsViewModel(FilePath));
        Sta.ShowHidden(window);
        Assert.Contains($"Version {SettingsViewModel.Version}, open source, MIT license", Visuals.Texts(window));

        Visuals.Find<ComboBox>(window).Single().SelectedItem = s_russian;
        Sta.FinishLayout();

        Assert.Contains($"Версия {SettingsViewModel.Version}, открытый код, лицензия MIT", Visuals.Texts(window));
        Assert.Contains("Настройки", Visuals.Texts(window));

        TitleBar titleBar = Visuals.Find<TitleBar>(window).Single();
        Assert.Equal(Visibility.Visible, titleBar.MaximizeButton.Visibility);
        bool isClosed = false;
        window.Closed += (_, _) => isClosed = true;
        Visuals.Click(titleBar.CloseButton);
        Assert.True(isClosed);
    });

    [Fact]
    public void Program_PreparesFirstStartAndExits()
    {
        // The installer runs the same command and waits for it.
        ProcessStartInfo start = new(Path.Combine(AppContext.BaseDirectory, "Balancer.exe"), "--prepare");
        start.Environment["BALANCER_DATA_DIR"] = _folder;
        using Process process = Process.Start(start)!;
        try
        {
            Assert.True(process.WaitForExit(TimeSpan.FromSeconds(30)), "The program did not exit.");
            Assert.Equal(0, process.ExitCode);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill();
            }
        }
    }
}
