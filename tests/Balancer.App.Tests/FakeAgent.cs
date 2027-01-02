using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using Balancer.App.Messages;
using Balancer.App.Rules;
using Balancer.Core.Commands;
using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Balancer.Data;
using Microsoft.Data.Sqlite;

namespace Balancer.App.Tests;

/// <summary>
/// Stands in for the agent: receives commands through a real pipe and keeps the rules in a real database.
/// It is Thursday, 14 January 2027, 20:20, and the clock stands still.
/// </summary>
internal sealed class FakeAgent : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("balancer-tests-").FullName;
    private readonly string _pipeName = $"Balancer.Tests.{Guid.NewGuid():N}";
    private readonly CancellationTokenSource _stop = new();
    private readonly Clock _clock = new();
    private readonly Task _listening;

    /// <param name="current">The rules in force, or null before the first setup.</param>
    /// <param name="isRunning">Whether somebody answers.</param>
    public FakeAgent(RuleSet? current = null, bool isRunning = true)
    {
        using (SqliteConnection database = Database.OpenForWriting(DatabasePath))
        {
            new RuleStore(database).Save(new RuleBook(current, []), Now);
        }

        _listening = isRunning ? Task.Run(ListenAsync) : Task.CompletedTask;
        // A running agent gets as much time as a slow machine needs. Without one the client always waits until the end.
        AgentClient client = new(_pipeName, isRunning ? TimeSpan.FromSeconds(60) : TimeSpan.FromMilliseconds(100));
        Rules = new AgentRules(DatabasePath, client, _clock);
        Messages = new MessageLibrary(DatabasePath, client);
    }

    public static DateTimeOffset Now { get; } = new(2027, 1, 14, 20, 20, 0, TimeSpan.FromHours(3));

    /// <summary>Somebody who closes every file dialog.</summary>
    public static FileDialogs NoDialogs { get; } = new(() => null, () => null, _ => null, () => null, _ => null, _ => null, _ => false);

    public AgentRules Rules { get; }

    public MessageLibrary Messages { get; }

    public string DatabasePath => Path.Combine(_folder, "balancer.db");

    public List<AgentRequest> Requests { get; } = [];

    /// <summary>If set, every command is refused with this text.</summary>
    public string? Problem { get; set; }

    /// <summary>The connection closes without an answer after the command has been carried out.</summary>
    public bool LosesAnswers { get; set; }

    public RuleBook Book
    {
        get
        {
            using SqliteConnection database = Database.OpenForReading(DatabasePath)!;
            return new RuleStore(database).Load();
        }
    }

    /// <summary>Returns a moment of January 2027 in the time zone of the tests. Thursday is the 14th.</summary>
    public static DateTimeOffset At(int day, int hour, int minute = 0) => new DateTimeOffset(2027, 1, 1, hour, minute, 0, TimeSpan.FromHours(3)).AddDays(day - 1);

    /// <summary>Creates a session. Without a reason the game is still running.</summary>
    public static Session Played(string game, DateTimeOffset start, int minutes, SessionEndReason? reason = SessionEndReason.User) => new(
        new Game(GameSource.Steam, game, game), [new PlaySegment(start, TimeSpan.FromMinutes(minutes))], TimeSpan.Zero, new Moment(start.AddMinutes(minutes), TimeSpan.FromDays(1)), reason);

    /// <summary>Records sessions. The interface sees them after it has read the database again.</summary>
    public void Record(params Session[] sessions)
    {
        using SqliteConnection database = Database.OpenForWriting(DatabasePath);
        SessionStore store = new(database);
        foreach (Session session in sessions)
        {
            store.Add(session);
        }
    }

    public void Record(Extension extension)
    {
        using SqliteConnection database = Database.OpenForWriting(DatabasePath);
        new RuleStore(database).AddExtension(extension);
    }

    /// <summary>Moves the clock of the interface.</summary>
    public void Wait(TimeSpan time) => _clock.Now += time;

    public void Dispose()
    {
        _stop.Cancel();
        _listening.Wait();
        _stop.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private async Task ListenAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using NamedPipeServerStream pipe = new(_pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                using StreamReader reader = new(pipe);
                AgentRequest request = JsonSerializer.Deserialize((await reader.ReadLineAsync(_stop.Token).ConfigureAwait(false))!, AgentJson.Default.AgentRequest)!;
                Requests.Add(request);
                AgentReply reply = Execute(request);
                if (!LosesAnswers)
                {
                    await pipe.WriteAsync((byte[])[.. JsonSerializer.SerializeToUtf8Bytes(reply, AgentJson.Default.AgentReply), (byte)'\n'], _stop.Token).ConfigureAwait(false);
                    await reader.ReadLineAsync(_stop.Token).ConfigureAwait(false);
                }
            }
            catch (Exception e) when (e is IOException or OperationCanceledException)
            {
                // The client has left, or the test has ended.
            }
        }
    }

    private AgentReply Execute(AgentRequest request)
    {
        if (Problem is not null)
        {
            return new AgentReply(Problem);
        }

        using SqliteConnection database = Database.OpenForWriting(DatabasePath);
        if (request.Messages is { } messages)
        {
            new MessageStore(database).Save(messages);
            return new AgentReply();
        }

        RuleStore store = new(database);
        RuleBook book = store.Load();
        if (request.Path is { } path)
        {
            // The real agent does more, and its own tests check that.
            using SqliteConnection backup = Database.OpenForReading(path)!;
            store.Save(book.Save(book.Planned ?? new RuleSet(), BackupFile.ReadContent(backup, _clock.Now).Rules!, _clock.Now), _clock.Now);
            return new AgentReply();
        }

        store.Save(request.Command is AgentCommand.Save ? book.Save(request.Before!, request.After!, _clock.Now) : book.Cancel(request.Change!.Value), _clock.Now);
        return new AgentReply();
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = FakeAgent.Now;

        public override TimeZoneInfo LocalTimeZone { get; } = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(3), "Test", "Test");

        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }
}
