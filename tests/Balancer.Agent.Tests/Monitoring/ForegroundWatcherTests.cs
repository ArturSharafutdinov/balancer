using Balancer.Agent.Monitoring;
using Balancer.Agent.Tracking;

namespace Balancer.Agent.Tests.Monitoring;

[Collection(SingleInstance.Name)]
public class ForegroundWatcherTests
{
    [Fact]
    public void Only_one_watcher_can_exist_at_a_time()
    {
        using (new ForegroundWatcher(_ => { }))
        {
            Assert.Throws<InvalidOperationException>(() => new ForegroundWatcher(_ => { }));
        }

        using ForegroundWatcher next = new(_ => { });
    }

    [Fact]
    public void The_start_of_a_game_is_the_start_of_its_oldest_process()
    {
        WindowsGameEnvironment environment = new();
        string directory = Path.GetDirectoryName(Environment.ProcessPath)!;

        Assert.InRange(environment.FindOldestStartUtc(directory)!.Value, DateTime.UtcNow.AddHours(-1), DateTime.UtcNow);
        Assert.Null(environment.FindOldestStartUtc(Path.Combine(directory, "missing")));
    }
}
