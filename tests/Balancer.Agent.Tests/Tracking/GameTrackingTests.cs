using Balancer.Agent.Tracking;
using Balancer.Core.Monitoring;
using Balancer.Core.Sessions;

namespace Balancer.Agent.Tests.Tracking;

public class GameTrackingTests
{
    private readonly MemoryStore _store = new();
    private readonly FakeComputer _environment = new();

    [Fact]
    public void A_game_closed_by_the_user_is_recorded()
    {
        GameTracking tracking = Create();
        List<bool> running = [];
        tracking.SessionChanged += running.Add;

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
        GameTracking tracking = Create();
        tracking.OnSteamEvent(new SteamEvent.GameStarted(999));

        Assert.Equal(new Game(GameSource.Steam, "999", null), Assert.Single(_store.Sessions).Game);
    }

    [Fact]
    public void Foreground_time_counts_only_programs_from_the_game_folder()
    {
        GameTracking tracking = Create();
        _environment.ForegroundProcessId = _environment.Start(@"C:\Games\TF2\bin\tf.exe");
        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        _environment.Pass(10);
        tracking.OnForegroundChanged(_environment.Start(@"C:\Games\TF2 Tools\tool.exe"));
        _environment.Pass(5);
        tracking.OnForegroundChanged(0);
        _environment.Pass(5);
        tracking.OnForegroundChanged(_environment.Start(@"c:\games\tf2\tf.exe"));
        _environment.Pass(1);
        tracking.OnSteamEvent(new SteamEvent.GameStopped(440));

        Assert.Equal(TimeSpan.FromMinutes(11), Assert.Single(_store.Sessions).Foreground);
    }

    [Fact]
    public void A_missed_change_of_the_active_window_is_noticed_at_the_next_save()
    {
        GameTracking tracking = Create();
        _environment.ForegroundProcessId = _environment.Start(FakeComputer.Tf2Path);
        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        _environment.ForegroundProcessId = _environment.Start(@"C:\Windows\System32\PickerHost.exe");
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
        _environment.Start(FakeComputer.Tf2Path);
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
        _environment.Start(FakeComputer.Tf2Path);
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

    [Fact]
    public void A_blocked_program_is_recorded_from_its_first_active_window_until_it_exits()
    {
        _environment.BlockedPrograms.Add(FakeComputer.MinecraftPath);
        GameTracking tracking = Create();
        int id = _environment.Start(FakeComputer.MinecraftPath);

        tracking.OnForegroundChanged(id);
        Assert.Equal("Minecraft", Assert.Single(tracking.Running).DisplayName);
        _environment.Pass(10);
        tracking.OnForegroundChanged(0);
        _environment.Pass(5);
        _environment.Exit(id);
        _environment.Pass(0);

        Session session = Assert.Single(_store.Sessions);
        Assert.Equal(new Game(GameSource.Executable, FakeComputer.MinecraftPath, "Minecraft"), session.Game);
        Assert.Equal(TimeSpan.FromMinutes(15), session.Duration);
        Assert.Equal(TimeSpan.FromMinutes(10), session.Foreground);
        Assert.Equal(SessionEndReason.User, session.EndReason);
        Assert.Empty(tracking.Running);
    }

    [Fact]
    public void A_steam_game_started_without_steam_is_recorded_as_the_same_game()
    {
        GameTracking tracking = Create();
        int id = _environment.Start(FakeComputer.Tf2Path);
        tracking.OnForegroundChanged(id);
        _environment.Pass(1);

        // Some games start Steam themselves.
        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        _environment.Pass(1);
        tracking.OnSteamEvent(new SteamEvent.GameStopped(440));
        Assert.NotNull(tracking.Current);
        _environment.Exit(id);
        _environment.Pass(0);

        Session session = Assert.Single(_store.Sessions);
        Assert.Equal(new Game(GameSource.Steam, "440", "Team Fortress 2"), session.Game);
        Assert.Equal(TimeSpan.FromMinutes(2), session.Duration);
    }

    [Fact]
    public void A_launcher_that_exits_does_not_end_the_session()
    {
        GameTracking tracking = Create();
        int launcher = _environment.Start(@"C:\Games\TF2\launcher.exe");
        tracking.OnForegroundChanged(launcher);
        _environment.Pass(1);
        int game = _environment.Start(FakeComputer.Tf2Path);
        _environment.Exit(launcher);
        _environment.Pass(9);
        Assert.Null(Assert.Single(_store.Sessions).EndReason);
        _environment.Exit(game);
        _environment.Pass(0);

        Assert.Equal(TimeSpan.FromMinutes(10), Assert.Single(_store.Sessions).Duration);
        Assert.Equal(SessionEndReason.User, _store.Sessions[0].EndReason);
    }

    [Fact]
    public void A_second_game_gets_its_session_when_the_first_one_ends()
    {
        _environment.BlockedPrograms.Add(FakeComputer.MinecraftPath);
        GameTracking tracking = Create();
        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        tracking.OnForegroundChanged(_environment.Start(FakeComputer.MinecraftPath));
        _environment.Pass(3);
        tracking.OnSteamEvent(new SteamEvent.GameStopped(440));
        _environment.Pass(2);
        tracking.Save();

        Assert.Equal(["Team Fortress 2", "Minecraft"], _store.Sessions.Select(s => s.Game.Name));
        Assert.Equal([3, 2], _store.Sessions.Select(s => s.Duration.TotalMinutes));
    }

    [Fact]
    public void After_a_restart_a_running_program_is_found_by_its_process()
    {
        _environment.BlockedPrograms.Add(FakeComputer.MinecraftPath);
        int id = _environment.Start(FakeComputer.MinecraftPath);
        _environment.Pass(1);
        GameTracking tracking = Create();
        tracking.OnForegroundChanged(id);
        _environment.Pass(5);
        tracking.Save();

        GameTracking restarted = Create();
        restarted.CloseAbandoned();
        _environment.Pass(5);
        restarted.Save();

        Assert.Equal(TimeSpan.FromMinutes(10), Assert.Single(_store.Sessions).Duration);
        Assert.Null(_store.Sessions[0].EndReason);
    }

    [Fact]
    public void A_game_that_may_not_be_played_has_no_session()
    {
        bool mayPlay = false;
        GameTracking tracking = Create();
        tracking.MayPlay = () => mayPlay;
        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        Assert.Empty(_store.Sessions);
        Assert.Single(tracking.Running);

        mayPlay = true;
        tracking.EnsureSession();
        Assert.Single(_store.Sessions);
    }

    [Fact]
    public void A_game_closed_by_the_agent_keeps_the_reason()
    {
        GameTracking tracking = Create();
        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        tracking.EndReason = SessionEndReason.DailyLimit;
        tracking.OnSteamEvent(new SteamEvent.GameStopped(440, ClientLost: true));
        tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        tracking.OnSteamEvent(new SteamEvent.GameStopped(440));

        Assert.Equal([SessionEndReason.DailyLimit, SessionEndReason.User], _store.Sessions.Select(s => s.EndReason!.Value));
    }

    private GameTracking Create() => new(_store, _environment, _environment);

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
