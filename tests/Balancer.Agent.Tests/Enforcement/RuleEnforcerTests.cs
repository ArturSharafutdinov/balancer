using Balancer.Agent.Enforcement;
using Balancer.Agent.Tracking;
using Balancer.Core.Commands;
using Balancer.Core.Monitoring;
using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Balancer.Data;
using Microsoft.Data.Sqlite;

namespace Balancer.Agent.Tests.Enforcement;

public sealed class RuleEnforcerTests : IDisposable
{
    private const int SteamId = 10;

    // The fake computer starts on Thursday at 20:00.
    private static readonly RuleSet s_evening = new() { Schedule = [new ScheduleInterval(DayOfWeek.Thursday, TimeSpan.FromHours(18), TimeSpan.FromHours(3))] };
    private static readonly RuleSet s_closed = new() { Schedule = [] };

    private readonly string _folder = Directory.CreateTempSubdirectory("balancer-tests-").FullName;
    private readonly SqliteConnection _database;
    private readonly RuleStore _rules;
    private readonly SessionStore _sessions;
    private readonly FakeComputer _computer = new();
    private GameTracking _tracking;
    private RuleEnforcer _enforcer;
    private int _gameId;

    public RuleEnforcerTests()
    {
        _database = Database.OpenForWriting(Path.Combine(_folder, "balancer.db"));
        _rules = new RuleStore(_database);
        _sessions = new SessionStore(_database);
        (_tracking, _enforcer) = Create();
        _computer.SteamAskedToExit = StopSteam;
    }

