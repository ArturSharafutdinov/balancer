using System.Diagnostics.CodeAnalysis;

namespace Balancer.Core.Rules;

/// <summary>A period of the week when playing is allowed. It can cross midnight.</summary>
/// <param name="Day">The day on which the interval starts.</param>
/// <param name="Start">The time of day when it starts.</param>
/// <param name="Length">How long it lasts, 24 hours at most.</param>
public sealed record ScheduleInterval(DayOfWeek Day, TimeSpan Start, TimeSpan Length);

public enum ExtensionPeriod
{
    Day,
    Week,
}

/// <summary>How often a running session can be extended. Unused extensions do not carry over.</summary>
/// <param name="Count">How many extensions there are in one period.</param>
/// <param name="Per">The period.</param>
/// <param name="Length">How much time one extension adds.</param>
public sealed record ExtensionRules(int Count, ExtensionPeriod Per, TimeSpan Length);

/// <summary>Everything that decides when playing is allowed.</summary>
/// <remarks>Do not compare rules with ==: the lists are compared by reference. Use <see cref="RulesComparison"/>.</remarks>
public sealed record RuleSet
{
    /// <summary>When playing is allowed. Null means that there is no schedule, and an empty list that playing is never allowed.</summary>
    public IReadOnlyList<ScheduleInterval>? Schedule { get; init; }

    /// <summary>Play time for one day, or null if it is not limited.</summary>
    public TimeSpan? DailyLimit { get; init; }

    /// <summary>Play time for one week, or null if it is not limited.</summary>
    public TimeSpan? WeeklyLimit { get; init; }

    /// <summary>How long before the end the warning appears.</summary>
    public TimeSpan Warning { get; init; } = TimeSpan.FromMinutes(10);

    public ExtensionRules Extensions { get; init; } = new(1, ExtensionPeriod.Week, TimeSpan.FromMinutes(30));

    /// <summary>Paths of the programs that are blocked together with Steam.</summary>
    public IReadOnlyList<string> Programs { get; init; } = [];

    /// <summary>The time of day when a new day starts for the limits. Weeks start at this time on Monday.</summary>
    public TimeSpan DayStart { get; init; } = TimeSpan.FromHours(6);

    public bool StartsWithWindows { get; init; } = true;

    /// <summary>Tells whether a program is on the list of blocked programs.</summary>
    public bool Blocks(string path) => Programs.Contains(path, StringComparer.OrdinalIgnoreCase);

    /// <summary>Checks rules that came from another process or a file.</summary>
    /// <param name="problem">What is wrong, if the result is false.</param>
    public bool IsValid([NotNullWhen(false)] out string? problem)
    {
        TimeSpan day = TimeSpan.FromDays(1);
        problem = this switch
        {
            { Schedule: { } schedule } when schedule.Any(i => i is null || !Enum.IsDefined(i.Day) || i.Start < TimeSpan.Zero || i.Start >= day || i.Length <= TimeSpan.Zero || i.Length > day)
                => "The schedule has an interval with a wrong time.",
            { DailyLimit: { } limit } when limit <= TimeSpan.Zero || limit > day => "The daily limit must be between 0 and 24 hours.",
            { WeeklyLimit: { } limit } when limit <= TimeSpan.Zero || limit > 7 * day => "The weekly limit must be between 0 and 168 hours.",
            _ when Warning < TimeSpan.Zero || Warning > day => "The warning time is wrong.",
            _ when Extensions is null || Extensions.Count < 0 || !Enum.IsDefined(Extensions.Per) || Extensions.Length <= TimeSpan.Zero || Extensions.Length > day
                => "The extensions are wrong.",
            _ when Programs is null || Programs.Any(path => !Path.IsPathFullyQualified(path ?? "") || path!.Contains('\0', StringComparison.Ordinal)) => "A program needs a full path.",
            _ when DayStart < TimeSpan.Zero || DayStart >= day => "The start of the day is wrong.",
            _ => null,
        };
        return problem is null;
    }
}
