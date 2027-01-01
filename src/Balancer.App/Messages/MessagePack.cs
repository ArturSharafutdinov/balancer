using System.IO;
using Balancer.App.Localization;
using Balancer.Core.Messages;

namespace Balancer.App.Messages;

/// <summary>The messages that come with the app. They are neutral: they know nothing about the user.</summary>
public static class MessagePack
{
    /// <summary>Returns the messages of a set in one language. The format is the same as for imported files.</summary>
    public static IReadOnlyList<Message> Load(MessageSet set, Language language)
    {
        ArgumentNullException.ThrowIfNull(language);
        string name = $"Messages.{language.Code}.{set}.txt";
        using Stream stream = typeof(MessagePack).Assembly.GetManifestResourceStream(name) ?? throw new ArgumentException($"There are no messages '{name}'.", nameof(set));
        using StreamReader reader = new(stream);
        return Message.Parse(reader.ReadToEnd());
    }

    public static Message Pick(MessageSet set, Language language, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        IReadOnlyList<Message> messages = Load(set, language);
        return messages[random.Next(messages.Count)];
    }
}
