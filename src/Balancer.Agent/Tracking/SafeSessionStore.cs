using Balancer.Core.Sessions;
using Microsoft.Data.Sqlite;

namespace Balancer.Agent.Tracking;

/// <summary>A failed save must not stop the tracking: the next one contains everything the failed one did.</summary>
internal sealed class SafeSessionStore(ISessionStore store, AgentLog log) : ISessionStore
{
    public long Add(Session session) => store.Add(session);

    public void Update(long id, Session session)
    {
        try
        {
            store.Update(id, session);
        }
        catch (SqliteException e)
        {
            log.Write($"session was not saved: {e.Message}");
        }
    }

    public IReadOnlyList<(long Id, Session Session)> FindUnfinished() => store.FindUnfinished();
}
