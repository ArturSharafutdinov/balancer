using Balancer.App.Localization;
using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Balancer.Core.Statistics;
using Balancer.Core.Timeline;

namespace Balancer.App.Controls;

/// <summary>A moment with a text above the timeline.</summary>
public sealed record TimelineMark(DateTime Time, string Text);

/// <summary>What the timeline shows.</summary>
/// <param name="Now">The current time.</param>
/// <param name="Open">Hours when playing is allowed.</param>
/// <param name="Sessions">Game sessions.</param>
/// <param name="IsBlockedAfterNow">Whether to label the rest of the day as blocked.</param>
public sealed record TimelineContent(DateTime Now, IReadOnlyList<TimelineSpan> Open, IReadOnlyList<TimelineSpan> Sessions, bool IsBlockedAfterNow = false)
{
    // A shorter session is thinner than a line.
    private static readonly TimeSpan s_shortestSession = TimeSpan.FromMinutes(1);

    /// <summary>When Steam unlocks and closes, in order.</summary>
    public IReadOnlyList<TimelineMark> Events { get; init; } = [];

    /// <summary>When the warning appears.</summary>
    public TimelineMark? Warning { get; init; }

    /// <summary>Whether to name allowed and blocked hours.</summary>
    public bool NamesHours { get; init; }

    /// <summary>How much time to show after the current moment at least.</summary>
    public TimeSpan TimeAfterNow { get; init; }

    /// <summary>The day, if the timeline must not go beyond it.</summary>
    public TimelineSpan? Day { get; init; }

    /// <summary>The timeline in words, for screen readers.</summary>
    public string Text => string.Join(". ",
    [
        Localizer.Current.Format("Timeline_Now", Localizer.Time(Now)),
        .. Events.Select(mark => mark.Text),
        .. Sessions.Select(session => $"{session.Name} {Localizer.Time(session.Start)} – {Localizer.Time(session.End)}"),
    ]);

    /// <summary>Shows one day with its sessions.</summary>
    public static TimelineContent Create(DayOverview day, IEnumerable<Session> sessions, DateTimeOffset now, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(day);
        return new TimelineContent(
            Local(now),
            [.. day.Open.Select(range => new TimelineSpan(Local(range.Start), Local(range.End)))],
            [
                .. sessions.Where(session => session.LastSeen.Wall > day.DayStart && session.Duration >= s_shortestSession)
                    .Select(session => new TimelineSpan(Local(session.Start > day.DayStart ? session.Start : day.DayStart), Local(session.LastSeen.Wall), session.Game.DisplayName)),
            ])
        {
            Day = new TimelineSpan(Local(day.DayStart), Local(day.DayEnd)),
        };

        DateTime Local(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, zone).DateTime;
    }
}
