using System.IO.Pipes;
using Balancer.Agent.Enforcement;
using Balancer.Agent.Monitoring;
using Balancer.Core.Commands;

namespace Balancer.Agent.Tests.Enforcement;

public sealed class CommandServerTests : IDisposable
{
    private readonly string _pipeName = $"Balancer.Tests.{Guid.NewGuid():N}";
    private readonly string _folder = Directory.CreateTempSubdirectory("balancer-tests-").FullName;
    private readonly EventLoop _loop = new();
    private readonly Task _running;
    private readonly CommandServer _server;

    public CommandServerTests()
    {
        _running = Task.Factory.StartNew(_loop.Run, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        _server = new CommandServer(_pipeName, _loop, _ => new AgentReply("Done"), new AgentLog(_folder), TimeSpan.FromMilliseconds(200));
    }

    private string LogPath => Path.Combine(_folder, "agent.log");

    public void Dispose()
    {
        _server.Dispose();
        _loop.Stop();
        _running.Wait(TestContext.Current.CancellationToken);
        _loop.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Clients_that_leave_at_once_do_not_block_the_next_one()
    {
        for (int i = 0; i < 300; i++)
        {
            await using NamedPipeClientStream pipe = Connect();
            await pipe.ConnectAsync(5_000, TestContext.Current.CancellationToken);
        }

        await CheckThatServerAnswers();
    }

    [Fact]
    public async Task A_client_that_hangs_does_not_block_the_next_one()
    {
        await using NamedPipeClientStream hanging = Connect();
        await hanging.ConnectAsync(5_000, TestContext.Current.CancellationToken);

        await CheckThatServerAnswers();
    }

    private async Task CheckThatServerAnswers()
    {
        Assert.Equal("Done", (await new AgentClient(_pipeName, TimeSpan.FromSeconds(5)).SendAsync(new AgentRequest(AgentCommand.Status)))?.Problem);
        Assert.False(File.Exists(LogPath));
    }

    private NamedPipeClientStream Connect() => new(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
}
