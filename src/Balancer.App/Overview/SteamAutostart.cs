using System.Buffers.Binary;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace Balancer.App.Overview;

/// <summary>
/// Whether Steam starts together with Windows. It is turned off the way Task Manager does it: the entry of Steam stays,
/// and Windows is told to skip it. So the user can turn it on again in the settings of Windows.
/// </summary>
/// <param name="root">The key of the current user that has the keys <c>Run</c> and <c>Explorer\StartupApproved\Run</c>.</param>
public sealed class SteamAutostart(string root = SteamAutostart.WindowsRoot)
{
    private const string WindowsRoot = @"Software\Microsoft\Windows\CurrentVersion", ValueName = "Steam";

    private string ApprovedPath => $@"{root}\Explorer\StartupApproved\Run";

    public bool IsOn
    {
        get
        {
            try
            {
                using RegistryKey? run = Registry.CurrentUser.OpenSubKey($@"{root}\Run");
                using RegistryKey? approved = Registry.CurrentUser.OpenSubKey(ApprovedPath);
                // The first byte is odd if the entry is turned off. Without a value it is on.
                bool isSkipped = approved?.GetValue(ValueName) is byte[] { Length: > 0 } state && state[0] % 2 == 1;
                return run?.GetValue(ValueName) is string { Length: > 0 } && !isSkipped;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
            {
                return false;
            }
        }
    }

    /// <summary>Returns false if Windows does not allow the change.</summary>
    public bool TurnOff(DateTimeOffset now)
    {
        // The number 3 and the time when the entry was turned off.
        byte[] state = new byte[12];
        state[0] = 3;
        BinaryPrimitives.WriteInt64LittleEndian(state.AsSpan(4), now.ToFileTime());
        try
        {
            using RegistryKey approved = Registry.CurrentUser.CreateSubKey(ApprovedPath);
            approved.SetValue(ValueName, state, RegistryValueKind.Binary);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }
}
