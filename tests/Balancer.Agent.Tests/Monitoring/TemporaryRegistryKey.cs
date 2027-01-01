using Microsoft.Win32;

namespace Balancer.Agent.Tests.Monitoring;

internal sealed class TemporaryRegistryKey : IDisposable
{
    public string Path { get; } = $@"Software\Balancer.Tests\{Guid.NewGuid():N}";

    public TemporaryRegistryKey()
    {
        Key = Registry.CurrentUser.CreateSubKey(Path);
    }

    public RegistryKey Key { get; }

    public void SetSteam(int processId, int runningAppId)
    {
        Key.SetValue("RunningAppID", runningAppId);
        using RegistryKey active = Key.CreateSubKey("ActiveProcess");
        active.SetValue("pid", processId);
    }

    public void Dispose()
    {
        Key.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(Path, throwOnMissingSubKey: false);
    }
}
