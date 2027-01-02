using System.ComponentModel;
using Balancer.App.Controls;
using Balancer.App.Localization;
using Balancer.App.Rules;
using Balancer.Core.Statistics;

namespace Balancer.App.Statistics;

/// <summary>A line of the list of games.</summary>
public sealed record GameRow(string Game, string Played, string Sessions, string Average, string EndedByUser);

/// <summary>Time played within a period.</summary>
public sealed class StatisticsViewModel : INotifyPropertyChanged
{
    private const string Nothing = "–";

    private PlayHistory? _history;
    private StatisticsPeriod _period = StatisticsPeriod.ThisWeek;

    public event PropertyChangedEventHandler? PropertyChanged;

    private static Localizer Texts => Localizer.Current;

    public SummaryContent Summary { get; private set; } = SummaryContent.NotRead;

    public ChartContent? Chart { get; private set; }

    /// <summary>What a full bar of the chart means.</summary>
    public string Scale { get; private set; } = "";

    public IReadOnlyList<GameRow> Games { get; private set; } = [];

    public bool IsRead => _history is not null;

    public bool HasGames => Games.Count > 0;

    public bool IsEmpty => IsRead && !HasGames;

    public bool IsThisWeek
    {
        get => _period is StatisticsPeriod.ThisWeek;
        set => Choose(value, StatisticsPeriod.ThisWeek);
    }

    public bool IsLastMonth
    {
        get => _period is StatisticsPeriod.LastMonth;
        set => Choose(value, StatisticsPeriod.LastMonth);
    }

    /// <summary>Shows what the agent has recorded, or that it could not be read.</summary>
    public void Show(PlayHistory? history)
    {
        _history = history;
        Refresh();
    }

    /// <summary>Updates the texts, for example after the language has changed.</summary>
    public void Refresh()
    {
        (Summary, Chart, Scale, Games) = (SummaryContent.NotRead, null, "", []);
        if (_history is { } history)
        {
            PlayStatistics statistics = PlayStatistics.Create(_period, history.Sessions, history.Now, history.Zone, history.Rules.DayStart);
            (PlayTotal current, PlayTotal previous) = (statistics.Current, statistics.Previous);
            Summary = new SummaryContent(Texts.DurationParts(current.Played), Texts[IsThisWeek ? "Statistics_PlayedThisWeek" : "Statistics_PlayedLastMonth"], null,
            [
                new Figure(Texts["Statistics_Sessions"], Number(current.Sessions), Before(Number(previous.Sessions))),
                new Figure(Texts["Statistics_Average"], Average(current), Before(Average(previous))),
                new Figure(Texts["Statistics_EndedByUser"], Share(current), Before(Share(previous)), current.Ended == 0 ? null : (double)current.EndedByUser / current.Ended),
            ]);

            TimeSpan full = FullBar(statistics, history.Rules.DailyLimit);
            Scale = Texts.Format(full == history.Rules.DailyLimit ? "Statistics_FullBarLimit" : "Statistics_FullBar", Texts.Duration(full));
            Chart = new ChartContent([.. statistics.Days.Select(day => CreateDay(day, statistics.Today, full))], ShowsTips: IsLastMonth);
            Games = [.. statistics.Games.Select(game => new GameRow(game.Game.DisplayName, Texts.Duration(game.Total.Played), Number(game.Total.Sessions), Average(game.Total), Share(game.Total)))];
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    /// <summary>A full bar is the daily limit. Without a limit, or if some day was longer, it is the longest day in whole hours.</summary>
    private static TimeSpan FullBar(PlayStatistics statistics, TimeSpan? limit)
    {
        TimeSpan longest = statistics.Days.Max(day => day.Played);
        return limit is { } value && longest <= value ? value : TimeSpan.FromHours(Math.Max(1, Math.Ceiling(longest.TotalHours)));
    }

    private static string Number(int value) => value.ToString(Texts.Culture);

    private static string Average(PlayTotal total) => total.Average is { } average ? Texts.Duration(average) : Nothing;

    private static string Share(PlayTotal total) => total.Ended == 0 ? Nothing : Texts.Format("Statistics_Share", total.EndedByUser, total.Ended);

    private static string Before(string value) => Texts.Format("Statistics_Previous", value);

    private void Choose(bool isChosen, StatisticsPeriod period)
    {
        // The other button of the pair reports that it is not chosen any more.
        if (isChosen && _period != period)
        {
            _period = period;
            Refresh();
        }
    }

    private ChartDay CreateDay(DayTotal day, DateOnly today, TimeSpan full)
    {
        bool isAhead = day.Day > today, isPlayed = day.Played > TimeSpan.Zero;
        string weekday = Texts.Capitalize(day.Day.ToString("ddd", Texts.Culture)), date = day.Day.ToString("d MMM", Texts.Culture), played = Texts.Duration(day.Played);
        // In a month only Mondays have a date. The label of today needs the room of its neighbours.
        string name = IsThisWeek ? weekday
            : day.Day == today ? Texts["Statistics_Today"]
            : day.Day.DayOfWeek is DayOfWeek.Monday && today.DayNumber - day.Day.DayNumber > 2 ? date
            : "";
        return new ChartDay(
            name, IsLastMonth || isAhead ? "" : isPlayed ? played : "0", $"{weekday}, {date}", isAhead ? null : isPlayed ? played : Texts["Statistics_NotPlayed"], day.Played / full, day.Day == today);
    }
}
