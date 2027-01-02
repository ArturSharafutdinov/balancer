using System.IO;
using System.Text.Json;

namespace Balancer.App.Settings;

/// <summary>
/// Settings of the interface itself. They do not affect the rules, so the app stores them in its own file
/// instead of the database, which only the agent writes to.
/// </summary>
/// <param name="Language">The code of the language, or null to follow Windows.</param>
/// <param name="IsSteamOfferAnswered">The user has already decided about the autostart of Steam.</param>
public sealed record Preferences(string? Language = null, bool IsSteamOfferAnswered = false)
{
    private static readonly JsonSerializerOptions s_options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static string DefaultPath
    {
        get
        {
            string? folder = Environment.GetEnvironmentVariable("BALANCER_DATA_DIR");
            folder = string.IsNullOrWhiteSpace(folder)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Balancer")
                : folder;
            return Path.Combine(folder, "app.json");
        }
    }

    /// <summary>Reads the file. A missing or damaged file gives the defaults: the interface must open anyway.</summary>
    public static Preferences Load(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path), s_options) ?? new Preferences();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Preferences();
        }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, s_options));
        File.Move(temporary, path, overwrite: true);
    }
}
