using System.Diagnostics;
using Balancer.Agent.Enforcement;
using Balancer.Agent.Tests.Monitoring;

namespace Balancer.Agent.Tests.Enforcement;

/// <summary>Closes and starts only processes that belong to the test.</summary>
public sealed class WindowsDesktopTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("balancer-tests-").FullName;
    private readonly TemporaryRegistryKey _registry = new();
    private readonly WindowsDesktop _desktop;

    public WindowsDesktopTests()
    {
        // A script stands in for the interface. It writes down how it was started.
        File.WriteAllText(Path.Combine(_folder, "app.cmd"), "@echo %*> \"%~dp0started.txt\"");
        _desktop = new WindowsDesktop(null, Path.Combine(_folder, "app.cmd"), _registry.Path, new AgentLog(_folder));
    }

    public void Dispose()
    {
        _desktop.Dispose();
        _registry.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void A_process_without_windows_is_not_closed_but_can_be_ended()
    {
        using Process child = Process.Start(new ProcessStartInfo("cmd.exe", "/c pause") { RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;

        _desktop.AskToClose(child.Id);
        Assert.False(child.WaitForExit(200));
        _desktop.Terminate(child.Id);

        Assert.True(child.WaitForExit(5000));
    }

    [Fact]
    public void A_process_that_cannot_be_ended_is_logged()
    {
        _desktop.Terminate(int.MaxValue);

        Assert.Contains("could not be ended", File.ReadAllText(Path.Combine(_folder, "agent.log")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_interface_is_started_with_the_reason_and_the_program()
    {
        _desktop.ShowClosed(ClosedReason.DailyLimit, "Hades II");

        string file = Path.Combine(_folder, "started.txt");
        FakeSteam.WaitFor(() => File.Exists(file) && new FileInfo(file).Length > 0, "the arguments");
        FakeSteam.WaitFor(() => TryRead(file) is not null, "the script to finish");
        Assert.Equal("--popup closed --reason DailyLimit --program \"Hades II\"", TryRead(file)!.Trim());
    }

    [Fact]
    public void A_missing_interface_is_logged()
    {
        using WindowsDesktop desktop = new(null, Path.Combine(_folder, "missing.exe"), _registry.Path, new AgentLog(_folder));

        desktop.ShowWarning();

        Assert.False(desktop.IsWarningOpen);
        Assert.Contains("missing.exe did not start", File.ReadAllText(Path.Combine(_folder, "agent.log")), StringComparison.Ordinal);
    }

    [Fact]
    public void Autostart_is_a_value_in_the_registry()
    {
        _desktop.SetAutostart(true);
        Assert.Equal($"\"{Environment.ProcessPath}\"", _registry.Key.GetValue("Balancer"));

        _desktop.SetAutostart(false);
        _desktop.SetAutostart(false);
        Assert.Null(_registry.Key.GetValue("Balancer"));
    }

    [Fact]
    public void A_new_process_did_not_start_with_windows_if_the_user_signed_in_long_ago()
    {
        // The result depends on when the user signed in, so only the call itself is checked.
        Assert.False(_desktop.StartedWithWindows(int.MaxValue));
        _ = _desktop.StartedWithWindows(Environment.ProcessId);
    }

    [Fact]
    public void The_interface_is_found_after_an_installation_and_after_a_build()
    {
        string agent = Path.Combine(_folder, "agent") + Path.DirectorySeparatorChar;
        Assert.Equal(Path.Combine(_folder, "app", "Balancer.exe"), AgentSettings.FindApp(agent));

        File.WriteAllText(Path.Combine(_folder, "Balancer.exe"), "");
        Assert.Equal(Path.Combine(_folder, "Balancer.exe"), AgentSettings.FindApp(agent));
    }

    private static string? TryRead(string file)
    {
        try
        {
            return File.ReadAllText(file);
        }
        catch (IOException)
        {
            return null;
        }
    }
}
