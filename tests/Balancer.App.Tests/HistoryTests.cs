using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using Balancer.App.Controls;
using Balancer.App.Localization;
using Balancer.App.Overview;
using Balancer.App.Statistics;
using Balancer.Core.Rules;
using Balancer.Core.Sessions;

namespace Balancer.App.Tests;

/// <summary>Tests the pages that show what has been played. The sessions are the ones from the mockups.</summary>
public sealed class HistoryTests : IDisposable
{
    private static readonly RuleSet s_rules = new()
    {
        Schedule = [.. Enum.GetValues<DayOfWeek>().Select(day => new ScheduleInterval(day, TimeSpan.FromHours(18.5), TimeSpan.FromHours(3)))],
        DailyLimit = TimeSpan.FromHours(3),
        WeeklyLimit = TimeSpan.FromHours(12),
    };

    private static readonly Session[] s_sessions =
    [
        FakeAgent.Played("Hades II", FakeAgent.At(9, 14, 40), 85),
        FakeAgent.Played("Factorio", FakeAgent.At(10, 16, 20), 180, SessionEndReason.DailyLimit),
        FakeAgent.Played("Hades II", FakeAgent.At(11, 19), 150, SessionEndReason.Schedule),
        FakeAgent.Played("Factorio", FakeAgent.At(13, 18, 45), 70),
        FakeAgent.Played("Stardew Valley", FakeAgent.At(13, 20, 5), 40),
        FakeAgent.Played("Stardew Valley", FakeAgent.At(14, 18, 40), 35),
        // The agent saved it three minutes ago.
        FakeAgent.Played("Hades II", FakeAgent.At(14, 19, 25), 52, null),
    ];

    public void Dispose() => Sta.Run(() =>
    {
        foreach (Window window in Application.Current.Windows.Cast<Window>().ToArray())
        {
            window.Close();
        }

        Localizer.Current.Language = Language.English;
    });

