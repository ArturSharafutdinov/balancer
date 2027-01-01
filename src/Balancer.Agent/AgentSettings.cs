using Balancer.Agent.Enforcement;
using Balancer.Agent.Monitoring;
using Balancer.Core.Commands;

namespace Balancer.Agent;

/// <summary>
/// Everything the agent shares with the rest of the computer. Tests replace all of it, so they never touch
/// the real Steam client, the owner's data or an agent that is already running.
/// </summary>
/// <param name="InstanceName">The name that allows only one agent at a time.</param>
/// <param name="PipeName">The pipe that receives commands.</param>
/// <param name="Folder">The folder for the database and the log.</param>
/// <param name="SteamKeyPath">The registry key of the Steam client under the current user.</param>
/// <param name="IsSteamClient">Tells whether a process is the Steam client.</param>
/// <param name="OpenExitHandle">Opens a handle that is signalled when a process ends.</param>
/// <param name="StopTimeout">How long to wait until a running agent stops.</param>
/// <param name="CreateDesktop">Creates the part that closes programs and shows windows. Takes the folder of Steam and the log.</param>
internal sealed record AgentSettings(
    string InstanceName,
    string PipeName,
    string Folder,
    string SteamKeyPath,
    Func<int, bool> IsSteamClient,
    Func<int, WaitHandle?> OpenExitHandle,
    TimeSpan StopTimeout,
    Func<string?, AgentLog, IDesktop> CreateDesktop)
{
    private const string AutostartKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static AgentSettings Default => new(
        @"Local\Balancer.Agent",
        AgentClient.DefaultPipeName,
        Data.DataFolder.Path,
        SteamRegistry.KeyPath,
        ProcessInfo.IsSteamClient,
        ProcessInfo.OpenExitHandle,
        TimeSpan.FromSeconds(10),
        (steamPath, log) => new WindowsDesktop(steamPath, FindApp(AppContext.BaseDirectory), AutostartKeyPath, log));

    public string StopEventName => InstanceName + ".Stop";

    public string DatabasePath => Path.Combine(Folder, Data.DataFolder.DatabaseFile);

    /// <summary>The installed agent is in a folder inside the folder of the app. After a build the two folders are next to each other.</summary>
    internal static string FindApp(string agentFolder)
    {
        string parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(agentFolder)) ?? agentFolder;
        string installed = Path.Combine(parent, "Balancer.exe");
        return File.Exists(installed) ? installed : Path.Combine(parent, "app", "Balancer.exe");
    }
}
