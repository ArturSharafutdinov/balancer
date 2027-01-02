using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Input;
using Balancer.App.Localization;
using Balancer.App.Rules;
using Balancer.Core.Rules;

namespace Balancer.App.Schedule;

/// <summary>An allowed period on the grid. Its times are minutes since the start of the day of the grid.</summary>
public sealed class ScheduleWindow(ScheduleDay day, int from, int to) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public ScheduleDay Day => day;

    public int From { get; private set; } = from;

    public int To { get; private set; } = to;

    public bool IsSelected { get; private set; }

    public string Text => $"{Clock(From)} – {Clock(To)}";

    /// <summary>The name for screen readers.</summary>
    public string AccessibleName => Localizer.Current.Format("Schedule_Window", day.FullName, Clock(From), Clock(To));

    internal static string Clock(int minutes) => Localizer.Clock(ScheduleDays.Start + TimeSpan.FromMinutes(minutes));

    internal void Move(int from, int to)
    {
        (From, To) = (from, to);
        Refresh();
    }

    internal void Select(bool isSelected)
    {
        IsSelected = isSelected;
        Refresh();
    }

    internal void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}

/// <summary>A row of the grid.</summary>
public sealed class ScheduleDay(DayOfWeek day) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public DayOfWeek Day => day;

    /// <summary>Allowed periods in order.</summary>
    public ObservableCollection<ScheduleWindow> Windows { get; } = [];

    public bool IsToday { get; private set; }

    public string FullName => Localizer.Current.Capitalize(Localizer.Current.Culture.DateTimeFormat.GetDayName(day));

    public string Name
    {
        get
        {
            string name = Localizer.Current.Capitalize(Localizer.Current.Culture.DateTimeFormat.GetAbbreviatedDayName(day));
            return IsToday ? Localizer.Current.Format("Schedule_Today", name) : name;
        }
    }

    internal void Refresh(DayOfWeek today)
    {
        IsToday = day == today;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        foreach (ScheduleWindow window in Windows)
        {
            window.Refresh();
        }
    }
}

/// <summary>Which part of a period the mouse holds.</summary>
public enum DragPart
{
    Start,
    Whole,
    End,
}

/// <summary>The Schedule page: a week where allowed hours are drawn with the mouse or typed.</summary>
public sealed partial class ScheduleViewModel : RulesPage
{
    /// <summary>Periods drawn with the mouse start and end at quarters of an hour.</summary>
    private const int Step = 15;

    private const int Shortest = 30;
    private Drag? _drag;
    private string? _typedFrom, _typedTo;
    // Without hours this means no schedule. Otherwise it is an empty one, which blocks everything.
    private bool _startsFromNoSchedule = true;

    public ScheduleViewModel(AgentRules rules)
        : base(rules)
    {
        Remove = new ActionCommand(RemoveSelected);
        RemoveSchedule = new ActionCommand(RemoveAll);
        Refresh();
    }

    /// <param name="Day">The row.</param>
    /// <param name="Window">The period, or null until the mouse has moved far enough to draw a new one.</param>
    /// <param name="Part">What the mouse holds. Not used for a new period.</param>
    /// <param name="IsNew">Whether the period is being drawn.</param>
    /// <param name="Origin">Where the mouse was pressed.</param>
    /// <param name="From">The start at that moment.</param>
    /// <param name="To">The end at that moment.</param>
    /// <param name="Room">Free time around the period.</param>
    private sealed record Drag(ScheduleDay Day, ScheduleWindow? Window, DragPart Part, bool IsNew, double Origin, int From, int To, DayWindow Room);

    public IReadOnlyList<ScheduleDay> Days { get; } = [.. ScheduleDays.Week.Select(day => new ScheduleDay(day))];

    public ScheduleWindow? Selected { get; private set; }

    public bool HasSelected => Selected is not null;

    public string SelectedDay => Selected?.Day.FullName ?? "";

    /// <summary>The start of the selected period as the user types it. It takes effect in <see cref="CommitTimes"/>.</summary>
    public string FromText
    {
        get => _typedFrom ?? (Selected is { } window ? ScheduleWindow.Clock(window.From) : "");
        set => _typedFrom = value;
    }

    public string ToText
    {
        get => _typedTo ?? (Selected is { } window ? ScheduleWindow.Clock(window.To) : "");
        set => _typedTo = value;
    }

    public ICommand Remove { get; }

