using Balancer.Core.Steam;

namespace Balancer.Core.Tests.Steam;

public sealed class SteamLibraryCatalogTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("balancer-steam-").FullName;
    private readonly string _steam;
    private readonly string _library;

    public SteamLibraryCatalogTests()
    {
        _steam = Path.Combine(_root, "Steam");
        _library = Path.Combine(_root, "Library");
        Directory.CreateDirectory(Path.Combine(_steam, "steamapps"));
        Directory.CreateDirectory(Path.Combine(_library, "steamapps"));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void FindApp_ReadsMainLibraryWithoutLibraryFoldersFile()
    {
        WriteManifest(_steam, 1643320, "S.T.A.L.K.E.R. 2: Heart of Chornobyl", "S.T.A.L.K.E.R. 2 Heart of Chornobyl");

        SteamApp? app = new SteamLibraryCatalog(_steam).FindApp(1643320);

        Assert.Equal(
            new SteamApp(
                1643320,
                "S.T.A.L.K.E.R. 2: Heart of Chornobyl",
                InstallDirectory(_steam, "S.T.A.L.K.E.R. 2 Heart of Chornobyl")),
            app);
    }

    [Fact]
    public void FindApp_AcceptsSteamPathWithForwardSlashes()
    {
        WriteManifest(_steam, 10, "Game", "Game");

        SteamApp? app = new SteamLibraryCatalog(_steam.Replace('\\', '/') + "/").FindApp(10);

        Assert.Equal(InstallDirectory(_steam, "Game"), app?.InstallDirectory);
    }

    [Fact]
    public void FindApp_ReadsNewLibraryFoldersLayout()
    {
        WriteLibraryFolders($$"""
            "libraryfolders"
            {
                "0" { "path" "{{Escape(_steam)}}" "apps" { "10" "123" } }
                "1" { "path" "{{Escape(_library)}}" "label" "" }
            }
            """);
        WriteManifest(_library, 20, "Game", "Game");

        Assert.Equal(InstallDirectory(_library, "Game"), new SteamLibraryCatalog(_steam).FindApp(20)?.InstallDirectory);
    }

    [Fact]
    public void FindApp_ReadsOldLibraryFoldersLayout()
    {
        WriteLibraryFolders($$"""
            "LibraryFolders"
            {
                "TimeNextStatsReport" "1600000000"
                "ContentStatsID" "-123"
                "1" "{{Escape(_library)}}"
            }
            """);
        WriteManifest(_library, 20, "Game", "Game");

        Assert.Equal(InstallDirectory(_library, "Game"), new SteamLibraryCatalog(_steam).FindApp(20)?.InstallDirectory);
    }

    [Fact]
    public void FindApp_SkipsUnusableLibraries()
    {
        WriteLibraryFolders($$"""
            "libraryfolders"
            {
                "1" { "path" "{{Escape(Path.Combine(_root, "Missing"))}}" }
                "2" { "path" "relative" }
                "3" { "path" "" }
                "4" { "label" "no path" }
                "5" { "path" "{{Escape(_library)}}" }
            }
            """);
        WriteManifest(_library, 20, "Game", "Game");
        var catalog = new SteamLibraryCatalog(_steam);

        Assert.NotNull(catalog.FindApp(20));
        Assert.NotNull(catalog.FindAppByExecutable(Path.Combine(InstallDirectory(_library, "Game"), "game.exe")));
        Assert.Null(catalog.FindAppByExecutable(Path.Combine(InstallDirectory(Path.Combine(_root, "Missing"), "Game"), "game.exe")));
    }

    [Fact]
    public void FindApp_UsesMainLibraryWhenLibraryFoldersFileIsMalformed()
    {
        WriteLibraryFolders("\"libraryfolders\" { \"0\" {");
        WriteManifest(_steam, 10, "Game", "Game");

        Assert.NotNull(new SteamLibraryCatalog(_steam).FindApp(10));
    }

    [Fact]
    public void FindApp_ReturnsNullWhenSteamDirectoryIsMissing()
    {
        var catalog = new SteamLibraryCatalog(Path.Combine(_root, "Missing"));

        Assert.Null(catalog.FindApp(10));
        Assert.Null(catalog.FindAppByExecutable(Path.Combine(_root, "game.exe")));
    }

    [Fact]
    public void Lookups_FindAppsAndLibrariesAddedLater()
    {
        var catalog = new SteamLibraryCatalog(_steam);
        string executable = Path.Combine(InstallDirectory(_library, "Game"), "game.exe");
        Assert.Null(catalog.FindApp(20));
        Assert.Null(catalog.FindAppByExecutable(executable));

        WriteLibraryFolders($$"""libraryfolders { 1 { path "{{Escape(_library)}}" } }""");
        WriteManifest(_library, 20, "Game", "Game");

        Assert.NotNull(catalog.FindApp(20));
        Assert.NotNull(catalog.FindAppByExecutable(executable));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\"AppState\" { \"appid\" \"10\" \"installdir\" \"Ga")]
    [InlineData("\"Other\" { \"appid\" \"10\" \"installdir\" \"Game\" }")]
    [InlineData("\"AppState\" { \"installdir\" \"Game\" }")]
    [InlineData("\"AppState\" { \"appid\" \"11\" \"installdir\" \"Game\" }")]
    [InlineData("\"AppState\" { \"appid\" \"10\" \"name\" \"Game\" }")]
    public void FindApp_SkipsUnusableManifest(string manifest)
    {
        WriteManifestText(_steam, 10, manifest);
        WriteLibraryFolders($$"""libraryfolders { 1 { path "{{Escape(_library)}}" } }""");
        var catalog = new SteamLibraryCatalog(_steam);
        Assert.Null(catalog.FindApp(10));

        WriteManifest(_library, 10, "Game", "Game");

        Assert.Equal(InstallDirectory(_library, "Game"), catalog.FindApp(10)?.InstallDirectory);
    }

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData(".. ")]
    [InlineData("../common/Game")]
    [InlineData(@"Game\..\..\Other")]
    [InlineData("/Game")]
    [InlineData(@"\Game")]
    [InlineData(@"C:\Windows")]
    [InlineData("C:Windows")]
    [InlineData(@"\\server\share")]
    [InlineData("Game\0")]
    public void FindApp_RejectsInstallDirectoryOutsideCommon(string installDir)
    {
        WriteManifest(_steam, 10, "Game", installDir);

        Assert.Null(new SteamLibraryCatalog(_steam).FindApp(10));
    }

    [Fact]
    public void FindApp_UsesInstallDirectoryNameWhenNameIsMissing()
    {
        WriteManifestText(_steam, 10, """AppState { appid 10 installdir Game }""");

        Assert.Equal("Game", new SteamLibraryCatalog(_steam).FindApp(10)?.Name);
    }

    [Fact]
    public void FindApp_ReadsManifestThatSteamHasOpenForWriting()
    {
        string path = WriteManifest(_steam, 10, "Game", "Game");
        using var writer = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);

        Assert.NotNull(new SteamLibraryCatalog(_steam).FindApp(10));
    }

    [Fact]
    public void Lookups_SkipLockedManifest()
    {
        string locked = WriteManifest(_steam, 10, "Locked", "Locked");
        WriteManifest(_steam, 20, "Game", "Game");
        using var writer = new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var catalog = new SteamLibraryCatalog(_steam);

        Assert.Null(catalog.FindApp(10));
        Assert.Equal(20u, catalog.FindAppByExecutable(Path.Combine(InstallDirectory(_steam, "Game"), "game.exe"))?.AppId);
    }

    [Fact]
    public void FindAppByExecutable_RespectsDirectoryBoundaries()
    {
        WriteManifest(_steam, 10, "Game", "Game");
        WriteManifest(_steam, 20, "Game 2", "Game 2");
        var catalog = new SteamLibraryCatalog(_steam);

        Assert.Equal(10u, catalog.FindAppByExecutable(Path.Combine(InstallDirectory(_steam, "Game"), "game.exe"))?.AppId);
        Assert.Equal(20u, catalog.FindAppByExecutable(Path.Combine(InstallDirectory(_steam, "Game 2"), "bin", "game.exe"))?.AppId);
        Assert.Null(catalog.FindAppByExecutable(Path.Combine(InstallDirectory(_steam, "Game 3"), "game.exe")));
        Assert.Null(catalog.FindAppByExecutable(InstallDirectory(_steam, "Game")));
    }

    [Fact]
    public void FindAppByExecutable_IgnoresCaseAndSlashDirection()
    {
        WriteManifest(_steam, 10, "Game", "Game");
        string executable = Path.Combine(InstallDirectory(_steam, "Game"), "Game.exe");
        var catalog = new SteamLibraryCatalog(_steam);

        Assert.NotNull(catalog.FindAppByExecutable(executable.ToUpperInvariant()));
        Assert.NotNull(catalog.FindAppByExecutable(executable.Replace('\\', '/')));
    }

    [Fact]
    public void FindAppByExecutable_PrefersInnermostInstallDirectory()
    {
        WriteManifest(_steam, 10, "Outer", "Game");
        WriteManifest(_steam, 20, "Inner", "Game/Tools");
        WriteManifest(_steam, 30, "Outer again", "Game");

        string executable = Path.Combine(InstallDirectory(_steam, "Game"), "Tools", "editor.exe");

        Assert.Equal(20u, new SteamLibraryCatalog(_steam).FindAppByExecutable(executable)?.AppId);
    }

    [Fact]
    public void FindAppByExecutable_ReturnsNullOutsideInstallDirectories()
    {
        WriteManifest(_steam, 10, "Game", "Game");
        var catalog = new SteamLibraryCatalog(_steam);

        Assert.Null(catalog.FindAppByExecutable(Path.Combine(_steam, "steam.exe")));
        Assert.Null(catalog.FindAppByExecutable(Path.Combine(InstallDirectory(_steam, "Game"), "..", "game.exe")));
        Assert.Null(catalog.FindAppByExecutable("game.exe"));
        Assert.Null(catalog.FindAppByExecutable(string.Empty));
    }

    [Fact]
    public void FindAppByExecutable_SkipsFilesWithoutAppIdInName()
    {
        WriteManifest(_steam, 10, "Game", "Game");
        File.WriteAllText(Path.Combine(_steam, "steamapps", "appmanifest_.acf"), "AppState { }");
        File.WriteAllText(Path.Combine(_steam, "steamapps", "appmanifest_10 - Copy.acf"), "AppState { }");

        string executable = Path.Combine(InstallDirectory(_steam, "Game"), "game.exe");

        Assert.Equal(10u, new SteamLibraryCatalog(_steam).FindAppByExecutable(executable)?.AppId);
    }

    private static string InstallDirectory(string library, string name) =>
        Path.Combine(library, "steamapps", "common", name);

    private static string Escape(string path) => path.Replace(@"\", @"\\", StringComparison.Ordinal);

    private void WriteLibraryFolders(string text) =>
        File.WriteAllText(Path.Combine(_steam, "steamapps", "libraryfolders.vdf"), text);

    private static string WriteManifest(string library, uint appId, string name, string installDir) =>
        WriteManifestText(library, appId, $$"""
            "AppState"
            {
                "appid"		"{{appId}}"
                "universe"		"1"
                "name"		"{{name}}"
                "StateFlags"		"4"
                "installdir"		"{{Escape(installDir)}}"
                "UserConfig"
                {
                    "language"		"english"
                }
            }
            """);

    private static string WriteManifestText(string library, uint appId, string text)
    {
        string path = Path.Combine(library, "steamapps", $"appmanifest_{appId}.acf");
        File.WriteAllText(path, text);
        return path;
    }
}
