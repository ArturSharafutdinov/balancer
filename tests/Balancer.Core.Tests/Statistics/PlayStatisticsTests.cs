using Balancer.Core.Sessions;
using Balancer.Core.Statistics;

namespace Balancer.Core.Tests.Statistics;

public class PlayStatisticsTests
{
    private static readonly TimeZoneInfo s_zone = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(3), "Test", "Test");
    private static readonly TimeSpan s_dayStart = TimeSpan.FromHours(6);
    private static readonly DateTimeOffset s_now = At(14, 20, 20);

    // This week: Monday, Wednesday and today. The week before: one session on Sunday.
    private static readonly Session[] s_sessions =
    [
        Played("Factorio", At(10, 16, 20), 180, SessionEndReason.DailyLimit),
        Played("Hades II", At(11, 19), 150, SessionEndReason.Schedule),
        Played("Factorio", At(13, 18, 45), 70, SessionEndReason.User),
        Played("Stardew Valley", At(13, 20, 5), 40, SessionEndReason.Unknown),
        Played("Stardew Valley", At(14, 18, 40), 35, SessionEndReason.User),
        Played("Hades II", At(14, 19, 25), 55, null),
    ];

    [Fact]
    public void A_week_is_compared_with_the_week_before()
    {
        PlayStatistics week = Create(StatisticsPeriod.ThisWeek, s_sessions);

        // The running session and the one that ended in an unknown way are not part of the share.
        Assert.Equal(new PlayTotal(TimeSpan.FromMinutes(350), 5, 2, 3), week.Current);
        Assert.Equal(TimeSpan.FromMinutes(70), week.Current.Average);
        Assert.Equal(new PlayTotal(TimeSpan.FromHours(3), 1, 0, 1), week.Previous);
        Assert.Equal(new DateOnly(2027, 1, 14), week.Today);
    }

    [Fact]
    public void A_week_has_all_its_days()
    {
        PlayStatistics week = Create(StatisticsPeriod.ThisWeek, s_sessions);

        Assert.Equal(Enumerable.Range(11, 7).Select(day => new DateOnly(2027, 1, day)), week.Days.Select(day => day.Day));
        Assert.Equal([150, 0, 110, 90, 0, 0, 0], week.Days.Select(day => day.Played.TotalMinutes));
    }

    [Fact]
    public void A_month_is_the_last_30_days()
    {
        PlayStatistics month = Create(StatisticsPeriod.LastMonth, [Played("Factorio", At(-16, 12), 30, SessionEndReason.User), Played("Factorio", At(-15, 12), 20, SessionEndReason.User), .. s_sessions]);

        Assert.Equal(30, month.Days.Count);
        Assert.Equal(new DateOnly(2026, 12, 16), month.Days[0].Day);
        Assert.Equal(month.Today, month.Days[^1].Day);
        Assert.Equal(7, month.Current.Sessions);
        Assert.Equal(TimeSpan.FromMinutes(30), month.Previous.Played);
    }

    [Fact]
    public void Games_are_sorted_by_time()
    {
        PlayStatistics week = Create(StatisticsPeriod.ThisWeek, s_sessions);

        Assert.Equal(["Hades II", "Stardew Valley", "Factorio"], week.Games.Select(game => game.Game.Name));
        Assert.Equal(new PlayTotal(TimeSpan.FromMinutes(205), 2, 0, 1), week.Games[0].Total);
    }

    [Fact]
    public void A_session_over_the_border_of_weeks_is_divided()
    {
        // From Monday 05:00 to 07:00, and the week starts at 06:00.
        PlayStatistics week = Create(StatisticsPeriod.ThisWeek, [Played("Factorio", At(11, 5), 120, SessionEndReason.User)]);

        Assert.Equal(TimeSpan.FromHours(1), week.Current.Played);
        Assert.Equal(TimeSpan.FromHours(1), week.Previous.Played);
    }

    [Fact]
    public void A_launch_shorter_than_a_minute_is_not_a_session()
    {
        PlayStatistics week = Create(StatisticsPeriod.ThisWeek,
            [Launched("Hades II", 30), Played("Hades II", At(13, 19), 60, SessionEndReason.Schedule), Launched("Hades II", 59), Launched("Factorio", 20)]);

        Assert.Equal((1, 0, 1), (week.Current.Sessions, week.Current.EndedByUser, week.Current.Ended));
        Assert.Equal(TimeSpan.FromHours(1), week.Current.Average);
        // The limits count these seconds too.
        Assert.Equal(new TimeSpan(1, 1, 49), week.Current.Played);
        Assert.Equal(["Hades II"], week.Games.Select(game => game.Game.Name));
    }

    [Fact]
    public void A_session_of_a_minute_counts()
    {
        Assert.Equal(1, Create(StatisticsPeriod.ThisWeek, [Played("Factorio", At(13, 19), 1, SessionEndReason.User)]).Current.Sessions);
    }

    [Fact]
    public void Without_sessions_there_is_no_average()
    {
        PlayStatistics week = Create(StatisticsPeriod.ThisWeek, []);

        Assert.Null(week.Current.Average);
        Assert.Empty(week.Games);
        Assert.Equal(7, week.Days.Count);
    }

    [Fact]
    public void Sessions_are_needed_for_two_months()
    {
        Assert.Equal(new DateTimeOffset(2026, 11, 16, 6, 0, 0, TimeSpan.FromHours(3)), PlayStatistics.Since(s_now, s_zone, s_dayStart));
    }

    private static PlayStatistics Create(StatisticsPeriod period, Session[] sessions) => PlayStatistics.Create(period, sessions, s_now, s_zone, s_dayStart);

    private static Session Played(string name, DateTimeOffset start, int minutes, SessionEndReason? reason) => new(
        new Game(GameSource.Steam, name, name), [new PlaySegment(start, TimeSpan.FromMinutes(minutes))], TimeSpan.Zero, new Moment(start.AddMinutes(minutes), TimeSpan.FromDays(1)), reason);

    private static Session Launched(string name, int seconds) => Played(name, At(13, 18), 0, SessionEndReason.User) with { Segments = [new PlaySegment(At(13, 18), TimeSpan.FromSeconds(seconds))] };

    // Day 0 and the days before it belong to December.
    private static DateTimeOffset At(int day, int hour, int minute = 0) => new DateTimeOffset(2027, 1, 1, hour, minute, 0, TimeSpan.FromHours(3)).AddDays(day - 1);
}
