namespace Balancer.Core.Messages;

/// <summary>Chooses messages so that the same one does not come back soon.</summary>
public static class MessageRotation
{
    /// <summary>
    /// Returns a random message from those that are turned on, or null if there are none. A message comes back only after
    /// half of the others have been shown, so with two messages they alternate.
    /// </summary>
    /// <param name="messages">All messages of the set.</param>
    /// <param name="recent">The messages shown before, the newest last.</param>
    /// <param name="random">Chooses the message.</param>
    public static Message? Pick(IEnumerable<Message> messages, IReadOnlyList<Message> recent, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        Message[] enabled = [.. messages.Where(message => message.IsEnabled).Distinct()];
        if (enabled.Length == 0)
        {
            return null;
        }

        // Messages that were changed or turned off in the meantime do not count.
        HashSet<Message> resting = [.. recent.Reverse().Where(enabled.Contains).Distinct().Take(enabled.Length / 2)];
        Message[] ready = [.. enabled.Where(message => !resting.Contains(message))];
        return ready[random.Next(ready.Length)];
    }
}
