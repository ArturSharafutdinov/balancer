using Balancer.Core.Messages;
using Balancer.Core.Rules;
using Microsoft.Data.Sqlite;

namespace Balancer.Data.Tests;

public sealed class MessageStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "balancer-tests-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_folder, "balancer.db");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Every_set_and_language_has_its_own_messages()
    {
        using SqliteConnection connection = Database.OpenForWriting(FilePath);
        MessageStore store = new(connection);
        Message[] messages = [new("Вечер короткий.", "Приготовь ужин.", false), new("One", "")];

        store.Save(new MessageList("ru", MessageSet.LimitReached, [new Message("Old", "Old")]));
        store.Save(new MessageList("ru", MessageSet.LimitReached, messages));
        store.Save(new MessageList("en", MessageSet.LimitReached, []));

        Assert.Equal(messages, store.Find(MessageSet.LimitReached, "ru"));
        Assert.Empty(store.Find(MessageSet.LimitReached, "en")!);
        Assert.Null(store.Find(MessageSet.EndOfSession, "ru"));
    }

    [Fact]
    public void A_database_without_messages_is_updated_and_keeps_its_rules()
    {
        using (SqliteConnection connection = Database.OpenForWriting(FilePath))
        {
            new RuleStore(connection).Save(new RuleBook(new RuleSet { DailyLimit = TimeSpan.FromHours(1) }, []), DateTimeOffset.UnixEpoch);
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "DROP TABLE message_sets; PRAGMA user_version = 2;";
            command.ExecuteNonQuery();
        }

        using SqliteConnection updated = Database.OpenForWriting(FilePath);

        Assert.Null(new MessageStore(updated).Find(MessageSet.LimitReached, "en"));
        Assert.Equal(TimeSpan.FromHours(1), new RuleStore(updated).Load().Current!.DailyLimit);
    }
}
