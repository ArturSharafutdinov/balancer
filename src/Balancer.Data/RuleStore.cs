using System.Text.Json;
using Balancer.Core.Rules;
using Microsoft.Data.Sqlite;

namespace Balancer.Data;

/// <summary>Rules in SQLite. Times are Unix milliseconds in UTC, and a set of rules is one JSON text.</summary>
public sealed class RuleStore(SqliteConnection connection) : IRuleStore
{
    public RuleBook Load()
    {
        RuleSet? current = null;
        RuleGroups setUp = RuleGroups.None;
        using (SqliteCommand command = Command(null, "SELECT rules FROM rule_sets ORDER BY id DESC"))
        {
            // The newest version is in force. The older ones tell which rules were set up before.
            using SqliteDataReader row = command.ExecuteReader();
            while (setUp != RuleGroups.All && row.Read())
            {
                RuleSet version = Parse(row.GetString(0));
                current ??= version;
                setUp |= RulesComparison.SetUpIn(version);
            }
        }

        List<RuleChange> pending = [];
        using (SqliteCommand command = Command(null, "SELECT id, effective_utc, before, after FROM rule_changes ORDER BY effective_utc, rowid"))
        {
            using SqliteDataReader row = command.ExecuteReader();
            while (row.Read())
            {
                pending.Add(new RuleChange(Guid.Parse(row.GetString(0)), ToTime(row.GetInt64(1)), Parse(row.GetString(2)), Parse(row.GetString(3))));
            }
        }

        using SqliteCommand first = Command(null, "SELECT effective_utc FROM rule_sets ORDER BY id LIMIT 1");
        return new RuleBook(current, pending, setUp, first.ExecuteScalar() is long time ? ToTime(time) : null);
    }

    public void Save(RuleBook book, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(book);
        RuleSet? saved = Load().Current;
        using SqliteTransaction transaction = connection.BeginTransaction();
        if (book.Current is { } current && (saved is null || !RulesComparison.AreSame(saved, current)))
        {
            using SqliteCommand command = Command(transaction, "INSERT INTO rule_sets (effective_utc, rules) VALUES ($time, $rules)");
            command.Parameters.AddWithValue("$time", now.ToUnixTimeMilliseconds());
            command.Parameters.AddWithValue("$rules", ToJson(current));
            command.ExecuteNonQuery();
        }

        using (SqliteCommand command = Command(transaction, "DELETE FROM rule_changes"))
        {
            command.ExecuteNonQuery();
        }

        foreach (RuleChange change in book.Pending)
        {
            using SqliteCommand command = Command(transaction, "INSERT INTO rule_changes (id, effective_utc, before, after) VALUES ($id, $time, $before, $after)");
            command.Parameters.AddWithValue("$id", change.Id.ToString());
            command.Parameters.AddWithValue("$time", change.EffectiveAt.ToUnixTimeMilliseconds());
            command.Parameters.AddWithValue("$before", ToJson(change.Before));
            command.Parameters.AddWithValue("$after", ToJson(change.After));
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public IReadOnlyList<Extension> FindExtensions(DateTimeOffset since)
    {
        using SqliteCommand command = Command(null, "SELECT used_utc, until_utc FROM extensions WHERE used_utc >= $since ORDER BY used_utc");
        command.Parameters.AddWithValue("$since", since.ToUnixTimeMilliseconds());
        List<Extension> extensions = [];
        using SqliteDataReader row = command.ExecuteReader();
        while (row.Read())
        {
            extensions.Add(new Extension(ToTime(row.GetInt64(0)), ToTime(row.GetInt64(1))));
        }

        return extensions;
    }

    public void AddExtension(Extension extension)
    {
        ArgumentNullException.ThrowIfNull(extension);
        using SqliteCommand command = Command(null, "INSERT INTO extensions (used_utc, until_utc) VALUES ($used, $until)");
        command.Parameters.AddWithValue("$used", extension.UsedAt.ToUnixTimeMilliseconds());
        command.Parameters.AddWithValue("$until", extension.Until.ToUnixTimeMilliseconds());
        command.ExecuteNonQuery();
    }

    public void AddAttempt(DateTimeOffset time, string program, BlockCause cause)
    {
        using SqliteCommand command = Command(null, "INSERT INTO block_events (time_utc, utc_offset_minutes, program, cause) VALUES ($time, $offset, $program, $cause)");
        command.Parameters.AddWithValue("$time", time.ToUnixTimeMilliseconds());
        command.Parameters.AddWithValue("$offset", (long)time.Offset.TotalMinutes);
        command.Parameters.AddWithValue("$program", program);
        command.Parameters.AddWithValue("$cause", cause.ToString());
        command.ExecuteNonQuery();
    }

    private SqliteCommand Command(SqliteTransaction? transaction, string sql)
    {
        SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
#pragma warning disable CA2100 // The SQL is built from constants in this class. Values are always parameters.
        command.CommandText = sql;
#pragma warning restore CA2100
        return command;
    }

    private static string ToJson(RuleSet rules) => JsonSerializer.Serialize(rules, RulesJson.Default.RuleSet);

    private static RuleSet Parse(string json) =>
        JsonSerializer.Deserialize(json, RulesJson.Default.RuleSet) ?? throw new JsonException("The saved rules are empty.");

    private static DateTimeOffset ToTime(long milliseconds) => DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).ToLocalTime();
}
