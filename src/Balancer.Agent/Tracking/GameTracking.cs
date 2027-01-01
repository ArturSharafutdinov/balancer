using System.Globalization;
using Balancer.Core.Monitoring;
using Balancer.Core.Sessions;
using Balancer.Core.Steam;

namespace Balancer.Agent.Tracking;

/// <summary>What the tracking needs to know about processes. Tests replace it.</summary>
internal interface IGameEnvironment
{
    Moment Now { get; }

    /// <summary>The process whose window is active, or 0 if it is not known.</summary>
    int ForegroundProcessId { get; }

    string? GetPath(int processId);

    /// <summary>Finds running processes of a program, or of all programs inside a folder.</summary>
    IReadOnlyList<int> FindProcesses(string path);

    DateTime? GetStartTimeUtc(int processId);

    /// <summary>Calls back once when a process exits. Returns null if it is already gone.</summary>
    IDisposable? WatchExit(int processId, Action exited);
}

/// <summary>Finds out what a game or a program is.</summary>
internal interface IGameCatalog
{
    SteamApp? FindApp(uint appId);

    SteamApp? FindAppByExecutable(string path);

    /// <summary>Tells whether the user has added this program to the blocked ones.</summary>
    bool IsBlockedProgram(string path);
}

/// <summary>A game or a blocked program that is running.</summary>
/// <param name="Game">The game as the statistics know it.</param>
/// <param name="Path">The folder of a Steam game or the path of a program. Null if Steam runs a game that is not installed.</param>
internal sealed record RunningGame(Game Game, string? Path)
{
    public string DisplayName => Game.Name ?? Game.SourceId;

