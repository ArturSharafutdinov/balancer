using Balancer.Core.Sessions;

namespace Balancer.Core.Rules;

/// <summary>A period between two moments.</summary>
public readonly record struct TimeRange(DateTimeOffset Start, DateTimeOffset End);

/// <summary>Turns the weekly schedule into periods on the calendar.</summary>
public static class WeekSchedule
{
    private const int MinutesInWeek = 7 * 24 * 60;

    /// <summary>
    /// Returns the periods when playing is allowed between two moments, in order. Intervals that touch each other
    /// are joined, so the end of a period is a moment when playing stops being allowed. Nothing goes beyond <paramref name="to"/>.
    /// </summary>
    public static IReadOnlyList<TimeRange> Between(IReadOnlyList<ScheduleInterval>? schedule, DateTimeOffset from, DateTimeOffset to, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        if (schedule is null)
        {
            return [new TimeRange(from, to)];
        }

        List<TimeRange> ranges = [];
        // An interval that started yesterday can still be running.
        DateOnly day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(from, zone).DateTime).AddDays(-1);
        DateOnly last = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(to, zone).DateTime);
        for (; day <= last; day = day.AddDays(1))
        {
            foreach (ScheduleInterval interval in schedule.Where(i => i.Day == day.DayOfWeek))
            {
                TimeRange range = new(PlayTime.StartOf(day, zone, interval.Start), PlayTime.StartOf(day, zone, interval.Start + interval.Length));
                if (range.End > from && range.Start < to && range.Start < range.End)
                {
                    ranges.Add(range with { End = range.End < to ? range.End : to });
                }
            }
        }

        return Join(ranges);
    }

    /// <summary>Puts periods in order and joins those that overlap or touch each other.</summary>
    public static IReadOnlyList<TimeRange> Join(IEnumerable<TimeRange> ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        List<TimeRange> joined = [];
        foreach (TimeRange range in ranges.OrderBy(r => r.Start))
        {
            if (joined.Count > 0 && range.Start <= joined[^1].End)
            {
                joined[^1] = joined[^1] with { End = range.End > joined[^1].End ? range.End : joined[^1].End };
            }
            else
            {
                joined.Add(range);
            }
        }

        return joined;
    }

    /// <summary>Tells whether the second schedule allows playing at any time when the first one does not.</summary>
    public static bool IsLooser(IReadOnlyList<ScheduleInterval>? before, IReadOnlyList<ScheduleInterval>? after)
    {
        bool[] old = Minutes(before), next = Minutes(after);
        for (int i = 0; i < MinutesInWeek; i++)
        {
            if (next[i] && !old[i])
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Tells whether two schedules allow playing at the same times.</summary>
    public static bool AreSame(IReadOnlyList<ScheduleInterval>? first, IReadOnlyList<ScheduleInterval>? second) =>
        Minutes(first).AsSpan().SequenceEqual(Minutes(second));

    /// <summary>Tells for every minute of the week, from midnight on Sunday, whether playing is allowed.</summary>
    internal static bool[] Minutes(IReadOnlyList<ScheduleInterval>? schedule)
    {
        bool[] minutes = new bool[MinutesInWeek];
        if (schedule is null)
        {
            Array.Fill(minutes, true);
            return minutes;
        }

        foreach (ScheduleInterval interval in schedule)
        {
            // Parts of a minute count as a whole one, so they cannot be used to get around the delay.
            int first = (int)interval.Day * 24 * 60 + (int)Math.Floor(interval.Start.TotalMinutes);
            int end = (int)interval.Day * 24 * 60 + (int)Math.Ceiling((interval.Start + interval.Length).TotalMinutes);
            for (int minute = first; minute < end; minute++)
            {
                minutes[minute % MinutesInWeek] = true;
            }
        }

        return minutes;
    }
}
