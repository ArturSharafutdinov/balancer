using System.Windows;
using Balancer.App.Controls;
using Balancer.App.Localization;
using Balancer.App.Popups;
using Balancer.Core.Timeline;

namespace Balancer.App.Tests;

public sealed class BlockedTests : IDisposable
{
    // A Thursday.
    private static readonly DateTime s_now = new(2027, 1, 14, 17, 50, 0);

    public void Dispose() => Localizer.Current.Language = Language.English;

    [Theory]
    [InlineData("en", "2027-01-14 18:30", "Steam unlocks 18:30")]
    [InlineData("en", "2027-01-15 00:10", "Steam unlocks tomorrow 00:10")]
    [InlineData("en", "2027-01-16 14:00", "Steam unlocks Saturday 14:00")]
    [InlineData("en", "2027-01-20 18:30", "Steam unlocks Wednesday 18:30")]
    [InlineData("en", "2027-01-21 18:30", "Steam unlocks 21 January 18:30")]
    [InlineData("en", null, "")]
    [InlineData("ru", "2027-01-15 14:00", "Steam доступен завтра с 14:00")]
    [InlineData("ru", "2027-01-21 18:30", "Steam доступен с 18:30, 21 января")]
    public void Unlocks_NamesDayOnlyWhenNeeded(string language, string? time, string expected)
    {
        Localizer.Current.Language = Language.All.Single(l => l.Code == language);
        DateTime? unlocksAt = time is null ? null : DateTime.Parse(time, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(expected, new BlockedViewModel(Content(BlockReason.Schedule) with { UnlocksAt = unlocksAt }).Unlocks);
    }

    [Theory]
    [InlineData(BlockReason.Schedule, "Steam closed, outside schedule")]
    [InlineData(BlockReason.DailyLimit, "Steam closed, daily limit reached")]
    [InlineData(BlockReason.WeeklyLimit, "Steam closed, weekly limit reached")]
    [InlineData(BlockReason.TimeUp, "Steam closed, time's up")]
    public void Cause_IsNamedForEveryReason(BlockReason reason, string expected)
    {
        Assert.Equal(expected, new BlockedViewModel(Content(reason)).Cause);
    }

    [Theory]
    [InlineData("en", "Minecraft closed, outside schedule", "Minecraft unlocks 18:30")]
    [InlineData("ru", "Minecraft закрыт: время вне расписания", "Minecraft доступен с 18:30")]
    public void Program_IsNamedInsteadOfSteam(string language, string cause, string unlocks)
    {
        Localizer.Current.Language = Language.All.Single(l => l.Code == language);
        BlockedViewModel model = new(Content(BlockReason.Schedule) with { Program = "Minecraft", UnlocksAt = s_now.Date.AddHours(18.5) });

        Assert.Equal(cause, model.Cause);
        Assert.Equal(unlocks, model.Unlocks);
    }

    [Fact]
    public void Today_ShowsTimeLeftOrElseTimePlayed()
    {
        BlockedContent content = Content(BlockReason.Schedule) with { PlayedToday = TimeSpan.FromHours(3) };

        Assert.Equal("1 h 30 min left today", new BlockedViewModel(content with { LeftToday = TimeSpan.FromMinutes(90) }).Today);
        Assert.Equal("Played today 3 h", new BlockedViewModel(content with { LeftToday = null }).Today);
    }

    [Fact]
    public void TimelineText_ListsSessionsForScreenReaders()
    {
        Assert.Equal("Now 17:50. Factorio 14:10 – 15:40", new BlockedViewModel(Content(BlockReason.DailyLimit)).TimelineText);
    }

    [Fact]
    public void Window_ShowsMessageAndClosesWithItsButton() => Sta.Run(() =>
    {
        BlockedWindow window = new(new BlockedViewModel(Content(BlockReason.DailyLimit)));
        bool isClosed = false;
        window.Closed += (_, _) => isClosed = true;
        Sta.ShowHidden(window);

        Assert.Contains("Enough for today.", Visuals.Texts(window));
        Assert.Contains("Stretch.", Visuals.Texts(window));
        TitleBar titleBar = Visuals.Find<TitleBar>(window).Single();
        Assert.Equal(Visibility.Collapsed, titleBar.MinimizeButton.Visibility);
        Assert.Equal(Visibility.Collapsed, titleBar.MaximizeButton.Visibility);

        Visuals.Click(Visuals.Find<System.Windows.Controls.Button>(window).Single(b => b.IsDefault));
        Assert.True(isClosed);
    });

    [Theory]
    [InlineData("warning")]
    [InlineData("schedule")]
    [InlineData("limit")]
    [InlineData("time-up")]
    public void SamplePopups_OpenByName(string name) => Sta.Run(() => Assert.NotNull(SamplePopups.Create(name)));

    [Fact]
    public void SamplePopups_RejectUnknownName() => Assert.Throws<ArgumentException>(() => SamplePopups.Create("other"));

    private static BlockedContent Content(BlockReason reason) => new(
        reason, "Enough for today.", "Stretch.",
        new TimelineContent(s_now, [new TimelineSpan(s_now.Date.AddHours(14), s_now.Date.AddHours(17.5))], [new TimelineSpan(s_now.Date.AddMinutes(850), s_now.Date.AddMinutes(940), "Factorio")]),
        null, null, TimeSpan.Zero);
}
