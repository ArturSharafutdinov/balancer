using System.Text.Json;
using Balancer.Core.Messages;
using Microsoft.Data.Sqlite;

namespace Balancer.Data;

/// <summary>The messages that the user has changed. A set that was never changed is not here.</summary>
public sealed class MessageStore(SqliteConnection connection)
{
    /// <summary>Returns the saved messages of a set, or null if the user has not changed it.</summary>
    public IReadOnlyList<Message>? Find(MessageSet set, string language)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT messages FROM message_sets WHERE language = $language AND name = $name";
        command.Parameters.AddWithValue("$language", language);
        command.Parameters.AddWithValue("$name", set.ToString());
        return command.ExecuteScalar() is string json ? JsonSerializer.Deserialize(json, MessagesJson.Default.IReadOnlyListMessage) : null;
    }

    /// <summary>Returns all sets that can be used. The data may come from a backup.</summary>
    public IReadOnlyList<MessageList> FindAll()
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT language, name, messages FROM message_sets ORDER BY language, name";
        List<MessageList> lists = [];
        using SqliteDataReader row = command.ExecuteReader();
        while (row.Read())
        {
            if (Enum.TryParse(row.GetString(1), out MessageSet set)
                && JsonSerializer.Deserialize(row.GetString(2), MessagesJson.Default.IReadOnlyListMessage) is { } messages
                && new MessageList(row.GetString(0), set, messages) is var list && list.IsValid(out _))
            {
                lists.Add(list);
            }
        }

        return lists;
    }

    public void Save(MessageList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT OR REPLACE INTO message_sets (language, name, messages) VALUES ($language, $name, $messages)";
        command.Parameters.AddWithValue("$language", list.Language);
        command.Parameters.AddWithValue("$name", list.Set.ToString());
        command.Parameters.AddWithValue("$messages", JsonSerializer.Serialize(list.Messages, MessagesJson.Default.IReadOnlyListMessage));
        command.ExecuteNonQuery();
    }
}
