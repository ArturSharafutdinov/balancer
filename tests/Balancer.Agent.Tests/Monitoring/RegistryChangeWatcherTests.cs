using Balancer.Agent.Monitoring;

namespace Balancer.Agent.Tests.Monitoring;

public sealed class RegistryChangeWatcherTests : IDisposable
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(5);
    private readonly TemporaryRegistryKey _registry = new();

    public void Dispose() => _registry.Dispose();

    [Fact]
    public void It_stays_silent_without_changes()
    {
        using var watcher = new RegistryChangeWatcher(_registry.Key);

        Assert.False(watcher.Changed.WaitOne(TimeSpan.FromMilliseconds(200)));
    }

    [Fact]
    public void It_reports_changes_in_the_key_and_below_it_after_rearming()
    {
        _registry.SetSteam(1, 0);
        using var watcher = new RegistryChangeWatcher(_registry.Key);

        _registry.Key.SetValue("RunningAppID", 440);
        Assert.True(watcher.Changed.WaitOne(s_timeout));

        watcher.Arm();
        using Microsoft.Win32.RegistryKey active = _registry.Key.CreateSubKey("ActiveProcess");
        active.SetValue("pid", 2);
        Assert.True(watcher.Changed.WaitOne(s_timeout));
    }
}
