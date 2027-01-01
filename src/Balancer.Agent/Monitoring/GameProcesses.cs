using Windows.Win32;

namespace Balancer.Agent.Monitoring;

internal static unsafe class GameProcesses
{
    /// <summary>Takes one snapshot of the processes whose executable lies inside a directory.</summary>
    public static IReadOnlyList<(int ProcessId, string Path)> FindInDirectory(string directory)
    {
        string prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)) + Path.DirectorySeparatorChar;
        var found = new List<(int, string)>();
        foreach (uint processId in GetProcessIds())
        {
            if (processId != 0
                && ProcessInfo.GetExecutablePath((int)processId) is { } path
                && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                found.Add(((int)processId, path));
            }
        }

        return found;
    }

    private static uint[] GetProcessIds()
    {
        for (int capacity = 1024; ; capacity *= 2)
        {
            uint[] ids = new uint[capacity];
            uint bytes;
            fixed (uint* pointer = ids)
            {
                if (!PInvoke.EnumProcesses(pointer, (uint)(capacity * sizeof(uint)), &bytes))
                {
                    return [];
                }
            }

            int count = (int)(bytes / sizeof(uint));
            if (count < capacity)
            {
                return ids[..count];
            }
        }
    }
}
