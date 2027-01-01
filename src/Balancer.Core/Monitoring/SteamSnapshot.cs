namespace Balancer.Core.Monitoring;

/// <summary>What Steam reports about itself at one moment. Zero means "not running".</summary>
public readonly record struct SteamSnapshot(int ClientProcessId, uint RunningAppId)
{
    public static SteamSnapshot Stopped => default;
}
