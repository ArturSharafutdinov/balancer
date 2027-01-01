using Balancer.Core.Monitoring;
using Microsoft.Win32;

namespace Balancer.Agent.Monitoring;

/// <summary>
/// Connects the registry and the Steam process to <see cref="SteamStateTracker"/>. Watching the
/// process as well matters because a crashed client never clears its registry values.
/// </summary>
internal sealed class SteamMonitor : IDisposable
{
    private readonly EventLoop _loop;
    private readonly SteamRegistry _registry;
    private readonly RegistryChangeWatcher _watcher;
    private readonly Func<int, WaitHandle?> _openExitHandle;
    private readonly Action<SteamEvent> _onEvent;
    private readonly SteamStateTracker _tracker = new();
    private WaitHandle? _clientExit;

    public SteamMonitor(
        EventLoop loop,
        RegistryKey key,
        Func<int, bool> isSteamProcess,
        Func<int, WaitHandle?> openExitHandle,
        Action<SteamEvent> onEvent)
    {
        _loop = loop;
        _registry = new SteamRegistry(key, isSteamProcess);
        _openExitHandle = openExitHandle;
        _onEvent = onEvent;
        _watcher = new RegistryChangeWatcher(key);
        _loop.Add(_watcher.Changed, () =>
        {
            _watcher.Arm();
            Refresh();
        });
    }

    public SteamSnapshot Current => _tracker.Current;

    /// <summary>Reads the state now. Call once after construction to pick up what already runs.</summary>
    public void Refresh()
    {
        foreach (SteamEvent steamEvent in _tracker.Update(_registry.Read()))
        {
            switch (steamEvent)
            {
                case SteamEvent.ClientStarted started:
                    WatchClientExit(started.ProcessId);
                    break;
                case SteamEvent.ClientStopped:
                    ReleaseClientExit();
                    break;
            }

            _onEvent(steamEvent);
        }
    }

    public void Dispose()
    {
        ReleaseClientExit();
        _loop.Remove(_watcher.Changed);
        _watcher.Dispose();
    }

    private void WatchClientExit(int processId)
    {
        ReleaseClientExit();
        _clientExit = _openExitHandle(processId);
        if (_clientExit is not null)
        {
            _loop.Add(_clientExit, OnClientExited);
        }
    }

    private void OnClientExited()
    {
        // The handle stays signalled, so it has to leave the loop before anything else happens.
        ReleaseClientExit();
        Refresh();
    }

    private void ReleaseClientExit()
    {
        if (_clientExit is not null)
        {
            _loop.Remove(_clientExit);
            _clientExit.Dispose();
            _clientExit = null;
        }
    }
}
