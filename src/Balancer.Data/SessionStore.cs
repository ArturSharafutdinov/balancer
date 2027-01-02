using Balancer.Core.Sessions;
using Microsoft.Data.Sqlite;

namespace Balancer.Data;

/// <summary>Sessions in SQLite. Times are Unix milliseconds in UTC, durations are milliseconds.</summary>
public sealed class SessionStore(SqliteConnection connection) : ISessionStore
{
    public long Add(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        using SqliteTransaction transaction = connection.BeginTransaction();
        using SqliteCommand command = Command(
            transaction,
            """
            INSERT INTO sessions (game_id, started_utc, utc_offset_minutes, last_seen_utc, last_seen_awake, duration, foreground, end_reason)
            VALUES ($game, $started, $offset, $seen, $awake, $duration, $foreground, $reason)
            RETURNING id
            """);
        command.Parameters.AddWithValue("$game", SaveGame(transaction, session.Game));
        command.Parameters.AddWithValue("$started", session.Start.ToUnixTimeMilliseconds());
        command.Parameters.AddWithValue("$offset", (long)session.Start.Offset.TotalMinutes);
        AddState(command, session);
        long id = (long)command.ExecuteScalar()!;
        SaveSegments(transaction, id, session.Segments);
        transaction.Commit();
        return id;
    }

    public void Update(long id, Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        using SqliteTransaction transaction = connection.BeginTransaction();
        using SqliteCommand command = Command(
            transaction,
            """
            UPDATE sessions
            SET last_seen_utc = $seen, last_seen_awake = $awake, duration = $duration, foreground = $foreground, end_reason = $reason
            WHERE id = $id
            """);
        command.Parameters.AddWithValue("$id", id);
        AddState(command, session);
        command.ExecuteNonQuery();
        SaveSegments(transaction, id, session.Segments);
        transaction.Commit();
    }

    public IReadOnlyList<(long Id, Session Session)> FindUnfinished() => Read("WHERE s.end_reason IS NULL ORDER BY s.id", _ => { });

    /// <summary>Returns sessions that overlap a period, the oldest first.</summary>
    public IReadOnlyList<Session> FindBetween(DateTimeOffset from, DateTimeOffset to) =>
        [.. Read("WHERE s.started_utc < $to AND s.last_seen_utc > $from ORDER BY s.started_utc, s.id", parameters =>
        {
            parameters.AddWithValue("$from", from.ToUnixTimeMilliseconds());
            parameters.AddWithValue("$to", to.ToUnixTimeMilliseconds());
        }).Select(row => row.Session)];

    /// <summary>Returns the last sessions, the newest first.</summary>
    public IReadOnlyList<Session> FindLatest(int count) =>
        [.. Read("ORDER BY s.started_utc DESC, s.id DESC LIMIT $count", parameters => parameters.AddWithValue("$count", count)).Select(row => row.Session)];

    private List<(long Id, Session Session)> Read(string condition, Action<SqliteParameterCollection> addParameters)
    {
        using SqliteCommand command = Command(
            null,
            $"""
            SELECT s.id, g.source, g.source_id, g.name, s.utc_offset_minutes, s.last_seen_utc, s.last_seen_awake, s.foreground, s.end_reason
            FROM sessions s JOIN games g ON g.id = s.game_id
            {condition}
            """);
        addParameters(command.Parameters);
        List<(long, Session)> sessions = [];
        using SqliteDataReader row = command.ExecuteReader();
        while (row.Read())
        {
            long id = row.GetInt64(0);
            TimeSpan offset = TimeSpan.FromMinutes(row.GetInt64(4));
            Game game = new(Enum.Parse<GameSource>(row.GetString(1)), row.GetString(2), row.IsDBNull(3) ? null : row.GetString(3));
            sessions.Add((id, new Session(
                game,
                ReadSegments(id, offset),
                TimeSpan.FromMilliseconds(row.GetInt64(7)),
                new Moment(ToTime(row.GetInt64(5), offset), TimeSpan.FromMilliseconds(row.GetInt64(6))),
                row.IsDBNull(8) ? null : Enum.Parse<SessionEndReason>(row.GetString(8)))));
        }

        return sessions;
    }

    private List<PlaySegment> ReadSegments(long sessionId, TimeSpan offset)
    {
        using SqliteCommand command = Command(null, "SELECT start_utc, duration FROM session_segments WHERE session_id = $id ORDER BY number");
        command.Parameters.AddWithValue("$id", sessionId);
        List<PlaySegment> segments = [];
        using SqliteDataReader row = command.ExecuteReader();
        while (row.Read())
        {
            segments.Add(new PlaySegment(ToTime(row.GetInt64(0), offset), TimeSpan.FromMilliseconds(row.GetInt64(1))));
        }

        return segments;
    }

    private long SaveGame(SqliteTransaction transaction, Game game)
    {
        // An uninstalled game has no name any more, so a known name is never replaced with an empty one.
        using SqliteCommand command = Command(
            transaction,
            """
            INSERT INTO games (source, source_id, name) VALUES ($source, $sourceId, $name)
            ON CONFLICT (source, source_id) DO UPDATE SET name = coalesce(excluded.name, name)
            RETURNING id
            """);
        command.Parameters.AddWithValue("$source", game.Source.ToString());
        command.Parameters.AddWithValue("$sourceId", game.SourceId);
        command.Parameters.AddWithValue("$name", (object?)game.Name ?? DBNull.Value);
        return (long)command.ExecuteScalar()!;
    }

    private void SaveSegments(SqliteTransaction transaction, long sessionId, IReadOnlyList<PlaySegment> segments)
    {
        for (int i = 0; i < segments.Count; i++)
        {
            using SqliteCommand command = Command(
                transaction,
                """
                INSERT INTO session_segments (session_id, number, start_utc, duration) VALUES ($session, $number, $start, $duration)
                ON CONFLICT (session_id, number) DO UPDATE SET start_utc = excluded.start_utc, duration = excluded.duration
                """);
            command.Parameters.AddWithValue("$session", sessionId);
            command.Parameters.AddWithValue("$number", i);
            command.Parameters.AddWithValue("$start", segments[i].Start.ToUnixTimeMilliseconds());
            command.Parameters.AddWithValue("$duration", (long)segments[i].Duration.TotalMilliseconds);
            command.ExecuteNonQuery();
        }
    }

    private static void AddState(SqliteCommand command, Session session)
    {
        command.Parameters.AddWithValue("$seen", session.LastSeen.Wall.ToUnixTimeMilliseconds());
        command.Parameters.AddWithValue("$awake", (long)session.LastSeen.Awake.TotalMilliseconds);
        command.Parameters.AddWithValue("$duration", (long)session.Duration.TotalMilliseconds);
        command.Parameters.AddWithValue("$foreground", (long)session.Foreground.TotalMilliseconds);
        command.Parameters.AddWithValue("$reason", (object?)session.EndReason?.ToString() ?? DBNull.Value);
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

    private static DateTimeOffset ToTime(long milliseconds, TimeSpan offset) => DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).ToOffset(offset);
}
