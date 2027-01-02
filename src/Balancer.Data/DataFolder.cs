namespace Balancer.Data;

/// <summary>Where Balancer keeps its files.</summary>
public static class DataFolder
{
    public const string DatabaseFile = "balancer.db";

    /// <summary>The folder from <c>BALANCER_DATA_DIR</c>, or <c>%LOCALAPPDATA%\Balancer</c>.</summary>
    public static string Path
    {
        get
        {
            string? folder = Environment.GetEnvironmentVariable("BALANCER_DATA_DIR");
            return string.IsNullOrWhiteSpace(folder)
                ? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Balancer")
                : folder;
        }
    }

    public static string Database => System.IO.Path.Combine(Path, DatabaseFile);

    /// <summary>The messages that the block window has shown lately. The interface writes this file.</summary>
    public static string RecentMessages => System.IO.Path.Combine(Path, "recent-messages.json");
}
