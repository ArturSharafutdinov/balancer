using Balancer.App.Localization;
using Balancer.App.Schedule;
using Balancer.Core.Rules;

namespace Balancer.App.Tests;

public sealed class ScheduleTests : IDisposable
{
    private static readonly RuleSet s_rules = new()
    {
        Schedule = [.. ScheduleDays.Week.Select(day => new ScheduleInterval(day, TimeSpan.FromHours(18.5), TimeSpan.FromHours(3)))],
        DailyLimit = TimeSpan.FromHours(3),
    };

    public void Dispose() => Localizer.Current.Language = Language.English;

    [Fact]
    public void Week_ShowsIntervalsAndToday()
    {
        using FakeAgent agent = new(s_rules);
        ScheduleViewModel page = Open(agent);

        Assert.Equal(["Mon", "Tue", "Wed", "Thu, today", "Fri", "Sat", "Sun"], page.Days.Select(day => day.Name));
        Assert.All(page.Days, day => Assert.Equal("18:30 – 21:30", day.Windows.Single().Text));
        Assert.Equal("Friday, 18:30 to 21:30", page.Days[4].Windows[0].AccessibleName);
        Assert.Equal("Games run only during these hours. Drag to add or resize.", page.Note);

        // After midnight the evening of the previous day still goes on.
        agent.Wait(TimeSpan.FromHours(5));
        agent.Rules.Load();
        Assert.True(page.Days[3].IsToday);

        Localizer.Current.Language = Language.All.Single(l => l.Code == "ru");
        page.Refresh();
        Assert.Equal(["Пн", "Вт", "Ср", "Чт, сегодня", "Пт", "Сб", "Вс"], page.Days.Select(day => day.Name));
    }

    [Theory]
    [InlineData("en", "+1 h on Friday", "Starts 24 hours after saving", "Starts tomorrow at 20:20", "Old schedule applies until then")]
    [InlineData("ru", "Пятница: +1 ч", "Применится через 24 часа", "Применится завтра в 20:20", "До этого действует старое расписание")]
    public async Task LongerEvening_WaitsAndCanBeCancelled(string language, string change, string delay, string starts, string old)
    {
        Localizer.Current.Language = Language.All.Single(l => l.Code == language);
        using FakeAgent agent = new(s_rules);
        ScheduleViewModel page = Open(agent);

        Drag(page, page.Days[4].Windows[0], DragPart.End, 21.5, 22.5);
        Assert.Equal((change, delay), (page.Lines.Single().Title, page.Lines.Single().Note));
        Assert.Equal(("18:30", "22:30"), (page.FromText, page.ToText));
        await page.SaveAsync();

        Assert.Equal((starts, old), (page.Lines.Single().Title, page.Lines.Single().Note));
        Assert.Equal("18:30 – 22:30", page.Days[4].Windows[0].Text);
        Assert.False(page.HasSelected);
        Assert.True(RulesComparison.AreSame(s_rules, agent.Book.Current!));

        await page.CancelAsync(page.Lines.Single().Change!.Value);
        Assert.Empty(page.Lines);
        Assert.Equal("18:30 – 21:30", page.Days[4].Windows[0].Text);
    }

    [Fact]
    public async Task ShorterEvening_AppliesAtOnce()
    {
        using FakeAgent agent = new(s_rules);
        ScheduleViewModel page = Open(agent);

        Drag(page, page.Days[0].Windows[0], DragPart.Start, 18.5, 19);
        Drag(page, page.Days[1].Windows[0], DragPart.Start, 18.5, 19);
        Assert.Equal(("−1 h on 2 days", "Starts right after saving"), (page.Lines.Single().Title, page.Lines.Single().Note));
        await page.SaveAsync();

        Assert.Equal(("Saved", "New schedule is in effect"), (page.Lines.Single().Title, page.Lines.Single().Note));
        Assert.Equal([new DayWindow(13 * 60, 15 * 60 + 30)], ScheduleDays.Windows(agent.Book.Current!.Schedule!, DayOfWeek.Monday));
        Assert.Equal(TimeSpan.FromHours(3), agent.Book.Current.DailyLimit);
    }

