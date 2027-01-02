using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using Balancer.App.Messages;
using Balancer.App.Popups;
using Balancer.Core.Commands;
using Balancer.Core.Messages;
using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Balancer.Core.Timeline;
using Balancer.Data;
using Microsoft.Data.Sqlite;

namespace Balancer.App.Tests;

public sealed class AgentPopupTests : IDisposable
{
    private static readonly TimeZoneInfo s_zone = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(3), "Test", "Test");
    private static readonly RuleSet s_evenings = new()
    {
        Schedule = [.. Enum.GetValues<DayOfWeek>().Select(day => new ScheduleInterval(day, TimeSpan.FromHours(18.5), TimeSpan.FromHours(3)))],
        DailyLimit = TimeSpan.FromHours(2),
    };

    private readonly string _folder = Directory.CreateTempSubdirectory("balancer-tests-").FullName;

    private string DatabasePath => Path.Combine(_folder, "balancer.db");

    private string RecentPath => Path.Combine(_folder, "recent-messages.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void BeforeSchedule_ShowsOpenHoursAndTimeLeft()
    {
        Save(s_evenings);

        BlockedContent content = Create(BlockReason.Schedule, At(14, 17, 50));

        Assert.Equal([new TimelineSpan(Clock(14, 18, 30), Clock(14, 21, 30))], content.Timeline.Open);
        Assert.Empty(content.Timeline.Sessions);
        Assert.False(content.Timeline.IsBlockedAfterNow);
        Assert.Equal(Clock(14, 18, 30), content.UnlocksAt);
        Assert.Equal(TimeSpan.FromHours(2), content.LeftToday);
    }

    [Fact]
    public void AfterSchedule_ShowsTimePlayedInsteadOfTimeLeft()
    {
        Save(s_evenings, Played("Hades II", At(14, 20), 90));

        BlockedContent content = Create(BlockReason.TimeUp, At(14, 21, 30));

        Assert.Null(content.LeftToday);
        Assert.Equal(TimeSpan.FromMinutes(90), content.PlayedToday);
        Assert.Equal(Clock(15, 18, 30), content.UnlocksAt);
        Assert.Equal([new TimelineSpan(Clock(14, 20), Clock(14, 21, 30), "Hades II")], content.Timeline.Sessions);
    }

    [Fact]
    public void UsedUpLimit_EndsOpenHoursNow()
    {
        Save(s_evenings, Played("Hades II", At(14, 18, 30), 120));

        BlockedContent content = Create(BlockReason.DailyLimit, At(14, 20, 40));

        Assert.True(content.Timeline.IsBlockedAfterNow);
        Assert.Equal([new TimelineSpan(Clock(14, 18, 30), Clock(14, 20, 40))], content.Timeline.Open);
        Assert.Equal(Clock(15, 18, 30), content.UnlocksAt);
    }

    [Fact]
    public void SessionFromYesterday_StartsWithDay()
    {
        Save(s_evenings, Played("Hades II", At(14, 5), 90), Played("Short", At(14, 7), 0));

        BlockedContent content = Create(BlockReason.Schedule, At(14, 12));

        Assert.Equal([new TimelineSpan(Clock(14, 6), Clock(14, 6, 30), "Hades II")], content.Timeline.Sessions);
    }

    [Fact]
    public void WithoutDatabase_MessageIsShownAnyway()
    {
        BlockedContent content = Create(BlockReason.Schedule, At(14, 12));

        Assert.NotEmpty(content.Why);
        Assert.Null(content.UnlocksAt);
    }

    [Fact]
    public async Task Warning_ExtendsThroughAgent()
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMinutes(10);
        string pipe = $"Balancer.Tests.{Guid.NewGuid():N}";
        Task<AgentCommand[]> agent = Answer(
            pipe, new AgentReply(null, deadline, 1, TimeSpan.FromMinutes(30)), new AgentReply(null, deadline.AddMinutes(30), 0, TimeSpan.FromMinutes(30)));

        await Sta.RunAsync(async () =>
        {
            WarningWindow window = (await AgentPopups.CreateWarningAsync(new AgentClient(pipe, TimeSpan.FromSeconds(10)), TimeProvider.System))!;
            WarningViewModel model = (WarningViewModel)window.DataContext;
            Assert.True(model.CanExtend);

            TaskCompletionSource extended = new();
            model.PropertyChanged += (_, _) => extended.TrySetResult();
            model.ExtendCommand.Execute(null);
            await extended.Task.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Equal(deadline.AddMinutes(30), model.Limit.Deadline);
            Assert.False(model.CanExtend);
            window.Close();
        });

        Assert.Equal([AgentCommand.Status, AgentCommand.Extend], await agent);
    }

    [Fact]
    public async Task Warning_IsNotShownWithoutRunningGame()
    {
        string pipe = $"Balancer.Tests.{Guid.NewGuid():N}";
        Task agent = Answer(pipe, new AgentReply());

        await Sta.RunAsync(async () => Assert.Null(await AgentPopups.CreateWarningAsync(new AgentClient(pipe, TimeSpan.FromSeconds(10)), TimeProvider.System)));

        await agent;
    }

    [Fact]
    public void Message_IsOneOfThoseTurnedOn()
    {
        Save(s_evenings);
        SaveMessages(new Message("Off", "Off", false), new Message("Mine", "Walk"), new Message("Off too", "", false));
        BlockedContent content = Create(BlockReason.DailyLimit, At(14, 21));
        Assert.Equal(("Mine", "Walk"), (content.Why, content.Instead));
        // The other sets still have the messages that come with the app.
        Assert.NotEmpty(Create(BlockReason.Schedule, At(14, 21)).Why);

        SaveMessages(new Message("Off", "Off", false));
        content = Create(BlockReason.WeeklyLimit, At(14, 21));
        Assert.Equal(("", ""), (content.Why, content.Instead));
        Sta.Run(() =>
        {
            BlockedWindow window = new(new BlockedViewModel(content));
            Sta.ShowHidden(window);
            Assert.DoesNotContain(Visuals.Find<System.Windows.Controls.TextBlock>(window), text => text.IsVisible && text.Text.Length == 0 && text.FontSize == 20);
            window.Close();
        });
    }

    [Fact]
    public void Message_IsNotRepeatedByNextWindow()
    {
        Save(s_evenings);
        SaveMessages(new Message("One", ""), new Message("Two", ""));

        string[] shown = [.. Enumerable.Range(0, 4).Select(_ => Create(BlockReason.DailyLimit, At(14, 21)).Why)];
        Assert.Equal(2, shown.Take(2).Distinct().Count());
        Assert.Equal(shown[..2], shown[2..]);
        // Another set has its own order, and a damaged file is not a reason to show no window.
        Assert.NotEmpty(Create(BlockReason.Schedule, At(14, 21)).Why);
        File.WriteAllText(RecentPath, "nonsense");
        Assert.Contains(Create(BlockReason.DailyLimit, At(14, 21)).Why, shown);
        Assert.Single(new RecentMessages(RecentPath).Read(MessageSet.LimitReached));
    }

    [Fact]
    public void Message_IsShownEvenIfItCannotBeRemembered()
    {
        Save(s_evenings);
        Directory.CreateDirectory(RecentPath);

        Assert.NotEmpty(Create(BlockReason.Schedule, At(14, 21)).Why);
    }

    private void SaveMessages(params Message[] messages)
    {
        using SqliteConnection database = Database.OpenForWriting(DatabasePath);
        new MessageStore(database).Save(new MessageList("en", MessageSet.LimitReached, messages));
    }

    /// <summary>Stands in for the agent: gives prepared replies and returns the commands it received.</summary>
    private static async Task<AgentCommand[]> Answer(string pipeName, params AgentReply[] replies)
    {
        List<AgentCommand> commands = [];
        foreach (AgentReply reply in replies)
        {
            using NamedPipeServerStream pipe = new(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            await pipe.WaitForConnectionAsync().ConfigureAwait(false);
            using StreamReader reader = new(pipe);
            commands.Add(JsonSerializer.Deserialize((await reader.ReadLineAsync().ConfigureAwait(false))!, AgentJson.Default.AgentRequest)!.Command);
            await pipe.WriteAsync((byte[])[.. JsonSerializer.SerializeToUtf8Bytes(reply, AgentJson.Default.AgentReply), (byte)'\n']).ConfigureAwait(false);
            await reader.ReadLineAsync().ConfigureAwait(false);
        }

        return [.. commands];
    }

    private void Save(RuleSet rules, params Session[] sessions)
    {
        using SqliteConnection database = Database.OpenForWriting(DatabasePath);
        new RuleStore(database).Save(new RuleBook(rules, []), At(11, 12));
        foreach (Session session in sessions)
        {
            new SessionStore(database).Add(session);
        }
    }

    private BlockedContent Create(BlockReason reason, DateTimeOffset now) => AgentPopups.CreateContent(
        reason, null, now, s_zone, DatabasePath, new RecentMessages(RecentPath), new Random(1));

    private static Session Played(string name, DateTimeOffset start, int minutes)
    {
        PlaySegment segment = new(start, TimeSpan.FromMinutes(minutes));
        return new Session(new Game(GameSource.Steam, name, name), [segment], segment.Duration, new Moment(segment.End, TimeSpan.FromHours(1)), SessionEndReason.User);
    }

    // 14 January 2027 is a Thursday.
    private static DateTimeOffset At(int day, int hour, int minute = 0) => new(2027, 1, day, hour, minute, 0, TimeSpan.FromHours(3));

    private static DateTime Clock(int day, int hour, int minute = 0) => new(2027, 1, day, hour, minute, 0);
}
