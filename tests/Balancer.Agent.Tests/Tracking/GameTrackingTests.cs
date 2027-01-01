using Balancer.Agent.Tracking;
using Balancer.Core.Monitoring;
using Balancer.Core.Sessions;
using Balancer.Core.Steam;

namespace Balancer.Agent.Tests.Tracking;

public class GameTrackingTests
{
    private static readonly SteamApp s_app = new(440, "Team Fortress 2", @"C:\Games\TF2");
    private readonly MemoryStore _store = new();
    private readonly FakeEnvironment _environment = new();

    [Fact]
    public void A_game_closed_by_the_user_is_recorded()
    {
        GameTracking tracking = Create();
        List<bool> running = [];
        tracking.RunningChanged += running.Add;

        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        _environment.Pass(30);
        tracking.OnSteamEvent(new SteamEvent.GameStopped(440));

        Session session = Assert.Single(_store.Sessions);
        Assert.Equal("Team Fortress 2", session.Game.Name);
        Assert.Equal(TimeSpan.FromMinutes(30), session.Duration);
        Assert.Equal(SessionEndReason.User, session.EndReason);
        Assert.Equal([true, false], running);
    }

    [Fact]
    public void If_steam_disappears_the_reason_is_unknown()
    {
        GameTracking tracking = Create();
        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        tracking.OnSteamEvent(new SteamEvent.GameStopped(440, ClientLost: true));

        Assert.Equal(SessionEndReason.Unknown, Assert.Single(_store.Sessions).EndReason);
    }

    [Fact]
    public void A_game_that_is_not_installed_is_recorded_without_a_name()
    {
        GameTracking tracking = new(_store, _ => null, _environment);
        tracking.OnSteamEvent(new SteamEvent.GameStarted(999));

        Assert.Equal(new Game(GameSource.Steam, "999", null), Assert.Single(_store.Sessions).Game);
    }

    [Fact]
    public void Foreground_time_counts_only_programs_from_the_game_folder()
    {
        GameTracking tracking = Create();
        _environment.ForegroundPath = @"C:\Games\TF2\bin\tf.exe";
        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        _environment.Pass(10);
        tracking.OnForegroundChanged(@"C:\Games\TF2 Tools\tool.exe");
        _environment.Pass(5);
        tracking.OnForegroundChanged(null);
        _environment.Pass(5);
        tracking.OnForegroundChanged(@"c:\games\tf2\tf.exe");
        _environment.Pass(1);
        tracking.OnSteamEvent(new SteamEvent.GameStopped(440));

        Assert.Equal(TimeSpan.FromMinutes(11), Assert.Single(_store.Sessions).Foreground);
    }

    [Fact]
    public void A_missed_change_of_the_active_window_is_noticed_at_the_next_save()
    {
        GameTracking tracking = Create();
        _environment.ForegroundPath = @"C:\Games\TF2\tf.exe";
        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        _environment.ForegroundPath = @"C:\Windows\System32\PickerHost.exe";
        _environment.Pass(5);
        tracking.Save();
        _environment.Pass(20);
        tracking.OnSteamEvent(new SteamEvent.GameStopped(440));

        Assert.Equal(TimeSpan.FromMinutes(5), Assert.Single(_store.Sessions).Foreground);
    }

    [Fact]
    public void After_a_restart_the_running_game_keeps_its_session()
    {
        GameTracking tracking = Create();
        _environment.ProcessStartUtc = _environment.Now.Wall.UtcDateTime;
        _environment.Pass(1);
        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        _environment.Pass(10);
        tracking.Save();
        _environment.Pass(2);

        GameTracking restarted = Create();
        restarted.OnSteamEvent(new SteamEvent.GameStarted(440));
        restarted.CloseAbandoned();
        _environment.Pass(8);
        restarted.OnSteamEvent(new SteamEvent.GameStopped(440));

        Session session = Assert.Single(_store.Sessions);
        Assert.Equal(TimeSpan.FromMinutes(20), session.Duration);
        Assert.Equal(SessionEndReason.User, session.EndReason);
    }

    [Fact]
    public void After_a_power_failure_the_old_session_is_closed_at_the_last_save()
    {
        GameTracking tracking = Create();
        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        _environment.Pass(10);
        tracking.Save();

        _environment.RestartWindows();
        _environment.ProcessStartUtc = _environment.Now.Wall.UtcDateTime;
        _environment.Pass(1);
        GameTracking restarted = Create();
        restarted.OnSteamEvent(new SteamEvent.GameStarted(440));
        restarted.CloseAbandoned();

        Assert.Equal(2, _store.Sessions.Count);
        Assert.Equal(TimeSpan.FromMinutes(10), _store.Sessions[0].Duration);
        Assert.Equal(SessionEndReason.Unknown, _store.Sessions[0].EndReason);
        Assert.Null(_store.Sessions[1].EndReason);
    }

    [Fact]
    public void Without_a_running_game_the_old_session_is_closed()
    {
        Create().OnSteamEvent(new SteamEvent.GameStarted(440));

        Create().CloseAbandoned();

        Assert.Equal(SessionEndReason.Unknown, Assert.Single(_store.Sessions).EndReason);
    }

    private GameTracking Create() => new(_store, id => id == s_app.AppId ? s_app : null, _environment);

    private sealed class FakeEnvironment : IGameEnvironment
    {
        public Moment Now { get; private set; } = new(new DateTimeOffset(2027, 1, 14, 20, 0, 0, TimeSpan.Zero), TimeSpan.FromHours(3));

        public string? ForegroundPath { get; set; }

        public DateTime? ProcessStartUtc { get; set; }

        public DateTime? FindOldestStartUtc(string directory) => directory == s_app.InstallDirectory ? ProcessStartUtc : null;

        public void Pass(int minutes) => Now = new Moment(Now.Wall.AddMinutes(minutes), Now.Awake + TimeSpan.FromMinutes(minutes));

        public void RestartWindows() => Now = new Moment(Now.Wall.AddMinutes(5), TimeSpan.FromMinutes(1));
    }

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