    /// <summary>Goes back to no schedule at all, when games run at any time.</summary>
    public ICommand RemoveSchedule { get; }

    public bool CanRemoveSchedule => CanEdit && Before.Schedule is not null && After.Schedule is not null;

    public override string Name => Texts["Section_Schedule"];

    public string Note => Texts[After.Schedule switch
    {
        null => "Schedule_None",
        [] => "Schedule_Empty",
        _ => "Schedule_Note",
    }];

    protected override string OldRulesText => Texts["Schedule_Old"];

    protected override string NewRulesText => Texts["Schedule_Saved"];

    public void Select(ScheduleWindow? window)
    {
        if (window == Selected)
        {
            return;
        }

        Selected?.Select(false);
        Selected = window;
        _typedFrom = _typedTo = null;
        window?.Select(true);
        Refresh();
    }

    /// <summary>Starts to move or resize a period.</summary>
    /// <param name="window">The period.</param>
    /// <param name="part">What the mouse holds.</param>
    /// <param name="minute">Where the mouse is.</param>
    public void BeginDrag(ScheduleWindow window, DragPart part, double minute)
    {
        ArgumentNullException.ThrowIfNull(window);
        Select(window);
        _drag = new Drag(window.Day, window, part, false, minute, window.From, window.To, Room(window.Day, window, window.From, window.To));
    }

    /// <summary>Starts to draw a new period in free time.</summary>
    public void BeginDrag(ScheduleDay day, double minute)
    {
        ArgumentNullException.ThrowIfNull(day);
        Select(null);
        int start = Snap(minute);
        _drag = new Drag(day, null, DragPart.End, true, minute, start, start, Room(day, null, start, start));
    }

    public void DragTo(double minute)
    {
        if (_drag is not { } drag)
        {
            return;
        }

        (int from, int to) = (drag.From, drag.To);
        int by = Snap(minute - drag.Origin);
        if (drag.IsNew)
        {
            // A click without a movement does not draw anything.
            if ((drag.Window is null && Math.Abs(minute - drag.Origin) < Step / 2.0) || drag.Room.To - drag.Room.From < Shortest)
            {
                return;
            }

            int point = Math.Clamp(Snap(minute), drag.Room.From, drag.Room.To);
            if (point >= from)
            {
                to = Math.Clamp(Math.Max(point, from + Shortest), drag.Room.From, drag.Room.To);
                from = Math.Min(from, to - Shortest);
            }
            else
            {
                from = Math.Clamp(Math.Min(point, to - Shortest), drag.Room.From, drag.Room.To);
                to = Math.Max(to, from + Shortest);
            }
        }
        else if (drag.Part is DragPart.Start)
        {
            from = Math.Max(drag.Room.From, Math.Min(from + by, to - Shortest));
        }
        else if (drag.Part is DragPart.End)
        {
            to = Math.Min(drag.Room.To, Math.Max(to + by, from + Shortest));
        }
        else
        {
            by = Math.Clamp(by, drag.Room.From - from, drag.Room.To - to);
            (from, to) = (from + by, to + by);
        }

        if (drag.Window is null)
        {
            ScheduleWindow window = new(drag.Day, from, to);
            _drag = drag with { Window = window };
            drag.Day.Windows.Insert(drag.Day.Windows.Count(other => other.From < from), window);
            Select(window);
            EditSchedule();
        }
        else if (drag.Window.From != from || drag.Window.To != to)
        {
            drag.Window.Move(from, to);
            _typedFrom = _typedTo = null;
            EditSchedule();
        }
    }

    public void EndDrag() => _drag = null;

    /// <summary>Applies the typed times. Times that are wrong or overlap another period are put back.</summary>
    public void CommitTimes()
    {
        if (Selected is not { } window || (_typedFrom is null && _typedTo is null))
        {
            return;
        }

        int? from = Parse(FromText, isEnd: false), to = Parse(ToText, isEnd: true);
        DayWindow room = Room(window.Day, window, window.From, window.To);
        _typedFrom = _typedTo = null;
        if (from >= room.From && to <= room.To && to - from >= Shortest && (from != window.From || to != window.To))
        {
            window.Move(from.Value, to.Value);
            EditSchedule();
        }
        else
        {
            Refresh();
        }
    }

    public void RemoveSelected()
    {
        if (Selected is { } window)
        {
            EndDrag();
            Select(null);
            window.Day.Windows.Remove(window);
            EditSchedule();
        }
    }

