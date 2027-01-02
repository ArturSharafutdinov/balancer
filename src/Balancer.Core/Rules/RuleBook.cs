namespace Balancer.Core.Rules;

/// <summary>A saved change that waits because it loosens the rules.</summary>
/// <param name="Id">Identifies the change.</param>
/// <param name="EffectiveAt">When it takes effect.</param>
/// <param name="Before">The rules that the user changed.</param>
/// <param name="After">The same rules after the change. Only the differences are applied.</param>
public sealed record RuleChange(Guid Id, DateTimeOffset EffectiveAt, RuleSet Before, RuleSet After);

/// <summary>The rules in force and the changes that wait for their time.</summary>
/// <param name="Current">The rules in force, or null until the user sets them. Without rules nothing is blocked.</param>
/// <param name="Pending">Waiting changes, the earliest first.</param>
/// <param name="Earlier">The groups that were set up in earlier versions of the rules.</param>
/// <param name="FirstSavedAt">When the user saved rules for the first time.</param>
public sealed record RuleBook(RuleSet? Current, IReadOnlyList<RuleChange> Pending, RuleGroups Earlier = RuleGroups.None, DateTimeOffset? FirstSavedAt = null)
{
    /// <summary>How long a change that loosens the rules waits.</summary>
    public static readonly TimeSpan Delay = TimeSpan.FromHours(24);

    /// <summary>How long after the first rules the other groups can still be set up without waiting.</summary>
    public static readonly TimeSpan SetUpTime = TimeSpan.FromHours(24);

    public static RuleBook Empty { get; } = new(null, []);

    /// <summary>The groups the user has set up at least once. Going back to the defaults does not change this, so the first setup cannot be repeated.</summary>
    public RuleGroups SetUp => Current is { } rules ? Earlier | RulesComparison.SetUpIn(rules) : Earlier;

    /// <summary>The rules after all waiting changes have taken effect, or null until the user sets them.</summary>
    public RuleSet? Planned => ApplyDue(DateTimeOffset.MaxValue).Current;

    /// <summary>
    /// Saves a change. Stricter rules apply at once. If anything becomes looser, the whole change waits for 24 hours.
    /// The first setup of each group applies at once, if it happens within 24 hours after the first rules.
    /// </summary>
    /// <param name="before">The rules the user saw. They can be older than <see cref="Current"/>, and only what the user changed is applied.</param>
    /// <param name="after">The rules the user saved.</param>
    /// <param name="now">The current time.</param>
    public RuleBook Save(RuleSet before, RuleSet after, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        RuleBook book = ApplyDue(now);
        if (book.Current is not { } current)
        {
            return book with { Current = after, FirstSavedAt = now };
        }

        // The latest decision about a setting replaces the earlier ones that still wait.
        RuleChange[] pending = [.. book.Pending.Select(change => Supersede(change, before, after)).Where(change => !RulesComparison.AreSame(change.Before, change.After))];
        RuleSet changed = Apply(before, after, current);
        // Without a limit, an unused first setup could be kept for the moment when the user wants to get around the rules.
        RuleGroups settled = now - book.FirstSavedAt >= SetUpTime ? RuleGroups.All : book.SetUp;
        return RulesComparison.IsLooser(current, changed, settled)
            ? book with { Pending = [.. pending, new RuleChange(Guid.NewGuid(), now + Delay, before, after)] }
            : book with { Current = changed, Pending = pending, Earlier = book.SetUp };
    }

    /// <summary>Cancels a waiting change. Does nothing if it has already been applied or cancelled.</summary>
    public RuleBook Cancel(Guid id) => this with { Pending = [.. Pending.Where(change => change.Id != id)] };

    /// <summary>Applies the changes whose time has come. Returns the same object if there are none.</summary>
    public RuleBook ApplyDue(DateTimeOffset now)
    {
        if (Current is not { } rules || Pending.All(change => change.EffectiveAt > now))
        {
            return this;
        }

        foreach (RuleChange change in Pending.Where(change => change.EffectiveAt <= now).OrderBy(change => change.EffectiveAt))
        {
            rules = Apply(change.Before, change.After, rules);
        }

        return this with { Current = rules, Pending = [.. Pending.Where(change => change.EffectiveAt > now)], Earlier = SetUp };
    }

    /// <summary>Makes the same change to other rules.</summary>
    private static RuleSet Apply(RuleSet before, RuleSet after, RuleSet target) => new()
    {
        Schedule = RulesComparison.HasSameSchedule(before, after) ? target.Schedule : after.Schedule,
        DailyLimit = before.DailyLimit == after.DailyLimit ? target.DailyLimit : after.DailyLimit,
        WeeklyLimit = before.WeeklyLimit == after.WeeklyLimit ? target.WeeklyLimit : after.WeeklyLimit,
        Warning = before.Warning == after.Warning ? target.Warning : after.Warning,
        Extensions = before.Extensions == after.Extensions ? target.Extensions : after.Extensions,
        Programs = [.. target.Programs.Except(RulesComparison.Removed(before, after), StringComparer.OrdinalIgnoreCase)
            .Union(RulesComparison.Removed(after, before), StringComparer.OrdinalIgnoreCase)],
        DayStart = before.DayStart == after.DayStart ? target.DayStart : after.DayStart,
        StartsWithWindows = before.StartsWithWindows == after.StartsWithWindows ? target.StartsWithWindows : after.StartsWithWindows,
    };

    /// <summary>Removes from a waiting change everything that the new change sets as well.</summary>
    private static RuleChange Supersede(RuleChange change, RuleSet before, RuleSet after)
    {
        string[] touched = [.. RulesComparison.Removed(before, after), .. RulesComparison.Removed(after, before)];
        return change with { Before = Without(change.Before), After = Without(change.After) };

        RuleSet Without(RuleSet rules) => Apply(before, after, rules) with { Programs = [.. rules.Programs.Except(touched, StringComparer.OrdinalIgnoreCase)] };
    }
}
