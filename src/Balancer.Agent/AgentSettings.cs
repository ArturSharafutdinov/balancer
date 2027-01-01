using Balancer.Agent.Monitoring;

namespace Balancer.Agent;

/// <summary>
/// Everything the agent shares with the rest of the computer. Tests replace all of it, so they never touch
/// the real Steam client, the owner's data or an agent that is already running.
/// </summary>
/// <param name="InstanceName">The name that allows only one agent at a time.</param>
/// <param name="Folder">The folder for the database and the log.</param>
/// <param name="SteamKeyPath">The registry key of the Steam client under the current user.</param>
/// <param name="IsSteamClient">Tells whether a process is the Steam client.</param>
/// <param name="OpenExitHandle">Opens a handle that is signalled when a process ends.</param>
/// <param name="StopTimeout">How long to wait until a running agent stops.</param>
internal sealed record AgentSettings(
    string InstanceName, string Folder, string SteamKeyPath, Func<int, bool> IsSteamClient, Func<int, WaitHandle?> OpenExitHandle, TimeSpan StopTimeout)
{
    public static AgentSettings Default => new(
        @"Local\Balancer.Agent", Data.DataFolder.Path, SteamRegistry.KeyPath, ProcessInfo.IsSteamClient, ProcessInfo.OpenExitHandle, TimeSpan.FromSeconds(10));

    public string StopEventName => InstanceName + ".Stop";

    public string DatabasePath => Path.Combine(Folder, Data.DataFolder.DatabaseFile);
}
