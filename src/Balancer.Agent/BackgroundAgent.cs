using Balancer.Agent.Monitoring;
using Balancer.Agent.Tracking;
using Balancer.Core.Sessions;
using Balancer.Core.Steam;
using Balancer.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace Balancer.Agent;

/// <summary>The background process: records game sessions until the user signs out or the agent is told to stop.</summary>
internal static class BackgroundAgent
{
    private const string InstanceName = @"Local\Balancer.Agent";
    private const string StopEventName = @"Local\Balancer.Agent.Stop";
    private static readonly TimeSpan s_savePeriod = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan s_stopTimeout = TimeSpan.FromSeconds(10);

    public static int Run()
    {
        using Mutex instance = new(initiallyOwned: true, InstanceName, out bool isFirst);
        if (!isFirst)
        {
            return 0;
        }

        try
        {
            AgentLog.Write($"started, version {typeof(BackgroundAgent).Assembly.GetName().Version}");
            Track();
            AgentLog.Write("stopped");
            return 0;
        }
        catch (Exception e)
        {
            AgentLog.Write($"failed: {e}");
            return 1;
        }
        finally
        {
            instance.ReleaseMutex();
        }
    }

    /// <summary>Asks the running agent to stop and waits for it. The installer does this before it replaces files.</summary>
    public static int Stop()
    {
        if (!EventWaitHandle.TryOpenExisting(StopEventName, out EventWaitHandle? stop))
        {
            return 0;
        }

        using (stop)
        {
            stop.Set();
        }

        using Mutex instance = new(initiallyOwned: false, InstanceName);
        try
        {
            if (!instance.WaitOne(s_stopTimeout))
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

    private static void Track()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(SteamRegistry.KeyPath);
        if (key?.GetValue("SteamPath") is not string steamPath)
        {
            AgentLog.Write("Steam is not installed for this user");
            return;
        }

        using SqliteConnection database = Database.OpenForWriting(DataFolder.Database);
        using EventLoop loop = new();
        using EventWaitHandle stop = new(initialState: false, EventResetMode.AutoReset, StopEventName);
        using SaveTimer timer = new();

        GameTracking tracking = new(new SafeSessionStore(new SessionStore(database)), new SteamLibraryCatalog(steamPath).FindApp, new WindowsGameEnvironment());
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
        using SteamMonitor steam = new(loop, key, ProcessInfo.IsSteamClient, ProcessInfo.OpenExitHandle, tracking.OnSteamEvent);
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

    /// <summary>A failed save must not stop the tracking: the next one contains everything the failed one did.</summary>
    private sealed class SafeSessionStore(SessionStore store) : ISessionStore
    {
        public long Add(Session session) => store.Add(session);

        public void Update(long id, Session session)
        {
            try
            {
                store.Update(id, session);
            }
            catch (SqliteException e)
            {
                AgentLog.Write($"session was not saved: {e.Message}");
            }
        }

        public IReadOnlyList<(long Id, Session Session)> FindUnfinished() => store.FindUnfinished();
    }
}
