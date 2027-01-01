using Balancer.Core.Sessions;

namespace Balancer.Core.Tests.Sessions;

public class SessionTrackerTests
{
    private static readonly Game s_game = new(GameSource.Steam, "440", "Team Fortress 2");
    private readonly MemoryStore _store = new();
    private readonly SessionTracker _tracker;
    private Moment _now = new(new DateTimeOffset(2027, 1, 14, 20, 0, 0, TimeSpan.Zero), TimeSpan.FromHours(5));

    public SessionTrackerTests()
    {
        _tracker = new SessionTracker(_store);
    }

    private Session Saved => _store.Sessions[^1];

    [Fact]
    public void A_session_lasts_from_start_to_stop()
    {
        _tracker.Start(s_game, _now, isForeground: true);
        Play(90);
        _tracker.Stop(_now, SessionEndReason.User);

        Assert.Equal(TimeSpan.FromMinutes(90), Saved.Duration);
        Assert.Equal(SessionEndReason.User, Saved.EndReason);
        Assert.Single(Saved.Segments);
        Assert.Null(_tracker.Current);
    }

    [Fact]
    public void Regular_marks_save_progress_in_one_segment()
    {
        _tracker.Start(s_game, _now, isForeground: true);
        Play(5);
        _tracker.Mark(_now);
        Play(5);
        _tracker.Mark(_now);

        Assert.Equal(new PlaySegment(_now.Wall.AddMinutes(-10), TimeSpan.FromMinutes(10)), Assert.Single(Saved.Segments));
        Assert.Null(Saved.EndReason);
    }

    [Fact]
    public void Sleep_is_not_counted_and_splits_the_session()
    {
        DateTimeOffset start = _now.Wall;
        _tracker.Start(s_game, _now, isForeground: true);
        Play(30);
        _tracker.Mark(_now);
        _now = _now with { Wall = _now.Wall.AddHours(8) };
        _tracker.Mark(_now);
        Play(10);
        _tracker.Stop(_now, SessionEndReason.User);

        Assert.Equal(
            [new PlaySegment(start, TimeSpan.FromMinutes(30)), new PlaySegment(start.AddMinutes(510), TimeSpan.FromMinutes(10))],
            Saved.Segments);
        Assert.Equal(TimeSpan.FromMinutes(40), Saved.Foreground);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-3)]
    public void A_clock_change_does_not_affect_the_duration(int hours)
    {
        _tracker.Start(s_game, _now, isForeground: true);
        Play(20);
        _now = _now with { Wall = _now.Wall.AddHours(hours) };
        _tracker.Mark(_now);
        Play(20);
        _tracker.Stop(_now, SessionEndReason.User);

        Assert.Equal(TimeSpan.FromMinutes(40), Saved.Duration);
        Assert.Equal(_now.Wall, Saved.Segments[^1].End);
    }

    [Fact]
    public void A_small_clock_correction_keeps_one_segment()
    {
        _tracker.Start(s_game, _now, isForeground: true);
        Play(5);
        _now = _now with { Wall = _now.Wall.AddSeconds(1) };
        _tracker.Stop(_now, SessionEndReason.User);

        Assert.Single(Saved.Segments);
    }

    [Fact]
    public void Foreground_time_is_counted_only_while_the_game_is_active()
    {
        _tracker.Start(s_game, _now, isForeground: false);
        Play(1);
        _tracker.SetForeground(true, _now);
        Play(20);
        _tracker.SetForeground(false, _now);
        Play(9);
        _tracker.Stop(_now, SessionEndReason.User);

        Assert.Equal(TimeSpan.FromMinutes(20), Saved.Foreground);
        Assert.Equal(TimeSpan.FromMinutes(30), Saved.Duration);
    }

    [Fact]
    public void A_resumed_session_includes_the_time_without_the_agent()
    {
        _tracker.Start(s_game, _now, isForeground: true);
        Play(10);
        _tracker.Mark(_now);
        (long id, Session session) = Assert.Single(_store.FindUnfinished());

        Play(4);
        SessionTracker restarted = new(_store);
        restarted.Resume(id, session, _now, isForeground: true);
        Play(6);
        restarted.Stop(_now, SessionEndReason.User);

        Assert.Single(_store.Sessions);
        Assert.Equal(TimeSpan.FromMinutes(20), Saved.Duration);
        Assert.Equal(TimeSpan.FromMinutes(16), Saved.Foreground);
    }

    [Fact]
    public void Starting_another_game_finishes_the_first_one()
    {
        _tracker.Start(s_game, _now, isForeground: true);
        Play(10);
        _tracker.Start(new Game(GameSource.Steam, "570", "Dota 2"), _now, isForeground: true);

        Assert.Equal(2, _store.Sessions.Count);
        Assert.Equal(SessionEndReason.Unknown, _store.Sessions[0].EndReason);
        Assert.Null(_store.Sessions[1].EndReason);
    }

    [Fact]
    public void Without_a_game_nothing_is_saved()
    {
        _tracker.Mark(_now);
        _tracker.SetForeground(true, _now);
        _tracker.Stop(_now, SessionEndReason.User);

        Assert.Empty(_store.Sessions);
    }

    private void Play(int minutes) => _now = new Moment(_now.Wall.AddMinutes(minutes), _now.Awake + TimeSpan.FromMinutes(minutes));

    private sealed class MemoryStore : ISessionStore
    {
        public List<Session> Sessions { get; } = [];

        public long Add(Session session)
        {
            Sessions.Add(session);
            return Sessions.Count - 1;
        }

        public void Update(long id, Session session) => Sessions[(int)id] = session;

        public IReadOnlyList<(long Id, Session Session)> FindUnfinished() =>
            [.. Sessions.Select((s, i) => ((long)i, s)).Where(x => x.s.EndReason is null)];
    }
}
