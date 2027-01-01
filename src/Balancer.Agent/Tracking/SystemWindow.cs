using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Balancer.Agent.Tracking;

/// <summary>
/// An invisible window that hears about sleep, clock changes and sign-out. Windows sends these messages
/// to top-level windows only, so a message-only window would not receive them.
/// </summary>
internal sealed unsafe class SystemWindow : IDisposable
{
    private const string ClassName = "Balancer.Agent";
    private static SystemWindow? s_current;
    private readonly HWND _window;
    private readonly Action _timeChanged;
    private readonly Action _signingOut;

    /// <param name="timeChanged">The computer is about to sleep, has just woken up, or the clock was changed.</param>
    /// <param name="signingOut">The user signs out or shuts the computer down. The process ends right after this call.</param>
    public SystemWindow(Action timeChanged, Action signingOut)
    {
        if (Interlocked.CompareExchange(ref s_current, this, null) is not null)
        {
            throw new InvalidOperationException("Only one system window can exist at a time.");
        }

        _timeChanged = timeChanged;
        _signingOut = signingOut;
        fixed (char* name = ClassName)
        {
            HINSTANCE module = (HINSTANCE)NativeLibrary.GetMainProgramHandle();
            WNDCLASSEXW description = new()
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &OnMessage,
                hInstance = module,
                lpszClassName = name,
            };
            // The class stays registered after a window is disposed, which only happens in tests.
            PInvoke.RegisterClassEx(&description);
            _window = PInvoke.CreateWindowEx(0, name, name, 0, 0, 0, 0, 0, default, default, module, null);
        }

        if (_window.IsNull)
        {
            s_current = null;
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    internal nint Handle => (nint)_window.Value;

    public void Dispose()
    {
        PInvoke.DestroyWindow(_window);
        s_current = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT OnMessage(HWND window, uint message, WPARAM wParam, LPARAM lParam)
    {
        switch (message)
        {
            case PInvoke.WM_POWERBROADCAST when (uint)wParam.Value is PInvoke.PBT_APMSUSPEND or PInvoke.PBT_APMRESUMEAUTOMATIC:
            case PInvoke.WM_TIMECHANGE:
                s_current?._timeChanged();
                break;
            case PInvoke.WM_ENDSESSION when wParam.Value != 0:
                s_current?._signingOut();
                break;
        }

        return PInvoke.DefWindowProc(window, message, wParam, lParam);
    }
}