    [Fact]
    public void Overview_ShowsRunningGame() => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules);
        agent.Record(s_sessions);

        OverviewViewModel page = Read(agent).Overview;

        Assert.Equal("1 h 10 min left today", page.Summary.Text);
        Assert.Equal(
            [new Figure("Played today", "1 h 30 min", "of 3 h", 0.5), new Figure("This week", "5 h 50 min", "of 12 h", 350.0 / 720), new Figure("Extensions", "1 left", "30 min each")],
            page.Summary.Figures);
        Assert.Equal("Now 20:20. Steam closes 21:30. Stardew Valley 18:40 – 19:15. Hades II 19:25 – 20:20", page.Timeline!.Text);
        Assert.Equal("Warning 21:20", page.Timeline.Warning!.Text);
        Assert.Equal(
            [
                new SessionRow("Hades II", "Today, 19:25", "55 min", "Playing", true, false),
                new SessionRow("Stardew Valley", "Today, 18:40", "35 min", "You", false, true),
                new SessionRow("Stardew Valley", "Wed, 20:05", "40 min", "You", false, true),
                new SessionRow("Factorio", "Wed, 18:45", "1 h 10 min", "You", false, true),
                new SessionRow("Hades II", "Mon, 19:00", "2 h 30 min", "Schedule", false, false),
                new SessionRow("Factorio", "Sun, 16:20", "3 h", "Daily limit", false, false),
                new SessionRow("Hades II", "Sat, 14:40", "1 h 25 min", "You", false, true),
            ],
            page.Sessions);
        Assert.False(page.NeedsSchedule);
    });

    [Theory]
    [InlineData(-150, "40 min until games unlock", "Now 17:50. Steam unlocks 18:30. Steam closes 21:30")]
    [InlineData(100, "20 h 30 min until games unlock", "Now 22:00")]
    public void Overview_CountsDownWhileBlocked(int minutes, string summary, string timeline) => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules);
        agent.Wait(TimeSpan.FromMinutes(minutes));

        OverviewViewModel page = Read(agent).Overview;

        Assert.Equal(summary, page.Summary.Text);
        Assert.Equal(timeline, page.Timeline!.Text);
        Assert.Null(page.Timeline.Warning);
        Assert.True(page.IsNew);
    });

    [Fact]
    public void Overview_CountsLongWaitInDays() => Sta.Run(() =>
    {
        using FakeAgent agent = new(new RuleSet { Schedule = [new ScheduleInterval(DayOfWeek.Sunday, TimeSpan.FromHours(12), TimeSpan.FromHours(3))] });

        Assert.Equal("2 d 15 h until games unlock", Read(agent).Overview.Summary.Text);
    });

    [Fact]
    public void Overview_RoundsTimeLeftUp() => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules);
        agent.Wait(TimeSpan.FromSeconds(30));

        Assert.Equal("1 h 10 min left today", Read(agent).Overview.Summary.Text);
    });

    [Fact]
    public void Overview_ShowsExtension() => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules with { WeeklyLimit = null });
        agent.Record(FakeAgent.Played("Hades II", FakeAgent.At(14, 19), 155, null));
        agent.Record(new Extension(FakeAgent.At(14, 21, 25), FakeAgent.At(14, 22)));
        agent.Wait(TimeSpan.FromMinutes(75));

        OverviewViewModel page = Read(agent).Overview;

        Assert.Equal("25 min left today", page.Summary.Text);
        Assert.Equal(new Figure("This week", "2 h 35 min", "no limit"), page.Summary.Figures[1]);
        Assert.Equal("0 left", page.Summary.Figures[2].Value);
        Assert.Equal("Steam closes 22:00", Assert.Single(page.Timeline!.Events).Text);
    });

    [Theory]
    [InlineData(false, "No schedule yet", "Games aren't blocked, only play time is recorded")]
    [InlineData(true, "Games are always blocked", "Schedule is empty")]
    public void Overview_OffersToSetSchedule(bool isEmpty, string caption, string note) => Sta.Run(() =>
    {
        using FakeAgent agent = new(isEmpty ? new RuleSet { Schedule = [] } : null);
        MainWindow window = Open(agent);

        Assert.Equal([caption, note, "Recent sessions", "No sessions yet. Start a Steam game to see it here."], VisibleTexts(window.OverviewPage).Where(text => text != "Set schedule"));
        Visuals.Click(window.OverviewPage.SetScheduleButton);
        Sta.FinishLayout();

        Assert.Equal(Visibility.Visible, window.SchedulePage.Visibility);
        Assert.Equal(Visibility.Collapsed, window.OverviewPage.Visibility);
    });

    [Fact]
    public void Overview_ShowsOlderAndUnknownSessions() => Sta.Run(() =>
    {
        using FakeAgent agent = new(new RuleSet { Extensions = new ExtensionRules(0, ExtensionPeriod.Week, TimeSpan.FromMinutes(30)), DailyLimit = TimeSpan.FromHours(3) });
        // The agent stopped together with the computer, so the last session has no end.
        agent.Record(FakeAgent.Played("Factorio", FakeAgent.At(3, 12), 60, SessionEndReason.WeeklyLimit), FakeAgent.Played("Factorio", FakeAgent.At(14, 12), 60, null));

        OverviewViewModel page = Read(agent).Overview;

        Assert.Equal(["Unknown", "Weekly limit"], page.Sessions.Select(session => session.EndedBy));
        Assert.Equal("3 Jan, 12:00", page.Sessions[1].Started);
        Assert.Equal(new Figure("Extensions", "None", ""), page.Summary.Figures[2]);
        Assert.Equal("Now 20:20. Factorio 12:00 – 13:00", page.Timeline!.Text);
    });

    [Fact]
    public void Statistics_ShowWeekAndMonth() => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules);
        agent.Record(s_sessions);
        StatisticsViewModel page = Read(agent).Statistics;

        Assert.Equal("5 h 50 min played this week", page.Summary.Text);
        Assert.Equal(
            [new Figure("Sessions", "5", "Previous: 2"), new Figure("Average session", "1 h 10 min", "Previous: 2 h 12 min"), new Figure("Ended by you", "3 of 4", "Previous: 1 of 2", 0.75)],
            page.Summary.Figures);
        Assert.Equal("Full bar: 3 h daily limit", page.Scale);
        Assert.Equal(["2 h 30 min", "0", "1 h 50 min", "1 h 30 min", "", "", ""], page.Chart!.Days.Select(day => day.Value));
        Assert.Equal("Mon, 11 Jan: 2 h 30 min. Tue, 12 Jan: Not played. Wed, 13 Jan: 1 h 50 min. Thu, 14 Jan: 1 h 30 min", page.Chart.Text);
        Assert.Equal(new GameRow("Hades II", "3 h 25 min", "2", "1 h 42 min", "0 of 1"), page.Games[0]);

        page.IsLastMonth = true;

        Assert.False(page.IsThisWeek);
        Assert.Equal("10 h 15 min played last month", page.Summary.Text);
        Assert.Equal(new Figure("Ended by you", "4 of 6", "Previous: –", 4.0 / 6), page.Summary.Figures[2]);
        Assert.Equal(["21 Dec", "28 Dec", "4 Jan", "11 Jan", "Today"], page.Chart!.Days.Select(day => day.Name).Where(name => name.Length > 0));
        Assert.Equal(1, page.Chart.Days[25].Share);
    });

    [Theory]
    [InlineData(null, 0, "Full bar: 1 h")]
    [InlineData(null, 250, "Full bar: 5 h")]
    [InlineData(3, 250, "Full bar: 5 h")]
    public void Statistics_FullBarFitsLongestDay(int? limit, int minutes, string scale) => Sta.Run(() =>
    {
        using FakeAgent agent = new(new RuleSet { DailyLimit = limit is { } hours ? TimeSpan.FromHours(hours) : null });
        if (minutes > 0)
        {
            agent.Record(FakeAgent.Played("Factorio", FakeAgent.At(13, 12), minutes));
        }

        StatisticsViewModel page = Read(agent).Statistics;

        Assert.Equal(scale, page.Scale);
        Assert.Equal(minutes == 0, page.IsEmpty);
    });

    [Fact]
    public void Chart_ShowsDayUnderMouse() => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules);
        agent.Record(s_sessions);
        MainWindow window = Open(agent);
        window.StatisticsTab.IsChecked = true;
        Sta.FinishLayout();
        DayChart chart = window.StatisticsPage.Chart;
        chart.PointAt(chart.ActualWidth * 0.1);
        Assert.Null(chart.Pointed);

        window.StatisticsPage.LastMonth.IsChecked = true;
        Sta.FinishLayout();
        chart.PointAt(chart.ActualWidth * 25.5 / 30);
        Sta.FinishLayout();

        Assert.Equal(("Sun, 10 Jan", "3 h"), (chart.Pointed!.Date, chart.Pointed.Time));
        chart.PointAt(null);
        Assert.Null(chart.Pointed);
        Assert.Equal(["Hades II", "Factorio", "Stardew Valley"], Visuals.Find<TableRow>(window.StatisticsPage.GameList).Select(row => ((TextBlock)row.Children[0]).Text));
    });

    [Fact]
    public void Lists_KeepLinesThatHaveNotChanged() => Sta.Run(() =>
    {
        ItemsControl list = new();
        List<NotifyCollectionChangedAction> changes = [];
        StableItems.SetSource(list, "abcd".ToArray());
        ((INotifyCollectionChanged)list.ItemsSource).CollectionChanged += (_, e) => changes.Add(e.Action);

        StableItems.SetSource(list, "NaBc".ToArray());

        Assert.Equal("NaBc", string.Concat(list.ItemsSource.Cast<char>()));
        // N and B have been added, b and d have been removed.
        Assert.Equal(
            [NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Remove, NotifyCollectionChangedAction.Remove], changes);
        StableItems.SetSource(list, null);
        Assert.Empty(list.ItemsSource);
    });

    [Fact]
    public void Pictures_HaveDescriptionsForScreenReaders() => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules);
        agent.Record(s_sessions);
        MainWindow window = Open(agent);
        AutomationPeer timeline = UIElementAutomationPeer.CreatePeerForElement(window.OverviewPage.Timeline);

        Assert.Equal(AutomationControlType.Image, timeline.GetAutomationControlType());
        Assert.Equal("Now 20:20. Steam closes 21:30. Stardew Valley 18:40 – 19:15. Hades II 19:25 – 20:20", timeline.GetName());

        window.StatisticsTab.IsChecked = true;
        Sta.FinishLayout();

        Assert.StartsWith("Mon, 11 Jan: 2 h 30 min. ", UIElementAutomationPeer.CreatePeerForElement(window.StatisticsPage.Chart).GetName(), StringComparison.Ordinal);
    });

    [Fact]
    public void Timeline_FindsSessionUnderMouse() => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules);
        agent.Record(s_sessions);
        DayTimeline timeline = Open(agent).OverviewPage.Timeline;

        // The timeline shows 18:00 to 22:00.
        Assert.Equal("Stardew Valley", timeline.SessionAt(new Point(timeline.ActualWidth * 1 / 4, 40))?.Name);
        Assert.Null(timeline.SessionAt(new Point(timeline.ActualWidth * 1 / 4, 90)));
        Assert.Null(timeline.SessionAt(new Point(timeline.ActualWidth * 0.9, 40)));
    });

    [Fact]
    public void Pages_TellThatHistoryIsNotRead() => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules);
        MainWindow window = Open(agent);
        File.WriteAllText(agent.DatabasePath, "This is not a database, and it is long enough to have a header of one hundred bytes, which SQLite reads first.");

        ((MainViewModel)window.DataContext).UpdateHistory();
        Sta.FinishLayout();

        Assert.Equal(["Couldn't read play time", "Next try in a minute", "Recent sessions"], VisibleTexts(window.OverviewPage));
        window.StatisticsTab.IsChecked = true;
        Sta.FinishLayout();
        Assert.Equal(["Couldn't read play time", "Next try in a minute"], VisibleTexts(window.StatisticsPage));
    });

    [Fact]
    public void NextUpdate_IsRightAfterMinute() => Sta.Run(() =>
    {
        using FakeAgent agent = new(s_rules);
        agent.Wait(TimeSpan.FromSeconds(45));

        Assert.Equal(TimeSpan.FromSeconds(15.1), Read(agent).UntilNextMinute());
    });

    private static MainViewModel Read(FakeAgent agent) => new(Path.Combine(Path.GetDirectoryName(agent.DatabasePath)!, "app.json"), agent.Rules, agent.Messages, FakeAgent.NoDialogs);

    private static MainWindow Open(FakeAgent agent)
    {
        MainWindow window = new(Read(agent), _ => UnsavedChoice.Discard);
        Sta.ShowHidden(window);
        return window;
    }

    private static IEnumerable<string> VisibleTexts(DependencyObject page) => Visuals.Find<TextBlock>(page).Where(text => text.IsVisible && text.Text.Length > 0).Select(text => text.Text);
}
