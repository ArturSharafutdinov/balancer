using Windows.Win32;

namespace Balancer.Agent.Monitoring;

internal static unsafe class GameProcesses
{
    /// <summary>Takes one snapshot of the processes of a program, or of all programs inside a directory.</summary>
    /// <param name="path">The path of the executable or of the directory.</param>
    public static IReadOnlyList<int> Find(string path)
    {
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)), prefix = full + Path.DirectorySeparatorChar;
        List<int> found = [];
        foreach (uint processId in GetProcessIds())
        {
            if (processId != 0
                && ProcessInfo.GetExecutablePath((int)processId) is { } executable
                && (executable.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || executable.Equals(full, StringComparison.OrdinalIgnoreCase)))
            {
                found.Add((int)processId);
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
