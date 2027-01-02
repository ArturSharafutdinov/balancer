using Balancer.Agent.Enforcement;
using Balancer.Agent.Monitoring;
using Balancer.Agent.Tracking;
using Balancer.Core.Commands;
using Balancer.Core.Monitoring;
using Balancer.Core.Sessions;
using Balancer.Core.Steam;
using Balancer.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace Balancer.Agent;

/// <summary>The background process: records game sessions and applies the rules until the user signs out or the agent is told to stop.</summary>
internal sealed class BackgroundAgent(AgentSettings settings)
{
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
        string? steamPath = key?.GetValue("SteamPath") as string;
        if (steamPath is null)
        {
            // Programs that the user has added are still watched. Steam is found at the next start.
            _log.Write("Steam is not installed for this user");
        }

        using SqliteConnection database = Database.OpenForWriting(settings.DatabasePath);
        using EventLoop loop = new();
        using EventWaitHandle stop = new(initialState: false, EventResetMode.AutoReset, settings.StopEventName);
        using WakeTimer saveTimer = new(), alarm = new();
        IDesktop desktop = settings.CreateDesktop(steamPath, _log);
        using IDisposable? disposable = desktop as IDisposable;

        SessionStore sessions = new(database);
        RuleEnforcer? enforcer = null;
        GameCatalog catalog = new(steamPath is null ? null : new SteamLibraryCatalog(steamPath), path => enforcer!.IsBlockedProgram(path));
        GameTracking tracking = new(new SafeSessionStore(sessions, _log), catalog, new WindowsGameEnvironment(loop));
        enforcer = new RuleEnforcer(new RuleStore(database), sessions.FindBetween, tracking, desktop, alarm, () => SystemClock.Now, _log);
        tracking.MayPlay = enforcer.MayPlay;

        tracking.Changed += enforcer.Update;
        tracking.SessionChanged += isRunning =>
        {
            if (isRunning)
            {
                saveTimer.Repeat(SessionTracker.SavePeriod);
            }
            else
            {
                saveTimer.Stop();
            }
        };
        loop.Add(stop, loop.Stop);
        loop.Add(saveTimer.Elapsed, tracking.Save);
        loop.Add(alarm.Elapsed, enforcer.Update);

        void OnTimeChanged()
        {
            TimeZoneInfo.ClearCachedData();
            tracking.Save();
            enforcer.Update();
        }

        using SystemWindow window = new(OnTimeChanged, () => tracking.Stop(SessionEndReason.User));
        using SteamMonitor? steam = steamPath is null ? null : new(loop, key!, settings.IsSteamClient, settings.OpenExitHandle, steamEvent =>
        {
            tracking.OnSteamEvent(steamEvent);
            switch (steamEvent)
            {
                case SteamEvent.ClientStarted started:
                    enforcer.OnSteamStarted(started.ProcessId);
                    break;
                case SteamEvent.ClientStopped:
                    // A game that outlives Steam has to be noticed again.
                    tracking.CheckForeground();
                    enforcer.OnSteamStopped();
                    break;
            }
        });
        using ForegroundWatcher foreground = new(tracking.OnForegroundChanged);

        steam?.Refresh();
        tracking.CloseAbandoned();
        tracking.CheckForeground();
        enforcer.Start();
        MessageKeeper messages = new(new MessageStore(database));
        BackupKeeper backups = new(database, settings.Folder, enforcer, () => SystemClock.Now.Wall);
        AgentReply Execute(AgentRequest request) => request.Command switch
        {
            AgentCommand.SaveMessages => messages.Execute(request),
            AgentCommand.Restore => backups.Execute(request),
            _ => enforcer.Execute(request),
        };
        using (new CommandServer(settings.PipeName, loop, Execute, _log))
        {
            loop.Run();
        }

        // The session stays open: after an update the agent starts again and continues it.
        tracking.Save();
    }
}
