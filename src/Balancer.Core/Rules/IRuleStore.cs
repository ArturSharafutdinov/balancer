namespace Balancer.Core.Rules;

/// <summary>A moment when a session was extended.</summary>
/// <param name="UsedAt">When the user asked for it.</param>
/// <param name="Until">When the added time ends.</param>
public sealed record Extension(DateTimeOffset UsedAt, DateTimeOffset Until);

/// <summary>Keeps the rules and what happened because of them. Only the agent writes to it.</summary>
public interface IRuleStore
{
    RuleBook Load();

    /// <summary>Saves the rules. Older versions stay, so that past statistics can be compared with the limits of that time.</summary>
    void Save(RuleBook book, DateTimeOffset now);

    /// <summary>Returns extensions used since a moment, the oldest first.</summary>
    IReadOnlyList<Extension> FindExtensions(DateTimeOffset since);

    void AddExtension(Extension extension);

    /// <summary>Records an attempt to play during blocked time.</summary>
    /// <param name="time">When it happened.</param>
    /// <param name="program">What was started: a name of a game or a program.</param>
    /// <param name="cause">What blocked it.</param>
    void AddAttempt(DateTimeOffset time, string program, BlockCause cause);
}
