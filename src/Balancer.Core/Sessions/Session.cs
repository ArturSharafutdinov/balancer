namespace Balancer.Core.Sessions;

public enum GameSource
{
    Steam,
    Executable,
}

/// <summary>A game as the statistics know it.</summary>
/// <param name="Source">Where the game comes from.</param>
/// <param name="SourceId">The Steam application ID or the path of the executable.</param>
/// <param name="Name">The display name, or null if it is not known.</param>
public sealed record Game(GameSource Source, string SourceId, string? Name)
{
    /// <summary>The name, or the ID of a game whose name is not known.</summary>
    public string DisplayName => Name ?? SourceId;

    public bool IsSameAs(Game other) => other is not null && Source == other.Source && SourceId == other.SourceId;
}

/// <summary>Why a session ended.</summary>
public enum SessionEndReason
{
    /// <summary>The user closed the game.</summary>
    User,
    Schedule,
    DailyLimit,
    WeeklyLimit,

    /// <summary>The agent was not running or Steam crashed, so nobody saw how the game was closed.</summary>
    Unknown,
}

/// <summary>A moment on two clocks.</summary>
/// <param name="Wall">The date and time. The user, Windows and time servers can change it.</param>
/// <param name="Awake">Time since Windows started, without sleep. It only moves forward, so durations are measured with it.</param>
public readonly record struct Moment(DateTimeOffset Wall, TimeSpan Awake);

/// <summary>Play time without interruptions: inside a segment the computer did not sleep and the clock was not changed.</summary>
public sealed record PlaySegment(DateTimeOffset Start, TimeSpan Duration)
{
    public DateTimeOffset End => Start + Duration;
}

/// <summary>One run of a game.</summary>
/// <param name="Game">The game.</param>
/// <param name="Segments">Play time in order. There is always at least one segment.</param>
/// <param name="Foreground">How long the game window was active.</param>
/// <param name="LastSeen">When the session was last updated. For a finished session this is the end.</param>
/// <param name="EndReason">Why the session ended, or null while the game is running.</param>
public sealed record Session(Game Game, IReadOnlyList<PlaySegment> Segments, TimeSpan Foreground, Moment LastSeen, SessionEndReason? EndReason)
{
    // A game that is closed right after its start has not been played.
    private static readonly TimeSpan s_shortest = TimeSpan.FromMinutes(1);

    public DateTimeOffset Start => Segments[0].Start;

    /// <summary>Whether the game ran for less than a minute. Such a launch does not count as a session in the statistics.</summary>
    public bool IsTooShort => Duration < s_shortest;

    public TimeSpan Duration => Segments.Aggregate(TimeSpan.Zero, (sum, segment) => sum + segment.Duration);

    /// <summary>
    /// Tells whether a saved session is still running. The agent saves it regularly, so an old one was left
    /// by an agent that stopped together with the computer.
    /// </summary>
    public bool IsRunning(DateTimeOffset now) => EndReason is null && (now - LastSeen.Wall).Duration() <= SessionTracker.SavePeriod + TimeSpan.FromMinutes(1);

    /// <summary>Adds the time since the last save to a session that is still running. Other sessions stay as they are.</summary>
    public Session ContinueUntil(DateTimeOffset now)
    {
        TimeSpan unsaved = now - LastSeen.Wall;
        return !IsRunning(now) || unsaved <= TimeSpan.Zero
            ? this
            : this with
            {
                Segments = [.. Segments.SkipLast(1), Segments[^1] with { Duration = Segments[^1].Duration + unsaved }],
                LastSeen = new Moment(now, LastSeen.Awake + unsaved),
            };
    }
}
