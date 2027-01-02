using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Balancer.Core.Messages;

/// <summary>All messages of one set in one language, as the user has saved them.</summary>
/// <param name="Language">The code of the language, such as "en".</param>
/// <param name="Set">When the messages are shown.</param>
/// <param name="Messages">The messages in the order of the page. An empty list means that the user wants none.</param>
public sealed record MessageList(string Language, MessageSet Set, IReadOnlyList<Message> Messages)
{
    /// <summary>Checks a list that came from another process.</summary>
    public bool IsValid([NotNullWhen(false)] out string? problem)
    {
        problem = this switch
        {
            { Language: not { Length: >= 2 and <= 20 } } => "The language is missing.",
            _ when !Enum.IsDefined(Set) => "The set of messages is unknown.",
            { Messages: null } => "The messages are missing.",
            _ when Messages.Any(message => message is null || !message.CanBeSaved()) => "A message is empty or too long.",
            _ => null,
        };
        return problem is null;
    }
}

/// <summary>Converts messages to JSON without reflection, which Native AOT does not support.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(IReadOnlyList<Message>))]
public sealed partial class MessagesJson : JsonSerializerContext;
