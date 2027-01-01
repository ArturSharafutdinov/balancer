using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;

namespace Balancer.App.Controls;

/// <summary>Parts of the window that Windows draws: the frame and the taskbar icon.</summary>
internal static class WindowLook
{
    public static void Apply(Window window)
    {
        window.Icon = BitmapFrame.Create(new Uri($"pack://application:,,,/Balancer;component/Assets/{(IsTaskbarLight() ? "balancer-dark.ico" : "balancer.ico")}"));
        window.SourceInitialized += (_, _) => UseDarkFrame(window);
    }

    private static unsafe void UseDarkFrame(Window window)
    {
        BOOL isDark = true;
        PInvoke.DwmSetWindowAttribute((HWND)new WindowInteropHelper(window).Handle, DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE, &isDark, (uint)sizeof(BOOL));
    }

    private static bool IsTaskbarLight() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is 1;
}
