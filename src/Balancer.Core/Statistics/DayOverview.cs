using Balancer.Core.Rules;
using Balancer.Core.Sessions;

namespace Balancer.Core.Statistics;

/// <summary>What matters most at the moment.</summary>
public enum OverviewStatus
{
    /// <summary>There is neither a schedule nor a limit, so nothing is ever blocked.</summary>
    NoRules,
    Allowed,
    Blocked,

    /// <summary>Nothing unlocks in the near future, because the schedule is empty.</summary>
    AlwaysBlocked,
}

/// <summary>The current day as the rules see it.</summary>
/// <param name="Status">What matters most at the moment.</param>
/// <param name="Time">How much can still be played today, or how long games stay blocked. Null without rules or if nothing unlocks.</param>
/// <param name="State">What the rules say at this moment.</param>
/// <param name="PlayedThisWeek">Time played since Monday.</param>
/// <param name="ExtensionsLeft">How many extensions can still be used.</param>
/// <param name="Open">Hours of this day when playing was, is or will be allowed. Empty without a schedule.</param>
/// <param name="IsLimitReached">Whether a limit blocks playing now.</param>
/// <param name="UnlocksAt">When playing becomes allowed, if it happens today.</param>
/// <param name="ClosesAt">When the current or the next allowed time ends, if it happens today.</param>
/// <param name="WarnsAt">When the warning appears, if a game is running and the warning is still ahead.</param>
/// <param name="DayStart">When this day started.</param>
/// <param name="DayEnd">When this day ends.</param>
public sealed record DayOverview(
    OverviewStatus Status, TimeSpan? Time, RuleState State, TimeSpan PlayedThisWeek, int ExtensionsLeft, IReadOnlyList<TimeRange> Open, bool IsLimitReached,
    DateTimeOffset? UnlocksAt, DateTimeOffset? ClosesAt, DateTimeOffset? WarnsAt, DateTimeOffset DayStart, DateTimeOffset DayEnd)
{
    /// <param name="rules">The rules in force.</param>
    /// <param name="now">The current time.</param>
    /// <param name="zone">The time zone of the schedule.</param>
    /// <param name="sessions">Sessions since the start of the week at least, continued up to now.</param>
    /// <param name="extensions">Extensions used since the day before the start of the week at least.</param>
    public static DayOverview Create(RuleSet rules, DateTimeOffset now, TimeZoneInfo zone, IReadOnlyCollection<Session> sessions, IReadOnlyCollection<Extension> extensions)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(extensions);
        bool isPlaying = sessions.Any(session => session.IsRunning(now)), isExtended = extensions.Any(extension => extension.Until > now);
        PlaySegment[] played = [.. sessions.SelectMany(session => session.Segments)];
        RuleState state = RuleEngine.Evaluate(rules, now, zone, played, isPlaying, extensions.Select(extension => (DateTimeOffset?)extension.Until).Max());
        DateOnly today = PlayTime.DayOf(now, zone, rules.DayStart), monday = PlayTime.MondayOf(today);
        DateTimeOffset dayStart = PlayTime.StartOf(today, zone, rules.DayStart), dayEnd = PlayTime.StartOf(today.AddDays(1), zone, rules.DayStart);
        TimeSpan playedThisWeek = PlayTime.ByDay(played, zone, rules.DayStart).Where(day => day.Key >= monday && day.Key <= today).Aggregate(TimeSpan.Zero, (sum, day) => sum + day.Value);
        bool isLimitReached = !state.IsAllowed && state.Cause is BlockCause.DailyLimit or BlockCause.WeeklyLimit;
        IReadOnlyList<TimeRange> open = OpenHours();

        bool hasRules = rules.Schedule is not null || rules.DailyLimit is not null || rules.WeeklyLimit is not null;
        (OverviewStatus status, TimeSpan? time) = state switch
        {
            _ when !hasRules => (OverviewStatus.NoRules, (TimeSpan?)null),
            { IsAllowed: true } => (OverviewStatus.Allowed, TimeLeft()),
            { UnlocksAt: { } unlocks } => (OverviewStatus.Blocked, unlocks - now),
            _ => (OverviewStatus.AlwaysBlocked, null),
        };

        DateTimeOffset? unlocksAt = state.UnlocksAt < dayEnd ? state.UnlocksAt : null, closesAt = null, warnsAt = null;
        if (state.IsAllowed && state.Deadline < dayEnd)
        {
            closesAt = state.Deadline;
            warnsAt = isPlaying && closesAt - rules.Warning > now ? closesAt - rules.Warning : null;
        }
        else if (unlocksAt is not null)
        {
            closesAt = open.Where(range => range.End > unlocksAt && range.End < dayEnd).Select(range => (DateTimeOffset?)range.End).FirstOrDefault();
        }

        return new DayOverview(
            status, time, state, playedThisWeek, RuleEngine.ExtensionsLeft(rules, now, zone, extensions.Select(extension => extension.UsedAt)), open, isLimitReached,
            unlocksAt, closesAt, warnsAt, dayStart, dayEnd);

        // The hours of the schedule with the extensions. Nothing stays open after a limit is used up.
        IReadOnlyList<TimeRange> OpenHours()
        {
            if (rules.Schedule is null)
            {
                return [];
            }

            IEnumerable<TimeRange> extended = extensions.Where(extension => extension.Until > dayStart)
                .Select(extension => new TimeRange(extension.UsedAt > dayStart ? extension.UsedAt : dayStart, extension.Until < dayEnd ? extension.Until : dayEnd));
            IReadOnlyList<TimeRange> ranges = WeekSchedule.Join(WeekSchedule.Between(rules.Schedule, dayStart, dayEnd, zone)
                .Select(range => range.Start < dayStart ? range with { Start = dayStart } : range).Concat(extended));
            DateTimeOffset? end = isLimitReached ? now : state.DeadlineCause is BlockCause.DailyLimit or BlockCause.WeeklyLimit ? state.Deadline : null;
            return end is not { } last ? ranges : [.. ranges.Where(range => range.Start < last).Select(range => range.End > last ? range with { End = last } : range)];
        }

        TimeSpan TimeLeft()
        {
            TimeSpan left = rules.Schedule is null
                ? dayEnd - now
                : open.Where(range => range.End > now).Aggregate(TimeSpan.Zero, (sum, range) => sum + (range.End - (range.Start > now ? range.Start : now)));
            left = state.LeftToday < left ? state.LeftToday.Value : left;
            // An extension adds time even if a limit is used up.
            DateTimeOffset end = state.Deadline < dayEnd ? state.Deadline.Value : dayEnd;
            return isExtended && end - now > left ? end - now : left;
        }
    }
}
