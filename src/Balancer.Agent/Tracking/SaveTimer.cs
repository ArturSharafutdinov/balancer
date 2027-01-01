using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Balancer.Agent.Tracking;

/// <summary>Wakes the event loop while a game is running, so that a power failure loses only a few minutes.</summary>
internal sealed unsafe class SaveTimer : IDisposable
{
    private readonly TimerHandle _handle = new();

    public WaitHandle Elapsed => _handle;

    public void Start(TimeSpan period)
    {
        // Windows may delay the signal by a tenth of the period to combine it with other wake-ups.
        uint tolerance = (uint)(period.TotalMilliseconds / 10);
        // A negative time is relative.
        long due = -period.Ticks;
        if (!PInvoke.SetWaitableTimerEx(_handle.Value, &due, (int)period.TotalMilliseconds, null, null, null, tolerance))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    public void Stop() => PInvoke.CancelWaitableTimer(_handle.Value);

    public void Dispose() => _handle.Dispose();

    private sealed class TimerHandle : WaitHandle
    {
        public TimerHandle()
        {
            HANDLE handle = PInvoke.CreateWaitableTimer(null, false, default(PCWSTR));
            if (handle.IsNull)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            SafeWaitHandle = new SafeWaitHandle(handle, ownsHandle: true);
        }

        public HANDLE Value => (HANDLE)SafeWaitHandle.DangerousGetHandle();
    }
}
