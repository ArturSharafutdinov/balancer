using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Balancer.App.Popups;

/// <summary>
/// The card in the top right corner over the game. Windows never activates it, neither when it appears nor when
/// its buttons are clicked, so the game keeps the keyboard and is not minimized.
/// </summary>
public partial class WarningWindow : Window
{
    private readonly WarningViewModel _model;
    private readonly DispatcherTimer _timer = new();
    private HMONITOR _monitor;

    public WarningWindow(WarningViewModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
        DataContext = model;
        InitializeComponent();

        model.CloseRequested += (_, _) => Close();
        // Fires only when the shown number changes, once a minute, and only while the card is open.
        model.PropertyChanged += (_, _) => ScheduleRefresh();
        _timer.Tick += (_, _) => model.Refresh();
        SizeChanged += (_, _) => MoveToCorner();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(MoveToCorner);
        Closed += (_, _) => _timer.Stop();
        ScheduleRefresh();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // The card belongs on the monitor with the game.
        _monitor = PInvoke.MonitorFromWindow(PInvoke.GetForegroundWindow(), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);

        HWND handle = Handle;
        int style = PInvoke.GetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        style |= (int)(WINDOW_EX_STYLE.WS_EX_NOACTIVATE | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW);
        _ = PInvoke.SetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, style);
        HwndSource.FromHwnd(handle).AddHook(OnMessage);
        MoveToCorner();
    }

    private HWND Handle => (HWND)new WindowInteropHelper(this).Handle;

    private static nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != PInvoke.WM_MOUSEACTIVATE)
        {
            return 0;
        }

        handled = true;
        return (nint)PInvoke.MA_NOACTIVATE;
    }

    private void ScheduleRefresh()
    {
        _timer.Stop();
        if (_model.UntilNextChange is { Ticks: > 0 } wait)
        {
            _timer.Interval = wait + TimeSpan.FromMilliseconds(50);
            _timer.Start();
        }
    }

    private void MoveToCorner()
    {
        MONITORINFO info = new() { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        if (Handle.IsNull || ActualWidth == 0 || !PInvoke.GetMonitorInfo(_monitor, ref info))
        {
            return;
        }

        // The card is 24 px from the edges, which is exactly the margin reserved for its shadow.
        int width = (int)Math.Ceiling(ActualWidth * VisualTreeHelper.GetDpi(this).DpiScaleX);
        PInvoke.SetWindowPos(Handle, HWND.Null, info.rcWork.right - width, info.rcWork.top, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
    }
}
