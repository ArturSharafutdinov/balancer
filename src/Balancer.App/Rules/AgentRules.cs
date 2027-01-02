using System.Text.Json;
using Balancer.Core.Commands;
using Balancer.Core.Rules;
using Balancer.Data;
using Microsoft.Data.Sqlite;

namespace Balancer.App.Rules;

/// <summary>What came of a command.</summary>
public enum AgentAnswer
{
    Done,
    NoAnswer,
    Refused,
}

/// <summary>
/// The rules as the interface sees them. They are read from the database and changed by the agent:
/// the interface only sends commands and then reads the result.
/// </summary>
public sealed class AgentRules(string databasePath, AgentClient agent, TimeProvider time)
{
    /// <summary>The rules were read again.</summary>
    public event EventHandler? Changed;

    public RuleBook Book { get; private set; } = RuleBook.Empty;

    /// <summary>False if the database could not be read. <see cref="Book"/> is out of date then.</summary>
    public bool IsRead { get; private set; }

    public DateTimeOffset Now => time.GetLocalNow();

    public DateTime ToLocal(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, time.LocalTimeZone).DateTime;

    /// <summary>The rules in force and the waiting changes together: what the user has decided so far.</summary>
    public RuleSet Planned => Book.Planned ?? new RuleSet();

    /// <summary>The rules in force, or the defaults before the first setup.</summary>
    public RuleSet Current => Book.Current ?? new RuleSet();

    public void Load()
    {
        try
        {
            using SqliteConnection? database = Database.OpenForReading(databasePath);
            // The agent creates the database. Without it there are no rules yet.
            Book = database is null ? RuleBook.Empty : new RuleStore(database).Load().ApplyDue(Now);
            IsRead = true;
        }
        catch (Exception e) when (e is SqliteException or JsonException)
        {
            IsRead = false;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Reads what the agent has recorded, or returns null if the database could not be read.</summary>
    public PlayHistory? ReadHistory()
    {
        DateTimeOffset now = Now;
        RuleSet rules = Book.ApplyDue(now).Current ?? new RuleSet();
        try
        {
            using SqliteConnection? database = Database.OpenForReading(databasePath);
            return database is null ? new PlayHistory(rules, now, time.LocalTimeZone, [], [], []) : PlayHistory.Read(database, rules, now, time.LocalTimeZone);
        }
        catch (SqliteException)
        {
            return null;
        }
    }

    /// <summary>Tells whether the agent would apply a change only after 24 hours.</summary>
    public bool WouldWait(RuleSet before, RuleSet after) => Book.Save(before, after, Now).Pending.Any(change => Book.Pending.All(known => known.Id != change.Id));

    public async Task<AgentAnswer> SaveAsync(RuleSet before, RuleSet after)
    {
        AgentAnswer answer = await SendAsync(new AgentRequest(AgentCommand.Save, before, after));
        // The agent may have saved the rules even if its answer was lost.
        return IsRead && RulesComparison.AreSame(Planned, after) ? AgentAnswer.Done : answer;
    }

    public async Task<AgentAnswer> CancelAsync(Guid change)
    {
        AgentAnswer answer = await SendAsync(new AgentRequest(AgentCommand.Cancel, Change: change));
        return IsRead && Book.Pending.All(pending => pending.Id != change) ? AgentAnswer.Done : answer;
    }

    private async Task<AgentAnswer> SendAsync(AgentRequest request)
    {
        AgentReply? reply = await agent.SendAsync(request);
        Load();
        return reply is null ? AgentAnswer.NoAnswer : reply.Problem is null ? AgentAnswer.Done : AgentAnswer.Refused;
    }
}