    [Fact]
    public async Task FirstSchedule_IsDrawnAcrossMidnightAndAppliesAtOnce()
    {
        using FakeAgent agent = new();
        ScheduleViewModel page = Open(agent);
        Assert.Equal("Without schedule, games run at any time. Drag to add hours.", page.Note);

        Draw(page, page.Days[6], 22.05, 25);
        Assert.Equal("22:00 – 01:00", page.Selected!.Text);
        Assert.Equal(("New schedule: 3 h per week", "Starts right after saving"), (page.Lines.Single().Title, page.Lines.Single().Note));

        // Removing it again means no schedule, not an empty one that would block everything.
        page.RemoveSelected();
        Assert.Empty(page.Lines);

        Draw(page, page.Days[6], 22, 25);
        await page.SaveAsync();
        Assert.Equal("Saved", page.Lines.Single().Title);
        Assert.Equal([new ScheduleInterval(DayOfWeek.Sunday, TimeSpan.FromHours(22), TimeSpan.FromHours(3))], agent.Book.Current!.Schedule);
    }

    [Theory]
    [InlineData("en", "Schedule removed", "Starts 24 hours after saving", "Without schedule, games run at any time. Drag to add hours.")]
    [InlineData("ru", "Расписание убрано", "Применится через 24 часа", "Без расписания играть можно в любое время. Тяни мышью, чтобы добавить часы.")]
    public async Task RemovedSchedule_WaitsAndCanBeCancelled(string language, string title, string delay, string note)
    {
        Localizer.Current.Language = Language.All.Single(l => l.Code == language);
        using FakeAgent agent = new(s_rules);
        ScheduleViewModel page = Open(agent);
        Assert.True(page.CanRemoveSchedule);

        page.RemoveSchedule.Execute(null);
        Assert.Equal((title, delay, note), (page.Lines.Single().Title, page.Lines.Single().Note, page.Note));
        Assert.All(page.Days, day => Assert.Empty(day.Windows));
        Assert.False(page.CanRemoveSchedule);

        page.Undo();
        Assert.All(page.Days, day => Assert.Single(day.Windows));
        Assert.True(page.CanRemoveSchedule);

        page.RemoveSchedule.Execute(null);
        await page.SaveAsync();
        Assert.Equal(title, page.Lines.Single().Details);
        Assert.NotNull(agent.Book.Current!.Schedule);
        Assert.Null(agent.Book.Pending.Single().After.Schedule);
        Assert.False(page.CanRemoveSchedule);

        await page.CancelAsync(page.Lines.Single().Change!.Value);
        Assert.All(page.Days, day => Assert.Single(day.Windows));
    }

    [Fact]
    public void HoursDrawnAfterRemoval_MakeNewSchedule()
    {
        using FakeAgent agent = new(s_rules);
        ScheduleViewModel page = Open(agent);

        page.RemoveSchedule.Execute(null);
        Draw(page, page.Days[4], 18.5, 20.5);
        Assert.Equal("−19 h on 7 days", page.Lines.Single().Title);

        // Without the drawn hours there is no schedule again, not an empty one that would block everything.
        page.RemoveSelected();
        Assert.Equal("Schedule removed", page.Lines.Single().Title);
    }

    [Fact]
    public async Task RemovingEverything_BlocksAllHours()
    {
        using FakeAgent agent = new(s_rules with { Schedule = [s_rules.Schedule![0]] });
        ScheduleViewModel page = Open(agent);

        page.Select(page.Days[0].Windows[0]);
        page.Remove.Execute(null);

        Assert.False(page.HasSelected);
        Assert.Equal("Schedule is empty, games are always blocked. Drag to add hours.", page.Note);
        Assert.Equal("−3 h on Monday", page.Lines.Single().Title);
        await page.SaveAsync();
        Assert.Equal([], agent.Book.Current!.Schedule);
    }

