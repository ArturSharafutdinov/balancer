using System.IO.Pipes;
using Balancer.Core.Commands;
using Balancer.Core.Messages;
using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Balancer.Data;
using Microsoft.Data.Sqlite;

namespace Balancer.Agent.Tests;

[Collection(SingleInstance.Name)]
public sealed class BackgroundAgentTests : IDisposable
{
    private readonly FakeSteam _steam = new();

    public void Dispose() => _steam.Dispose();

    [Fact]
    public async Task It_records_a_game_until_it_is_told_to_stop()
    {
        Task<int> agent = Start();
        FakeSteam.WaitFor(() => File.Exists(_steam.Settings.DatabasePath), "the database");
        _steam.StartGame();
        FakeSteam.WaitFor(() => _steam.Sessions() is [""], "a running session");
        _steam.StopGame();
        FakeSteam.WaitFor(() => _steam.Sessions() is ["User"], "a finished session");

        Assert.Equal(0, new BackgroundAgent(_steam.Settings).Stop());

        Assert.Equal(0, await agent);
        Assert.Contains("started, version", _steam.Log, StringComparison.Ordinal);
        Assert.Contains("stopped", _steam.Log, StringComparison.Ordinal);
        Assert.DoesNotContain("Team Fortress", _steam.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_session_stays_open_when_the_agent_stops_and_is_closed_if_the_game_is_gone()
    {
        _steam.StartGame();
        Task<int> agent = Start();
        FakeSteam.WaitFor(() => _steam.Sessions() is [""], "a running session");
        new BackgroundAgent(_steam.Settings).Stop();
        await agent;
        Assert.Equal([""], _steam.Sessions());

        _steam.StopGame();
        agent = Start();
        FakeSteam.WaitFor(() => _steam.Sessions() is ["Unknown"], "the old session to be closed");

        new BackgroundAgent(_steam.Settings).Stop();
        await agent;
    }

    [Fact]
    public async Task A_second_copy_exits_at_once()
    {
        _steam.StartGame();
        Task<int> agent = Start();
        FakeSteam.WaitFor(() => _steam.Sessions() is [""], "a running session");

        Assert.Equal(0, await Start());

        Assert.False(agent.IsCompleted);
        Assert.Equal([""], _steam.Sessions());
        new BackgroundAgent(_steam.Settings).Stop();
        await agent;
    }

    [Fact]
    public async Task Without_steam_it_still_accepts_rules()
    {
        _steam.Uninstall();
        Task<int> agent = Start();

        AgentReply? reply = await _steam.Client.SendAsync(new AgentRequest(AgentCommand.Save, new RuleSet(), new RuleSet { DailyLimit = TimeSpan.FromHours(1) }));

        Assert.NotNull(reply);
        Assert.Null(reply.Problem);
        Assert.Contains("Steam is not installed", _steam.Log, StringComparison.Ordinal);
        new BackgroundAgent(_steam.Settings).Stop();
        await agent;
    }

    [Fact]
    public async Task Rules_from_the_interface_close_steam_and_the_game()
    {
        _steam.Desktop.SteamAskedToExit = _steam.StopSteam;
        _steam.StartGame();
        Task<int> agent = Start();
        FakeSteam.WaitFor(() => _steam.Sessions() is [""], "a running session");

        await _steam.Client.SendAsync(new AgentRequest(AgentCommand.Save, new RuleSet(), new RuleSet { Schedule = [] }));
        Assert.Equal(["window TimeUp Steam", "exit steam"], _steam.Desktop.Log);
        _steam.Desktop.Pass(0);

        FakeSteam.WaitFor(() => _steam.Sessions() is ["Schedule"], "a finished session");
        new BackgroundAgent(_steam.Settings).Stop();
        await agent;
    }

    [Fact]
    public async Task Messages_from_the_interface_are_checked_and_saved()
    {
        Task<int> agent = Start();
        MessageList list = new("ru", MessageSet.LimitReached, [new Message("Хватит на сегодня.", "Разомнись.", false)]);

        Assert.Equal(new AgentReply(), await _steam.Client.SendAsync(new AgentRequest(AgentCommand.SaveMessages, Messages: list)));
        Assert.NotNull((await _steam.Client.SendAsync(new AgentRequest(AgentCommand.SaveMessages)))?.Problem);
        Assert.NotNull((await _steam.Client.SendAsync(new AgentRequest(AgentCommand.SaveMessages, Messages: list with { Messages = [new Message("", "")] })))?.Problem);

        new BackgroundAgent(_steam.Settings).Stop();
        await agent;
        using SqliteConnection database = Database.OpenForReading(_steam.Settings.DatabasePath)!;
        Assert.Equal(list.Messages, new MessageStore(database).Find(MessageSet.LimitReached, "ru"));
    }

    [Fact]
    public async Task A_restored_backup_brings_back_everything_but_looser_rules_wait()
    {
        string backup = Path.Combine(Path.GetDirectoryName(_steam.Settings.Folder)!, "old.balancer");
        DateTimeOffset start = DateTimeOffset.Now.AddDays(-20);
        RuleSet loose = new() { DailyLimit = TimeSpan.FromHours(3), WeeklyLimit = TimeSpan.FromHours(5) };
        RuleSet strict = new() { DailyLimit = TimeSpan.FromHours(1), WeeklyLimit = TimeSpan.FromHours(9) };
        CreateBackup(backup, loose, start);
        byte[] before = await File.ReadAllBytesAsync(backup, TestContext.Current.CancellationToken);
        Task<int> agent = Start();
        await _steam.Client.SendAsync(new AgentRequest(AgentCommand.Save, new RuleSet(), strict));

        Assert.Null((await _steam.Client.SendAsync(new AgentRequest(AgentCommand.Restore, Path: backup)))!.Problem);
        Assert.NotNull((await _steam.Client.SendAsync(new AgentRequest(AgentCommand.Restore)))!.Problem);
        Assert.NotNull((await _steam.Client.SendAsync(new AgentRequest(AgentCommand.Restore, Path: _steam.Settings.DatabasePath)))!.Problem);

        new BackgroundAgent(_steam.Settings).Stop();
        await agent;
        using SqliteConnection database = Database.OpenForReading(_steam.Settings.DatabasePath)!;
        RuleBook book = new RuleStore(database).Load();
        // The whole change waits if any part of it is looser.
        Assert.Equal((strict.DailyLimit, strict.WeeklyLimit), (book.Current!.DailyLimit, book.Current.WeeklyLimit));
        Assert.Equal((loose.DailyLimit, loose.WeeklyLimit), (book.Planned!.DailyLimit, book.Planned.WeeklyLimit));
        Assert.Equal("Restored", Assert.Single(new MessageStore(database).Find(MessageSet.EndOfSession, "en")!).Reason);
        Assert.Equal("Old game", Assert.Single(new SessionStore(database).FindLatest(5)).Game.Name);
        Assert.Equal(before, await File.ReadAllBytesAsync(backup, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(_steam.Settings.Folder, "restore*"));
    }

    private static void CreateBackup(string path, RuleSet rules, DateTimeOffset start)
    {
        string source = path + ".db";
        using SqliteConnection database = Database.OpenForWriting(source);
        new RuleStore(database).Save(new RuleBook(rules, []), start);
        new MessageStore(database).Save(new MessageList("en", MessageSet.EndOfSession, [new Message("Restored", "")]));
        new SessionStore(database).Add(new Session(
            new Game(GameSource.Steam, "7", "Old game"), [new PlaySegment(start, TimeSpan.FromHours(1))], TimeSpan.Zero, new Moment(start.AddHours(1), TimeSpan.FromDays(1)), SessionEndReason.User));
        BackupFile.Create(database, path, start.AddHours(2));
    }

    [Fact]
    public async Task Broken_requests_and_clients_do_not_stop_the_agent()
    {
        Task<int> agent = Start();
        foreach (string text in new[] { "", "\n", "nonsense\n", "null\n", "{\"command\":\"fly\"}\n" })
        {
            await using NamedPipeClientStream pipe = new(".", _steam.Settings.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            await pipe.ConnectAsync(10_000, TestContext.Current.CancellationToken);
            await pipe.WriteAsync(System.Text.Encoding.UTF8.GetBytes(text), TestContext.Current.CancellationToken);
        }

        Assert.Equal(new AgentReply(), await _steam.Client.SendAsync(new AgentRequest(AgentCommand.Status)));
        new BackgroundAgent(_steam.Settings).Stop();
        Assert.Equal(0, await agent);
    }

    [Fact]
    public async Task Without_an_agent_a_command_gives_no_reply()
    {
        Assert.Null(await new AgentClient(_steam.Settings.PipeName, TimeSpan.FromMilliseconds(100)).SendAsync(new AgentRequest(AgentCommand.Status)));
    }

    [Fact]
    public async Task A_damaged_database_is_logged_and_left_as_it_is()
    {
        string content = new('x', 5000);
        Directory.CreateDirectory(_steam.Settings.Folder);
        await File.WriteAllTextAsync(_steam.Settings.DatabasePath, content, TestContext.Current.CancellationToken);

        Assert.Equal(1, await Start());

        Assert.Contains("failed:", _steam.Log, StringComparison.Ordinal);
        Assert.Equal(content, await File.ReadAllTextAsync(_steam.Settings.DatabasePath, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Stopping_without_a_running_agent_succeeds()
    {
        Assert.Equal(0, new BackgroundAgent(_steam.Settings).Stop());
    }

    [Fact]
    public void Stopping_an_agent_that_does_not_react_reports_a_failure()
    {
        using EventWaitHandle stop = new(initialState: false, EventResetMode.AutoReset, _steam.Settings.StopEventName);
        using Mutex instance = new(initiallyOwned: true, _steam.Settings.InstanceName);
        BackgroundAgent agent = new(_steam.Settings with { StopTimeout = TimeSpan.FromMilliseconds(100) });

        // A mutex belongs to a thread, so the other side needs its own one.
        int result = -1;
        Thread thread = new(() => result = agent.Stop());
        thread.Start();
        thread.Join();

        Assert.Equal(1, result);
        instance.ReleaseMutex();
    }

    private Task<int> Start() =>
        Task.Factory.StartNew(new BackgroundAgent(_steam.Settings).Run, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
}
