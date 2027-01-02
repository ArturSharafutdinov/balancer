using Balancer.Core.Messages;
using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Microsoft.Data.Sqlite;

namespace Balancer.Data.Tests;

public sealed class BackupFileTests : IDisposable
{
    private static readonly DateTimeOffset s_now = new(2027, 1, 14, 20, 20, 0, TimeSpan.FromHours(3));
    private readonly string _folder = Directory.CreateTempSubdirectory("balancer-tests-").FullName;

    private string Source => Path.Combine(_folder, "source.db");

    private string Target => Path.Combine(_folder, "target.db");

    private string Backup => Path.Combine(_folder, "my copy.balancer");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_backup_is_made_while_the_agent_writes_and_knows_its_time()
    {
        using SqliteConnection agent = Database.OpenForWriting(Source);
        new SessionStore(agent).Add(Played("1", s_now.AddHours(-3)));
        new RuleStore(agent).Save(new RuleBook(new RuleSet { DailyLimit = TimeSpan.FromHours(2) }, []), s_now);
        File.WriteAllText(Backup, "an older file");

        using (SqliteConnection reader = Database.OpenForReading(Source)!)
        {
            BackupFile.Create(reader, Backup, s_now);
        }

        BackupInfo info = BackupFile.Read(Backup)!;
        Assert.Equal((s_now, s_now.Offset, true), (info.CreatedAt, info.CreatedAt.Offset, info.IsSupported));
        Assert.Equal(["my copy.balancer"], Directory.GetFiles(_folder, "my copy*").Select(Path.GetFileName));
        using SqliteConnection copy = Database.OpenForWriting(Backup);
        Assert.Equal(TimeSpan.FromHours(2), BackupFile.ReadContent(copy, s_now).Rules!.DailyLimit);
    }

    [Fact]
    public void Other_files_are_not_backups()
    {
        Database.OpenForWriting(Source).Dispose();
        File.WriteAllText(Target, "nonsense");

        Assert.Null(BackupFile.Read(Source));
        Assert.Null(BackupFile.Read(Target));
        Assert.Null(BackupFile.Read(Path.Combine(_folder, "missing")));
    }

    [Fact]
    public void A_backup_of_a_newer_version_is_recognized()
    {
        Save(_ => { });
        Change("PRAGMA user_version = 1000");
        Assert.False(BackupFile.Read(Backup)!.IsSupported);

        Change("DELETE FROM backup");
        Assert.Null(BackupFile.Read(Backup));
    }

