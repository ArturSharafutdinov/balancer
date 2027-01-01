using Balancer.Agent.Monitoring;

namespace Balancer.Agent.Tests;

[Collection(SingleInstance.Name)]
public sealed class ProbeTests : IDisposable
{
    private readonly FakeSteam _steam = new();

    public void Dispose() => _steam.Dispose();

    [Fact]
    public async Task It_prints_steam_and_game_events_and_records_nothing()
    {
        using EventLoop loop = new();
        using SharedText output = new();
        Task<int> probe = Task.Factory.StartNew(
            () => Probe.Run(_steam.Settings, loop, output), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        WaitForText("steam started, process 10");
        _steam.StartGame();
        WaitForText("game started, 440 \"Team Fortress 2\"");
        _steam.StopGame();
        WaitForText("game stopped, 440 \"Team Fortress 2\"");
        loop.Stop();

        Assert.Equal(0, await probe);
        Assert.False(Directory.Exists(_steam.Settings.Folder));

        void WaitForText(string expected) => FakeSteam.WaitFor(() => output.ToString().Contains(expected, StringComparison.Ordinal), expected);
    }

    [Fact]
    public void Without_steam_it_says_so()
    {
        _steam.Uninstall();
        using EventLoop loop = new();
        using StringWriter output = new();

        Assert.Equal(1, Probe.Run(_steam.Settings, loop, output));
        Assert.Contains("Steam is not installed", output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Text that one thread writes while another one reads it.</summary>
    private sealed class SharedText : StringWriter
    {
        private readonly Lock _lock = new();

        public override void WriteLine(string? value)
        {
            lock (_lock)
            {
                base.WriteLine(value);
            }
        }

        public override string ToString()
        {
            lock (_lock)
            {
                return base.ToString();
            }
        }
    }
}
