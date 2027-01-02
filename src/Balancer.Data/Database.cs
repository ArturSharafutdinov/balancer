using Microsoft.Data.Sqlite;

namespace Balancer.Data;

/// <summary>Opens the database and creates or updates its tables.</summary>
public static class Database
{
    /// <summary>The SQL that brings the database from version N to N + 1. Released steps never change: add a new one instead.</summary>
    private static readonly string[] s_migrations =
    [
        """
        CREATE TABLE games (
            id INTEGER PRIMARY KEY,
            source TEXT NOT NULL,
            source_id TEXT NOT NULL,
            name TEXT,
            UNIQUE (source, source_id)
        ) STRICT;

        CREATE TABLE sessions (
            id INTEGER PRIMARY KEY,
            game_id INTEGER NOT NULL REFERENCES games (id),
            started_utc INTEGER NOT NULL,
            utc_offset_minutes INTEGER NOT NULL,
            last_seen_utc INTEGER NOT NULL,
            last_seen_awake INTEGER NOT NULL,
            duration INTEGER NOT NULL,
            foreground INTEGER NOT NULL,
            end_reason TEXT
        ) STRICT;
        CREATE INDEX sessions_by_start ON sessions (started_utc);
        CREATE INDEX sessions_unfinished ON sessions (id) WHERE end_reason IS NULL;

        CREATE TABLE session_segments (
            session_id INTEGER NOT NULL REFERENCES sessions (id) ON DELETE CASCADE,
            number INTEGER NOT NULL,
            start_utc INTEGER NOT NULL,
            duration INTEGER NOT NULL,
            PRIMARY KEY (session_id, number)
        ) STRICT, WITHOUT ROWID;
        """,
        """
        CREATE TABLE rule_sets (
            id INTEGER PRIMARY KEY,
            effective_utc INTEGER NOT NULL,
            rules TEXT NOT NULL
        ) STRICT;

        CREATE TABLE rule_changes (
            id TEXT PRIMARY KEY,
            effective_utc INTEGER NOT NULL,
            before TEXT NOT NULL,
            after TEXT NOT NULL
        ) STRICT;

        CREATE TABLE extensions (
            id INTEGER PRIMARY KEY,
            used_utc INTEGER NOT NULL,
            until_utc INTEGER NOT NULL
        ) STRICT;

        CREATE TABLE block_events (
            id INTEGER PRIMARY KEY,
            time_utc INTEGER NOT NULL,
            utc_offset_minutes INTEGER NOT NULL,
            program TEXT NOT NULL,
            cause TEXT NOT NULL
        ) STRICT;
        """,
        """
        CREATE TABLE message_sets (
            language TEXT NOT NULL,
            name TEXT NOT NULL,
            messages TEXT NOT NULL,
            PRIMARY KEY (language, name)
        ) STRICT, WITHOUT ROWID;
        """,
    ];

    /// <summary>Opens the database for the agent, the only process that writes to it.</summary>
    public static SqliteConnection OpenForWriting(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        SqliteConnection connection = Open(path, SqliteOpenMode.ReadWriteCreate);
        try
        {
            // The interface can read while the agent writes. Every save reaches the disk, so a power failure loses only unsaved time.
            Execute(connection, "PRAGMA journal_mode = WAL; PRAGMA synchronous = FULL; PRAGMA foreign_keys = ON;");
            Migrate(connection);
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>Opens the database for the interface. Returns null if the agent has not created it yet.</summary>
    public static SqliteConnection? OpenForReading(string path) => File.Exists(path) ? Open(path, SqliteOpenMode.ReadOnly) : null;

    /// <summary>Returns false if a newer Balancer has made the database.</summary>
    internal static bool IsSupported(SqliteConnection connection) => GetVersion(connection) is var version && version > 0 && version <= s_migrations.Length;

    internal static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private static void Migrate(SqliteConnection connection)
    {
        long version = GetVersion(connection);
        if (version > s_migrations.Length)
        {
            throw new InvalidOperationException($"The database has version {version}, but this Balancer supports versions up to {s_migrations.Length}. Update Balancer.");
        }

        for (; version < s_migrations.Length; version++)
        {
            using SqliteTransaction transaction = connection.BeginTransaction();
            Execute(connection, s_migrations[version] + $"PRAGMA user_version = {version + 1};", transaction);
            transaction.Commit();
        }
    }

    private static long GetVersion(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return (long)command.ExecuteScalar()!;
    }

    private static void Execute(SqliteConnection connection, string sql, SqliteTransaction? transaction = null)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
#pragma warning disable CA2100 // The SQL comes from this file only.
        command.CommandText = sql;
#pragma warning restore CA2100
        command.ExecuteNonQuery();
    }
}