    private void RemoveAll()
    {
        EndDrag();
        Select(null);
        foreach (ScheduleDay day in Days)
        {
            day.Windows.Clear();
        }

        _startsFromNoSchedule = true;
        EditSchedule();
    }

    public override void Refresh()
    {
        DayOfWeek today = (Rules.Now - ScheduleDays.Start).DayOfWeek;
        foreach (ScheduleDay day in Days)
        {
            day.Refresh(today);
        }

        base.Refresh();
    }

    protected override RuleSet Copy(RuleSet source, RuleSet target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        return target with { Schedule = source.Schedule };
    }

    protected override IEnumerable<string> Describe(RuleSet before, RuleSet after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (before.Schedule is null && after.Schedule is not null)
        {
            // Compared with no schedule at all, the difference would be almost the whole week.
            yield return Texts.Format("Schedule_New", Texts.Duration(ScheduleDays.Compare([], after.Schedule).Added));
            yield break;
        }

        if (before.Schedule is not null && after.Schedule is null)
        {
            yield return Texts["Schedule_Removed"];
            yield break;
        }

        ScheduleDifference difference = ScheduleDays.Compare(before.Schedule, after.Schedule);
        if (difference.Days.Count == 0)
        {
            yield break;
        }

        string time = string.Join(", ",
        [
            .. difference.Added > TimeSpan.Zero ? ["+" + Texts.Duration(difference.Added)] : Array.Empty<string>(),
            .. difference.Removed > TimeSpan.Zero ? ["−" + Texts.Duration(difference.Removed)] : Array.Empty<string>(),
        ]);
        yield return difference.Days is [DayOfWeek day]
            ? Texts.Format("Schedule_ChangedDay", time, Days.Single(d => d.Day == day).FullName)
            : Texts.Format("Schedule_ChangedDays", time, difference.Days.Count);
    }

    protected override void OnDraftReplaced()
    {
        _startsFromNoSchedule = Draft.Schedule is null;
        if (RulesComparison.AreSame(new RuleSet { Schedule = ToSchedule() }, new RuleSet { Schedule = Draft.Schedule }))
        {
            return;
        }

        EndDrag();
        Select(null);
        foreach (ScheduleDay day in Days)
        {
            day.Windows.Clear();
            foreach (DayWindow window in ScheduleDays.Windows(Draft.Schedule ?? [], day.Day))
            {
                day.Windows.Add(new ScheduleWindow(day, window.From, window.To));
            }
        }
    }

    protected override void OnEditingEnded() => Select(null);

    private static int Snap(double minutes) => (int)Math.Round(minutes / Step, MidpointRounding.AwayFromZero) * Step;

    /// <summary>Returns the free time around a period, up to its neighbours or the edges of the day.</summary>
    private static DayWindow Room(ScheduleDay day, ScheduleWindow? window, int from, int to) => new(
        day.Windows.Where(other => other != window && other.To <= from).Select(other => other.To).DefaultIfEmpty(0).Max(),
        day.Windows.Where(other => other != window && other.From >= to).Select(other => other.From).DefaultIfEmpty(ScheduleDays.MinutesInDay).Min());

    /// <summary>Reads a time such as 18:30, 18.30 or 1830. Returns minutes since the start of the day of the grid.</summary>
    private static int? Parse(string text, bool isEnd)
    {
        if (TimeText().Match(text) is not { Success: true } match)
        {
            return null;
        }

        int hour = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), minute = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        if (hour > 24 || minute > 59)
        {
            return null;
        }

        int start = (int)ScheduleDays.Start.TotalMinutes, time = (hour % 24 * 60) + minute;
        // The same time can be the start of the day and its end.
        return time < start || (isEnd && time == start) ? time + ScheduleDays.MinutesInDay - start : time - start;
    }

    [GeneratedRegex(@"^\s*(\d{1,2})[:.]?(\d{2})\s*$")]
    private static partial Regex TimeText();

    private void EditSchedule() => Edit(Draft with { Schedule = ToSchedule() });

    private ScheduleInterval[]? ToSchedule()
    {
        ScheduleInterval[] intervals = [.. Days.SelectMany(day => day.Windows.Select(window => ScheduleDays.ToInterval(day.Day, new DayWindow(window.From, window.To))))];
        // Removing the first drawn period must not turn "no schedule" into "never".
        return intervals.Length == 0 && _startsFromNoSchedule ? null : intervals;
    }
}
