using System.Text.Json;
using Balancer.App.Localization;
using Balancer.App.Rules;
using Balancer.Core.Commands;
using Balancer.Core.Messages;
using Balancer.Data;
using Microsoft.Data.Sqlite;

namespace Balancer.App.Messages;

/// <summary>
/// The messages of the user. A set that the user has not changed has the messages that come with the app.
/// Every language has its own sets. The agent writes the changes to the database, as it does with the rules.
/// </summary>
public sealed class MessageLibrary(string databasePath, AgentClient agent)
{
    /// <summary>Returns all messages of a set.</summary>
    /// <param name="database">The database, or null if the agent has not created it yet.</param>
    /// <param name="set">When the messages are shown.</param>
    /// <param name="language">The language of the interface.</param>
    public static IReadOnlyList<Message> Read(SqliteConnection? database, MessageSet set, Language language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return (database is null ? null : new MessageStore(database).Find(set, language.Code)) ?? MessagePack.Load(set, language);
    }

    /// <summary>Returns all messages of a set, or null if the database could not be read.</summary>
    public IReadOnlyList<Message>? Read(MessageSet set, Language language)
    {
        try
        {
            using SqliteConnection? database = Database.OpenForReading(databasePath);
            return Read(database, set, language);
        }
        catch (Exception e) when (e is SqliteException or JsonException)
        {
            return null;
        }
    }

    public async Task<AgentAnswer> SaveAsync(MessageSet set, Language language, IReadOnlyList<Message> messages)
    {
        ArgumentNullException.ThrowIfNull(language);
        AgentReply? reply = await agent.SendAsync(new AgentRequest(AgentCommand.SaveMessages, Messages: new MessageList(language.Code, set, messages)));
        if (reply is { Problem: null })
        {
            return AgentAnswer.Done;
        }

        // The agent may have saved the messages even if its answer was lost.
        return reply is not null ? AgentAnswer.Refused : Read(set, language)?.SequenceEqual(messages) is true ? AgentAnswer.Done : AgentAnswer.NoAnswer;
    }
}