    public bool Owns(string? executable) =>
        executable is not null && Path is not null
        && (executable.Equals(Path, StringComparison.OrdinalIgnoreCase)
            || executable.StartsWith(System.IO.Path.TrimEndingDirectorySeparator(Path) + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Knows what is running and records sessions. Steam reports its own games. Other games and blocked programs are
/// noticed when their window becomes active, and their processes are watched until they exit.
/// </summary>
internal sealed class GameTracking(ISessionStore store, IGameCatalog catalog, IGameEnvironment environment)
{
    private readonly SessionTracker _tracker = new(store);
    private readonly List<Entry> _running = [];

    private sealed record Entry(RunningGame Game, IDisposable? Watch)
    {
        public bool IsFromSteam => Watch is null;
    }

    /// <summary>Raised when a game starts or stops.</summary>
    public event Action? Changed;

    /// <summary>Raised with true when a session starts and with false when it ends.</summary>
    public event Action<bool>? SessionChanged;

    /// <summary>Decides whether a session may start. A game that is going to be closed at once has none.</summary>
    public Func<bool> MayPlay { get; set; } = () => true;

    public Session? Current => _tracker.Current;

    /// <summary>Everything that is running, in the order it was noticed.</summary>
    public IReadOnlyList<RunningGame> Running => [.. _running.Select(entry => entry.Game)];

    /// <summary>Why the running session ends if the agent is closing the game. Cleared when a new session starts.</summary>
    public SessionEndReason? EndReason { get; set; }

    /// <summary>Returns the running session as it is now, without saving it.</summary>
    public Session? CurrentAt(Moment now) => _tracker.At(now);

    /// <summary>
    /// Deals with sessions that were not finished because the agent stopped. Call it once, after the first
    /// Steam events: a Steam game that is still running has already taken its session back.
    /// </summary>
    public void CloseAbandoned()
    {
        foreach ((_, Session session) in store.FindUnfinished())
        {
            // Programs that Steam knows nothing about are found by their processes.
            SteamApp? app = session.Game.Source == GameSource.Steam && uint.TryParse(session.Game.SourceId, CultureInfo.InvariantCulture, out uint id) ? catalog.FindApp(id) : null;
            string? path = session.Game.Source == GameSource.Executable ? session.Game.SourceId : app?.InstallDirectory;
            if (path is not null && !_running.Any(entry => entry.Game.Game.IsSameAs(session.Game)))
            {
                Watch(new RunningGame(session.Game, path));
            }
        }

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
                SteamApp? app = catalog.FindApp(started.AppId);
                Add(new Entry(ToGame(started.AppId, app), null));
                break;
            case SteamEvent.GameStopped stopped when _running.Find(entry => entry.IsFromSteam) is { } entry:
                // If Steam itself is gone, nobody knows whether the game is still running.
                Remove(entry, stopped.ClientLost ? SessionEndReason.Unknown : SessionEndReason.User);
                break;
        }
    }

    public void OnForegroundChanged(int processId)
    {
        string? path = processId == 0 ? null : environment.GetPath(processId);
        if (path is not null && !_running.Any(entry => entry.Game.Owns(path)))
        {
            if (catalog.IsBlockedProgram(path))
            {
                Watch(new RunningGame(new Game(GameSource.Executable, path, Path.GetFileNameWithoutExtension(path)), path));
            }
            else if (catalog.FindAppByExecutable(path) is { } app)
            {
                Watch(ToGame(app.AppId, app));
            }
        }

        if (_tracker.Current is not null)
        {
            _tracker.SetForeground(IsCurrent(path), environment.Now);
        }
    }

    /// <summary>Looks at the active window without waiting for an event.</summary>
    public void CheckForeground() => OnForegroundChanged(environment.ForegroundProcessId);

    /// <summary>Saves the progress. Call it from the timer and around sleep and clock changes.</summary>
    /// <remarks>
    /// It also looks at the active window: Windows does not report every change. A firewall prompt, for example,
    /// can take the foreground back from a starting game without an event.
    /// </remarks>
    public void Save()
    {
        _tracker.Mark(environment.Now);
        CheckForeground();
    }

    /// <summary>Saves the progress only, for a window that reads it from the database.</summary>
    public void SaveProgress() => _tracker.Mark(environment.Now);

    /// <summary>Starts a session if something is running without one and playing is allowed.</summary>
    public void EnsureSession()
    {
        if (_tracker.Current is not null || _running.Count == 0 || !MayPlay())
        {
            return;
        }

        RunningGame game = _running[0].Game;
        bool isForeground = game.Owns(environment.ForegroundProcessId is var id and not 0 ? environment.GetPath(id) : null);
        EndReason = null;
        if (FindInterrupted(game) is { } interrupted)
        {
            _tracker.Resume(interrupted.Id, interrupted.Session, environment.Now, isForeground);
        }
        else
        {
            _tracker.Start(game.Game, environment.Now, isForeground);
        }

        SessionChanged?.Invoke(true);
    }

    public void Stop(SessionEndReason reason)
    {
        if (_tracker.Current is not null)
        {
            _tracker.Stop(environment.Now, EndReason ?? reason);
            SessionChanged?.Invoke(false);
        }
    }

    private void Watch(RunningGame game)
    {
        // A launcher can exit after it has started the game, so any process of the game will do.
        foreach (int processId in environment.FindProcesses(game.Path!))
        {
            Entry? entry = null;
            if (environment.WatchExit(processId, () => OnExited(entry!)) is { } watch)
            {
                entry = new Entry(game, watch);
                Add(entry);
                return;
            }
        }
    }

    private void OnExited(Entry entry)
    {
        _running.Remove(entry);
        entry.Watch?.Dispose();
        // The game goes on if it has another process.
        Watch(entry.Game);
        if (!_running.Any(other => other.Game.Game.IsSameAs(entry.Game.Game)))
        {
            Finish(entry.Game, SessionEndReason.User);
        }
    }

    private void Add(Entry entry)
    {
        _running.Add(entry);
        EnsureSession();
        Changed?.Invoke();
    }

    private void Remove(Entry entry, SessionEndReason reason)
    {
        _running.Remove(entry);
        if (!_running.Any(other => other.Game.Game.IsSameAs(entry.Game.Game)))
        {
            Finish(entry.Game, reason);
        }
    }

    private void Finish(RunningGame game, SessionEndReason reason)
    {
        if (_tracker.Current is { } session && session.Game.IsSameAs(game.Game))
        {
            Stop(reason);
        }

        EnsureSession();
        Changed?.Invoke();
    }

    /// <summary>Finds the session of a game that kept running while the agent was restarted.</summary>
    private (long Id, Session Session)? FindInterrupted(RunningGame game)
    {
        if (game.Path is null || environment.FindProcesses(game.Path).Select(environment.GetStartTimeUtc).Min() is not { } processStart)
        {
            return null;
        }

        foreach ((long id, Session session) in store.FindUnfinished())
        {
            // A process older than the last save means the same run of the game, and so the same run of Windows.
            if (session.Game.IsSameAs(game.Game) && processStart < session.LastSeen.Wall.UtcDateTime && session.LastSeen.Awake <= environment.Now.Awake)
            {
                return (id, session);
            }
        }

        return null;
    }

    private bool IsCurrent(string? path) =>
        _running.Find(entry => entry.Game.Game.IsSameAs(_tracker.Current!.Game))?.Game.Owns(path) ?? false;

    private static RunningGame ToGame(uint appId, SteamApp? app) =>
        new(new Game(GameSource.Steam, appId.ToString(CultureInfo.InvariantCulture), app?.Name), app?.InstallDirectory);
}
