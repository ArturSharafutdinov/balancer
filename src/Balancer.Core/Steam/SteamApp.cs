namespace Balancer.Core.Steam;

/// <summary>An installed Steam app.</summary>
/// <param name="AppId">Steam application ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="InstallDirectory">Absolute path of the directory with the app's files.</param>
public sealed record SteamApp(uint AppId, string Name, string InstallDirectory);
