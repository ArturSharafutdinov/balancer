using System.Text.Json.Serialization;
using Balancer.Core.Messages;
using Balancer.Core.Rules;

namespace Balancer.Core.Commands;

public enum AgentCommand
{
    /// <summary>Changes nothing and returns the state.</summary>
    Status,

    /// <summary>Extends the running session.</summary>
    Extend,

    /// <summary>Saves changed rules. Needs <see cref="AgentRequest.Before"/> and <see cref="AgentRequest.After"/>.</summary>
    Save,

    /// <summary>Cancels a change that waits. Needs <see cref="AgentRequest.Change"/>.</summary>
    Cancel,

    /// <summary>Replaces the messages of one set. Needs <see cref="AgentRequest.Messages"/>.</summary>
    SaveMessages,

    /// <summary>Restores a backup. Needs <see cref="AgentRequest.Path"/>.</summary>
    Restore,
}

/// <summary>What the interface asks the agent to do.</summary>
/// <param name="Command">The command.</param>
/// <param name="Before">The rules the user saw.</param>
/// <param name="After">The rules the user saved.</param>
/// <param name="Change">The ID of a waiting change.</param>
/// <param name="Messages">All messages of a set.</param>
/// <param name="Path">The full path of a backup.</param>
public sealed record AgentRequest(
    AgentCommand Command, RuleSet? Before = null, RuleSet? After = null, Guid? Change = null, MessageList? Messages = null, string? Path = null);

/// <summary>The answer to every command.</summary>
/// <param name="Problem">Why the command was not carried out, or null. It is meant for a log, not for the user.</param>
/// <param name="Deadline">When the running game will be closed, or null.</param>
/// <param name="ExtensionsLeft">How many extensions can still be used.</param>
/// <param name="ExtensionLength">How much time one extension adds.</param>
public sealed record AgentReply(string? Problem = null, DateTimeOffset? Deadline = null, int ExtensionsLeft = 0, TimeSpan ExtensionLength = default);

/// <summary>Converts messages to JSON without reflection, which Native AOT does not support.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AgentRequest))]
[JsonSerializable(typeof(AgentReply))]
public sealed partial class AgentJson : JsonSerializerContext;
