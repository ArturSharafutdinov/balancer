namespace Balancer.Core.Rules;

/// <summary>Why a program cannot be added to the blocked ones.</summary>
public enum ProgramProblem
{
    None,
    Balancer,
    Steam,
    Windows,
}

/// <summary>Decides which programs can be blocked.</summary>
public static class BlockedPrograms
{
    /// <summary>Checks a program before it is added. Closing Windows programs or Balancer would harm the computer or the rules.</summary>
    /// <param name="path">The full path of the program.</param>
    /// <param name="windowsFolder">Where Windows is installed.</param>
    public static ProgramProblem Check(string path, string windowsFolder)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentException.ThrowIfNullOrEmpty(windowsFolder);
        // The path can contain ".." parts.
        path = Path.GetFullPath(path);
        string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(windowsFolder)) + Path.DirectorySeparatorChar;
        return Path.GetFileName(path).ToUpperInvariant() switch
        {
            "BALANCER.EXE" or "BALANCER.AGENT.EXE" => ProgramProblem.Balancer,
            // Steam has its own line on the list. As a program it would be taken for a game.
            "STEAM.EXE" => ProgramProblem.Steam,
            _ when path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) => ProgramProblem.Windows,
            _ => ProgramProblem.None,
        };
    }
}
