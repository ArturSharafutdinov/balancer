using System.Globalization;
using Balancer.Agent.Monitoring;
using Balancer.Core.Monitoring;
using Balancer.Core.Steam;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.System.Console;

namespace Balancer.Agent;

/// <summary>
/// Prints what the agent can see and changes nothing. Names of programs that are not games are
/// never printed, so the output is safe to paste into a bug report.
/// </summary>
internal sealed class Probe(EventLoop loop, SteamLibraryCatalog catalog, TextWriter output)
{
    private uint _runningAppId;
    private int _reportedProcessId;

    /// <summary>Opens a console window, unless the output is redirected to a file.</summary>
    public static int RunInConsole(AgentSettings settings)
    {
        bool isRedirected = !PInvoke.GetStdHandle(STD_HANDLE.STD_OUTPUT_HANDLE).IsNull;
        if (!isRedirected)
        {
            PInvoke.AllocConsole();
        }

        Console.OutputEncoding = System.Text.Encoding.UTF8;
        using EventLoop loop = new();
        ConsoleCancelEventHandler cancel = (_, args) =>
        {
            args.Cancel = true;
            loop.Stop();
        };
        Console.CancelKeyPress += cancel;
        int result = Run(settings, loop, Console.Out);
        Console.CancelKeyPress -= cancel;
        if (!isRedirected && result != 0)
        {
            Console.ReadKey(intercept: true);
        }

        return result;
    }

    /// <summary>Prints events until the loop is stopped.</summary>
    public static int Run(AgentSettings settings, EventLoop loop, TextWriter output)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(settings.SteamKeyPath);
        if (key?.GetValue("SteamPath") is not string steamPath)
        {
            output.WriteLine("Steam is not installed for this user.");
            return 1;
        }

        Probe probe = new(loop, new SteamLibraryCatalog(steamPath), output);
        using SteamMonitor steam = new(loop, key, settings.IsSteamClient, settings.OpenExitHandle, probe.OnSteamEvent);
        using ForegroundWatcher foreground = new(probe.OnForegroundChanged);
        probe.Write("watching; press Ctrl+C to stop");
        steam.Refresh();
        loop.Run();
        probe.WriteUsage();
        return 0;
    }

    private void OnSteamEvent(SteamEvent steamEvent)
    {
        switch (steamEvent)
        {
            case SteamEvent.ClientStarted started:
                Write($"steam started, process {started.ProcessId}{DescribeAge(started.ProcessId)}");
                break;
            case SteamEvent.ClientStopped stopped:
                Write($"steam stopped, process {stopped.ProcessId}");
                break;
            case SteamEvent.GameStarted started:
                _runningAppId = started.AppId;
                Write($"game started, {DescribeApp(started.AppId)}");
                WriteGameProcesses(started.AppId);
                break;
            case SteamEvent.GameStopped stopped:
                Write($"game stopped, {DescribeApp(stopped.AppId)}");
                WriteGameProcesses(stopped.AppId);
                _runningAppId = 0;
                break;
        }

        WriteUsage();
    }

    private void OnForegroundChanged(int processId)
    {
        string? path = ProcessInfo.GetExecutablePath(processId);
        SteamApp? app = path is null ? null : catalog.FindAppByExecutable(path);
        if (app is null)
        {
            if (_reportedProcessId != 0)
            {
                _reportedProcessId = 0;
                Write("game left the foreground");
            }

            return;
        }

        if (processId == _reportedProcessId)
        {
            return;
        }

        _reportedProcessId = processId;
        string origin = app.AppId == _runningAppId ? "reported by Steam" : "NOT reported by Steam";
        Write($"game in the foreground, {DescribeApp(app.AppId)}, process {processId}{DescribeAge(processId)}, {origin}");
    }

    private void WriteGameProcesses(uint appId)
    {
        if (catalog.FindApp(appId) is not { } app)
        {
            return;
        }

        foreach (int processId in GameProcesses.Find(app.InstallDirectory))
        {
            Write($"  process {processId} {Path.GetFileName(ProcessInfo.GetExecutablePath(processId))}{DescribeAge(processId)}");
        }
    }

    private string DescribeApp(uint appId) => $"{appId} \"{catalog.FindApp(appId)?.Name ?? "unknown"}\"";

    private static string DescribeAge(int processId) =>
        ProcessInfo.GetStartTimeUtc(processId) is { } start
            ? string.Create(CultureInfo.InvariantCulture, $" (running for {(DateTime.UtcNow - start).TotalSeconds:F1} s)")
            : string.Empty;

    private void WriteUsage()
    {
        Environment.ProcessCpuUsage cpu = Environment.CpuUsage;
        Write(string.Create(
            CultureInfo.InvariantCulture,
            $"  agent: {loop.WakeCount} wake-ups, {cpu.TotalTime.TotalMilliseconds:F0} ms CPU, {Environment.WorkingSet / 1048576.0:F1} MB working set"));
    }

    private void Write(string message)
    {
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:HH:mm:ss.fff} {message}"));
        output.Flush();
    }
}