    [Fact]
    public void Drag_StopsAtNeighboursAndEdges()
    {
        using FakeAgent agent = new(s_rules);
        ScheduleViewModel page = Open(agent);
        ScheduleDay monday = page.Days[0];
        ScheduleWindow evening = monday.Windows[0];

        Draw(page, monday, 10, 12);
        Draw(page, monday, 23, 22);
        Assert.Equal(["10:00 – 12:00", "18:30 – 21:30", "22:00 – 23:00"], monday.Windows.Select(window => window.Text));

        Drag(page, evening, DragPart.Whole, 20, 30);
        Assert.Equal("19:00 – 22:00", evening.Text);
        Drag(page, evening, DragPart.Start, 19, 7);
        Assert.Equal("12:00 – 22:00", evening.Text);
        Drag(page, evening, DragPart.Start, 12, 29);
        Assert.Equal("21:30 – 22:00", evening.Text);
        Drag(page, monday.Windows[2], DragPart.End, 23, 40);
        Assert.Equal("22:00 – 06:00", monday.Windows[2].Text);
        Drag(page, monday.Windows[0], DragPart.Whole, 11, 2);
        Assert.Equal("06:00 – 08:00", monday.Windows[0].Text);
    }

    [Fact]
    public void Click_SelectsOrClearsWithoutChange()
    {
        using FakeAgent agent = new(s_rules);
        ScheduleViewModel page = Open(agent);

        Drag(page, page.Days[2].Windows[0], DragPart.Whole, 20, 20.05);
        Assert.Equal("Wednesday", page.SelectedDay);
        Assert.True(page.Days[2].Windows[0].IsSelected);

        Draw(page, page.Days[2], 10, 10.05);
        Assert.Null(page.Selected);
        Assert.Single(page.Days[2].Windows);
        Assert.Empty(page.Lines);
    }

    [Theory]
    [InlineData("19:00", "23:45", "19:00 – 23:45")]
    [InlineData("1907", "0.30", "19:07 – 00:30")]
    [InlineData("6:00", "06:00", "06:00 – 06:00")]
    [InlineData("22:00", "21:00", "18:30 – 21:30")]
    [InlineData("19:00", "19:15", "18:30 – 21:30")]
    [InlineData("19:60", "21:00", "18:30 – 21:30")]
    [InlineData("evening", "21:00", "18:30 – 21:30")]
    public void TypedTimes_ApplyTogetherOrGoBack(string from, string to, string expected)
    {
        using FakeAgent agent = new(s_rules);
        ScheduleViewModel page = Open(agent);
        page.Select(page.Days[5].Windows[0]);

        page.FromText = from;
        page.ToText = to;
        Assert.Equal("18:30 – 21:30", page.Selected!.Text);
        page.CommitTimes();

        Assert.Equal(expected, page.Selected.Text);
        Assert.Equal(expected, $"{page.FromText} – {page.ToText}");
    }

    [Fact]
    public async Task AgentThatDoesNotAnswer_LeavesDrawnHours()
    {
        using FakeAgent agent = new(s_rules, isRunning: false);
        ScheduleViewModel page = Open(agent);
        Draw(page, page.Days[5], 10, 12);

        await page.SaveAsync();

        Assert.Equal(("Not saved", "Background agent isn't answering. Try again."), (page.Lines.Single().Title, page.Lines.Single().Note));
        Assert.Equal(["10:00 – 12:00", "18:30 – 21:30"], page.Days[5].Windows.Select(window => window.Text));

        page.Undo();
        Assert.Single(page.Days[5].Windows);
        Assert.Empty(page.Lines);
    }

    private static ScheduleViewModel Open(FakeAgent agent)
    {
        ScheduleViewModel page = new(agent.Rules);
        agent.Rules.Load();
        return page;
    }

    // Hours are those of the clock, and after midnight they go on with 25, 26 and so on.
    private static void Drag(ScheduleViewModel page, ScheduleWindow window, DragPart part, double from, double to)
    {
        page.BeginDrag(window, part, (from - 6) * 60);
        page.DragTo((to - 6) * 60);
        page.EndDrag();
    }

    private static void Draw(ScheduleViewModel page, ScheduleDay day, double from, double to)
    {
        page.BeginDrag(day, (from - 6) * 60);
        page.DragTo((((from + to) / 2) - 6) * 60);
        page.DragTo((to - 6) * 60);
        page.EndDrag();
    }
}
