using System.ComponentModel;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Registry;

namespace Balancer.Agent.Monitoring;

/// <summary>Signals <see cref="Changed"/> when a registry key or anything below it changes.</summary>
internal sealed class RegistryChangeWatcher : IDisposable
{
    private readonly RegistryKey _key;
    private readonly AutoResetEvent _changed = new(false);

    /// <param name="key">Stays owned by the caller and must outlive the watcher.</param>
    public RegistryChangeWatcher(RegistryKey key)
    {
        _key = key;
        Arm();
    }

    public WaitHandle Changed => _changed;

    /// <summary>
    /// One registration reports one change. Call this before reading the key: a change that lands
    /// between the two then causes one extra wake-up instead of being lost.
    /// </summary>
    public void Arm()
    {
        WIN32_ERROR error = PInvoke.RegNotifyChangeKeyValue(
            _key.Handle,
            true,
            REG_NOTIFY_FILTER.REG_NOTIFY_CHANGE_NAME
                | REG_NOTIFY_FILTER.REG_NOTIFY_CHANGE_LAST_SET
                | REG_NOTIFY_FILTER.REG_NOTIFY_THREAD_AGNOSTIC,
            _changed.SafeWaitHandle,
            true);
        if (error != WIN32_ERROR.ERROR_SUCCESS)
        {
            throw new Win32Exception((int)error);
        }
    }

    public void Dispose() => _changed.Dispose();
}
