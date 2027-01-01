using System.Runtime.InteropServices.ComTypes;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;

namespace Balancer.Agent.Monitoring;

/// <summary>Process queries that need no rights over the target beyond limited information.</summary>
internal static unsafe class ProcessInfo
{
    private const int MaxPathLength = 32767;

    public static string? GetExecutablePath(int processId)
    {
        using SafeProcessHandle? handle = Open(processId, PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION);
        if (handle is null)
        {
            return null;
        }

        char[] buffer = new char[1024];
        while (true)
        {
            uint length = (uint)buffer.Length;
            fixed (char* pointer = buffer)
            {
                if (PInvoke.QueryFullProcessImageName((HANDLE)handle.DangerousGetHandle(), PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, pointer, &length))
                {
                    return new string(pointer, 0, (int)length);
                }
            }

            if (buffer.Length >= MaxPathLength)
            {
                return null;
            }

            buffer = new char[MaxPathLength];
        }
    }

    public static DateTime? GetStartTimeUtc(int processId)
    {
        using SafeProcessHandle? handle = Open(processId, PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION);
        FILETIME created, exited, kernel, user;
        if (handle is null || !PInvoke.GetProcessTimes((HANDLE)handle.DangerousGetHandle(), &created, &exited, &kernel, &user))
        {
            return null;
        }

        return DateTime.FromFileTimeUtc(((long)created.dwHighDateTime << 32) | (uint)created.dwLowDateTime);
    }

    /// <summary>A handle that becomes signalled when the process exits, or null if it is already gone.</summary>
    public static WaitHandle? OpenExitHandle(int processId)
    {
        SafeProcessHandle? handle = Open(processId, PROCESS_ACCESS_RIGHTS.PROCESS_SYNCHRONIZE);
        return handle is null ? null : new ProcessWaitHandle(handle);
    }

    public static bool Terminate(int processId)
    {
        using SafeProcessHandle? handle = Open(processId, PROCESS_ACCESS_RIGHTS.PROCESS_TERMINATE);
        return handle is not null && PInvoke.TerminateProcess((HANDLE)handle.DangerousGetHandle(), 1);
    }

    public static bool IsSteamClient(int processId) =>
        string.Equals(Path.GetFileName(GetExecutablePath(processId)), "steam.exe", StringComparison.OrdinalIgnoreCase);

    private static SafeProcessHandle? Open(int processId, PROCESS_ACCESS_RIGHTS rights)
    {
        HANDLE handle = PInvoke.OpenProcess(rights, false, (uint)processId);
        return handle.IsNull ? null : new SafeProcessHandle(handle, ownsHandle: true);
    }

    private sealed class ProcessWaitHandle : WaitHandle
    {
        private readonly SafeProcessHandle _process;

        public ProcessWaitHandle(SafeProcessHandle process)
        {
            _process = process;
            SafeWaitHandle = new SafeWaitHandle(process.DangerousGetHandle(), ownsHandle: false);
        }

        protected override void Dispose(bool explicitDisposing)
        {
            base.Dispose(explicitDisposing);
            if (explicitDisposing)
            {
                _process.Dispose();
            }
        }
    }
}
