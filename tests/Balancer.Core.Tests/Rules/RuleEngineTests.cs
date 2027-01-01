using Balancer.Core.Rules;
using Balancer.Core.Sessions;

namespace Balancer.Core.Tests.Rules;

public class RuleEngineTests
{
    private static readonly TimeZoneInfo s_zone = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(3), "Test", "Test");

    // Every evening 18:30 – 21:30, and on Friday until 01:00.
    private static readonly RuleSet s_evenings = new()
    {
        Schedule = [.. Enum.GetValues<DayOfWeek>().Select(day => new ScheduleInterval(day, new TimeSpan(18, 30, 0), TimeSpan.FromHours(day == DayOfWeek.Friday ? 6.5 : 3)))],
    };

    [Fact]
    public void Without_schedule_and_limits_everything_is_allowed()
    {
        RuleState state = Evaluate(new RuleSet(), At(14, 12), isPlaying: true);

        Assert.True(state.IsAllowed);
        Assert.Null(state.Cause);
        Assert.Null(state.Deadline);
        Assert.Null(state.UnlocksAt);
        Assert.Null(state.LeftToday);
    }

    [Fact]
    public void An_empty_schedule_blocks_everything()
    {
        RuleState state = Evaluate(new RuleSet { Schedule = [] }, At(14, 12));

        Assert.False(state.IsAllowed);
        Assert.Equal(BlockCause.Schedule, state.Cause);
        Assert.Null(state.UnlocksAt);
    }

    [Fact]
    public void Outside_the_schedule_playing_is_blocked_until_the_next_interval()
    {
        RuleState state = Evaluate(s_evenings, At(14, 17, 50));

        Assert.False(state.IsAllowed);
        Assert.Equal(BlockCause.Schedule, state.Cause);
        Assert.Equal(At(14, 18, 30), state.UnlocksAt);
        Assert.Null(state.Deadline);
    }

    [Theory]
    [InlineData(18, 30, true)]
    [InlineData(21, 29, true)]
    [InlineData(21, 30, false)]
    public void The_schedule_includes_its_start_and_not_its_end(int hour, int minute, bool isAllowed)
    {
        Assert.Equal(isAllowed, Evaluate(s_evenings, At(14, hour, minute)).IsAllowed);
    }

    [Fact]
    public void The_end_of_the_interval_is_the_deadline_even_if_only_steam_is_open()
    {
        RuleState state = Evaluate(s_evenings, At(14, 20));

        Assert.Equal(At(14, 21, 30), state.Deadline);
        Assert.Equal(BlockCause.Schedule, state.DeadlineCause);
    }

    [Fact]
    public void An_interval_can_cross_midnight()
    {
        // The night from Friday to Saturday.
        RuleState state = Evaluate(s_evenings, At(16, 0, 30));

        Assert.True(state.IsAllowed);
        Assert.Equal(At(16, 1), state.Deadline);
    }

    [Fact]
    public void Intervals_that_touch_each_other_have_one_deadline()
    {
        RuleSet rules = new()
        {
            Schedule =
            [
                new ScheduleInterval(DayOfWeek.Thursday, TimeSpan.FromHours(20), TimeSpan.FromHours(4)),
                new ScheduleInterval(DayOfWeek.Friday, TimeSpan.Zero, TimeSpan.FromHours(2)),
                new ScheduleInterval(DayOfWeek.Friday, TimeSpan.FromHours(1), TimeSpan.FromMinutes(30)),
            ],
        };

        Assert.Equal(At(15, 2), Evaluate(rules, At(14, 21)).Deadline);
    }

    [Fact]
    public void A_schedule_open_all_week_never_ends()
    {
        RuleSet rules = new() { Schedule = [.. Enum.GetValues<DayOfWeek>().Select(day => new ScheduleInterval(day, TimeSpan.Zero, TimeSpan.FromDays(1)))] };

        Assert.Null(Evaluate(rules, At(14, 21)).Deadline);
    }

    [Fact]
    public void The_daily_limit_sets_the_deadline_only_while_a_game_is_running()
    {
        RuleSet rules = s_evenings with { DailyLimit = TimeSpan.FromHours(2) };
        PlaySegment[] played = [Played(At(14, 19), 90)];

        RuleState playing = Evaluate(rules, At(14, 20, 30), played, isPlaying: true), idle = Evaluate(rules, At(14, 20, 30), played);

        Assert.Equal(At(14, 21), playing.Deadline);
        Assert.Equal(BlockCause.DailyLimit, playing.DeadlineCause);
        Assert.Equal(TimeSpan.FromMinutes(90), playing.PlayedToday);
        Assert.Equal(TimeSpan.FromMinutes(30), playing.LeftToday);
        Assert.Equal(At(14, 21, 30), idle.Deadline);
    }

    [Fact]
    public void A_used_up_daily_limit_blocks_until_the_next_day_that_has_open_hours()
    {
        RuleState state = Evaluate(s_evenings with { DailyLimit = TimeSpan.FromHours(1) }, At(14, 20), [Played(At(14, 18, 30), 60)]);

        Assert.Equal(BlockCause.DailyLimit, state.Cause);
        Assert.Equal(At(15, 18, 30), state.UnlocksAt);
        Assert.Equal(TimeSpan.Zero, state.LeftToday);
    }

    [Fact]
    public void Without_a_schedule_a_used_up_daily_limit_blocks_until_the_start_of_the_day()
    {
        RuleState state = Evaluate(new RuleSet { DailyLimit = TimeSpan.FromHours(1) }, At(15, 1), [Played(At(14, 23), 60)]);

        Assert.Equal(At(15, 6), state.UnlocksAt);
    }

    [Fact]
    public void The_weekly_limit_counts_from_monday()
    {
        RuleSet rules = s_evenings with { WeeklyLimit = TimeSpan.FromHours(3) };
        // Sunday evening belongs to the previous week, and so does the night before Monday 06:00.
        PlaySegment[] played = [Played(At(10, 19), 120), Played(At(11, 2), 60), Played(At(11, 19), 120), Played(At(13, 19), 30)];

        RuleState left = Evaluate(rules, At(14, 19), played, isPlaying: true), used = Evaluate(rules, At(14, 19), [.. played, Played(At(13, 20), 30)]);

        Assert.Equal(At(14, 19, 30), left.Deadline);
        Assert.Equal(BlockCause.WeeklyLimit, left.DeadlineCause);
        Assert.Equal(TimeSpan.FromMinutes(30), left.LeftToday);
        Assert.Equal(BlockCause.WeeklyLimit, used.Cause);
        Assert.Equal(At(18, 18, 30), used.UnlocksAt);
    }

    [Fact]
    public void A_new_day_during_the_game_gives_a_new_limit()
    {
        RuleSet rules = new() { DailyLimit = TimeSpan.FromHours(2) };

        // One hour is left, but the day ends in 30 minutes.
        Assert.Equal(At(15, 8), Evaluate(rules, At(15, 5, 30), [Played(At(14, 20), 60)], isPlaying: true).Deadline);
    }

    [Fact]
    public void A_limit_as_long_as_the_day_never_ends_the_game()
    {
        Assert.Null(Evaluate(new RuleSet { DailyLimit = TimeSpan.FromDays(1) }, At(15, 5, 30), isPlaying: true).Deadline);
    }

    [Fact]
    public void An_extension_moves_the_end_of_the_schedule()
    {
        RuleState before = Evaluate(s_evenings, At(14, 21, 25), isPlaying: true, extendedUntil: At(14, 22)),
            during = Evaluate(s_evenings, At(14, 21, 45), isPlaying: true, extendedUntil: At(14, 22)),
            after = Evaluate(s_evenings, At(14, 22), isPlaying: true, extendedUntil: At(14, 22));

        Assert.Equal(At(14, 22), before.Deadline);
        Assert.True(during.IsAllowed);
        Assert.Equal(At(14, 22), during.Deadline);
        Assert.Equal(BlockCause.Schedule, during.DeadlineCause);
        Assert.False(after.IsAllowed);
    }

    [Fact]
    public void An_extension_works_when_the_limit_is_used_up()
    {
        RuleState state = Evaluate(s_evenings with { DailyLimit = TimeSpan.FromHours(1) }, At(14, 20), [Played(At(14, 19), 60)], isPlaying: true, extendedUntil: At(14, 20, 30));

        Assert.True(state.IsAllowed);
        Assert.Equal(At(14, 20, 30), state.Deadline);
        Assert.Equal(BlockCause.DailyLimit, state.DeadlineCause);
    }

    [Fact]
    public void After_an_extension_the_game_goes_on_if_it_is_allowed_again()
    {
        // The daily limit ends at 05:50, and the extension lasts until the new day has started.
        RuleState state = Evaluate(new RuleSet { DailyLimit = TimeSpan.FromHours(1) }, At(15, 5, 45), [Played(At(15, 4, 50), 55)], isPlaying: true, extendedUntil: At(15, 6, 20));

        Assert.Equal(At(15, 7), state.Deadline);
    }

    [Fact]
    public void An_extension_does_not_shorten_a_later_deadline()
    {
        Assert.Equal(At(14, 21, 30), Evaluate(s_evenings, At(14, 20), isPlaying: true, extendedUntil: At(14, 20, 30)).Deadline);
    }

    [Theory]
    [InlineData(ExtensionPeriod.Week, 1)]
    [InlineData(ExtensionPeriod.Day, 2)]
    public void Extensions_are_counted_within_their_period(ExtensionPeriod period, int expected)
    {
        RuleSet rules = new() { Extensions = new ExtensionRules(3, period, TimeSpan.FromMinutes(30)) };

        Assert.Equal(expected, RuleEngine.ExtensionsLeft(rules, At(14, 20), s_zone, [At(10, 20), At(12, 20), At(14, 8)]));
    }

    [Fact]
    public void Fewer_allowed_extensions_than_used_leave_none()
    {
        RuleSet rules = new() { Extensions = new ExtensionRules(0, ExtensionPeriod.Week, TimeSpan.FromMinutes(30)) };

        Assert.Equal(0, RuleEngine.ExtensionsLeft(rules, At(14, 20), s_zone, [At(14, 8)]));
    }

    [Fact]
    public void The_schedule_follows_the_local_clock_when_it_changes()
    {
        // Clocks go forward by an hour at 02:00 on 28 March 2027.
        TimeZoneInfo.AdjustmentRule summer = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2027, 1, 1), new DateTime(2027, 12, 31), TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 28),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 3, 0, 0), 10, 31));
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("Summer", TimeSpan.FromHours(1), "Summer", "Summer", "Summer", [summer]);

        RuleState state = RuleEngine.Evaluate(s_evenings, new DateTimeOffset(2027, 3, 28, 12, 0, 0, TimeSpan.FromHours(2)), zone, [], isPlaying: false);

        Assert.Equal(new DateTimeOffset(2027, 3, 28, 18, 30, 0, TimeSpan.FromHours(2)), state.UnlocksAt);
    }

    private static RuleState Evaluate(RuleSet rules, DateTimeOffset now, PlaySegment[]? played = null, bool isPlaying = false, DateTimeOffset? extendedUntil = null) =>
        RuleEngine.Evaluate(rules, now, s_zone, played ?? [], isPlaying, extendedUntil);

    // 14 January 2027 is a Thursday.
    private static DateTimeOffset At(int day, int hour, int minute = 0) => new(2027, 1, day, hour, minute, 0, TimeSpan.FromHours(3));

    private static PlaySegment Played(DateTimeOffset start, int minutes) => new(start, TimeSpan.FromMinutes(minutes));
}
