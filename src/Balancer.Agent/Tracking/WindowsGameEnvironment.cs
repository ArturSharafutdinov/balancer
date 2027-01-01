using Balancer.Agent.Monitoring;
using Balancer.Core.Sessions;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Balancer.Agent.Tracking;

internal sealed unsafe class WindowsGameEnvironment : IGameEnvironment
{
    public Moment Now => SystemClock.Now;

    public string? ForegroundPath
    {
        get
        {
            HWND window = PInvoke.GetForegroundWindow();
            uint processId = 0;
            return window.IsNull || PInvoke.GetWindowThreadProcessId(window, &processId) == 0 ? null : ProcessInfo.GetExecutablePath((int)processId);
        }
    }

    public DateTime? FindOldestStartUtc(string directory) =>
        GameProcesses.FindInDirectory(directory).Select(process => ProcessInfo.GetStartTimeUtc(process.ProcessId)).Min();
}
