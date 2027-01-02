using Balancer.Core.Messages;
using Balancer.Core.Rules;
using Microsoft.Data.Sqlite;

namespace Balancer.Data;

/// <summary>What is known about a backup before it is restored.</summary>
/// <param name="CreatedAt">When it was made.</param>
/// <param name="IsSupported">False if a newer Balancer has made it.</param>
public sealed record BackupInfo(DateTimeOffset CreatedAt, bool IsSupported);

/// <summary>
/// A backup is a copy of the database with one more table that tells when it was made. Restoring replaces the rules and
/// the messages and adds the history: deleting sessions would give back time that has already been played.
/// </summary>
public static class BackupFile
{
    public const string Extension = ".balancer";

    // Data that the rest of Balancer could not read, or that is from the future, is left out.
    private const string SoundSession =
        """
        s.started_utc BETWEEN 0 AND $now AND s.last_seen_utc BETWEEN 0 AND $now AND s.utc_offset_minutes BETWEEN -840 AND 840
        AND s.duration BETWEEN 0 AND $now AND s.foreground BETWEEN 0 AND $now AND s.last_seen_awake BETWEEN 0 AND $now
        AND (s.end_reason IS NULL OR s.end_reason IN ('User', 'Schedule', 'DailyLimit', 'WeeklyLimit', 'Unknown'))
        AND g.source IN ('Steam', 'Executable')
        AND EXISTS (SELECT 1 FROM backup.session_segments p WHERE p.session_id = s.id)
        AND NOT EXISTS (SELECT 1 FROM backup.session_segments p
            WHERE p.session_id = s.id AND (p.start_utc NOT BETWEEN 0 AND $now OR p.duration NOT BETWEEN 0 AND $now))
        """;