    public void Dispose()
    {
        _database.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Without_rules_nothing_is_closed_and_the_agent_sleeps()
    {
        StartAgent(null);
        StartSteam();
        StartGame();
        _computer.Pass(600);

        Assert.Empty(_computer.Log);
        Assert.Null(_computer.AlarmAt);
    }

    [Fact]
    public void Steam_started_outside_the_schedule_is_closed_with_a_window()
    {
        StartAgent(s_closed);

        StartSteam();
        _computer.Pass(1);

        Assert.Equal(["window Schedule Steam", "exit steam"], _computer.Log);
        Assert.Equal(["Steam Schedule"], Attempts());
        Assert.Null(_computer.AlarmAt);
    }

    [Fact]
    public void Steam_that_starts_with_windows_is_closed_silently()
    {
        StartAgent(s_closed);
        _computer.SteamStartedWithWindows = true;

        StartSteam();
        _computer.Pass(1);

        Assert.Equal(["exit steam"], _computer.Log);
        Assert.Empty(Attempts());
    }

    [Fact]
    public void Steam_that_does_not_react_is_ended()
    {
        StartAgent(s_closed);
        _computer.SteamAskedToExit = () => { };

        StartSteam();
        _computer.Pass(TimeSpan.FromSeconds(29));
        Assert.DoesNotContain("terminate steam.exe", _computer.Log);
        _computer.Pass(TimeSpan.FromSeconds(2));

        Assert.Equal("terminate steam.exe", _computer.Log[^1]);
    }

    [Fact]
    public void At_the_end_of_the_schedule_the_game_gets_a_warning_and_is_closed()
    {
        StartAgent(s_evening);
        StartSteam();
        StartGame();

        _computer.Pass(49);
        Assert.Empty(_computer.Log);
        _computer.Pass(1);
        Assert.Equal(["warning"], _computer.Log);
        _computer.Pass(9.9);
        Assert.True(_computer.IsWarningOpen);
        _computer.Pass(0.1);

        Assert.Equal(["warning", "close tf.exe", "window TimeUp Steam", "exit steam"], _computer.Log);
        Assert.False(_computer.IsWarningOpen);
        Assert.Empty(Attempts());
        Session session = Assert.Single(Sessions());
        Assert.Equal(SessionEndReason.Schedule, session.EndReason);
        Assert.Equal(60, session.Duration.TotalMinutes, 0.1);
    }

    [Fact]
    public void A_game_that_does_not_close_is_ended_after_30_seconds()
    {
        StartAgent(s_evening);
        StartSteam();
        StartGame(isStubborn: true);

        _computer.Pass(60);
        _computer.Pass(TimeSpan.FromSeconds(29));
        Assert.Equal(["warning", "close tf.exe"], _computer.Log);
        _computer.Pass(TimeSpan.FromSeconds(1));

        Assert.Equal(["warning", "close tf.exe", "terminate tf.exe", "window TimeUp Steam", "exit steam"], _computer.Log);
    }

    [Fact]
    public void A_game_closed_before_the_deadline_was_closed_by_the_user()
    {
        StartAgent(s_evening);
        StartSteam();
        StartGame();
        _computer.Pass(55);
        _computer.Exit(_gameId);
        StopGame();

        Assert.False(_computer.IsWarningOpen);
        Assert.Equal(SessionEndReason.User, Assert.Single(Sessions()).EndReason);

        // Steam itself is closed when the schedule ends.
        _computer.Pass(5);
        Assert.Equal(["warning", "window TimeUp Steam", "exit steam"], _computer.Log);
    }

    [Fact]
    public void A_game_started_shortly_before_the_end_gets_its_warning_at_once()
    {
        StartAgent(s_evening);
        StartSteam();
        _computer.Pass(56);

        StartGame();

        Assert.Equal(["warning"], _computer.Log);
    }

    [Fact]
    public void The_daily_limit_counts_earlier_sessions_and_the_running_one()
    {
        StartAgent(new RuleSet { DailyLimit = TimeSpan.FromHours(1) });
        StartSteam();
        StartGame();
        _computer.Pass(20);
        _computer.Exit(_gameId);
        StopGame();
        // Time without a game does not count.
        _computer.Pass(60);
        StartGame();

        _computer.Pass(29);
        Assert.Empty(_computer.Log);
        _computer.Pass(2);
        Assert.Equal(["warning"], _computer.Log);
        _computer.Pass(10);

        Assert.Equal(SessionEndReason.DailyLimit, Sessions()[^1].EndReason);
        Assert.Equal(60, Sessions().Sum(s => s.Duration.TotalMinutes), 0.1);

        // Starting Steam again today is an attempt.
        _computer.Log.Clear();
        StartSteam();
        Assert.Contains("window DailyLimit Steam", _computer.Log);
        Assert.Equal(["Steam DailyLimit"], Attempts());
    }

    [Fact]
    public void An_extension_moves_the_end_and_gives_another_warning()
    {
        StartAgent(s_evening);
        StartSteam();
        StartGame();
        _computer.Pass(55);

        AgentReply reply = _enforcer.Execute(new AgentRequest(AgentCommand.Extend));

        Assert.Null(reply.Problem);
        Assert.Equal(0, reply.ExtensionsLeft);
        Assert.Equal(_computer.Now.Wall.AddMinutes(35), reply.Deadline);
        // The open card shows the new time itself.
        Assert.True(_computer.IsWarningOpen);
        _computer.IsWarningOpen = false;
        _computer.Pass(24);
        Assert.Equal(["warning"], _computer.Log);
        _computer.Pass(1);
        Assert.Equal(["warning", "warning"], _computer.Log);
        _computer.Pass(10);
        Assert.Equal("exit steam", _computer.Log[^1]);
        Assert.Equal(90, Assert.Single(Sessions()).Duration.TotalMinutes, 0.1);
    }

    [Fact]
    public void A_card_that_stays_open_after_an_extension_is_not_shown_twice()
    {
        StartAgent(s_evening);
        StartSteam();
        StartGame();
        _computer.Pass(55);
        _enforcer.Execute(new AgentRequest(AgentCommand.Extend));
        _computer.Pass(30);

        Assert.Equal(["warning"], _computer.Log);
        Assert.True(_computer.IsWarningOpen);
    }

    [Fact]
    public void Only_a_running_game_can_be_extended_and_only_as_often_as_allowed()
    {
        StartAgent(s_evening);
        Assert.NotNull(Extend().Problem);
        StartSteam();
        StartGame();
        // The warning has not been shown yet.
        Assert.NotNull(Extend().Problem);

        _computer.Pass(55);
        Assert.Null(Extend().Problem);
        _computer.Pass(30);
        Assert.NotNull(Extend().Problem);

        AgentReply Extend() => _enforcer.Execute(new AgentRequest(AgentCommand.Extend));
    }

    [Fact]
    public void An_extension_survives_a_restart_of_the_agent()
    {
        StartAgent(s_evening);
        StartSteam();
        StartGame();
        _computer.Pass(55);
        _enforcer.Execute(new AgentRequest(AgentCommand.Extend));
        _tracking.Save();

        (_tracking, _enforcer) = Create();
        StartSteam();
        _tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        _enforcer.Start();
        _computer.Pass(20);

        Assert.DoesNotContain("exit steam", _computer.Log);
        Assert.Single(Sessions());
    }

    [Fact]
    public void A_restart_after_the_deadline_is_not_an_attempt()
    {
        StartAgent(s_evening);
        StartSteam();
        StartGame();
        _computer.Pass(40);
        _tracking.Save();

        // The agent is being updated.
        (_tracking, _enforcer) = Create();
        StartSteam();
        _tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
        _computer.Pass(25);
        _enforcer.Start();

        Assert.Contains("window TimeUp Steam", Settle());
        Assert.Empty(Attempts());
    }

    [Fact]
    public void Stricter_rules_apply_to_the_running_game_at_once()
    {
        StartAgent(s_evening);
        StartSteam();
        StartGame();

        AgentReply reply = Save(s_evening, s_closed);

        Assert.Null(reply.Problem);
        Assert.Equal(["close tf.exe", "window TimeUp Steam", "exit steam"], Settle());
    }

    [Fact]
    public void Looser_rules_apply_after_24_hours_without_another_event()
    {
        RuleSet all = new();
        StartAgent(s_closed);
        Save(s_closed, all);
        Assert.Single(_rules.Load().Pending);
        StartSteam();
        Settle();
        Assert.Contains("exit steam", _computer.Log);
        _computer.Log.Clear();

        _computer.Pass(24 * 60);
        Assert.Empty(_rules.Load().Pending);
        StartSteam();

        Assert.Empty(Settle());
    }

    [Fact]
    public void A_waiting_change_is_cancelled_by_its_id()
    {
        StartAgent(s_closed);
        Save(s_closed, new RuleSet());

        _enforcer.Execute(new AgentRequest(AgentCommand.Cancel, Change: _rules.Load().Pending[0].Id));

        Assert.Empty(_rules.Load().Pending);
        Assert.Null(_computer.AlarmAt);
    }

    [Fact]
    public void Wrong_or_incomplete_commands_change_nothing()
    {
        StartAgent(s_evening);

        Assert.Contains("limit", Save(s_evening, s_evening with { DailyLimit = TimeSpan.FromHours(-1) }).Problem, StringComparison.Ordinal);
        string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Assert.NotNull(Save(s_evening, s_evening with { Programs = [explorer] }).Problem);
        Assert.NotNull(_enforcer.Execute(new AgentRequest(AgentCommand.Save)).Problem);
        Assert.NotNull(_enforcer.Execute(new AgentRequest(AgentCommand.Cancel)).Problem);

        Assert.True(RulesComparison.AreSame(s_evening, _rules.Load().Current!));
    }

    [Fact]
    public void A_blocked_program_is_closed_without_steam()
    {
        StartAgent(s_closed with { Programs = [FakeComputer.MinecraftPath] });
        int id = _computer.Start(FakeComputer.MinecraftPath);

        _tracking.OnForegroundChanged(id);

        Assert.Equal(["window Schedule Minecraft", "close Minecraft.exe"], Settle());
        Assert.Equal(["Minecraft Schedule"], Attempts());
        Assert.Empty(Sessions());
        Assert.False(_computer.IsRunning(id));
    }

    [Fact]
    public void A_program_in_front_is_noticed_when_it_is_added_to_the_rules()
    {
        StartAgent(s_evening);
        _computer.ForegroundProcessId = _computer.Start(FakeComputer.MinecraftPath);
        _tracking.CheckForeground();
        Assert.Empty(Sessions());

        Save(s_evening, s_evening with { Programs = [FakeComputer.MinecraftPath] });

        Assert.Equal("Minecraft", Assert.Single(Sessions()).Game.Name);
    }

    [Fact]
    public void A_program_that_cannot_be_closed_is_left_alone()
    {
        StartAgent(s_closed with { Programs = [FakeComputer.MinecraftPath] });
        _tracking.OnForegroundChanged(_computer.Start(FakeComputer.MinecraftPath, isStubborn: true, isProtected: true));

        _computer.Pass(120);

        Assert.Equal(["window Schedule Minecraft", "close Minecraft.exe", "terminate Minecraft.exe"], _computer.Log);
        Assert.Contains("could not be closed", File.ReadAllText(Path.Combine(_folder, "agent.log")), StringComparison.Ordinal);
    }

    [Fact]
    public void A_game_that_starts_while_steam_is_closing_is_closed_too()
    {
        StartAgent(s_closed);
        _computer.SteamAskedToExit = () => { };
        StartSteam();
        StartGame();
        _computer.Pass(TimeSpan.FromSeconds(1));

        Assert.Equal(["window Schedule Steam", "exit steam", "close tf.exe"], _computer.Log.Take(3));
        Assert.Empty(Sessions());
    }

    [Fact]
    public void A_clock_change_moves_the_deadline()
    {
        StartAgent(s_evening);
        StartSteam();
        StartGame();

        _computer.SetClock(_computer.Now.Wall.AddMinutes(55));
        _tracking.Save();
        _enforcer.Update();

        Assert.Equal(["warning"], _computer.Log);
    }

    [Fact]
    public void Autostart_follows_the_rules()
    {
        StartAgent(s_evening with { StartsWithWindows = false });
        Assert.False(_computer.Autostart);

        Save(s_evening with { StartsWithWindows = false }, s_evening);

        Assert.True(_computer.Autostart);
    }

    private (GameTracking Tracking, RuleEnforcer Enforcer) Create()
    {
        GameTracking tracking = new(_sessions, new Catalog(_computer, path => _enforcer.IsBlockedProgram(path)), _computer);
        RuleEnforcer enforcer = new(_rules, _sessions.FindBetween, tracking, _computer, _computer, () => _computer.Now, new AgentLog(_folder));
        tracking.MayPlay = enforcer.MayPlay;
        tracking.Changed += enforcer.Update;
        _computer.Alarm = enforcer.Update;
        return (tracking, enforcer);
    }

    private void StartAgent(RuleSet? rules)
    {
        if (rules is not null)
        {
            _rules.Save(new RuleBook(rules, []), _computer.Now.Wall);
        }

        (_tracking, _enforcer) = Create();
        _enforcer.Start();
    }

    private void StartSteam()
    {
        _tracking.OnSteamEvent(new SteamEvent.ClientStarted(SteamId));
        _enforcer.OnSteamStarted(SteamId);
    }

    private void StopSteam()
    {
        StopGame();
        _enforcer.OnSteamStopped();
    }

    private void StartGame(bool isStubborn = false)
    {
        _gameId = _computer.Start(FakeComputer.Tf2Path, isStubborn);
        _tracking.OnSteamEvent(new SteamEvent.GameStarted(440));
    }

    private void StopGame() => _tracking.OnSteamEvent(new SteamEvent.GameStopped(440));

    private AgentReply Save(RuleSet before, RuleSet after) => _enforcer.Execute(new AgentRequest(AgentCommand.Save, before, after));

    /// <summary>Lets programs react, and returns what the agent did.</summary>
    private List<string> Settle()
    {
        _computer.Pass(TimeSpan.FromSeconds(31));
        return _computer.Log;
    }

    private IReadOnlyList<Session> Sessions() => _sessions.FindBetween(DateTimeOffset.MinValue, _computer.Now.Wall.AddYears(1));

    private List<string> Attempts()
    {
        using SqliteCommand command = _database.CreateCommand();
        command.CommandText = "SELECT program || ' ' || cause FROM block_events ORDER BY id";
        using SqliteDataReader row = command.ExecuteReader();
        List<string> attempts = [];
        while (row.Read())
        {
            attempts.Add(row.GetString(0));
        }

        return attempts;
    }

    private sealed class Catalog(FakeComputer computer, Func<string, bool> isBlocked) : IGameCatalog
    {
        public Core.Steam.SteamApp? FindApp(uint appId) => computer.FindApp(appId);

        public Core.Steam.SteamApp? FindAppByExecutable(string path) => computer.FindAppByExecutable(path);

        public bool IsBlockedProgram(string path) => isBlocked(path);
    }
}
