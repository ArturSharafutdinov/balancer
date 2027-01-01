using Balancer.Agent.Monitoring;
using Balancer.Core.Sessions;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Balancer.Agent.Tracking;

internal sealed unsafe class WindowsGameEnvironment(EventLoop loop) : IGameEnvironment
{
    public Moment Now => SystemClock.Now;

    public int ForegroundProcessId
    {
        get
        {
            HWND window = PInvoke.GetForegroundWindow();
            uint processId = 0;
            return window.IsNull || PInvoke.GetWindowThreadProcessId(window, &processId) == 0 ? 0 : (int)processId;
        }
    }

    public string? GetPath(int processId) => ProcessInfo.GetExecutablePath(processId);

    public IReadOnlyList<int> FindProcesses(string path) => GameProcesses.Find(path);

    public DateTime? GetStartTimeUtc(int processId) => ProcessInfo.GetStartTimeUtc(processId);

    public IDisposable? WatchExit(int processId, Action exited) =>
        ProcessInfo.OpenExitHandle(processId) is { } handle ? new ExitWatch(loop, handle, exited) : null;

    private sealed class ExitWatch : IDisposable
    {
        private readonly EventLoop _loop;
        private WaitHandle? _handle;

        public ExitWatch(EventLoop loop, WaitHandle handle, Action exited)
        {
            _loop = loop;
            _handle = handle;
            loop.Add(handle, () =>
            {
                // The handle stays signalled, so it has to leave the loop before anything else happens.
                Dispose();
                exited();
            });
        }

        public void Dispose()
        {
            if (_handle is not null)
            {
                _loop.Remove(_handle);
                _handle.Dispose();
                _handle = null;
            }
        }
    }
}
