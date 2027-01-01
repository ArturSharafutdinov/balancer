using Balancer.Agent.Tracking;
using Balancer.Core.Steam;

namespace Balancer.Agent.Enforcement;

/// <param name="steam">The library of Steam, or null if Steam is not installed.</param>
/// <param name="isBlocked">Looks a program up in the rules.</param>
internal sealed class GameCatalog(SteamLibraryCatalog? steam, Func<string, bool> isBlocked) : IGameCatalog
{
    public SteamApp? FindApp(uint appId) => steam?.FindApp(appId);

    public SteamApp? FindAppByExecutable(string path) => steam?.FindAppByExecutable(path);

    public bool IsBlockedProgram(string path) => isBlocked(path);
}
