using System.Globalization;

namespace Balancer.Agent;

/// <summary>A short text log. It contains starts, stops and errors, but no names of games or programs.</summary>
internal sealed class AgentLog(string folder)
{
    public const long MaxLength = 256 * 1024;

    public void Write(string message)
    {
        try
        {
            string path = Path.Combine(folder, "agent.log");
            Directory.CreateDirectory(folder);
            if (new FileInfo(path) is { Exists: true, Length: > MaxLength })
            {
                File.Move(path, path + ".old", overwrite: true);
            }

            File.AppendAllText(path, string.Create(CultureInfo.InvariantCulture, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz} {message}{Environment.NewLine}"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The agent must keep working without a log.
        }
    }
}
