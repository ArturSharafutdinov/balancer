using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Balancer.Agent.Monitoring;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.RemoteDesktop;

namespace Balancer.Agent.Enforcement;

/// <param name="steamPath">The folder of the Steam client, or null if it is not installed.</param>
/// <param name="appPath">The program that shows the windows.</param>
/// <param name="autostartKeyPath">The registry key with programs that start with Windows, under the current user.</param>
/// <param name="log">Errors are written here. None of them stops the agent.</param>
internal sealed unsafe class WindowsDesktop(string? steamPath, string appPath, string autostartKeyPath, AgentLog log) : IDesktop, IDisposable
{
    private const string AutostartName = "Balancer";

    // Programs that start with Windows do it within this time after the user signs in.
    private static readonly TimeSpan s_signInTime = TimeSpan.FromMinutes(2);
    private Process? _warning;

    public bool IsWarningOpen => _warning is { HasExited: false };

    public IReadOnlyList<int> FindProcesses(string path) => GameProcesses.Find(path);

    public void AskToClose(int processId)
    {
        LPARAM target = new(processId);
        PInvoke.EnumWindows(&CloseWindow, target);
    }

    public void Terminate(int processId)
    {
        if (!ProcessInfo.Terminate(processId))
        {
            log.Write($"process {processId} could not be ended, error {Marshal.GetLastPInvokeError()}");
        }
    }

    public void AskSteamToExit()
    {
        if (steamPath is not null)
        {
            Run(Path.Combine(Path.GetFullPath(steamPath), "steam.exe"), "-shutdown")?.Dispose();
        }
    }

    public bool StartedWithWindows(int processId) =>
        ProcessInfo.GetStartTimeUtc(processId) is { } start && GetSignInTimeUtc() is { } signIn && start - signIn < s_signInTime;

    public void ShowWarning()
    {
        CloseWarning();
        _warning = Run(appPath, "--popup", "warning");
    }

    public void CloseWarning()
    {
        if (_warning is { } warning)
        {
            if (!warning.HasExited)
            {
                AskToClose(warning.Id);
            }

            warning.Dispose();
            _warning = null;
        }
    }

    public void ShowClosed(ClosedReason reason, string? program)
    {
        string[] name = program is null ? [] : ["--program", program];
        Run(appPath, ["--popup", "closed", "--reason", reason.ToString(), .. name])?.Dispose();
    }

    public void SetAutostart(bool isOn)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(autostartKeyPath);
        if (isOn)
        {
            key.SetValue(AutostartName, $"\"{Environment.ProcessPath}\"");
        }
        else
        {
            key.DeleteValue(AutostartName, throwOnMissingValue: false);
        }
    }

    public void Dispose() => _warning?.Dispose();

    private Process? Run(string program, params string[] arguments)
    {
        try
        {
            return Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false });
        }
        catch (Win32Exception e)
        {
            log.Write($"{Path.GetFileName(program)} did not start: {e.Message}");
            return null;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static BOOL CloseWindow(HWND window, LPARAM processId)
    {
        uint owner = 0;
        if (PInvoke.IsWindowVisible(window) && PInvoke.GetWindowThreadProcessId(window, &owner) != 0 && (nint)owner == processId.Value)
        {
            // Posted and not sent, so a game that hangs cannot stop the agent.
            PInvoke.PostMessage(window, PInvoke.WM_CLOSE, default, default);
        }

        return true;
    }

    private static DateTime? GetSignInTimeUtc()
    {
        PWSTR buffer = default;
        uint length = 0;
        if (!PInvoke.WTSQuerySessionInformation(HANDLE.Null, PInvoke.WTS_CURRENT_SESSION, WTS_INFO_CLASS.WTSSessionInfo, &buffer, &length))
        {
            return null;
        }

        try
        {
            long time = length < sizeof(WTSINFOW) ? 0 : ((WTSINFOW*)buffer.Value)->LogonTime;
            return time > 0 ? DateTime.FromFileTimeUtc(time) : null;
        }
        finally
        {
            PInvoke.WTSFreeMemory(buffer.Value);
        }
    }
}
