using System.Diagnostics;
using Balancer.Agent.Monitoring;

namespace Balancer.Agent.Tests.Monitoring;

public sealed class ProcessInfoTests
{
    [Fact]
    public void The_current_process_is_described()
    {
        using Process current = Process.GetCurrentProcess();

        Assert.Equal(Environment.ProcessPath, ProcessInfo.GetExecutablePath(current.Id), ignoreCase: true);
        Assert.Equal(current.StartTime.ToUniversalTime(), ProcessInfo.GetStartTimeUtc(current.Id));
        Assert.False(ProcessInfo.IsSteamClient(current.Id));
    }

    [Fact]
    public void A_missing_process_is_not_an_error()
    {
        // Windows process ids are multiples of four.
        const int missing = int.MaxValue;

        Assert.Null(ProcessInfo.GetExecutablePath(missing));
        Assert.Null(ProcessInfo.GetStartTimeUtc(missing));
        Assert.Null(ProcessInfo.OpenExitHandle(missing));
    }

    [Fact]
    public void The_exit_handle_is_signalled_when_the_process_ends()
    {
        using Process child = Process.Start(new ProcessStartInfo("cmd.exe", "/c pause")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        })!;
        using WaitHandle? exit = ProcessInfo.OpenExitHandle(child.Id);

        Assert.NotNull(exit);
        Assert.False(exit.WaitOne(0));
        child.StandardInput.Close();
        Assert.True(exit.WaitOne(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void Processes_are_found_by_directory()
    {
        string directory = Path.GetDirectoryName(Environment.ProcessPath)!;

        Assert.Contains(GameProcesses.FindInDirectory(directory), process => process.ProcessId == Environment.ProcessId);
        Assert.Empty(GameProcesses.FindInDirectory(Path.Combine(directory, "missing")));
    }
}
