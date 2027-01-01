using System.Diagnostics;
using Balancer.Agent.Monitoring;
using Balancer.Agent.Tracking;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Balancer.Agent.Tests.Tracking;

[Collection(SingleInstance.Name)]
public class SystemEventsTests
{
    [Fact]
    public void The_window_reports_sleep_clock_changes_and_sign_out()
    {
        int timeChanges = 0, signOuts = 0;
        using SystemWindow window = new(() => timeChanges++, () => signOuts++);

        Send(window, PInvoke.WM_POWERBROADCAST, PInvoke.PBT_APMSUSPEND);
        Send(window, PInvoke.WM_POWERBROADCAST, PInvoke.PBT_APMRESUMEAUTOMATIC);
        Send(window, PInvoke.WM_TIMECHANGE, 0);
        Assert.Equal(3, timeChanges);

        // Zero means that another program cancelled the sign-out.
        Send(window, PInvoke.WM_ENDSESSION, 0);
        Assert.Equal(0, signOuts);
        Send(window, PInvoke.WM_ENDSESSION, 1);
        Assert.Equal(1, signOuts);
    }

    [Fact]
    public void The_timer_wakes_the_loop_until_it_is_stopped()
    {
        using EventLoop loop = new();
        using WakeTimer timer = new();
        int ticks = 0;
        loop.Add(timer.Elapsed, () =>
        {
            if (++ticks == 2)
            {
                timer.Stop();
                loop.Stop();
            }
        });

        using Timer watchdog = new(_ => loop.Stop(), null, TimeSpan.FromSeconds(10), Timeout.InfiniteTimeSpan);
        timer.Repeat(TimeSpan.FromMilliseconds(50));
        loop.Run();

        Assert.Equal(2, ticks);
        Assert.False(timer.Elapsed.WaitOne(200));
    }

    [Fact]
    public void Stopping_the_timer_takes_back_a_signal_that_has_already_come()
    {
        using WakeTimer timer = new();
        timer.Set(TimeSpan.FromMilliseconds(1));
        Thread.Sleep(100);

        timer.Stop();

        Assert.False(timer.Elapsed.WaitOne(0));
    }

    [Fact]
    public void An_alarm_rings_once_and_the_last_time_counts()
    {
        using WakeTimer timer = new();
        timer.Set(TimeSpan.FromMilliseconds(10));
        timer.Set(TimeSpan.FromSeconds(1));

        Assert.False(timer.Elapsed.WaitOne(100));
        Assert.True(timer.Elapsed.WaitOne(TimeSpan.FromSeconds(5)));
        Assert.False(timer.Elapsed.WaitOne(400));
    }

    [Fact]
    public void Both_clocks_move_together()
    {
        Stopwatch watch = Stopwatch.StartNew();
        Core.Sessions.Moment first = SystemClock.Now;
        Thread.Sleep(200);
        Core.Sessions.Moment second = SystemClock.Now;

        Assert.InRange(second.Awake - first.Awake, TimeSpan.FromMilliseconds(150), watch.Elapsed + TimeSpan.FromMilliseconds(50));
    }

    private static void Send(SystemWindow window, uint message, nuint wParam) =>
        PInvoke.SendMessage((HWND)window.Handle, message, new WPARAM(wParam), default);
}
