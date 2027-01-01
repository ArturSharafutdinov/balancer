using System.Globalization;
using Balancer.Agent.Monitoring;
using Balancer.Core.Monitoring;
using Balancer.Core.Sessions;
using Balancer.Core.Steam;

namespace Balancer.Agent.Tracking;

/// <summary>What the tracking needs to know about processes. Tests replace it.</summary>
internal interface IGameEnvironment
{
    Moment Now { get; }

    /// <summary>The path of the program whose window is active, or null if it is not known.</summary>
    string? ForegroundPath { get; }

    /// <summary>When the oldest process from a folder was started, or null if there is none.</summary>
    DateTime? FindOldestStartUtc(string directory);
}

/// <summary>Turns Steam events into sessions.</summary>
internal sealed class GameTracking(ISessionStore store, Func<uint, SteamApp?> findApp, IGameEnvironment environment)
{
    private readonly SessionTracker _tracker = new(store);
    private SteamApp? _app;

    /// <summary>Raised with true when a session starts and with false when it ends.</summary>
    public event Action<bool>? RunningChanged;

    public Session? Current => _tracker.Current;

    /// <summary>
    /// Deals with sessions that were not finished because the agent stopped. Call it once, after the first
    /// Steam events: a game that is still running has already taken its session back.
    /// </summary>
    public void CloseAbandoned()
    {
        foreach ((long id, Session session) in store.FindUnfinished())
        {
            if (id != _tracker.CurrentId)
            {
                store.Update(id, session with { EndReason = SessionEndReason.Unknown });
            }
        }
    }

    public void OnSteamEvent(SteamEvent steamEvent)
    {
        switch (steamEvent)
        {
            case SteamEvent.GameStarted started:
                OnGameStarted(started.AppId);
                break;
            case SteamEvent.GameStopped stopped:
                // If Steam itself is gone, nobody knows whether the game is still running.
                Stop(stopped.ClientLost ? SessionEndReason.Unknown : SessionEndReason.User);
                break;
        }
    }

    public void OnForegroundChanged(string? path)
    {
        if (_tracker.Current is not null)
        {
            _tracker.SetForeground(IsGame(path), environment.Now);
        }
    }

    /// <summary>Saves the progress. Call it from the timer and around sleep and clock changes.</summary>
    /// <remarks>
    /// It also looks at the active window: Windows does not report every change. A firewall prompt, for example,
    /// can take the foreground back from a starting game without an event.
    /// </remarks>
    public void Save()
    {
        _tracker.Mark(environment.Now);
        OnForegroundChanged(environment.ForegroundPath);
    }

    public void Stop(SessionEndReason reason)
    {
        if (_tracker.Current is null)
        {
            return;
        }

        _tracker.Stop(environment.Now, reason);
        _app = null;
        RunningChanged?.Invoke(false);
    }

    private void OnGameStarted(uint appId)
    {
        _app = findApp(appId);
        Game game = new(GameSource.Steam, appId.ToString(CultureInfo.InvariantCulture), _app?.Name);
        bool isForeground = IsGame(environment.ForegroundPath);
        if (FindInterrupted(game) is { } interrupted)
        {
            _tracker.Resume(interrupted.Id, interrupted.Session, environment.Now, isForeground);
        }
        else
        {
            _tracker.Start(game, environment.Now, isForeground);
        }

        RunningChanged?.Invoke(true);
    }

    /// <summary>Finds the session of a game that kept running while the agent was restarted.</summary>
    private (long Id, Session Session)? FindInterrupted(Game game)
    {
        if (_app is null || environment.FindOldestStartUtc(_app.InstallDirectory) is not { } processStart)
        {
            return null;
        }

        foreach ((long id, Session session) in store.FindUnfinished())
        {
            // A process older than the last save means the same run of the game, and so the same run of Windows.
            if (session.Game.IsSameAs(game) && processStart < session.LastSeen.Wall.UtcDateTime && session.LastSeen.Awake <= environment.Now.Awake)
            {
                return (id, session);
            }
        }

        return null;
    }

    private bool IsGame(string? path) =>
        path is not null && _app is not null
        && path.StartsWith(Path.TrimEndingDirectorySeparator(_app.InstallDirectory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
