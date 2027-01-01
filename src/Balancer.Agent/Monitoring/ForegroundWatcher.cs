using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;

namespace Balancer.Agent.Monitoring;

/// <summary>
/// Reports the process that owns the foreground window. Windows delivers the event through the
/// message queue of the thread that created the watcher; nothing is injected into other processes.
/// </summary>
internal sealed unsafe class ForegroundWatcher : IDisposable
{
    private static Action<int>? s_changed;
    private readonly UnhookWinEventSafeHandle _hook;

    public ForegroundWatcher(Action<int> changed)
    {
        if (Interlocked.CompareExchange(ref s_changed, changed, null) is not null)
        {
            throw new InvalidOperationException("Only one foreground watcher can exist at a time.");
        }

        _hook = PInvoke.SetWinEventHook(
            PInvoke.EVENT_SYSTEM_FOREGROUND,
            PInvoke.EVENT_SYSTEM_FOREGROUND,
            default,
            &OnEvent,
            0,
            0,
            PInvoke.WINEVENT_OUTOFCONTEXT | PInvoke.WINEVENT_SKIPOWNPROCESS);
        if (_hook.IsInvalid)
        {
            s_changed = null;
            throw new Win32Exception("SetWinEventHook failed.");
        }
    }

    public void Dispose()
    {
        _hook.Dispose();
        s_changed = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void OnEvent(HWINEVENTHOOK hook, uint @event, HWND window, int objectId, int childId, uint thread, uint time)
    {
        uint processId = 0;
        if (PInvoke.GetWindowThreadProcessId(window, &processId) != 0 && processId != 0)
        {
            s_changed?.Invoke((int)processId);
        }
    }
}
