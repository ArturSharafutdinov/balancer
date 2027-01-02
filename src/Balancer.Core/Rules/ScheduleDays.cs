namespace Balancer.Core.Rules;

/// <summary>A period within one day of the schedule grid, in minutes since the day of the grid starts.</summary>
public readonly record struct DayWindow(int From, int To);

/// <summary>How two schedules differ.</summary>
/// <param name="Added">Time that only the second schedule allows.</param>
/// <param name="Removed">Time that only the first schedule allows.</param>
/// <param name="Days">Days of the grid with a difference, Monday first.</param>
public sealed record ScheduleDifference(TimeSpan Added, TimeSpan Removed, IReadOnlyList<DayOfWeek> Days);

/// <summary>
/// Divides the schedule into the days of the grid. They start at 06:00 and not at midnight,
/// so an evening that ends after midnight stays in one piece and belongs to the day on which it began.
/// </summary>
public static class ScheduleDays
{
    public const int MinutesInDay = 24 * 60;

    /// <summary>The time of day at which every day of the grid starts.</summary>
    public static readonly TimeSpan Start = TimeSpan.FromHours(6);

    /// <summary>The days of the grid in order.</summary>
    public static IReadOnlyList<DayOfWeek> Week { get; } =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    /// <summary>Returns the allowed periods of one day of the grid, in order. Intervals that touch each other are joined.</summary>
    public static IReadOnlyList<DayWindow> Windows(IReadOnlyList<ScheduleInterval> schedule, DayOfWeek day)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        bool[] minutes = WeekSchedule.Minutes(schedule);
        List<DayWindow> windows = [];
        int? from = null;
        for (int minute = 0; minute <= MinutesInDay; minute++)
        {
            bool isOpen = minute < MinutesInDay && minutes[IndexOf(day, minute)];
            if (isOpen)
            {
                from ??= minute;
            }
            else if (from is { } start)
            {
                windows.Add(new DayWindow(start, minute));
                from = null;
            }
        }

        return windows;
    }

    /// <summary>Converts a period of the grid to an interval of the schedule.</summary>
    public static ScheduleInterval ToInterval(DayOfWeek day, DayWindow window)
    {
        TimeSpan start = Start + TimeSpan.FromMinutes(window.From), length = TimeSpan.FromMinutes(window.To - window.From);
        return start < TimeSpan.FromDays(1)
            ? new ScheduleInterval(day, start, length)
            : new ScheduleInterval((DayOfWeek)(((int)day + 1) % 7), start - TimeSpan.FromDays(1), length);
    }

    public static ScheduleDifference Compare(IReadOnlyList<ScheduleInterval>? before, IReadOnlyList<ScheduleInterval>? after)
    {
        bool[] old = WeekSchedule.Minutes(before), next = WeekSchedule.Minutes(after);
        int added = 0, removed = 0;
        List<DayOfWeek> days = [];
        foreach (DayOfWeek day in Week)
        {
            int changedBefore = added + removed;
            for (int minute = 0; minute < MinutesInDay; minute++)
            {
                int index = IndexOf(day, minute);
                added += next[index] && !old[index] ? 1 : 0;
                removed += old[index] && !next[index] ? 1 : 0;
            }

            if (added + removed > changedBefore)
            {
                days.Add(day);
            }
        }

        return new ScheduleDifference(TimeSpan.FromMinutes(added), TimeSpan.FromMinutes(removed), days);
    }

    private static int IndexOf(DayOfWeek day, int minute) => (((int)day * MinutesInDay) + (int)Start.TotalMinutes + minute) % (7 * MinutesInDay);
}
