using System.ComponentModel;
using Balancer.App.Controls;
using Balancer.App.Localization;
using Balancer.App.Rules;
using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Balancer.Core.Statistics;

namespace Balancer.App.Overview;

/// <summary>A line of the list of sessions.</summary>
public sealed record SessionRow(string Game, string Started, string Played, string EndedBy, bool IsPlaying, bool IsEndedByUser);

/// <summary>The current day: how much can still be played, and what has been played.</summary>
public sealed class OverviewViewModel(SteamOfferViewModel steamOffer) : INotifyPropertyChanged
{
    private PlayHistory? _history;

    public event PropertyChangedEventHandler? PropertyChanged;

    private static Localizer Texts => Localizer.Current;

    public SteamOfferViewModel SteamOffer => steamOffer;

    public SummaryContent Summary { get; private set; } = SummaryContent.NotRead;

    public TimelineContent? Timeline { get; private set; }

    public IReadOnlyList<SessionRow> Sessions { get; private set; } = [];

    public bool HasSessions => Sessions.Count > 0;

    /// <summary>The list is empty because nothing has been played yet.</summary>
    public bool IsNew => _history is not null && Sessions.Count == 0;

    /// <summary>Whether to offer to set a schedule.</summary>
    public bool NeedsSchedule { get; private set; }

    /// <summary>Shows what the agent has recorded, or that it could not be read.</summary>
    public void Show(PlayHistory? history)
    {
        _history = history;
        Refresh();
    }

    /// <summary>Updates the texts, for example after the language has changed.</summary>
    public void Refresh()
    {
        (Summary, Timeline, Sessions, NeedsSchedule) = (SummaryContent.NotRead, null, [], false);
        if (_history is { } history)
        {
            DayOverview day = DayOverview.Create(history.Rules, history.Now, history.Zone, history.Sessions, history.Extensions);
            NeedsSchedule = day.Status is OverviewStatus.NoRules or OverviewStatus.AlwaysBlocked;
            Summary = Summarize(day, history.Rules);
            Timeline = CreateTimeline(day, history);
            Sessions = [.. history.Latest.Select(session => CreateRow(session, history))];
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    /// <summary>Tells who or what has ended a session.</summary>
    internal static string EndedBy(Session session, DateTimeOffset now) => session.IsRunning(now) ? Texts["Session_Playing"] : session.EndReason switch
    {
        SessionEndReason.User => Texts["Session_User"],
        SessionEndReason.Schedule => Texts["Section_Schedule"],
        SessionEndReason.DailyLimit => Texts["Rules_DailyLimit"],
        SessionEndReason.WeeklyLimit => Texts["Rules_WeeklyLimit"],
        _ => Texts["Session_Unknown"],
    };

    private static SummaryContent Summarize(DayOverview day, RuleSet rules)
    {
        // Seconds are rounded up, so that the time left and the clock add up to the time on the timeline.
        IReadOnlyList<DurationPart> time = day.Time is { } value ? Texts.DurationParts(TimeSpan.FromMinutes(Math.Ceiling(value.TotalMinutes)), withDays: day.Status is OverviewStatus.Blocked) : [];
        return day.Status switch
        {
            OverviewStatus.NoRules => new SummaryContent(time, Texts["Overview_NoSchedule"], Texts["Overview_NoScheduleNote"], []),
            OverviewStatus.AlwaysBlocked => new SummaryContent(time, Texts["Overview_AlwaysBlocked"], Texts["Overview_AlwaysBlockedNote"], []),
            _ => new SummaryContent(time, Texts[day.Status is OverviewStatus.Allowed ? "Overview_LeftToday" : "Overview_Unlocks"], null,
            [
                Limited("Overview_PlayedToday", day.State.PlayedToday, rules.DailyLimit),
                Limited("Overview_ThisWeek", day.PlayedThisWeek, rules.WeeklyLimit),
                rules.Extensions.Count == 0
                    ? new Figure(Texts["Rules_Extensions"], Texts["Rules_ExtensionNone"], "")
                    : new Figure(Texts["Rules_Extensions"], Texts.Format("Overview_ExtensionsLeft", day.ExtensionsLeft), Texts.Format("Overview_ExtensionLength", Texts.Duration(rules.Extensions.Length))),
            ]),
        };
    }

    private static Figure Limited(string name, TimeSpan played, TimeSpan? limit) => limit is { } value
        ? new Figure(Texts[name], Texts.Duration(played), Texts.Format("Overview_OfLimit", Texts.Duration(value)), Math.Min(1, played / value))
        : new Figure(Texts[name], Texts.Duration(played), Texts["Rules_NoLimit"]);

    private static TimelineContent CreateTimeline(DayOverview day, PlayHistory history)
    {
        TimelineContent timeline = TimelineContent.Create(day, history.Sessions, history.Now, history.Zone);
        return timeline with
        {
            Events = [.. new[] { Mark("Timeline_Unlocks", day.UnlocksAt), history.Rules.Schedule is null ? null : Mark("Timeline_Closes", day.ClosesAt) }.OfType<TimelineMark>()],
            Warning = Mark("Timeline_Warning", day.WarnsAt),
            NamesHours = history.Rules.Schedule is not null,
            TimeAfterNow = timeline.Open.Any(open => open.End > timeline.Now) ? TimeSpan.Zero : TimeSpan.FromHours(2.5),
        };

        TimelineMark? Mark(string key, DateTimeOffset? time)
        {
            if (time is not { } moment)
            {
                return null;
            }

            DateTime local = TimeZoneInfo.ConvertTime(moment, history.Zone).DateTime;
            return new TimelineMark(local, Texts.Format(key, Localizer.Time(local)));
        }
    }

    private static SessionRow CreateRow(Session session, PlayHistory history)
    {
        DateTime start = TimeZoneInfo.ConvertTime(session.Start, history.Zone).DateTime, today = TimeZoneInfo.ConvertTime(history.Now, history.Zone).Date;
        string clock = Localizer.Time(start);
        string started = start.Date == today ? Texts.Format("Session_Today", clock)
            : $"{(start.Date > today.AddDays(-7) ? Texts.Capitalize(start.ToString("ddd", Texts.Culture)) : start.ToString("d MMM", Texts.Culture))}, {clock}";
        return new SessionRow(
            session.Game.DisplayName, started, Texts.Duration(session.Duration), EndedBy(session, history.Now), session.IsRunning(history.Now), session.EndReason is SessionEndReason.User);
    }
}
