using System.Collections.Concurrent;
using Balancer.Agent.Monitoring;
using Balancer.Core.Monitoring;

namespace Balancer.Agent.Tests.Monitoring;

public sealed class SteamMonitorTests : IDisposable
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(5);
    private readonly TemporaryRegistryKey _registry = new();
    private readonly ManualResetEvent _clientExit = new(false);
    private readonly BlockingCollection<SteamEvent> _events = [];
    private volatile bool _clientAlive = true;

    public void Dispose()
    {
        _registry.Dispose();
        _clientExit.Dispose();
        _events.Dispose();
    }

    [Fact]
    public void It_follows_a_game_from_start_to_a_client_crash()
    {
        _registry.SetSteam(10, 0);
        using var loop = new EventLoop();
        var thread = new Thread(() =>
        {
            using var monitor = new SteamMonitor(loop, _registry.Key, _ => _clientAlive, _ => _clientExit, _events.Add);
            monitor.Refresh();
            loop.Run();
        });
        thread.Start();
        try
        {
            Assert.Equal(new SteamEvent.ClientStarted(10), Next());

            _registry.Key.SetValue("RunningAppID", 440);
            Assert.Equal(new SteamEvent.GameStarted(440), Next());

            // The crash leaves the registry untouched: only the process handle tells.
            _clientAlive = false;
            _clientExit.Set();
            Assert.Equal(new SteamEvent.GameStopped(440, ClientLost: true), Next());
            Assert.Equal(new SteamEvent.ClientStopped(10), Next());
            Assert.Empty(_events);
        }
        finally
        {
            loop.Stop();
            Assert.True(thread.Join(s_timeout));
        }
    }

    private SteamEvent Next()
    {
        Assert.True(_events.TryTake(out SteamEvent? steamEvent, s_timeout), "No event arrived in time.");
        return steamEvent;
    }
}
