using Balancer.Agent.Tests.Monitoring;
using Balancer.Core.Commands;
using Balancer.Data;
using Microsoft.Data.Sqlite;

namespace Balancer.Agent.Tests;

/// <summary>A Steam client made of a temporary registry key and a library with one game, and a folder for the agent's files.</summary>
internal sealed class FakeSteam : IDisposable
{
    public const int ClientId = 10, GameId = 440;
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);
    private readonly TemporaryRegistryKey _registry = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("balancer-tests-").FullName;

    public FakeSteam()
    {
        string library = Path.Combine(_folder, "Steam", "steamapps");
        Directory.CreateDirectory(library);
        File.WriteAllText(Path.Combine(library, $"appmanifest_{GameId}.acf"),
            $$"""
            "AppState" { "appid" "{{GameId}}" "name" "Team Fortress 2" "installdir" "TF2" }
            """);
        _registry.Key.SetValue("SteamPath", Path.Combine(_folder, "Steam"));
        _registry.SetSteam(ClientId, 0);
        Settings = new AgentSettings(
            $@"Local\Balancer.Tests.{Guid.NewGuid():N}", $"Balancer.Tests.{Guid.NewGuid():N}", Path.Combine(_folder, "Data"), _registry.Path,
            id => id == ClientId, _ => null, TimeSpan.FromSeconds(10), (_, _) => Desktop);
    }

    public AgentSettings Settings { get; }

    public FakeComputer Desktop { get; } = new();

    public AgentClient Client => new(Settings.PipeName, s_timeout);

    public string Log => File.ReadAllText(Path.Combine(Settings.Folder, "agent.log"));

    public static void WaitFor(Func<bool> condition, string what) => Assert.True(SpinWait.SpinUntil(condition, s_timeout), $"Not in time: {what}");

    public void StartGame() => _registry.SetSteam(ClientId, GameId);

    public void StopGame() => _registry.SetSteam(ClientId, 0);

    public void StopSteam() => _registry.SetSteam(0, 0);

    public void Uninstall() => _registry.Key.DeleteValue("SteamPath");

    /// <summary>The end reasons of all saved sessions. A running one is empty.</summary>
    public IReadOnlyList<string> Sessions()
    {
        List<string> reasons = [];
        try
        {
            using SqliteConnection? database = Database.OpenForReading(Settings.DatabasePath);
            if (database is null)
            {
                return reasons;
            }

            using SqliteCommand command = database.CreateCommand();
            command.CommandText = "SELECT end_reason FROM sessions ORDER BY id";
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                reasons.Add(reader.IsDBNull(0) ? "" : reader.GetString(0));
            }
        }
        catch (SqliteException)
        {
            // The agent is creating the tables right now.
            return [];
        }

        return reasons;
    }

    public void Dispose()
    {
        _registry.Dispose();
        Directory.Delete(_folder, recursive: true);
    }
}
