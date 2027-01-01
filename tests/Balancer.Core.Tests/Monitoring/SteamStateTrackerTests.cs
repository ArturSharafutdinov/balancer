using Balancer.Core.Monitoring;

namespace Balancer.Core.Tests.Monitoring;

public sealed class SteamStateTrackerTests
{
    private readonly SteamStateTracker _tracker = new();

    [Fact]
    public void Nothing_is_reported_while_steam_is_closed()
    {
        Assert.Empty(_tracker.Update(SteamSnapshot.Stopped));
    }

    [Fact]
    public void An_unchanged_snapshot_reports_nothing()
    {
        _tracker.Update(new SteamSnapshot(10, 440));

        Assert.Empty(_tracker.Update(new SteamSnapshot(10, 440)));
    }

    [Fact]
    public void The_client_and_then_a_game_start()
    {
        Assert.Equal([new SteamEvent.ClientStarted(10)], _tracker.Update(new SteamSnapshot(10, 0)));
        Assert.Equal([new SteamEvent.GameStarted(440)], _tracker.Update(new SteamSnapshot(10, 440)));
    }

    [Fact]
    public void A_game_already_running_at_startup_is_reported()
    {
        Assert.Equal(
            [new SteamEvent.ClientStarted(10), new SteamEvent.GameStarted(440)],
            _tracker.Update(new SteamSnapshot(10, 440)));
    }

    [Fact]
    public void Switching_games_stops_the_first_before_starting_the_second()
    {
        _tracker.Update(new SteamSnapshot(10, 440));

        Assert.Equal(
            [new SteamEvent.GameStopped(440), new SteamEvent.GameStarted(570)],
            _tracker.Update(new SteamSnapshot(10, 570)));
    }

    [Fact]
    public void A_dead_client_ends_the_game_even_if_steam_left_it_in_the_registry()
    {
        _tracker.Update(new SteamSnapshot(10, 440));

        Assert.Equal(
            [new SteamEvent.GameStopped(440, ClientLost: true), new SteamEvent.ClientStopped(10)],
            _tracker.Update(new SteamSnapshot(0, 440)));
        Assert.Equal(SteamSnapshot.Stopped, _tracker.Current);
    }

    [Fact]
    public void A_restarted_client_ends_the_old_session()
    {
        _tracker.Update(new SteamSnapshot(10, 440));

        Assert.Equal(
            [
                new SteamEvent.GameStopped(440, ClientLost: true),
                new SteamEvent.ClientStopped(10),
                new SteamEvent.ClientStarted(20),
                new SteamEvent.GameStarted(440),
            ],
            _tracker.Update(new SteamSnapshot(20, 440)));
    }
}
