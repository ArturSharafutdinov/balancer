using System.Windows;
using Balancer.App.Controls;
using Balancer.App.Localization;
using Balancer.App.Messages;
using Balancer.Core.Commands;
using Balancer.Core.Messages;
using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Balancer.Core.Timeline;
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
    /// <param name="random">Chooses the message.</param>
    public static BlockedContent CreateContent(BlockReason reason, string? program, DateTimeOffset now, TimeZoneInfo zone, string databasePath, Random random)
    {
        RuleSet rules = new();
        IReadOnlyList<Session> sessions = [];
        using (SqliteConnection? database = Database.OpenForReading(databasePath))
        {
            if (database is not null)
            {
                rules = new RuleStore(database).Load().ApplyDue(now).Current ?? rules;
                sessions = new SessionStore(database).FindBetween(RuleEngine.WeekStart(rules, now, zone), now.AddDays(1));
            }
        }

        RuleState state = RuleEngine.Evaluate(rules, now, zone, [.. sessions.SelectMany(session => session.Segments)], isPlaying: false);
        DateOnly today = PlayTime.DayOf(now, zone, rules.DayStart);
        DateTimeOffset dayStart = PlayTime.StartOf(today, zone, rules.DayStart), dayEnd = PlayTime.StartOf(today.AddDays(1), zone, rules.DayStart);
        TimelineSpan[] played =
        [
            .. sessions.Where(session => session.LastSeen.Wall > dayStart && session.Duration >= TimeSpan.FromMinutes(1))
                .Select(session => new TimelineSpan(Local(Later(session.Start, dayStart)), Local(session.LastSeen.Wall), session.Game.Name ?? "")),
        ];

        // A used-up limit ends the open hours early.
        bool isLimitReached = state.Cause is BlockCause.DailyLimit or BlockCause.WeeklyLimit;
        IEnumerable<TimeRange> open = rules.Schedule is null ? [] : WeekSchedule.Between(rules.Schedule, dayStart, dayEnd, zone);
        if (isLimitReached)
        {
            open = open.Where(range => range.Start < now).Select(range => range.End > now ? range with { End = now } : range);
        }

        // Time left is of no use if nothing opens before the day ends.
        TimeSpan? left = state.LeftToday > TimeSpan.Zero && state.UnlocksAt < dayEnd ? state.LeftToday : null;
        Message message = MessagePack.Pick(ToSet(reason), Localizer.Current.Language, random);
        return new BlockedContent(
            reason,
            message.Reason,
            message.Activity,
            new TimelineContent(Local(now), [.. open.Select(range => new TimelineSpan(Local(range.Start), Local(range.End)))], played, isLimitReached),
            state.UnlocksAt is { } unlocksAt ? Local(unlocksAt) : null,
            left,
            state.PlayedToday,
            program);

        DateTime Local(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, zone).DateTime;
    }

    public static Window CreateClosed(BlockReason reason, string? program) => new BlockedWindow(new BlockedViewModel(
        CreateContent(reason, program, DateTimeOffset.Now, TimeZoneInfo.Local, DataFolder.Database, Random.Shared)));

    private static SessionLimit? ToLimit(AgentReply? reply) =>
        reply?.Deadline is { } deadline ? new SessionLimit(deadline, reply.ExtensionsLeft, reply.ExtensionLength) : null;

    private static MessageSet ToSet(BlockReason reason) => reason switch
    {
        BlockReason.Schedule => MessageSet.OutsideSchedule,
        BlockReason.TimeUp => MessageSet.EndOfSession,
        _ => MessageSet.LimitReached,
    };

    private static DateTimeOffset Later(DateTimeOffset first, DateTimeOffset second) => first > second ? first : second;
}
