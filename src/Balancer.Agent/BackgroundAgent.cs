using Balancer.Agent.Monitoring;
using Balancer.Agent.Tracking;
using Balancer.Core.Sessions;
using Balancer.Core.Steam;
using Balancer.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace Balancer.Agent;

/// <summary>The background process: records game sessions until the user signs out or the agent is told to stop.</summary>
internal sealed class BackgroundAgent(AgentSettings settings)
{
    private static readonly TimeSpan s_savePeriod = TimeSpan.FromMinutes(5);
    private readonly AgentLog _log = new(settings.Folder);

    public int Run()
    {
        using Mutex instance = new(initiallyOwned: true, settings.InstanceName, out bool isFirst);
        if (!isFirst)
        {
            return 0;
        }

        try
        {
            _log.Write($"started, version {typeof(BackgroundAgent).Assembly.GetName().Version}");
            Track();
            _log.Write("stopped");
            return 0;
        }
        catch (Exception e)
        {
            _log.Write($"failed: {e}");
            return 1;
        }
        finally
        {
            instance.ReleaseMutex();
        }
    }

    /// <summary>Asks the running agent to stop and waits for it. The installer does this before it replaces files.</summary>
    public int Stop()
    {
        if (!EventWaitHandle.TryOpenExisting(settings.StopEventName, out EventWaitHandle? stop))
        {
            return 0;
        }

        using (stop)
        {
            stop.Set();
        }

        using Mutex instance = new(initiallyOwned: false, settings.InstanceName);
        try
        {
            if (!instance.WaitOne(settings.StopTimeout))
            {
                return 1;
            }
        }
        catch (AbandonedMutexException)
        {
            // The agent ended without releasing the mutex. It is not running, which is all that matters.
        }

        instance.ReleaseMutex();
        return 0;
    }

    private void Track()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(settings.SteamKeyPath);
        if (key?.GetValue("SteamPath") is not string steamPath)
        {
            _log.Write("Steam is not installed for this user");
            return;
        }

        using SqliteConnection database = Database.OpenForWriting(settings.DatabasePath);
        using EventLoop loop = new();
        using EventWaitHandle stop = new(initialState: false, EventResetMode.AutoReset, settings.StopEventName);
        using SaveTimer timer = new();

        GameTracking tracking = new(new SafeSessionStore(new SessionStore(database), _log), new SteamLibraryCatalog(steamPath).FindApp, new WindowsGameEnvironment());
        tracking.RunningChanged += isRunning =>
        {
            if (isRunning)
            {
                timer.Start(s_savePeriod);
            }
            else
            {
                timer.Stop();
            }
        };
        loop.Add(stop, loop.Stop);
        loop.Add(timer.Elapsed, tracking.Save);

        using SystemWindow window = new(tracking.Save, () => tracking.Stop(SessionEndReason.User));
        using SteamMonitor steam = new(loop, key, settings.IsSteamClient, settings.OpenExitHandle, tracking.OnSteamEvent);
        using ForegroundWatcher foreground = new(processId =>
        {
            // Outside a session nothing depends on the active window.
            if (tracking.Current is not null)
            {
                tracking.OnForegroundChanged(ProcessInfo.GetExecutablePath(processId));
            }
        });

        steam.Refresh();
        tracking.CloseAbandoned();
        loop.Run();

        // The session stays open: after an update the agent starts again and continues it.
        tracking.Save();
    }
}
