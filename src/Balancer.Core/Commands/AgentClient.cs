using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;

namespace Balancer.Core.Commands;

/// <summary>Sends commands to the agent. A connection carries one request and one reply, each on its own line.</summary>
public sealed class AgentClient(string pipeName, TimeSpan timeout)
{
    /// <summary>The pipe of the agent in this Windows session. Another signed-in user has another agent.</summary>
    public static string DefaultPipeName
    {
        get
        {
            using Process process = Process.GetCurrentProcess();
            return $"Balancer.Agent.{process.SessionId}";
        }
    }

    public static AgentClient Default => new(DefaultPipeName, TimeSpan.FromSeconds(3));

    /// <summary>Sends a request. Returns null if the agent is not running or does not answer.</summary>
    public async Task<AgentReply?> SendAsync(AgentRequest request)
    {
        using CancellationTokenSource limit = new(timeout);
        try
        {
            // Only an agent of the same user is accepted on the other side.
            using NamedPipeClientStream pipe = new(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(limit.Token).ConfigureAwait(false);
            using StreamReader reader = new(pipe, leaveOpen: true);
            // A StreamWriter would touch the pipe again when it is disposed and fail if the agent has just exited.
            byte[] json = [.. JsonSerializer.SerializeToUtf8Bytes(request, AgentJson.Default.AgentRequest), (byte)'\n'];
            await pipe.WriteAsync(json, limit.Token).ConfigureAwait(false);
            string? reply = await reader.ReadLineAsync(limit.Token).ConfigureAwait(false);
            return reply is null ? null : JsonSerializer.Deserialize(reply, AgentJson.Default.AgentReply);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException or JsonException)
        {
            return null;
        }
    }
}
