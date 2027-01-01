using System.IO.Pipes;
using System.Text.Json;
using Balancer.Agent.Monitoring;
using Balancer.Core.Commands;

namespace Balancer.Agent.Enforcement;

/// <summary>
/// Receives commands of the interface through a named pipe. Waiting for a connection uses no thread. Commands are
/// carried out on the thread of the event loop, so the rest of the agent does not need locks.
/// </summary>
internal sealed class CommandServer : IDisposable
{
    private static readonly TimeSpan s_defaultClientTimeout = TimeSpan.FromSeconds(5), s_retryDelay = TimeSpan.FromMinutes(1);
    private readonly string _pipeName;
    private readonly EventLoop _loop;
    private readonly Func<AgentRequest, AgentReply> _execute;
    private readonly AgentLog _log;
    private readonly TimeSpan _clientTimeout;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _listening;

    public CommandServer(string pipeName, EventLoop loop, Func<AgentRequest, AgentReply> execute, AgentLog log, TimeSpan? clientTimeout = null)
    {
        _pipeName = pipeName;
        _loop = loop;
        _execute = execute;
        _log = log;
        _clientTimeout = clientTimeout ?? s_defaultClientTimeout;
        _listening = Task.Run(ListenAsync);
    }

    public void Dispose()
    {
        _stop.Cancel();
        // A command that still waits for the loop is cancelled as well, so this does not hang.
        _listening.Wait();
        _stop.Dispose();
    }

    private async Task ListenAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using NamedPipeServerStream pipe = new(
                    _pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                try
                {
                    await pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                }
                catch (IOException)
                {
                    // A client has connected and left before the wait began. The next one needs a new pipe.
                    continue;
                }

                await ServeAsync(pipe).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Another program has taken the name of the pipe. Everything except the commands keeps working.
                _log.Write($"commands are not available: {e.Message}");
                await Task.Delay(s_retryDelay, _stop.Token).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
            }
        }
    }

    private async Task ServeAsync(NamedPipeServerStream pipe)
    {
        // A client that hangs must not block the next one.
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        limit.CancelAfter(_clientTimeout);
        try
        {
            using StreamReader reader = new(pipe, leaveOpen: true);
            if (await reader.ReadLineAsync(limit.Token).ConfigureAwait(false) is not { } line)
            {
                return;
            }

            AgentReply reply = await ExecuteAsync(line).WaitAsync(limit.Token).ConfigureAwait(false);
            byte[] json = [.. JsonSerializer.SerializeToUtf8Bytes(reply, AgentJson.Default.AgentReply), (byte)'\n'];
            await pipe.WriteAsync(json, limit.Token).ConfigureAwait(false);
            // The client closes its end after it has read the reply. Closing this end first could lose the reply.
            await reader.ReadLineAsync(limit.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or OperationCanceledException && !_stop.IsCancellationRequested)
        {
            // The client has closed the connection or did not finish in time.
        }
    }

    private Task<AgentReply> ExecuteAsync(string line)
    {
        TaskCompletionSource<AgentReply> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _loop.Post(() =>
        {
            try
            {
                AgentRequest? request = JsonSerializer.Deserialize(line, AgentJson.Default.AgentRequest);
                result.SetResult(request is null ? new AgentReply("The request is empty.") : _execute(request));
            }
            catch (Exception e)
            {
                // Whatever a command does wrong, the agent must keep watching the games.
                _log.Write($"command failed: {e.GetType().Name}: {e.Message}");
                result.TrySetResult(new AgentReply(e.Message));
            }
        });
        return result.Task;
    }
}
