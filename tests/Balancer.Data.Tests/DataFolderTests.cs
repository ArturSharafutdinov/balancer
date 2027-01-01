namespace Balancer.Data.Tests;

public sealed class DataFolderTests : IDisposable
{
    private const string Variable = "BALANCER_DATA_DIR";
    private readonly string? _original = Environment.GetEnvironmentVariable(Variable);

    public void Dispose() => Environment.SetEnvironmentVariable(Variable, _original);

    [Fact]
    public void The_variable_replaces_the_usual_folder()
    {
        Environment.SetEnvironmentVariable(Variable, null);
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Balancer", "balancer.db"), DataFolder.Database);

        Environment.SetEnvironmentVariable(Variable, @"D:\Test");
        Assert.Equal(@"D:\Test\balancer.db", DataFolder.Database);
    }
}
