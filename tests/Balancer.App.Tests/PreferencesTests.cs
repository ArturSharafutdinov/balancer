using System.IO;
using Balancer.App.Settings;

namespace Balancer.App.Tests;

public sealed class PreferencesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "balancer-tests-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_folder, "app.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Save_CreatesFolderAndKeepsLanguage()
    {
        new Preferences("ru").Save(FilePath);

        Assert.Equal("ru", Preferences.Load(FilePath).Language);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{ broken")]
    public void Load_MissingOrDamagedFileGivesDefaults(string? content)
    {
        if (content is not null)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(FilePath, content);
        }

        Assert.Equal(new Preferences(), Preferences.Load(FilePath));
    }
}
