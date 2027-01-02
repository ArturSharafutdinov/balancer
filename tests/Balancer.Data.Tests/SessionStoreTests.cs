using Balancer.Core.Sessions;
using Microsoft.Data.Sqlite;

namespace Balancer.Data.Tests;

public sealed class SessionStoreTests : IDisposable
{
    private static readonly DateTimeOffset s_start = new(2027, 1, 14, 20, 0, 0, TimeSpan.FromHours(3));
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "balancer-tests-" + Guid.NewGuid().ToString("N"));
    private SqliteConnection _connection;

    public SessionStoreTests()
    {
        _connection = Database.OpenForWriting(FilePath);
    }

    private string FilePath => Path.Combine(_folder, "balancer.db");

    public void Dispose()
    {
        _connection.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void A_session_survives_reopening()
    {
        Session session = NewSession("440", "Team Fortress 2", null,
            new PlaySegment(s_start, TimeSpan.FromMinutes(30)), new PlaySegment(s_start.AddHours(5), TimeSpan.FromMinutes(10)));
        long id = new SessionStore(_connection).Add(session);
        _connection.Dispose();
        _connection = Database.OpenForWriting(FilePath);

        (long foundId, Session found) = Assert.Single(new SessionStore(_connection).FindUnfinished());

        Assert.Equal(id, foundId);
        AssertSame(session, found);
    }

    [Fact]
    public void Update_replaces_state_and_adds_segments()
    {
        SessionStore store = new(_connection);
        long id = store.Add(NewSession("440", "TF2", null, new PlaySegment(s_start, TimeSpan.Zero)));
        Session finished = NewSession("440", "TF2", SessionEndReason.User,
            new PlaySegment(s_start, TimeSpan.FromMinutes(30)), new PlaySegment(s_start.AddHours(1), TimeSpan.FromMinutes(10)));

        store.Update(id, finished);

        Assert.Empty(store.FindUnfinished());
        AssertSame(finished, Assert.Single(store.FindBetween(s_start.AddDays(-1), s_start.AddDays(1))));
    }

    [Fact]
    public void A_known_game_name_is_kept()
    {
        SessionStore store = new(_connection);
        store.Add(NewSession("440", "TF2", SessionEndReason.User, new PlaySegment(s_start, TimeSpan.FromMinutes(1))));
        store.Add(NewSession("440", null, SessionEndReason.User, new PlaySegment(s_start.AddHours(1), TimeSpan.FromMinutes(1))));

        Assert.All(store.FindBetween(s_start, s_start.AddDays(1)), s => Assert.Equal("TF2", s.Game.Name));
    }

    [Fact]
    public void FindBetween_returns_overlapping_sessions_in_order()
    {
        SessionStore store = new(_connection);
        foreach (int hour in new[] { 4, 0, 2 })
        {
            store.Add(NewSession(hour.ToString(System.Globalization.CultureInfo.InvariantCulture), null, SessionEndReason.User, new PlaySegment(s_start.AddHours(hour), TimeSpan.FromHours(1))));
        }

        Assert.Equal(["0", "2"], store.FindBetween(s_start.AddMinutes(30), s_start.AddHours(3)).Select(s => s.Game.SourceId));
    }

    [Fact]
    public void FindLatest_returns_the_newest_sessions_first()
    {
        SessionStore store = new(_connection);
        foreach (int hour in new[] { 4, 0, 2 })
        {
            store.Add(NewSession(hour.ToString(System.Globalization.CultureInfo.InvariantCulture), null, SessionEndReason.User, new PlaySegment(s_start.AddHours(hour), TimeSpan.FromHours(1))));
        }

        Assert.Equal(["4", "2"], store.FindLatest(2).Select(s => s.Game.SourceId));
    }

    [Fact]
    public void The_interface_reads_while_the_agent_has_the_database_open()
    {
        new SessionStore(_connection).Add(NewSession("440", "TF2", null, new PlaySegment(s_start, TimeSpan.FromMinutes(1))));

        using SqliteConnection reader = Database.OpenForReading(FilePath)!;

        Assert.Single(new SessionStore(reader).FindUnfinished());
        Assert.Throws<SqliteException>(() => new SessionStore(reader).Add(NewSession("1", null, null, new PlaySegment(s_start, TimeSpan.Zero))));
    }

    [Fact]
    public void Reading_a_missing_database_gives_null()
    {
        Assert.Null(Database.OpenForReading(Path.Combine(_folder, "missing.db")));
    }

    [Fact]
    public void A_database_from_a_newer_version_is_not_touched()
    {
        using (SqliteCommand command = _connection.CreateCommand())
        {
            command.CommandText = "PRAGMA user_version = 999";
            command.ExecuteNonQuery();
        }

        Assert.Throws<InvalidOperationException>(() => Database.OpenForWriting(FilePath));
    }

    private static Session NewSession(string id, string? name, SessionEndReason? reason, params PlaySegment[] segments) =>
        new(new Game(GameSource.Steam, id, name), segments, TimeSpan.FromMinutes(3), new Moment(segments[^1].End, TimeSpan.FromHours(7)), reason);

    private static void AssertSame(Session expected, Session actual)
    {
        Assert.Equal(expected.Segments, actual.Segments);
        Assert.Equal(expected with { Segments = [] }, actual with { Segments = [] });
        Assert.Equal(expected.Start.Offset, actual.Start.Offset);
    }
}
