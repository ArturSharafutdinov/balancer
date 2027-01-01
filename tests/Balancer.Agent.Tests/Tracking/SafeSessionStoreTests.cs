using Balancer.Agent.Tracking;
using Balancer.Core.Sessions;
using Microsoft.Data.Sqlite;

namespace Balancer.Agent.Tests.Tracking;

public sealed class SafeSessionStoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("balancer-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_failed_save_is_logged_and_the_next_one_works()
    {
        FailingStore store = new();
        SafeSessionStore safe = new(store, new AgentLog(_folder));

        safe.Update(1, null!);
        safe.Update(1, null!);

        Assert.Equal(2, store.Updates);
        Assert.EndsWith("session was not saved: disk is full", Assert.Single(File.ReadAllLines(Path.Combine(_folder, "agent.log"))));
    }

    /// <summary>Fails the first time.</summary>
    private sealed class FailingStore : ISessionStore
    {
        public int Updates { get; private set; }

        public long Add(Session session) => throw new NotSupportedException();

        public void Update(long id, Session session)
        {
            if (++Updates == 1)
            {
                throw new SqliteException("disk is full", 13);
            }
        }

        public IReadOnlyList<(long Id, Session Session)> FindUnfinished() => throw new NotSupportedException();
    }
}