    /// <summary>Copies the database into a new file. The interface does this itself, because it only reads the database.</summary>
    public static void Create(SqliteConnection database, string path, DateTimeOffset now)
    {
        string temporary = path + ".tmp";
        File.Delete(temporary);
        try
        {
            Execute(database, "VACUUM INTO $path", ("$path", temporary));
            using (SqliteConnection copy = Database.Open(temporary, SqliteOpenMode.ReadWrite))
            {
                Execute(copy, "CREATE TABLE backup (created_utc INTEGER NOT NULL, utc_offset_minutes INTEGER NOT NULL) STRICT");
                Execute(copy, "INSERT INTO backup VALUES ($time, $offset)", ("$time", now.ToUnixTimeMilliseconds()), ("$offset", (long)now.Offset.TotalMinutes));
            }

            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>Returns null if the file is not a backup or cannot be read.</summary>
    public static BackupInfo? Read(string path)
    {
        try
        {
            using SqliteConnection file = Database.Open(path, SqliteOpenMode.ReadOnly);
            using SqliteCommand command = file.CreateCommand();
            command.CommandText = "SELECT created_utc, utc_offset_minutes FROM backup";
            using SqliteDataReader row = command.ExecuteReader();
            return row.Read()
                ? new BackupInfo(DateTimeOffset.FromUnixTimeMilliseconds(row.GetInt64(0)).ToOffset(TimeSpan.FromMinutes(row.GetInt64(1))), Database.IsSupported(file))
                : null;
        }
        catch (Exception e) when (e is SqliteException or ArgumentException or InvalidCastException or OverflowException)
        {
            return null;
        }
    }

    /// <summary>Returns the rules that were in force and the messages of a backup that <see cref="Database.OpenForWriting"/> has opened.</summary>
    public static (RuleSet? Rules, IReadOnlyList<MessageList> Messages) ReadContent(SqliteConnection backup, DateTimeOffset now) =>
        (new RuleStore(backup).Load().ApplyDue(now).Current, new MessageStore(backup).FindAll());

    /// <summary>Saves the messages and adds the sessions, extensions and attempts that the database does not have yet.</summary>
    /// <param name="database">The database of the agent.</param>
    /// <param name="path">A backup with the current version of the tables.</param>
    /// <param name="messages">The checked messages of the backup.</param>
    /// <param name="now">The current time.</param>
    public static void AddTo(SqliteConnection database, string path, IReadOnlyList<MessageList> messages, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(messages);
        Execute(database, "ATTACH $path AS backup", ("$path", path));
        try
        {
            using SqliteTransaction transaction = database.BeginTransaction();
            // A set that the backup does not have was not changed then.
            Execute(database, "DELETE FROM main.message_sets");
            MessageStore store = new(database);
            foreach (MessageList list in messages)
            {
                store.Save(list);
            }

            // A session is the same if the game and the start are the same. One that was running when the backup was made
            // did not end there, and nobody knows how it ended.
            Execute(
                database,
                $"""
                INSERT INTO games (source, source_id, name)
                SELECT g.source, g.source_id, g.name FROM backup.games g WHERE EXISTS (SELECT 1 FROM backup.sessions s WHERE s.game_id = g.id AND {SoundSession})
                ON CONFLICT (source, source_id) DO UPDATE SET name = coalesce(name, excluded.name);

                CREATE TEMP TABLE restored AS
                SELECT s.id AS old_id, m.id AS game_id, s.started_utc FROM backup.sessions s
                JOIN backup.games g ON g.id = s.game_id JOIN main.games m ON m.source = g.source AND m.source_id = g.source_id
                WHERE {SoundSession} AND NOT EXISTS (SELECT 1 FROM main.sessions x WHERE x.game_id = m.id AND x.started_utc = s.started_utc)
                GROUP BY m.id, s.started_utc;

                INSERT INTO main.sessions (game_id, started_utc, utc_offset_minutes, last_seen_utc, last_seen_awake, duration, foreground, end_reason)
                SELECT r.game_id, s.started_utc, s.utc_offset_minutes, s.last_seen_utc, s.last_seen_awake, s.duration, s.foreground, coalesce(s.end_reason, 'Unknown')
                FROM temp.restored r JOIN backup.sessions s ON s.id = r.old_id ORDER BY s.started_utc;

                INSERT INTO main.session_segments (session_id, number, start_utc, duration)
                SELECT x.id, p.number, p.start_utc, p.duration FROM temp.restored r
                JOIN main.sessions x ON x.game_id = r.game_id AND x.started_utc = r.started_utc JOIN backup.session_segments p ON p.session_id = r.old_id;
                DROP TABLE temp.restored;

                INSERT INTO main.extensions (used_utc, until_utc)
                SELECT e.used_utc, e.until_utc FROM backup.extensions e
                WHERE e.used_utc BETWEEN 0 AND e.until_utc AND e.until_utc <= $now AND NOT EXISTS (SELECT 1 FROM main.extensions x WHERE x.used_utc = e.used_utc);

                INSERT INTO main.block_events (time_utc, utc_offset_minutes, program, cause)
                SELECT b.time_utc, b.utc_offset_minutes, b.program, b.cause FROM backup.block_events b
                WHERE b.time_utc BETWEEN 0 AND $now AND b.utc_offset_minutes BETWEEN -840 AND 840 AND b.cause IN ('Schedule', 'DailyLimit', 'WeeklyLimit')
                AND NOT EXISTS (SELECT 1 FROM main.block_events x WHERE x.time_utc = b.time_utc AND x.program = b.program);
                """,
                ("$now", now.ToUnixTimeMilliseconds()));
            transaction.Commit();
        }
        finally
        {
            Execute(database, "DETACH backup");
        }
    }

    private static void Execute(SqliteConnection connection, string sql, params ReadOnlySpan<(string Name, object Value)> parameters)
    {
        using SqliteCommand command = connection.CreateCommand();
#pragma warning disable CA2100 // The SQL is built from constants in this class. Values are always parameters.
        command.CommandText = sql;
#pragma warning restore CA2100
        foreach ((string name, object value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        command.ExecuteNonQuery();
    }
}
