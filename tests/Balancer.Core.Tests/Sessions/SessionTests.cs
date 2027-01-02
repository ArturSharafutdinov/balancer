using Balancer.Core.Sessions;

namespace Balancer.Core.Tests.Sessions;

public class SessionTests
{
    private static readonly DateTimeOffset s_start = new(2027, 1, 14, 19, 25, 0, TimeSpan.FromHours(3));

    [Theory]
    [InlineData(4, true)]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void A_session_is_running_while_the_agent_saves_it(int minutes, bool expected)
    {
        Assert.Equal(expected, Saved(null).IsRunning(s_start.AddMinutes(30 + minutes)));
    }

    [Fact]
    public void A_finished_session_is_not_running()
    {
        Assert.False(Saved(SessionEndReason.User).IsRunning(s_start.AddMinutes(31)));
    }

    [Fact]
    public void A_running_session_continues_after_the_last_save()
    {
        Session session = Saved(null).ContinueUntil(s_start.AddMinutes(33));

        Assert.Equal(TimeSpan.FromMinutes(33), session.Duration);
        Assert.Equal(s_start.AddMinutes(33), session.LastSeen.Wall);
        Assert.Equal(TimeSpan.FromMinutes(93), session.LastSeen.Awake);
    }

    [Theory]
    [InlineData(SessionEndReason.User, 33)]
    [InlineData(null, 60)]
    [InlineData(null, 29)]
    public void Other_sessions_stay_as_they_are(SessionEndReason? reason, int minutes)
    {
        Session session = Saved(reason);

        Assert.Same(session, session.ContinueUntil(s_start.AddMinutes(minutes)));
    }

    [Fact]
    public void A_game_without_a_name_shows_its_id()
    {
        Assert.Equal("1145350", new Game(GameSource.Steam, "1145350", null).DisplayName);
        Assert.Equal("Hades II", new Game(GameSource.Steam, "1145350", "Hades II").DisplayName);
    }

    private static Session Saved(SessionEndReason? reason) => new(
        new Game(GameSource.Steam, "1", "Hades II"), [new PlaySegment(s_start, TimeSpan.FromMinutes(30))], TimeSpan.Zero, new Moment(s_start.AddMinutes(30), TimeSpan.FromMinutes(90)), reason);
}
