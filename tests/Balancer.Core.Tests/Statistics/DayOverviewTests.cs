using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Balancer.Core.Statistics;

namespace Balancer.Core.Tests.Statistics;

public class DayOverviewTests
{
    private static readonly TimeZoneInfo s_zone = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(3), "Test", "Test");

    private static readonly RuleSet s_rules = new()
    {
        Schedule = [.. Enum.GetValues<DayOfWeek>().Select(day => new ScheduleInterval(day, new TimeSpan(18, 30, 0), TimeSpan.FromHours(3)))],
        DailyLimit = TimeSpan.FromHours(3),
        WeeklyLimit = TimeSpan.FromHours(12),
        Warning = TimeSpan.FromMinutes(10),
        Extensions = new ExtensionRules(1, ExtensionPeriod.Week, TimeSpan.FromMinutes(30)),
    };

    [Fact]
    public void While_playing_the_schedule_limits_the_time_left()
    {
        DayOverview day = Create(s_rules, At(14, 20, 20),
            [Played(At(11, 19), 150), Played(At(13, 18, 45), 110), Played(At(14, 18, 40), 35), Running(At(14, 19, 25), At(14, 20, 20))]);

        Assert.Equal(OverviewStatus.Allowed, day.Status);
        Assert.Equal(new TimeSpan(1, 10, 0), day.Time);
        Assert.Equal(new TimeSpan(1, 30, 0), day.State.PlayedToday);
        Assert.Equal(new TimeSpan(5, 50, 0), day.PlayedThisWeek);
        Assert.Equal(1, day.ExtensionsLeft);
        Assert.Equal([new TimeRange(At(14, 18, 30), At(14, 21, 30))], day.Open);
        Assert.Equal(At(14, 21, 30), day.ClosesAt);
        Assert.Equal(At(14, 21, 20), day.WarnsAt);
        Assert.Null(day.UnlocksAt);
        Assert.Equal(At(14, 6), day.DayStart);
    }

    [Fact]
    public void Before_the_hours_open_it_counts_down_to_them()
    {
        DayOverview day = Create(s_rules, At(14, 17, 50), []);

        Assert.Equal(OverviewStatus.Blocked, day.Status);
        Assert.Equal(TimeSpan.FromMinutes(40), day.Time);
        Assert.Equal(At(14, 18, 30), day.UnlocksAt);
        Assert.Equal(At(14, 21, 30), day.ClosesAt);
        Assert.Null(day.WarnsAt);
        Assert.False(day.IsLimitReached);
    }

    [Fact]
    public void After_the_hours_it_counts_down_to_tomorrow()
    {
        DayOverview day = Create(s_rules, At(14, 22), []);

        Assert.Equal(OverviewStatus.Blocked, day.Status);
        Assert.Equal(new TimeSpan(20, 30, 0), day.Time);
        Assert.Null(day.UnlocksAt);
        Assert.Null(day.ClosesAt);
    }

    [Fact]
    public void Without_a_running_game_there_is_no_warning()
    {
        DayOverview day = Create(s_rules, At(14, 20), []);

        Assert.Equal(new TimeSpan(1, 30, 0), day.Time);
        Assert.Equal(At(14, 21, 30), day.ClosesAt);
        Assert.Null(day.WarnsAt);
    }

    [Fact]
    public void A_limit_that_is_used_up_closes_the_rest_of_the_day()
    {
        RuleSet rules = s_rules with { DailyLimit = TimeSpan.FromHours(1) };

        DayOverview day = Create(rules, At(14, 20), [Played(At(14, 18, 40), 60)]);

        Assert.Equal(OverviewStatus.Blocked, day.Status);
        Assert.True(day.IsLimitReached);
        Assert.Equal([new TimeRange(At(14, 18, 30), At(14, 20))], day.Open);
        Assert.Null(day.UnlocksAt);
    }

    [Fact]
    public void A_limit_that_will_be_used_up_moves_the_end()
    {
        RuleSet rules = s_rules with { DailyLimit = TimeSpan.FromHours(1), Schedule = [.. s_rules.Schedule!, new ScheduleInterval(DayOfWeek.Thursday, TimeSpan.FromHours(23), TimeSpan.FromMinutes(30))] };

        DayOverview day = Create(rules, At(14, 19), [Running(At(14, 18, 40), At(14, 19))]);

        Assert.Equal(TimeSpan.FromMinutes(40), day.Time);
        Assert.Equal(At(14, 19, 40), day.ClosesAt);
        Assert.Equal([new TimeRange(At(14, 18, 30), At(14, 19, 40))], day.Open);
    }

    [Fact]
    public void Two_periods_of_one_day_are_added_up()
    {
        RuleSet rules = new() { Schedule = [Thursday(10, 2), Thursday(18, 3)] };

        DayOverview day = Create(rules, At(14, 11), []);

        Assert.Equal(TimeSpan.FromHours(4), day.Time);
        Assert.Equal(At(14, 12), day.ClosesAt);
    }

    [Fact]
    public void An_extension_makes_the_open_hours_longer()
    {
        DayOverview day = Create(s_rules, At(14, 21, 40), [Running(At(14, 20), At(14, 21, 40))], new Extension(At(14, 21, 25), At(14, 22)));

        Assert.Equal(OverviewStatus.Allowed, day.Status);
        Assert.Equal(TimeSpan.FromMinutes(20), day.Time);
        Assert.Equal(0, day.ExtensionsLeft);
        Assert.Equal([new TimeRange(At(14, 18, 30), At(14, 22))], day.Open);
        Assert.Equal(At(14, 22), day.ClosesAt);
        Assert.Equal(At(14, 21, 50), day.WarnsAt);
    }

    [Fact]
    public void An_extension_adds_time_to_a_used_up_limit()
    {
        RuleSet rules = s_rules with { DailyLimit = TimeSpan.FromHours(1) };

        DayOverview day = Create(rules, At(14, 20, 5), [Running(At(14, 19), At(14, 20, 5))], new Extension(At(14, 19, 55), At(14, 20, 30)));

        Assert.Equal(TimeSpan.FromMinutes(25), day.Time);
        Assert.False(day.IsLimitReached);
        Assert.Equal([new TimeRange(At(14, 18, 30), At(14, 20, 30))], day.Open);
    }

    [Fact]
    public void Limits_work_without_a_schedule()
    {
        DayOverview day = Create(new RuleSet { DailyLimit = TimeSpan.FromHours(3) }, At(14, 12), [Played(At(14, 10), 60)]);

        Assert.Equal(OverviewStatus.Allowed, day.Status);
        Assert.Equal(TimeSpan.FromHours(2), day.Time);
        Assert.Empty(day.Open);
        Assert.Null(day.ClosesAt);
    }

    [Fact]
    public void Without_a_schedule_the_day_itself_is_the_limit()
    {
        DayOverview day = Create(new RuleSet { DailyLimit = TimeSpan.FromHours(3) }, At(15, 4), []);

        Assert.Equal(TimeSpan.FromHours(2), day.Time);
    }

    [Fact]
    public void Without_rules_nothing_is_blocked()
    {
        DayOverview day = Create(new RuleSet(), At(14, 12), []);

        Assert.Equal(OverviewStatus.NoRules, day.Status);
        Assert.Null(day.Time);
    }

    [Fact]
    public void An_empty_schedule_blocks_for_good()
    {
        DayOverview day = Create(new RuleSet { Schedule = [] }, At(14, 12), []);

        Assert.Equal(OverviewStatus.AlwaysBlocked, day.Status);
        Assert.Null(day.Time);
        Assert.Empty(day.Open);
    }

    private static DayOverview Create(RuleSet rules, DateTimeOffset now, Session[] sessions, params Extension[] extensions) => DayOverview.Create(rules, now, s_zone, sessions, extensions);

    private static ScheduleInterval Thursday(int hour, int hours) => new(DayOfWeek.Thursday, TimeSpan.FromHours(hour), TimeSpan.FromHours(hours));

    private static Session Played(DateTimeOffset start, int minutes) => Create(start, start.AddMinutes(minutes), SessionEndReason.User);

    private static Session Running(DateTimeOffset start, DateTimeOffset now) => Create(start, now, null);

    private static Session Create(DateTimeOffset start, DateTimeOffset end, SessionEndReason? reason) =>
        new(new Game(GameSource.Steam, "1", "Hades II"), [new PlaySegment(start, end - start)], TimeSpan.Zero, new Moment(end, TimeSpan.FromDays(1)), reason);

    // 14 January 2027 is a Thursday.
    private static DateTimeOffset At(int day, int hour, int minute = 0) => new(2027, 1, day, hour, minute, 0, TimeSpan.FromHours(3));
}
