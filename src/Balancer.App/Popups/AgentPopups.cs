using System.Windows;
using Balancer.App.Controls;
using Balancer.App.Localization;
using Balancer.App.Messages;
using Balancer.Core.Commands;
using Balancer.Core.Messages;
using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Balancer.Core.Statistics;
using Balancer.Data;
using Microsoft.Data.Sqlite;

namespace Balancer.App.Popups;

/// <summary>Creates the windows that the agent opens. The time left comes from the agent, everything else from the database.</summary>
internal static class AgentPopups
{
    /// <summary>Creates the warning, or returns null if the game has been closed in the meantime.</summary>
    public static async Task<WarningWindow?> CreateWarningAsync(AgentClient agent, TimeProvider time)
    {
        if (ToLimit(await agent.SendAsync(new AgentRequest(AgentCommand.Status))) is not { } limit)
        {
            return null;
        }

        WarningViewModel model = new(limit, time);
        model.ExtendRequested += async (_, _) =>
        {
            // If the agent refuses, its answer still has the right time and the number of extensions.
            if (ToLimit(await agent.SendAsync(new AgentRequest(AgentCommand.Extend))) is { } extended)
            {
                model.Limit = extended;
            }
        };
        return new WarningWindow(model);
    }

    /// <summary>Collects what the block window shows.</summary>
    /// <param name="reason">Why the agent has closed the program.</param>
    /// <param name="program">What it has closed, or null for Steam.</param>
    /// <param name="now">The current time.</param>
    /// <param name="zone">The time zone of the schedule.</param>
    /// <param name="databasePath">The database of the agent.</param>
    /// <param name="recent">The messages shown before. The new one is added to them.</param>
    /// <param name="random">Chooses the message.</param>
    public static BlockedContent CreateContent(
        BlockReason reason, string? program, DateTimeOffset now, TimeZoneInfo zone, string databasePath, RecentMessages recent, Random random)
    {
        RuleSet rules = new();
        IReadOnlyList<Session> sessions = [];
        IReadOnlyList<Message> messages;
        using (SqliteConnection? database = Database.OpenForReading(databasePath))
        {
            if (database is not null)
            {
                rules = new RuleStore(database).Load().ApplyDue(now).Current ?? rules;
                sessions = new SessionStore(database).FindBetween(RuleEngine.WeekStart(rules, now, zone), now.AddDays(1));
            }

            messages = MessageLibrary.Read(database, ToSet(reason), Localizer.Current.Language);
        }

        // The agent has just closed the game, so an extension is over even if its last second still lasts.
        DayOverview day = DayOverview.Create(rules, now, zone, sessions, []);
        RuleState state = day.State;
        // Time left is of no use if nothing opens before the day ends.
        TimeSpan? left = state.LeftToday > TimeSpan.Zero && day.UnlocksAt is not null ? state.LeftToday : null;
        // The user can turn off all messages. The window then shows only when playing is possible again.
        Message? message = MessageRotation.Pick(messages, recent.Read(ToSet(reason)), random);
        if (message is not null)
        {
            recent.Add(ToSet(reason), message);
        }

        return new BlockedContent(
            reason,
            message?.Reason ?? "",
            message?.Activity ?? "",
            TimelineContent.Create(day, sessions, now, zone) with { IsBlockedAfterNow = day.IsLimitReached },
            state.UnlocksAt is { } unlocksAt ? TimeZoneInfo.ConvertTime(unlocksAt, zone).DateTime : null,
            left,
            state.PlayedToday,
            program);
    }

    public static Window CreateClosed(BlockReason reason, string? program) => new BlockedWindow(new BlockedViewModel(
        CreateContent(reason, program, DateTimeOffset.Now, TimeZoneInfo.Local, DataFolder.Database, new RecentMessages(DataFolder.RecentMessages), Random.Shared)));

    private static SessionLimit? ToLimit(AgentReply? reply) =>
        reply?.Deadline is { } deadline ? new SessionLimit(deadline, reply.ExtensionsLeft, reply.ExtensionLength) : null;

    private static MessageSet ToSet(BlockReason reason) => reason switch
    {
        BlockReason.Schedule => MessageSet.OutsideSchedule,
        BlockReason.TimeUp => MessageSet.EndOfSession,
        _ => MessageSet.LimitReached,
    };
}
