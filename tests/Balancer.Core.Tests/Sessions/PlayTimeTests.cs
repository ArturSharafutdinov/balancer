using Balancer.Core.Sessions;

namespace Balancer.Core.Tests.Sessions;

public class PlayTimeTests
{
    private static readonly TimeSpan s_sixInTheMorning = TimeSpan.FromHours(6);

    // Moves the clock forward from 02:00 to 03:00 on 28 March 2027.
    private static readonly TimeZoneInfo s_zone = TimeZoneInfo.CreateCustomTimeZone(
        "test", TimeSpan.FromHours(1), "test", "test", "test summer",
        [TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2027, 1, 1), new DateTime(2027, 12, 31), TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 28),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 3, 0, 0), 10, 31))]);

    private static DateTimeOffset Local(int month, int day, int hour, int minute = 0)
    {
        DateTime time = new(2027, month, day, hour, minute, 0);
        return new DateTimeOffset(time, s_zone.GetUtcOffset(time));
    }

    [Fact]
    public void Play_after_midnight_belongs_to_the_previous_day()
    {
        IReadOnlyDictionary<DateOnly, TimeSpan> days = PlayTime.ByDay(
            [new PlaySegment(Local(1, 14, 23), TimeSpan.FromHours(2))], s_zone, s_sixInTheMorning);

        Assert.Equal(new DateOnly(2027, 1, 14), Assert.Single(days).Key);
        Assert.Equal(TimeSpan.FromHours(2), days.Values.Single());
    }

    [Fact]
    public void Play_across_the_start_of_the_day_is_divided()
    {
        IReadOnlyDictionary<DateOnly, TimeSpan> days = PlayTime.ByDay(
            [new PlaySegment(Local(1, 15, 5, 30), TimeSpan.FromHours(2))], s_zone, s_sixInTheMorning);

        Assert.Equal(TimeSpan.FromMinutes(30), days[new DateOnly(2027, 1, 14)]);
        Assert.Equal(TimeSpan.FromMinutes(90), days[new DateOnly(2027, 1, 15)]);
    }

    [Fact]
    public void Segments_of_one_day_are_added_up()
    {
        IReadOnlyDictionary<DateOnly, TimeSpan> days = PlayTime.ByDay(
            [new PlaySegment(Local(1, 14, 10), TimeSpan.FromHours(1)), new PlaySegment(Local(1, 14, 20), TimeSpan.FromMinutes(30))],
            s_zone, s_sixInTheMorning);

        Assert.Equal(TimeSpan.FromMinutes(90), Assert.Single(days).Value);
    }

    [Fact]
    public void A_day_with_a_clock_change_is_an_hour_shorter()
    {
        IReadOnlyDictionary<DateOnly, TimeSpan> days = PlayTime.ByDay(
            [new PlaySegment(Local(3, 27, 6), TimeSpan.FromHours(24))], s_zone, s_sixInTheMorning);

        Assert.Equal(TimeSpan.FromHours(23), days[new DateOnly(2027, 3, 27)]);
        Assert.Equal(TimeSpan.FromHours(1), days[new DateOnly(2027, 3, 28)]);
    }

    [Fact]
    public void A_start_of_the_day_that_the_clock_skips_moves_past_the_skip()
    {
        Assert.Equal(Local(3, 28, 3), PlayTime.StartOf(new DateOnly(2027, 3, 28), s_zone, TimeSpan.FromHours(2)));
    }
}
