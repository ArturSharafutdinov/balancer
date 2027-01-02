using System.IO;
using System.Text.Json;
using Balancer.Core.Messages;

namespace Balancer.App.Messages;

/// <summary>
/// Remembers which messages were shown last. This does not affect the rules, so the interface keeps it in its own file.
/// If the file is lost, a message only comes back earlier.
/// </summary>
public sealed class RecentMessages(string path)
{
    // Long enough for a set of a thousand messages.
    private const int Limit = 500;

    /// <summary>Returns the messages of a set that were shown before, the newest last.</summary>
    public IReadOnlyList<Message> Read(MessageSet set) => Load().GetValueOrDefault(set, []);

    public void Add(MessageSet set, Message message)
    {
        Dictionary<MessageSet, Message[]> shown = Load();
        shown[set] = [.. shown.GetValueOrDefault(set, []).Append(message).TakeLast(Limit)];
        try
        {
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(shown));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The window is more important than the order of messages.
        }
    }

    private Dictionary<MessageSet, Message[]> Load()
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<MessageSet, Message[]>>(File.ReadAllText(path)) ?? [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }
}
