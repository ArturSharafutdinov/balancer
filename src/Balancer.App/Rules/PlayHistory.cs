using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Balancer.Core.Statistics;
using Balancer.Data;
using Microsoft.Data.Sqlite;

namespace Balancer.App.Rules;

/// <summary>What the agent has recorded, as it is at one moment.</summary>
/// <param name="Rules">The rules in force.</param>
/// <param name="Now">The moment.</param>
/// <param name="Zone">The time zone of the days.</param>
/// <param name="Sessions">Sessions for the statistics. The running one is continued up to the moment.</param>
/// <param name="Latest">The last sessions, the newest first.</param>
/// <param name="Extensions">Extensions of this week.</param>
public sealed record PlayHistory(
    RuleSet Rules, DateTimeOffset Now, TimeZoneInfo Zone, IReadOnlyList<Session> Sessions, IReadOnlyList<Session> Latest, IReadOnlyList<Extension> Extensions)
{
    private const int LatestCount = 20;

    public static PlayHistory Read(SqliteConnection database, RuleSet rules, DateTimeOffset now, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(rules);
        SessionStore sessions = new(database);
        return new PlayHistory(
            rules, now, zone,
            [.. sessions.FindBetween(PlayStatistics.Since(now, zone, rules.DayStart), now.AddDays(1)).Select(session => session.ContinueUntil(now))],
            [.. sessions.FindLatest(LatestCount).Select(session => session.ContinueUntil(now))],
            // An extension that was used right before Monday can still last.
            new RuleStore(database).FindExtensions(RuleEngine.WeekStart(rules, now, zone).AddDays(-1)));
    }
}
