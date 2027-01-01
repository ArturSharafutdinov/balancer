namespace Balancer.Core.Rules;

/// <summary>Compares two versions of the rules.</summary>
public static class RulesComparison
{
    public static bool AreSame(RuleSet first, RuleSet second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return HasSameSchedule(first, second)
            && first.DailyLimit == second.DailyLimit
            && first.WeeklyLimit == second.WeeklyLimit
            && first.Warning == second.Warning
            && first.Extensions == second.Extensions
            && !Removed(first, second).Any()
            && !Removed(second, first).Any()
            && first.DayStart == second.DayStart
            && first.StartsWithWindows == second.StartsWithWindows;
    }

    /// <summary>Tells whether the new rules allow anything that the old ones do not, or make them easier to get around.</summary>
    public static bool IsLooser(RuleSet before, RuleSet after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        return WeekSchedule.IsLooser(before.Schedule, after.Schedule)
            || IsLooser(before.DailyLimit, after.DailyLimit)
            || IsLooser(before.WeeklyLimit, after.WeeklyLimit)
            || MostIn(ExtensionPeriod.Day, after.Extensions) > MostIn(ExtensionPeriod.Day, before.Extensions)
            || MostIn(ExtensionPeriod.Week, after.Extensions) > MostIn(ExtensionPeriod.Week, before.Extensions)
            || Removed(before, after).Any()
            // Moving the start of the day can give a new daily limit in the middle of the evening.
            || before.DayStart != after.DayStart
            || (before.StartsWithWindows && !after.StartsWithWindows);
    }

    /// <summary>An empty schedule and no schedule are opposites, so a difference in minutes is not enough.</summary>
    internal static bool HasSameSchedule(RuleSet first, RuleSet second) =>
        first.Schedule is null == second.Schedule is null && WeekSchedule.AreSame(first.Schedule, second.Schedule);

    /// <summary>Returns programs that are on the first list only.</summary>
    internal static IEnumerable<string> Removed(RuleSet first, RuleSet second) => first.Programs.Except(second.Programs, StringComparer.OrdinalIgnoreCase);

    private static bool IsLooser(TimeSpan? before, TimeSpan? after) => before is not null && (after is null || after > before);

    /// <summary>The most time that extensions can add within a period.</summary>
    private static TimeSpan MostIn(ExtensionPeriod period, ExtensionRules extensions) =>
        extensions.Count * extensions.Length * (period == ExtensionPeriod.Week && extensions.Per == ExtensionPeriod.Day ? 7 : 1);
}
