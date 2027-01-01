using Balancer.Core.Monitoring;
using Microsoft.Win32;

namespace Balancer.Agent.Monitoring;

/// <summary>
/// Reads the state Steam keeps under HKCU\Software\Valve\Steam. Valve does not document these
/// values, so nothing outside this class may depend on them.
/// </summary>
internal sealed class SteamRegistry(RegistryKey key, Func<int, bool> isSteamProcess)
{
    public const string KeyPath = @"Software\Valve\Steam";

    public string? InstallPath => key.GetValue("SteamPath") as string;

    public SteamSnapshot Read()
    {
        int processId = 0;
        using (RegistryKey? active = key.OpenSubKey("ActiveProcess"))
        {
            if (active?.GetValue("pid") is int value)
            {
                processId = value;
            }
        }

        // The value survives a crash, and Windows may have given the same id to another process.
        if (processId == 0 || !isSteamProcess(processId))
        {
            return SteamSnapshot.Stopped;
        }

        uint appId = key.GetValue("RunningAppID") is int running ? unchecked((uint)running) : 0;
        return new SteamSnapshot(processId, appId);
    }
}