    [Fact]
    public void Restoring_replaces_messages_and_adds_only_what_is_missing()
    {
        Session both = Played("1", s_now.AddDays(-2)), lost = Played("2", s_now.AddDays(-1), name: "Lost game");
        Session running = Played("2", s_now.AddHours(-5), reason: null), later = Played("1", s_now.AddHours(-1));
        Extension used = new(s_now.AddDays(-2), s_now.AddDays(-2).AddHours(1)), future = new(s_now, s_now.AddHours(1));
        Save(database =>
        {
            SessionStore sessions = new(database);
            // The numbers of games and sessions are different in both databases.
            foreach (Session session in new[] { lost, both, running })
            {
                sessions.Add(session);
            }

            RuleStore rules = new(database);
            rules.AddExtension(used);
            rules.AddExtension(future);
            rules.AddAttempt(s_now.AddDays(-1), "Steam", BlockCause.Schedule);
            new MessageStore(database).Save(new MessageList("en", MessageSet.LimitReached, [new Message("Old", "")]));
        });
        using SqliteConnection target = Database.OpenForWriting(Target);
        new SessionStore(target).Add(both);
        new SessionStore(target).Add(later);
        new MessageStore(target).Save(new MessageList("en", MessageSet.LimitReached, [new Message("New", "")]));
        new MessageStore(target).Save(new MessageList("ru", MessageSet.EndOfSession, [new Message("New", "")]));

        // Restoring twice changes nothing more.
        Restore(target);
        Restore(target);

        IReadOnlyList<Session> all = new SessionStore(target).FindBetween(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
        Assert.Equal([both.Start, lost.Start, running.Start, later.Start], all.Select(session => session.Start));
        Assert.Equal(["1", "Lost game", "Lost game", "1"], all.Select(session => session.Game.DisplayName));
        Assert.Equal(SessionEndReason.Unknown, all[2].EndReason);
        Assert.Equal(lost.Segments, all[1].Segments);
        Assert.Equal(1L, Count(target, "extensions"));
        Assert.Equal(1L, Count(target, "block_events"));
        Assert.Equal("Old", Assert.Single(new MessageStore(target).Find(MessageSet.LimitReached, "en")!).Reason);
        Assert.Null(new MessageStore(target).Find(MessageSet.EndOfSession, "ru"));
    }

    [Fact]
    public void Damaged_sessions_and_messages_are_left_out()
    {
        Save(database =>
        {
            for (int i = 1; i <= 7; i++)
            {
                new SessionStore(database).Add(Played($"{i}", s_now.AddDays(-i)));
            }

            new MessageStore(database).Save(new MessageList("en", MessageSet.LimitReached, [new Message("Good", "")]));
        });
        Change("""
            UPDATE sessions SET end_reason = 'Aliens' WHERE id = 1;
            UPDATE sessions SET utc_offset_minutes = 5000 WHERE id = 2;
            UPDATE sessions SET duration = -1 WHERE id = 3;
            UPDATE games SET source = 'Console' WHERE id = 4;
            DELETE FROM session_segments WHERE session_id = 5;
            UPDATE session_segments SET start_utc = 99999999999999 WHERE session_id = 6;
            INSERT INTO message_sets VALUES ('en', 'Unknown', '[]'), ('en', 'EndOfSession', '[{"reason":"","activity":""}]');
            """);
        using SqliteConnection target = Database.OpenForWriting(Target);

        Restore(target);

        Assert.Equal("7", Assert.Single(new SessionStore(target).FindLatest(10)).Game.DisplayName);
        Assert.Equal(1L, Count(target, "games"));
        Assert.Equal(1L, Count(target, "message_sets"));
    }

    private static Session Played(string game, DateTimeOffset start, SessionEndReason? reason = SessionEndReason.User, string? name = null) => new(
        new Game(GameSource.Steam, game, name),
        [new PlaySegment(start, TimeSpan.FromMinutes(20)), new PlaySegment(start.AddMinutes(30), TimeSpan.FromMinutes(10))],
        TimeSpan.Zero, new Moment(start.AddMinutes(40), TimeSpan.FromHours(1)), reason);

    private void Save(Action<SqliteConnection> fill)
    {
        using SqliteConnection database = Database.OpenForWriting(Source);
        fill(database);
        BackupFile.Create(database, Backup, s_now);
    }

    private void Change(string sql)
    {
        using SqliteConnection backup = new($"Data Source={Backup};Pooling=False");
        backup.Open();
        using SqliteCommand command = backup.CreateCommand();
#pragma warning disable CA2100 // The SQL is written in the tests.
        command.CommandText = "PRAGMA foreign_keys = OFF;" + sql;
#pragma warning restore CA2100
        command.ExecuteNonQuery();
    }

    private void Restore(SqliteConnection target)
    {
        IReadOnlyList<MessageList> messages;
        using (SqliteConnection backup = Database.OpenForWriting(Backup))
        {
            (_, messages) = BackupFile.ReadContent(backup, s_now);
        }

        BackupFile.AddTo(target, Backup, messages, s_now);
    }

    private static long Count(SqliteConnection database, string table)
    {
        using SqliteCommand command = database.CreateCommand();
#pragma warning disable CA2100 // The names of the tables are written in the tests.
        command.CommandText = $"SELECT count(*) FROM {table}";
#pragma warning restore CA2100
        return (long)command.ExecuteScalar()!;
    }
}
