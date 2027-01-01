using Balancer.Agent.Monitoring;
using Balancer.Core.Monitoring;

namespace Balancer.Agent.Tests.Monitoring;

public sealed class SteamRegistryTests : IDisposable
{
    private readonly TemporaryRegistryKey _registry = new();

    public void Dispose() => _registry.Dispose();

    [Fact]
    public void Missing_values_mean_steam_is_stopped()
    {
        Assert.Equal(SteamSnapshot.Stopped, new SteamRegistry(_registry.Key, _ => true).Read());
    }

    [Fact]
    public void A_live_client_and_its_game_are_read()
    {
        _registry.SetSteam(10, 440);

        Assert.Equal(new SteamSnapshot(10, 440), new SteamRegistry(_registry.Key, id => id == 10).Read());
    }

    [Fact]
    public void Values_left_by_a_dead_client_are_ignored()
    {
        _registry.SetSteam(10, 440);

        Assert.Equal(SteamSnapshot.Stopped, new SteamRegistry(_registry.Key, _ => false).Read());
    }

    [Fact]
    public void App_ids_above_the_signed_range_survive()
    {
        _registry.SetSteam(10, unchecked((int)3_000_000_000));

        Assert.Equal(3_000_000_000u, new SteamRegistry(_registry.Key, _ => true).Read().RunningAppId);
    }
}
