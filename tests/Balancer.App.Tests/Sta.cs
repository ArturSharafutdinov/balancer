using System.Windows;
using System.Windows.Threading;

namespace Balancer.App.Tests;

/// <summary>
/// Runs code on the thread of a WPF application with the styles of Balancer. All tests share the thread:
/// a process can have only one application, and no window opens after the application has ended.
/// </summary>
internal static class Sta
{
    private static readonly Lazy<Dispatcher> s_dispatcher = new(Start);

    public static void Run(Action action) => s_dispatcher.Value.Invoke(action);

    /// <summary>Runs asynchronous code. It continues on the same thread after every await, as in the app.</summary>
    public static Task RunAsync(Func<Task> action) => s_dispatcher.Value.InvokeAsync(action).Task.Unwrap();

    /// <summary>Shows a window outside the screen, so the tests do not disturb the person at the computer.</summary>
    public static void ShowHidden(Window window)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = window.Top = -32000;
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.Show();
        FinishLayout();
    }

    /// <summary>Lets WPF update bindings, finish the layout and raise Loaded.</summary>
    public static void FinishLayout() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

    private static Dispatcher Start()
    {
        TaskCompletionSource<Dispatcher> ready = new();
        Thread thread = new(() =>
        {
            try
            {
                _ = new Application
                {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown,
                    Resources = (ResourceDictionary)Application.LoadComponent(new Uri("/Balancer;component/Theme/Theme.xaml", UriKind.Relative)),
                };
                ready.SetResult(Dispatcher.CurrentDispatcher);
            }
            catch (Exception e)
            {
                ready.SetException(e);
                return;
            }

            Dispatcher.Run();
        })
        { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    }
}
