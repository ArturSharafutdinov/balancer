using System.ComponentModel;
using System.Runtime.InteropServices;
using Balancer.Agent.Enforcement;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Balancer.Agent.Tracking;

/// <summary>Wakes the event loop regularly or once. Time asleep does not count.</summary>
internal sealed unsafe class WakeTimer : IAlarm, IDisposable
{
    private readonly TimerHandle _handle = new();

    public WaitHandle Elapsed => _handle;

    /// <summary>Signals regularly. Windows may delay a signal by a tenth of the period to combine it with other wake-ups.</summary>
    public void Repeat(TimeSpan period) => Start(period, (int)period.TotalMilliseconds, (uint)(period.TotalMilliseconds / 10));

    /// <summary>Signals once and replaces the time that was set before.</summary>
    public void Set(TimeSpan due) => Start(due, 0, 0);

    private void Start(TimeSpan due, int period, uint tolerance)
    {
        // A negative time is relative.
        long time = -due.Ticks;
        if (!PInvoke.SetWaitableTimerEx(_handle.Value, &time, period, null, null, null, tolerance))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    public void Stop()
    {
        PInvoke.CancelWaitableTimer(_handle.Value);
        // Cancelling keeps a signal that has already come. Waiting takes it away.
        _handle.WaitOne(0);
    }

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
