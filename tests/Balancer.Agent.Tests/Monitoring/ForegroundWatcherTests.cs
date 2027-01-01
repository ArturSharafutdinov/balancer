using System.Diagnostics;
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
    public void The_exit_of_a_process_is_reported_once_on_the_loop()
    {
        using EventLoop loop = new();
        WindowsGameEnvironment environment = new(loop);
        using Process child = Process.Start(new ProcessStartInfo("cmd.exe", "/c pause") { RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;
        using Process other = Process.Start(new ProcessStartInfo("cmd.exe", "/c pause") { RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;
        int exits = 0;
        using IDisposable? watch = environment.WatchExit(child.Id, () =>
        {
            exits++;
            loop.Stop();
        });
        environment.WatchExit(other.Id, () => exits += 10)!.Dispose();

        using Timer watchdog = new(_ => loop.Stop(), null, TimeSpan.FromSeconds(10), Timeout.InfiniteTimeSpan);
        other.StandardInput.Close();
        child.StandardInput.Close();
        loop.Run();

        Assert.Equal(1, exits);
        Assert.Null(environment.WatchExit(int.MaxValue, () => { }));
    }

    [Fact]
    public void The_environment_finds_processes_and_their_start()
    {
        using EventLoop loop = new();
        WindowsGameEnvironment environment = new(loop);
        string directory = Path.GetDirectoryName(Environment.ProcessPath)!;

        Assert.Contains(Environment.ProcessId, environment.FindProcesses(directory));
        Assert.InRange(environment.GetStartTimeUtc(Environment.ProcessId)!.Value, DateTime.UtcNow.AddHours(-1), DateTime.UtcNow);
        Assert.Equal(Environment.ProcessPath, environment.GetPath(Environment.ProcessId), ignoreCase: true);
        Assert.Empty(environment.FindProcesses(Path.Combine(directory, "missing")));
    }
}
