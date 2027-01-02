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
/// <param name="IsEnabled">False if the user has turned the message off.</param>
public sealed record Message(string Reason, string Activity, bool IsEnabled = true)
{
    /// <summary>The longest reason or activity. Longer ones do not fit into the block window.</summary>
    public const int MaxLength = 200;

    /// <summary>Tells whether the message can be saved.</summary>
    public bool CanBeSaved() => !string.IsNullOrWhiteSpace(Reason) && IsShortLine(Reason) && IsShortLine(Activity);

    /// <summary>
    /// Reads messages from plain text. A message has two lines, the reason and the activity, and an empty line separates
    /// messages. Repeated messages and additional lines are skipped.
    /// </summary>
    public static IReadOnlyList<Message> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        List<Message> messages = [];
        HashSet<Message> known = [];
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
                if (known.Add(message))
                {
                    messages.Add(message);
                }

                lines.Clear();
            }
        }

        return messages;
    }

    /// <summary>Writes messages as the text that <see cref="Parse"/> reads. It does not tell which ones are turned off.</summary>
    public static string Format(IEnumerable<Message> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        string newLine = Environment.NewLine;
        return string.Join(newLine, messages.Select(message => message.Reason + newLine + (message.Activity.Length > 0 ? message.Activity + newLine : "")));
    }

    private static bool IsShortLine(string text) => text is { Length: <= MaxLength } && !text.AsSpan().ContainsAny('\r', '\n');
}
