namespace Balancer.Core.Sessions;

public static class PlayTime
{
    /// <summary>
    /// Divides play time between days. A day starts at <paramref name="dayStart"/>, so with 06:00 a game played
    /// at 01:00 counts towards the previous date.
    /// </summary>
    public static IReadOnlyDictionary<DateOnly, TimeSpan> ByDay(IEnumerable<PlaySegment> segments, TimeZoneInfo zone, TimeSpan dayStart)
    {
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentNullException.ThrowIfNull(zone);
        SortedDictionary<DateOnly, TimeSpan> days = [];
        foreach (PlaySegment segment in segments)
        {
            DateTimeOffset start = segment.Start;
            while (start < segment.End)
            {
                DateOnly day = DayOf(start, zone, dayStart);
                DateTimeOffset next = StartOf(day.AddDays(1), zone, dayStart);
                DateTimeOffset end = next < segment.End ? next : segment.End;
                days[day] = days.GetValueOrDefault(day) + (end - start);
                start = end;
            }
        }

        return days;
    }

    /// <summary>Returns the day a moment belongs to.</summary>
    public static DateOnly DayOf(DateTimeOffset moment, TimeZoneInfo zone, TimeSpan dayStart)
    {
        DateOnly date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, zone).DateTime);
        return moment < StartOf(date, zone, dayStart) ? date.AddDays(-1) : date;
    }

    /// <summary>Returns the first day of the week of a day.</summary>
    public static DateOnly MondayOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>Returns the moment a day starts. If the clock skips that time, the day starts right after the skip.</summary>
    public static DateTimeOffset StartOf(DateOnly day, TimeZoneInfo zone, TimeSpan dayStart)
    {
        ArgumentNullException.ThrowIfNull(zone);
        DateTime local = day.ToDateTime(TimeOnly.MinValue) + dayStart;
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(15);
        }

        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }
}
