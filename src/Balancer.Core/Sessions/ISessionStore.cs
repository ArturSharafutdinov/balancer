namespace Balancer.Core.Sessions;

/// <summary>Keeps sessions. Only the agent writes to it.</summary>
public interface ISessionStore
{
    /// <summary>Adds a session and returns its ID.</summary>
    long Add(Session session);

    /// <summary>Saves the current state of a session.</summary>
    void Update(long id, Session session);

    /// <summary>Returns sessions that have not been finished, which happens when the agent stops during a game.</summary>
    IReadOnlyList<(long Id, Session Session)> FindUnfinished();
}
