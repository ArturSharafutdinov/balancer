using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Balancer.App.Controls;
using Balancer.App.Localization;
using Balancer.App.Rules;
using Balancer.App.Settings;
using Balancer.Core.Commands;
using Balancer.Core.Rules;

namespace Balancer.App.Tests;

public sealed class SettingsTests : IDisposable
{
    private static readonly Language s_russian = Language.All.Single(l => l.Code == "ru");
    // The settings were changed before, so this is not the first setup.
    private static readonly RuleSet s_rules = new() { DayStart = TimeSpan.FromHours(5) };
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
        Settings().SelectedLanguage = s_russian;

        Assert.Equal(s_russian, Localizer.Current.Language);
        Assert.Equal("ru", Preferences.Load(FilePath).Language);
    }

    [Fact]
    public void SelectedLanguage_IgnoresEmptyAndSameValue()
    {
        // A list without a selection passes null.
        SettingsViewModel settings = Settings();
        settings.SelectedLanguage = null!;
        settings.SelectedLanguage = Language.English;

        Assert.Equal(Language.English, settings.SelectedLanguage);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Window_SwitchesLanguageFromList() => Sta.Run(() =>
    {
        using FakeAgent agent = new();
        MainWindow window = new(new MainViewModel(FilePath, agent.Rules, agent.Messages, FakeAgent.NoDialogs));
        Sta.ShowHidden(window);
        window.SettingsTab.IsChecked = true;
        Sta.FinishLayout();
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
    public async Task Autostart_TurningOffWaitsAndTurningOnDoesNot()
    {
        using FakeAgent agent = new(s_rules);
        SettingsViewModel settings = new(FilePath, agent.Rules, FakeAgent.NoDialogs);
        agent.Rules.Load();

        settings.StartsWithWindows = false;
        Assert.Equal(("Start with Windows: off", "Starts 24 hours after saving"), (settings.Lines.Single().Title, settings.Lines.Single().Note));
        await settings.SaveAsync();
        Assert.Equal(("Starts tomorrow at 20:20", "Old settings apply until then"), (settings.Lines.Single().Title, settings.Lines.Single().Note));
        Assert.False(settings.StartsWithWindows);
        Assert.True(agent.Book.Current!.StartsWithWindows);

        settings.StartsWithWindows = true;
        Assert.Equal("Starts right after saving", settings.Lines.Single().Note);
        await settings.SaveAsync();
        Assert.Equal(("Saved", "New settings are in effect"), (settings.Lines.Single().Title, settings.Lines.Single().Note));
        Assert.Empty(agent.Book.Pending);
    }

    [Fact]
    public async Task DayStart_MovesByHoursAndWaits()
    {
        using FakeAgent agent = new(s_rules);
        SettingsViewModel settings = new(FilePath, agent.Rules, FakeAgent.NoDialogs);
        agent.Rules.Load();
        Assert.Equal("05:00", settings.DayStart.Text);

        settings.DayStart.Less.Execute(null);
        Assert.Equal("Day start: 05:00 → 04:00", settings.Lines.Single().Title);
        await settings.SaveAsync();

        Assert.Equal(TimeSpan.FromHours(4), agent.Book.Pending.Single().After.DayStart);
        for (int i = 0; i < 20; i++)
        {
            if (settings.DayStart.CanLess)
            {
                settings.DayStart.Less.Execute(null);
            }
        }

        Assert.Equal("00:00", settings.DayStart.Text);
    }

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

    private SettingsViewModel Settings() => new(FilePath, new AgentRules(FilePath, new AgentClient("unused", TimeSpan.FromSeconds(1)), TimeProvider.System), FakeAgent.NoDialogs);
}
