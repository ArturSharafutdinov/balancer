namespace Balancer.Core.Messages;

/// <summary>The messages of a file that a set does not have yet.</summary>
/// <param name="New">The messages to add, in the order of the file.</param>
/// <param name="TooLong">How many messages were left out because they are too long.</param>
public sealed record MessageImport(IReadOnlyList<Message> New, int TooLong)
{
    /// <summary>Reads a file with the format of <see cref="Message.Parse"/>. A message that is turned off counts as known.</summary>
    public static MessageImport Read(string text, IEnumerable<Message> existing)
    {
        ArgumentNullException.ThrowIfNull(existing);
        HashSet<Message> known = [.. existing.Select(message => message with { IsEnabled = true })];
        Message[] unknown = [.. Message.Parse(text).Where(message => !known.Contains(message))];
        Message[] added = [.. unknown.Where(message => message.CanBeSaved())];
        return new MessageImport(added, unknown.Length - added.Length);
    }
}
