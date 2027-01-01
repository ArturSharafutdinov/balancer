namespace Balancer.Agent.Tests;

public sealed class AgentLogTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("balancer-tests-").FullName;

    private string FilePath => Path.Combine(_folder, "agent.log");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Lines_are_added_to_the_end()
    {
        AgentLog log = new(_folder);

        log.Write("first");
        log.Write("second");

        Assert.Collection(File.ReadAllLines(FilePath), line => Assert.EndsWith(" first", line), line => Assert.EndsWith(" second", line));
    }

    [Fact]
    public void A_large_log_is_replaced_and_the_previous_one_is_kept()
    {
        string old = new('x', (int)AgentLog.MaxLength + 1);
        File.WriteAllText(FilePath, old);

        new AgentLog(_folder).Write("new");

        Assert.EndsWith(" new", Assert.Single(File.ReadAllLines(FilePath)));
        Assert.Equal(old, File.ReadAllText(FilePath + ".old"));
    }

    [Fact]
    public void A_log_that_cannot_be_written_does_not_stop_the_agent()
    {
        using FileStream locked = new(FilePath, FileMode.Create, FileAccess.Write, FileShare.None);

        new AgentLog(_folder).Write("lost");
    }
}
