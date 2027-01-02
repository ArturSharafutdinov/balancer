using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Balancer.App.Controls;
using Balancer.App.Localization;
using Balancer.App.Schedule;
using Balancer.Core.Rules;

namespace Balancer.App.Tests;

public sealed partial class MainWindowTests : IDisposable
{
    private const int MouseMove = 0x0200, LeftButtonDown = 0x0201, LeftButtonUp = 0x0202;
    private static readonly RuleSet s_rules = new()
    {
        Schedule = [.. ScheduleDays.Week.Select(day => new ScheduleInterval(day, TimeSpan.FromHours(18.5), TimeSpan.FromHours(3)))],
        DailyLimit = TimeSpan.FromHours(3),
        Programs = [@"C:\Games\Minecraft\Minecraft.exe"],
    };

    public void Dispose() => Sta.Run(() =>
    {
        // A window that a failed test has left open would fail the tests after it.
        foreach (Window window in Application.Current.Windows.Cast<Window>().ToArray())
        {
            window.Close();
        }

        Localizer.Current.Language = Language.English;
    });

    [Theory]
    [InlineData("en", "Schedule", "Rules", "Settings", "Thu, today", "Blocked programs", "Day starts at")]
    [InlineData("ru", "Расписание", "Правила", "Настройки", "Чт, сегодня", "Заблокированные программы", "Начало дня")]
    public void Menu_OpensPagesInBothLanguages(string language, string schedule, string rules, string settings, string day, string programs, string dayStart) => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules);
        MainWindow window = Open(agent);
        // The open window follows the language.
        Localizer.Current.Language = Language.All.Single(l => l.Code == language);
        Sta.FinishLayout();

        Assert.Equal([schedule, rules, settings], Visuals.Find<RadioButton>(window).Where(tab => tab.Style == window.FindResource("NavButton")).Select(tab => tab.Content));
        AssertPage(window.SchedulePage, schedule, day);
        Assert.Equal(7, Visuals.Find<Button>(window.SchedulePage).Count(button => button.DataContext is ScheduleWindow));

        window.RulesTab.IsChecked = true;
        Sta.FinishLayout();
        AssertPage(window.RulesPage, rules, programs);
        Assert.Contains("Minecraft.exe", Visuals.Texts(window.RulesPage));
        Assert.Equal(Visibility.Collapsed, window.SchedulePage.Visibility);

        window.SettingsTab.IsChecked = true;
        Sta.FinishLayout();
        AssertPage(window.SettingsPage, settings, dayStart);
        window.Close();
    });

    [Fact]
    public async Task Buttons_SaveAndCancelChange()
    {
        using FakeAgent agent = new(s_rules);
        await Sta.RunAsync(async () =>
        {
            MainWindow window = Open(agent);
            window.RulesTab.IsChecked = true;
            Sta.FinishLayout();
            Assert.Equal(["Daily limit: less", "Daily limit: more"], Visuals.Find<RepeatButton>(window.RulesPage.DailyLimit).Select(AutomationProperties.GetName));

            window.RulesPage.DailyLimit.MoreButton.Command.Execute(null);
            Sta.FinishLayout();
            ChangeBar bar = Visuals.Find<ChangeBar>(window.RulesPage).Single();
            Assert.Equal(["Undo", "Save"], Visible(bar).Select(button => button.Content));
            await ClickAndWait(Visible(bar)[1], agent);

            Assert.Contains("Starts tomorrow at 20:20", Visuals.Texts(bar));
            Assert.Equal(["Cancel change"], Visible(bar).Select(button => button.Content));
            Assert.Single(agent.Book.Pending);
            await ClickAndWait(Visible(bar)[0], agent);

            Assert.Empty(Visible(bar));
            Assert.Empty(agent.Book.Pending);
            window.Close();
        });

        static Button[] Visible(ChangeBar bar) => [.. Visuals.Find<Button>(bar).Where(button => button.Visibility is Visibility.Visible)];
    }

    [Fact]
    public void RulesPage_ShowsTurnedOffLimitAndExtensions() => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules);
        MainWindow window = Open(agent);
        window.RulesTab.IsChecked = true;
        Sta.FinishLayout();
        Assert.True(window.RulesPage.DailyLimitSwitch.IsChecked);
        Assert.False(window.RulesPage.WeeklyLimitSwitch.IsChecked);
        Assert.Contains("No limit", Visuals.Texts(window.RulesPage.WeeklyLimit));
        Assert.False(window.RulesPage.WeeklyLimit.MoreButton.IsEnabled);

        window.RulesPage.WeeklyLimitSwitch.IsChecked = true;
        window.RulesPage.PerDay.IsChecked = true;
        Sta.FinishLayout();
        Assert.Contains("12 h", Visuals.Texts(window.RulesPage.WeeklyLimit));
        Assert.False(window.RulesPage.PerWeek.IsChecked);

        window.RulesPage.ExtensionCount.LessButton.Command.Execute(null);
        Sta.FinishLayout();
        Assert.Equal(Visibility.Collapsed, window.RulesPage.ExtensionDetails.Visibility);
        window.Close();
    });

    [Fact]
    public void SchedulePage_PlacesHoursAndTakesTypedTimes() => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules);
        MainWindow window = Open(agent);
        ScheduleView page = window.SchedulePage;
        ScheduleViewModel model = (ScheduleViewModel)page.DataContext;
        Button friday = Visuals.Find<Button>(page).Single(button => button.DataContext == model.Days[4].Windows[0]);
        DayPanel track = Visuals.Find<DayPanel>(page).ElementAt(4);

        Assert.Equal(track.ActualWidth * 3 / 24, friday.ActualWidth, 1.0);
        Assert.Equal(track.ActualWidth * 12.5 / 24, friday.TranslatePoint(default, track).X, 1.0);
        Assert.Equal(Visibility.Collapsed, page.Editor.Visibility);

        model.Select(model.Days[4].Windows[0]);
        Sta.FinishLayout();
        Assert.Equal(Visibility.Visible, page.Editor.Visibility);
        Assert.Equal("18:30", page.FromBox.Text);
        page.ToBox.Text = "22:30";
        page.ToBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(page.ToBox)!, 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
        Sta.FinishLayout();

        Assert.Equal(track.ActualWidth * 4 / 24, friday.ActualWidth, 1.0);
        Assert.Contains("+1 h on Friday", Visuals.Texts(page));

        friday.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(friday)!, 0, Key.Delete) { RoutedEvent = Keyboard.KeyDownEvent });
        Sta.FinishLayout();
        Assert.Empty(model.Days[4].Windows);
        Assert.Equal(Visibility.Collapsed, page.Editor.Visibility);
        window.Close();
    });

    [Fact]
    public void Mouse_DrawsMovesAndResizesHours() => Sta.Run(() =>
    {
        using FakeAgent agent = new(new RuleSet { Schedule = [new ScheduleInterval(DayOfWeek.Friday, TimeSpan.FromHours(18), TimeSpan.FromHours(3))] });
        MainWindow window = Open(agent);
        ScheduleDay[] days = [.. ((MainViewModel)window.DataContext).Schedule.Days];
        DayPanel[] tracks = [.. Visuals.Find<DayPanel>(window.SchedulePage)];
        ScheduleWindow friday = days[4].Windows[0];

        Drag(0, 20, 25);
        Assert.Equal("20:00 – 01:00", days[0].Windows.Single().Text);
        Drag(4, 20.9, 23);
        Assert.Equal("18:00 – 23:00", friday.Text);
        Drag(4, 20, 18);
        Assert.Equal("16:00 – 21:00", friday.Text);
        Drag(4, 16.1, 15);
        Assert.Equal("15:00 – 21:00", friday.Text);
        Assert.Contains("15:00", Visuals.Find<TextBox>(window.SchedulePage).Select(box => box.Text));
        window.Close();

        void Drag(int day, double from, double to)
        {
            Send(MouseMove, day, from, 0);
            Send(LeftButtonDown, day, from, 1);
            Send(MouseMove, day, (from + to) / 2, 1);
            Send(MouseMove, day, to, 1);
            Send(LeftButtonUp, day, to, 0);
        }

        // The messages go straight to the window, so the real mouse is neither used nor moved.
        void Send(int message, int day, double hour, int buttons)
        {
            nint handle = new WindowInteropHelper(window).Handle;
            Matrix toPixels = PresentationSource.FromVisual(window)!.CompositionTarget!.TransformToDevice;
            Point point = toPixels.Transform(tracks[day].TranslatePoint(new Point(tracks[day].ActualWidth * (hour - 6) / 24, 20), window));
            if (message == MouseMove && buttons == 0)
            {
                // WPF ignores mouse messages of a window that is not under the mouse, unless the window has captured it.
                SetCapture(handle);
            }

            SendMessage(handle, message, buttons, ((int)point.Y << 16) | ((int)point.X & 0xFFFF));
            Sta.FinishLayout();
        }
    });

    private static void AssertPage(FrameworkElement page, params string[] texts)
    {
        Assert.Equal(Visibility.Visible, page.Visibility);
        Assert.All(texts, text => Assert.Contains(text, Visuals.Texts(page)));
    }

    private static MainWindow Open(FakeAgent agent)
    {
        MainWindow window = new(new MainViewModel(Path.Combine(Path.GetDirectoryName(agent.DatabasePath)!, "app.json"), agent.Rules, () => null));
        Sta.ShowHidden(window);
        return window;
    }

    /// <summary>Clicks a button that sends a command, and waits until the window has read the result.</summary>
    private static async Task ClickAndWait(Button button, FakeAgent agent)
    {
        TaskCompletionSource read = new(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnRead(object? sender, EventArgs e) => read.TrySetResult();
        agent.Rules.Changed += OnRead;
        button.Command.Execute(button.CommandParameter);
        await read.Task.WaitAsync(TimeSpan.FromSeconds(60));
        agent.Rules.Changed -= OnRead;
        Sta.FinishLayout();
    }

    [LibraryImport("user32.dll")]
    private static partial nint SetCapture(nint window);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, int message, nint wParam, nint lParam);
}
