using System.Globalization;
using Balancer.Core.Timeline;

namespace Balancer.Core.Tests.Timeline;

public class TimelineScaleTests
{
    [Theory]
    [InlineData(6, 10, "06:00", "09:00")]
    [InlineData(29, 50, "03:00", "06:00")]
    [InlineData(20, 0, "19:30", "22:30")]
    public void The_scale_stays_inside_the_day(int hour, int minute, string from, string to)
    {
        DateTime date = new(2027, 1, 14);
        TimelineSpan day = new(date.AddHours(6), date.AddHours(30));

        TimelineScale scale = TimelineScale.Fit(date.AddHours(hour).AddMinutes(minute), [], default, day);

        Assert.Equal((from, to), (scale.From.ToString("HH:mm", CultureInfo.InvariantCulture), scale.To.ToString("HH:mm", CultureInfo.InvariantCulture)));
    }

    private static DateTime At(int hour, int minute = 0) => new(2027, 1, 14, hour, minute, 0);

    [Fact]
    public void Fit_KeepsNowAndOpenHoursVisibleWithMargins()
    {
        TimelineScale scale = TimelineScale.Fit(At(17, 50), [new TimelineSpan(At(18, 30), At(21, 30))]);

        Assert.Equal(At(17, 30), scale.From);
        Assert.Equal(At(22), scale.To);
    }

    [Fact]
    public void Fit_ShowsRequestedTimeAfterNow()
    {
        TimelineScale scale = TimelineScale.Fit(At(17, 50), [new TimelineSpan(At(14), At(17, 30))], TimeSpan.FromHours(2.5));

        Assert.Equal(At(13, 30), scale.From);
        Assert.Equal(At(20, 30), scale.To);
    }

    [Fact]
    public void Fit_WithoutSpansIsThreeHoursLong()
    {
        TimelineScale scale = TimelineScale.Fit(At(12), []);

        Assert.Equal(TimeSpan.FromHours(3), scale.To - scale.From);
    }

    [Fact]
    public void Fit_WorksAcrossMidnight()
    {
        TimelineScale scale = TimelineScale.Fit(At(23), [new TimelineSpan(At(22), At(22).AddHours(3))]);

        Assert.Equal(At(21, 30), scale.From);
        Assert.Equal(At(0).AddDays(1).AddHours(1.5), scale.To);
    }

    [Theory]
    [InlineData(18, 0)]
    [InlineData(20, 0.5)]
    [InlineData(22, 1)]
    [InlineData(23, 1)]
    [InlineData(10, 0)]
    public void Position_IsClampedToScale(int hour, double expected)
    {
        Assert.Equal(expected, new TimelineScale(At(18), At(22)).Position(At(hour)), 6);
    }

    [Fact]
    public void Ticks_AreTenMinutesApartWithHourLabels()
    {
        TimelineTick[] ticks = [.. new TimelineScale(At(17, 30), At(19)).Ticks()];

        Assert.Equal(10, ticks.Length);
        Assert.Equal([At(18), At(19)], ticks.Where(t => t.IsLabelled).Select(t => t.Time));
    }

    [Fact]
    public void Ticks_AreSparserOnLongScale()
    {
        TimelineTick[] ticks = [.. new TimelineScale(At(9), At(23)).Ticks()];

        Assert.Equal(29, ticks.Length);
        Assert.Equal([10, 12, 14, 16, 18, 20, 22], ticks.Where(t => t.IsLabelled).Select(t => t.Time.Hour));
    }
}
