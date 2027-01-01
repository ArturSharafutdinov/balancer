using System.Globalization;

namespace Balancer.Core.Steam;

/// <summary>
/// Finds installed Steam apps in every library of a Steam installation.
/// Files are read on each call, so games installed later are found without a refresh.
/// </summary>
/// <remarks>
/// Steam rewrites these files at any time. Whatever is missing, unreadable or malformed is skipped.
/// </remarks>
public sealed class SteamLibraryCatalog
{
    private const string ManifestPrefix = "appmanifest_";
    private const string ManifestExtension = ".acf";

    private static readonly EnumerationOptions s_manifestEnumeration = new()
    {
        AttributesToSkip = FileAttributes.None,
        IgnoreInaccessible = true,
    };

    private readonly string _steamPath;

    /// <param name="steamPath">Steam's own directory. Forward slashes, as in the registry, are accepted.</param>
    public SteamLibraryCatalog(string steamPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(steamPath);
        _steamPath = Path.GetFullPath(steamPath);
    }

    public SteamApp? FindApp(uint appId)
    {
        foreach (string library in GetLibraries())
        {
            if (ReadManifest(library, appId) is { } app)
            {
                return app;
            }
        }

        return null;
    }

    /// <summary>Finds the app whose install directory contains the executable.</summary>
    /// <param name="executablePath">Absolute path. The file itself does not have to exist.</param>
    public SteamApp? FindAppByExecutable(string executablePath)
    {
        ArgumentNullException.ThrowIfNull(executablePath);
        if (TryNormalize(executablePath) is not { } executable)
        {
            return null;
        }

        SteamApp? closest = null;
        foreach (string library in GetLibraries())
        {
            // Most executables are not Steam games: do not read any manifest for them.
            if (!IsInside(executable, GetCommonDirectory(library)))
            {
                continue;
            }

            foreach (uint appId in GetAppIds(library))
            {
                // Install directories can be nested, the innermost one owns the file.
                if (ReadManifest(library, appId) is { } app
                    && IsInside(executable, app.InstallDirectory)
                    && (closest is null || app.InstallDirectory.Length > closest.InstallDirectory.Length))
                {
                    closest = app;
                }
            }
        }

        return closest;
    }

    private List<string> GetLibraries()
    {
        List<string> libraries = [_steamPath];
        VdfNode? folders = ReadFile(Path.Combine(GetSteamAppsDirectory(_steamPath), "libraryfolders.vdf"))?["libraryfolders"];
        foreach (VdfNode entry in folders?.Children ?? [])
        {
            // Libraries have numeric keys; the old layout keeps other settings next to them.
            if (!TryParseId(entry.Key, out _))
            {
                continue;
            }

            // New layout: "0" { "path" "D:\\Lib" }. Old layout: "1" "D:\\Lib".
            string? path = entry.Value ?? entry["path"]?.Value;
            if (path is not null
                && TryNormalize(path) is { } library
                && !libraries.Contains(library, StringComparer.OrdinalIgnoreCase))
            {
                libraries.Add(library);
            }
        }

        return libraries;
    }

    private static IEnumerable<uint> GetAppIds(string library)
    {
        string[] files;
        try
        {
            files = Directory.GetFiles(
                GetSteamAppsDirectory(library),
                ManifestPrefix + "*" + ManifestExtension,
                s_manifestEnumeration);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        foreach (string file in files)
        {
            if (TryParseId(Path.GetFileNameWithoutExtension(file)[ManifestPrefix.Length..], out uint appId))
            {
                yield return appId;
            }
        }
    }

    private static SteamApp? ReadManifest(string library, uint appId)
    {
        string fileName = string.Create(CultureInfo.InvariantCulture, $"{ManifestPrefix}{appId}{ManifestExtension}");
        VdfNode? state = ReadFile(Path.Combine(GetSteamAppsDirectory(library), fileName))?["AppState"];
        if (!TryParseId(state?["appid"]?.Value, out uint actualId)
            || actualId != appId
            || state?["installdir"]?.Value is not { } installDir
            || ResolveInstallDirectory(library, installDir) is not { } installDirectory)
        {
            return null;
        }

        string? name = state["name"]?.Value;
        return new SteamApp(appId, string.IsNullOrWhiteSpace(name) ? installDir : name, installDirectory);
    }

    private static string? ResolveInstallDirectory(string library, string installDir)
    {
        // Windows drops trailing dots and spaces, so ".. " is as dangerous as "..".
        if (Path.IsPathRooted(installDir)
            || installDir.Split('/', '\\').Any(segment => segment.Trim(' ', '.').Length == 0))
        {
            return null;
        }

        string common = GetCommonDirectory(library);
        return TryNormalize(Path.Combine(common, installDir)) is { } directory && IsInside(directory, common)
            ? directory
            : null;
    }

    private static VdfNode? ReadFile(string path)
    {
        try
        {
            // Never get in the way of Steam replacing the file.
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return VdfNode.Parse(reader.ReadToEnd());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException)
        {
            return null;
        }
    }

    private static string? TryNormalize(string path)
    {
        try
        {
            return Path.IsPathFullyQualified(path) ? Path.GetFullPath(path) : null;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            return null;
        }
    }

    private static bool IsInside(string path, string directory)
    {
        string prefix = Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar;
        return path.Length > prefix.Length && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryParseId(string? text, out uint id) =>
        uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out id);

    private static string GetSteamAppsDirectory(string library) => Path.Combine(library, "steamapps");

    private static string GetCommonDirectory(string library) => Path.Combine(library, "steamapps", "common");
}
