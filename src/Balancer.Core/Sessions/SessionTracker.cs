namespace Balancer.Core.Sessions;

/// <summary>Measures the running game session and saves it. Knows nothing about Windows: the caller supplies the time.</summary>
public sealed class SessionTracker(ISessionStore store)
{
    /// <summary>How often the agent saves a running session.</summary>
    public static readonly TimeSpan SavePeriod = TimeSpan.FromMinutes(5);

    // Time servers move the clock by less than this. A larger difference means sleep or a manual change.
    private static readonly TimeSpan s_tolerance = TimeSpan.FromSeconds(2);

    private long _id;
    private bool _isForeground;

    /// <summary>The running session, or null if no game is running.</summary>
    public Session? Current { get; private set; }

    /// <summary>The ID of the running session in the store, or null if no game is running.</summary>
    public long? CurrentId => Current is null ? null : _id;

    /// <summary>Returns the running session as it is at a moment, without changing or saving it.</summary>
    public Session? At(Moment now) => Current is null ? null : Advance(Current, now);

    /// <summary>Starts a session. A session that is still running is finished first.</summary>
    public void Start(Game game, Moment now, bool isForeground)
    {
        Stop(now, SessionEndReason.Unknown);
        _isForeground = isForeground;
        Current = new Session(game, [new PlaySegment(now.Wall, TimeSpan.Zero)], TimeSpan.Zero, now, null);
        _id = store.Add(Current);
    }

    /// <summary>
    /// Continues a session after the agent was restarted while the game kept running. Both moments must belong
    /// to the same run of Windows, otherwise <see cref="Moment.Awake"/> cannot be compared.
    /// </summary>
    public void Resume(long id, Session session, Moment now, bool isForeground)
    {
        ArgumentNullException.ThrowIfNull(session);
        Stop(now, SessionEndReason.Unknown);
        _id = id;
        _isForeground = false;
        Current = session with { EndReason = null };
        Mark(now);
        _isForeground = isForeground;
    }

    /// <summary>
    /// Counts the time since the last call and saves the session. Call it regularly, before and after sleep
    /// and after a clock change. Time asleep is not counted.
    /// </summary>
    public void Mark(Moment now)
    {
        if (Current is null)
        {
            return;
        }

        Current = Advance(Current, now);
        store.Update(_id, Current);
    }

    /// <summary>Tells whether the game window is active.</summary>
    public void SetForeground(bool isForeground, Moment now)
    {
        if (Current is null || isForeground == _isForeground)
        {
            return;
        }

        // Switching windows can be frequent, so the state is kept in memory until the next save.
        Current = Advance(Current, now);
        _isForeground = isForeground;
    }

    /// <summary>Finishes the session. Does nothing if no game is running.</summary>
    public void Stop(Moment now, SessionEndReason reason)
    {
        if (Current is null)
        {
            return;
        }

        store.Update(_id, Advance(Current, now) with { EndReason = reason });
        Current = null;
    }

    private Session Advance(Session session, Moment now)
    {
        TimeSpan awake = now.Awake - session.LastSeen.Awake;
        if (awake < TimeSpan.Zero)
        {
            awake = TimeSpan.Zero;
        }

        TimeSpan wall = now.Wall - session.LastSeen.Wall;
        PlaySegment last = session.Segments[^1];
        // The time since the last call belongs after the sleep or the clock change: the agent updates the session right before sleep.
        List<PlaySegment> segments = (wall - awake).Duration() <= s_tolerance
            ? [.. session.Segments.SkipLast(1), last with { Duration = last.Duration + awake }]
            : [.. session.Segments.Where(s => s.Duration > TimeSpan.Zero), new PlaySegment(now.Wall - awake, awake)];
        return session with
        {
            Segments = segments,
            Foreground = session.Foreground + (_isForeground ? awake : TimeSpan.Zero),
            LastSeen = now,
        };
    }
}
