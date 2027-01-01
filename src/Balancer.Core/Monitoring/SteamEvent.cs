namespace Balancer.Core.Monitoring;

/// <summary>A change in the Steam client or in the game it runs.</summary>
public abstract record SteamEvent
{
    private SteamEvent()
    {
    }

    public sealed record ClientStarted(int ProcessId) : SteamEvent;

    public sealed record ClientStopped(int ProcessId) : SteamEvent;

    public sealed record GameStarted(uint AppId) : SteamEvent;

    /// <param name="AppId">The game.</param>
    /// <param name="ClientLost">True if the Steam client disappeared together with the game.</param>
    public sealed record GameStopped(uint AppId, bool ClientLost = false) : SteamEvent;
}
