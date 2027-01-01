using Balancer.Core.Sessions;

namespace Balancer.Core.Rules;

/// <summary>What stops the user from playing.</summary>
public enum BlockCause
{
    Schedule,
    DailyLimit,
    WeeklyLimit,
}

/// <summary>What the rules say at one moment.</summary>
/// <param name="IsAllowed">Whether playing is allowed.</param>
/// <param name="Cause">What blocks playing. It is also set during an extension.</param>
/// <param name="Deadline">When playing stops being allowed, or null if it does not happen within two weeks.</param>
/// <param name="DeadlineCause">What blocks playing at the deadline.</param>
/// <param name="UnlocksAt">When playing is allowed again, or null if it is allowed now or stays blocked for two weeks.</param>
/// <param name="PlayedToday">Time played today.</param>
/// <param name="LeftToday">What is left of both limits today, or null without limits.</param>
public sealed record RuleState(
    bool IsAllowed, BlockCause? Cause, DateTimeOffset? Deadline, BlockCause? DeadlineCause, DateTimeOffset? UnlocksAt, TimeSpan PlayedToday, TimeSpan? LeftToday);

/// <summary>Decides when playing is allowed. Knows nothing about Windows: the caller supplies the time and the sessions.</summary>
public static class RuleEngine
{
    private static readonly TimeSpan s_horizon = TimeSpan.FromDays(15);

    /// <param name="rules">The rules in force.</param>
    /// <param name="now">The current time.</param>
    /// <param name="zone">The time zone of the schedule.</param>
    /// <param name="played">Play time since the start of the week at least, with the running session.</param>
    /// <param name="isPlaying">Whether a game is running, so that the limits are being used up.</param>
    /// <param name="extendedUntil">When the last extension ends.</param>
    public static RuleState Evaluate(
        RuleSet rules, DateTimeOffset now, TimeZoneInfo zone, IReadOnlyCollection<PlaySegment> played, bool isPlaying, DateTimeOffset? extendedUntil = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(played);
        DateOnly today = PlayTime.DayOf(now, zone, rules.DayStart), monday = MondayOf(today);
        DateTimeOffset nextDay = PlayTime.StartOf(today.AddDays(1), zone, rules.DayStart), nextWeek = PlayTime.StartOf(monday.AddDays(7), zone, rules.DayStart);
        IReadOnlyDictionary<DateOnly, TimeSpan> days = PlayTime.ByDay(played, zone, rules.DayStart);
        TimeSpan playedToday = days.GetValueOrDefault(today);
        TimeSpan playedThisWeek = days.Where(d => d.Key >= monday && d.Key < monday.AddDays(7)).Aggregate(TimeSpan.Zero, (sum, d) => sum + d.Value);
        TimeSpan? dayLeft = Left(rules.DailyLimit, playedToday), weekLeft = Left(rules.WeeklyLimit, playedThisWeek);

        IReadOnlyList<TimeRange> open = WeekSchedule.Between(rules.Schedule, now, now + s_horizon, zone);
        bool isOpen = open.Count > 0 && open[0].Start <= now;
        BlockCause? cause = !isOpen ? BlockCause.Schedule
            : weekLeft == TimeSpan.Zero ? BlockCause.WeeklyLimit
            : dayLeft == TimeSpan.Zero ? BlockCause.DailyLimit
            : null;

        DateTimeOffset? deadline = null;
        BlockCause? deadlineCause = null;
        if (cause is null)
        {
            if (open[0].End < now + s_horizon)
            {
                (deadline, deadlineCause) = (open[0].End, BlockCause.Schedule);
            }

            if (isPlaying)
            {
                Earliest(LimitEnd(rules.WeeklyLimit, weekLeft, now, nextWeek, TimeSpan.FromDays(7)), BlockCause.WeeklyLimit);
                Earliest(LimitEnd(rules.DailyLimit, dayLeft, now, nextDay, TimeSpan.FromDays(1)), BlockCause.DailyLimit);
            }
        }

        bool isAllowed = cause is null;
        if (extendedUntil is { } end && now < end && (!isAllowed || deadline < end))
        {
            // Playing may be allowed anyway when the extension ends, for example because a new day has started.
            RuleState after = Evaluate(rules, end, zone, isPlaying ? [.. played, new PlaySegment(now, end - now)] : played, isPlaying);
            isAllowed = true;
            (deadline, deadlineCause) = after.IsAllowed ? (after.Deadline, after.DeadlineCause) : (end, after.Cause);
        }

        return new RuleState(
            isAllowed, cause, deadline, deadlineCause, cause is null ? null : UnlockTime(), playedToday, dayLeft is null || weekLeft < dayLeft ? weekLeft : dayLeft);

        void Earliest(DateTimeOffset? time, BlockCause reason)
        {
            if (time is not null && (deadline is null || time < deadline))
            {
                (deadline, deadlineCause) = (time, reason);
            }
        }

        DateTimeOffset? UnlockTime()
        {
            foreach (TimeRange range in open)
            {
                DateTimeOffset start = range.Start > now ? range.Start : now;
                start = weekLeft == TimeSpan.Zero && start < nextWeek ? nextWeek : start;
                start = dayLeft == TimeSpan.Zero && start < nextDay ? nextDay : start;
                if (start < range.End)
                {
                    return start;
                }
            }

            return null;
        }
    }

    /// <summary>Returns how many extensions are left in the current day or week.</summary>
    /// <param name="rules">The rules in force.</param>
    /// <param name="now">The current time.</param>
    /// <param name="zone">The time zone of the schedule.</param>
    /// <param name="used">When extensions were used.</param>
    public static int ExtensionsLeft(RuleSet rules, DateTimeOffset now, TimeZoneInfo zone, IEnumerable<DateTimeOffset> used)
    {
        ArgumentNullException.ThrowIfNull(rules);
        DateTimeOffset start = rules.Extensions.Per == ExtensionPeriod.Week
            ? WeekStart(rules, now, zone)
            : PlayTime.StartOf(PlayTime.DayOf(now, zone, rules.DayStart), zone, rules.DayStart);
        return Math.Max(0, rules.Extensions.Count - used.Count(time => time >= start));
    }

    /// <summary>Returns the moment the current week started. Play time before it does not matter for the limits.</summary>
    public static DateTimeOffset WeekStart(RuleSet rules, DateTimeOffset now, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return PlayTime.StartOf(MondayOf(PlayTime.DayOf(now, zone, rules.DayStart)), zone, rules.DayStart);
    }

    private static DateOnly MondayOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    private static TimeSpan? Left(TimeSpan? limit, TimeSpan played) => limit is not { } value ? null : played < value ? value - played : TimeSpan.Zero;

    /// <summary>Returns when a limit is used up by playing without a break. A new day or week gives a new limit.</summary>
    private static DateTimeOffset? LimitEnd(TimeSpan? limit, TimeSpan? left, DateTimeOffset now, DateTimeOffset nextPeriod, TimeSpan period) =>
        limit is not { } value || left is not { } rest ? null
        : now + rest < nextPeriod ? now + rest
        : value < period ? nextPeriod + value
        : null;
}
