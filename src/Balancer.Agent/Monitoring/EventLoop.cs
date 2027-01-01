using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Balancer.Agent.Monitoring;

/// <summary>
/// The agent's only thread sleeps here. It wakes up for a signalled handle or a window message and
/// never on a timer of its own, which is what keeps idle CPU usage at zero.
/// </summary>
internal sealed class EventLoop : IDisposable
{
    private readonly List<(WaitHandle Handle, Action Callback)> _sources = [];
    private readonly AutoResetEvent _stop = new(false);
    private bool _running;

    public EventLoop()
    {
        _sources.Add((_stop, () => _running = false));
    }

    /// <summary>How many times the thread woke up. Idle agents should keep this flat.</summary>
    public long WakeCount { get; private set; }

    public void Add(WaitHandle handle, Action callback) => _sources.Add((handle, callback));

    public void Remove(WaitHandle handle) => _sources.RemoveAll(source => ReferenceEquals(source.Handle, handle));

    /// <summary>Safe to call from any thread, before or during <see cref="Run"/>.</summary>
    public void Stop() => _stop.Set();

    public void Run()
    {
        _running = true;
        while (_running)
        {
            // Callbacks may add or remove sources, so the array is rebuilt for every wait.
            HANDLE[] handles = [.. _sources.Select(source => (HANDLE)source.Handle.SafeWaitHandle.DangerousGetHandle())];
            uint result = (uint)PInvoke.MsgWaitForMultipleObjectsEx(
                handles,
                PInvoke.INFINITE,
                QUEUE_STATUS_FLAGS.QS_ALLINPUT,
                MSG_WAIT_FOR_MULTIPLE_OBJECTS_EX_FLAGS.MWMO_INPUTAVAILABLE);
            WakeCount++;

            if (result < handles.Length)
            {
                _sources[(int)result].Callback();
            }
            else if (result == handles.Length)
            {
                DispatchMessages();
            }
            else
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }
        }
    }

    public void Dispose() => _stop.Dispose();

    private static void DispatchMessages()
    {
        while (PInvoke.PeekMessage(out MSG message, default, 0, 0, PEEK_MESSAGE_REMOVE_TYPE.PM_REMOVE))
        {
            PInvoke.TranslateMessage(message);
            PInvoke.DispatchMessage(message);
        }
    }
}
