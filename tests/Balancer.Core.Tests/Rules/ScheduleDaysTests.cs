using Balancer.Core.Rules;

namespace Balancer.Core.Tests.Rules;

public class ScheduleDaysTests
{
    [Fact]
    public void Windows_KeepEveningThatEndsAfterMidnightInOnePiece()
    {
        ScheduleInterval[] schedule = [Interval(DayOfWeek.Friday, 22, 4)];

        Assert.Equal([new DayWindow(16 * 60, 20 * 60)], ScheduleDays.Windows(schedule, DayOfWeek.Friday));
        Assert.Empty(ScheduleDays.Windows(schedule, DayOfWeek.Saturday));
    }

    [Fact]
    public void Windows_ShowNightOnPreviousDay()
    {
        // The night to Monday belongs to Sunday, although the week ends in between.
        ScheduleInterval[] schedule = [Interval(DayOfWeek.Monday, 1, 2)];

        Assert.Equal([new DayWindow(19 * 60, 21 * 60)], ScheduleDays.Windows(schedule, DayOfWeek.Sunday));
        Assert.Empty(ScheduleDays.Windows(schedule, DayOfWeek.Monday));
    }

    [Fact]
    public void Windows_DivideIntervalAtSixAndJoinNeighbours()
    {
        ScheduleInterval[] schedule = [Interval(DayOfWeek.Monday, 20, 12), Interval(DayOfWeek.Monday, 18, 2)];

        Assert.Equal([new DayWindow(12 * 60, 24 * 60)], ScheduleDays.Windows(schedule, DayOfWeek.Monday));
        Assert.Equal([new DayWindow(0, 2 * 60)], ScheduleDays.Windows(schedule, DayOfWeek.Tuesday));
    }

    [Theory]
    [InlineData(DayOfWeek.Friday, 12.5, 15.5, DayOfWeek.Friday, 18.5)]
    [InlineData(DayOfWeek.Saturday, 18, 20, DayOfWeek.Sunday, 0)]
    [InlineData(DayOfWeek.Sunday, 19, 24, DayOfWeek.Monday, 1)]
    [InlineData(DayOfWeek.Monday, 0, 24, DayOfWeek.Monday, 6)]
    public void ToInterval_StartsOnCalendarDay(DayOfWeek day, double from, double to, DayOfWeek expectedDay, double expectedStart)
    {
        DayWindow window = new((int)(from * 60), (int)(to * 60));

        ScheduleInterval interval = ScheduleDays.ToInterval(day, window);

        Assert.Equal(new ScheduleInterval(expectedDay, TimeSpan.FromHours(expectedStart), TimeSpan.FromHours(to - from)), interval);
        Assert.Equal([window], ScheduleDays.Windows([interval], day));
        Assert.True(new RuleSet { Schedule = [interval] }.IsValid(out _));
    }

    [Fact]
    public void Compare_CountsTimeAndDays()
    {
        ScheduleDifference difference = ScheduleDays.Compare(
            [Interval(DayOfWeek.Friday, 18, 3), Interval(DayOfWeek.Monday, 18, 3)],
            [Interval(DayOfWeek.Friday, 18, 8), Interval(DayOfWeek.Monday, 19, 2)]);

        Assert.Equal(TimeSpan.FromHours(5), difference.Added);
        Assert.Equal(TimeSpan.FromHours(1), difference.Removed);
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Friday], difference.Days);
    }

    [Fact]
    public void Compare_TreatsNoScheduleAsWholeWeek()
    {
        ScheduleDifference difference = ScheduleDays.Compare(null, []);

        Assert.Equal(TimeSpan.FromDays(7), difference.Removed);
        Assert.Equal(7, difference.Days.Count);
    }

    private static ScheduleInterval Interval(DayOfWeek day, double start, double hours) => new(day, TimeSpan.FromHours(start), TimeSpan.FromHours(hours));
}
