namespace Balancer.Core.Monitoring;

/// <summary>
/// Turns consecutive snapshots into events. Steam touches its registry key for many unrelated
/// reasons, so most updates produce nothing.
/// </summary>
public sealed class SteamStateTracker
{
    public SteamSnapshot Current { get; private set; }

    public IReadOnlyList<SteamEvent> Update(SteamSnapshot next)
    {
        // After a crash Steam can leave the last game behind. No client means no Steam game.
        if (next.ClientProcessId == 0)
        {
            next = SteamSnapshot.Stopped;
        }

        SteamSnapshot previous = Current;
        if (next == previous)
        {
            return [];
        }

        Current = next;
        var events = new List<SteamEvent>(4);
        bool clientChanged = previous.ClientProcessId != next.ClientProcessId;
        bool gameChanged = clientChanged || previous.RunningAppId != next.RunningAppId;

        if (gameChanged && previous.RunningAppId != 0)
        {
            events.Add(new SteamEvent.GameStopped(previous.RunningAppId, clientChanged));
        }

        if (clientChanged && previous.ClientProcessId != 0)
        {
            events.Add(new SteamEvent.ClientStopped(previous.ClientProcessId));
        }

        if (clientChanged && next.ClientProcessId != 0)
        {
            events.Add(new SteamEvent.ClientStarted(next.ClientProcessId));
        }

        if (gameChanged && next.RunningAppId != 0)
        {
            events.Add(new SteamEvent.GameStarted(next.RunningAppId));
        }

        return events;
    }
}
