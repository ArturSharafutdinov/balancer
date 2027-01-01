namespace Balancer.Core.Messages;

/// <summary>When a message is shown.</summary>
public enum MessageSet
{
    OutsideSchedule,
    LimitReached,
    EndOfSession,
}

/// <summary>A message that helps to stop playing.</summary>
/// <param name="Reason">Why it is better not to play now.</param>
/// <param name="Activity">What to do instead. It can be empty.</param>
public sealed record Message(string Reason, string Activity)
{
    /// <summary>
    /// Reads messages from plain text. A message has two lines, the reason and the activity, and an empty line separates
    /// messages. Repeated messages and additional lines are skipped.
    /// </summary>
    public static IReadOnlyList<Message> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        List<Message> messages = [];
        List<string> lines = [];
        foreach (string line in text.ReplaceLineEndings("\n").Split('\n').Append(""))
        {
            string content = line.Trim().Trim('\uFEFF');
            if (content.Length > 0)
            {
                lines.Add(content);
            }
            else if (lines.Count > 0)
            {
                Message message = new(lines[0], lines.ElementAtOrDefault(1) ?? "");
                if (!messages.Contains(message))
                {
                    messages.Add(message);
                }

                lines.Clear();
            }
        }

        return messages;
    }
}
