using Balancer.Core.Sessions;

namespace Balancer.Core.Statistics;

public enum StatisticsPeriod
{
    /// <summary>From Monday to Sunday.</summary>
    ThisWeek,

    /// <summary>The last 30 days with today.</summary>
    LastMonth,
}

/// <summary>Sessions added up.</summary>
/// <param name="Played">Time played, with launches that were too short to count as sessions.</param>
/// <param name="Sessions">The number of sessions.</param>
/// <param name="EndedByUser">How many of them the user ended.</param>
/// <param name="Ended">How many of them ended in a known way.</param>
public sealed record PlayTotal(TimeSpan Played, int Sessions, int EndedByUser, int Ended)
{
    /// <summary>The part of the time that belongs to launches too short to count as sessions.</summary>
    public TimeSpan PlayedTooShort { get; init; }

    /// <summary>The average session, or null if there were none.</summary>
    public TimeSpan? Average => Sessions == 0 ? null : (Played - PlayedTooShort) / Sessions;
}

public sealed record DayTotal(DateOnly Day, TimeSpan Played);

public sealed record GameTotal(Game Game, PlayTotal Total);

/// <summary>Play time within a period, compared with the period before it.</summary>
/// <param name="Current">All sessions of the period.</param>
/// <param name="Previous">All sessions of the previous period of the same length.</param>
/// <param name="Days">Every day of the period. A week also has the days that are still ahead.</param>
/// <param name="Games">The games with at least one session in the period, the most played first.</param>
/// <param name="Today">The current day.</param>
public sealed record PlayStatistics(PlayTotal Current, PlayTotal Previous, IReadOnlyList<DayTotal> Days, IReadOnlyList<GameTotal> Games, DateOnly Today)
{
    private const int DaysInMonth = 30;

    /// <param name="period">The period.</param>
    /// <param name="sessions">Sessions since <see cref="Since"/>, continued up to now.</param>
    /// <param name="now">The current time.</param>
    /// <param name="zone">The time zone of the days.</param>
    /// <param name="dayStart">When a day starts.</param>
    public static PlayStatistics Create(StatisticsPeriod period, IReadOnlyCollection<Session> sessions, DateTimeOffset now, TimeZoneInfo zone, TimeSpan dayStart)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        DateOnly today = PlayTime.DayOf(now, zone, dayStart);
        (DateOnly first, int length) = period is StatisticsPeriod.ThisWeek ? (PlayTime.MondayOf(today), 7) : (today.AddDays(1 - DaysInMonth), DaysInMonth);
        (Session Session, IReadOnlyDictionary<DateOnly, TimeSpan> Days)[] days = [.. sessions.Select(session => (session, PlayTime.ByDay(session.Segments, zone, dayStart)))];

        (Session Session, TimeSpan Played)[] current = Between(first);
        return new PlayStatistics(
            Sum(current),
            Sum(Between(first.AddDays(-length))),
            [.. Enumerable.Range(0, length).Select(first.AddDays).Select(day => new DayTotal(day, days.Aggregate(TimeSpan.Zero, (sum, session) => sum + session.Days.GetValueOrDefault(day))))],
            [
                .. current.GroupBy(session => (session.Session.Game.Source, session.Session.Game.SourceId))
                    .Select(game => new GameTotal(game.Last().Session.Game, Sum(game)))
                    .Where(game => game.Total.Sessions > 0)
                    .OrderByDescending(game => game.Total.Played),
            ],
            today);

        // A session belongs to every period in which it was played, with its time within this period.
        (Session, TimeSpan)[] Between(DateOnly from) =>
        [
            .. days.Select(session => (session.Session, session.Days.Where(day => day.Key >= from && day.Key < from.AddDays(length)).Aggregate(TimeSpan.Zero, (sum, day) => sum + day.Value)))
                .Where(session => session.Item2 > TimeSpan.Zero),
        ];
    }

    /// <summary>Returns the moment since which sessions are needed for every period.</summary>
    public static DateTimeOffset Since(DateTimeOffset now, TimeZoneInfo zone, TimeSpan dayStart) =>
        PlayTime.StartOf(PlayTime.DayOf(now, zone, dayStart).AddDays(1 - (2 * DaysInMonth)), zone, dayStart);

    private static PlayTotal Sum(IEnumerable<(Session Session, TimeSpan Played)> sessions) => sessions.Aggregate(
        new PlayTotal(TimeSpan.Zero, 0, 0, 0),
        (total, session) => session.Session.IsTooShort
            ? total with { Played = total.Played + session.Played, PlayedTooShort = total.PlayedTooShort + session.Played }
            : new PlayTotal(
                total.Played + session.Played,
                total.Sessions + 1,
                total.EndedByUser + (session.Session.EndReason is SessionEndReason.User ? 1 : 0),
                total.Ended + (session.Session.EndReason is null or SessionEndReason.Unknown ? 0 : 1))
            { PlayedTooShort = total.PlayedTooShort });
}
