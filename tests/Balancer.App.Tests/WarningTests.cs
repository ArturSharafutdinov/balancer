using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Balancer.App.Popups;

namespace Balancer.App.Tests;

public partial class WarningTests
{
    private const int ExtendedStyle = -20, NoActivate = 0x08000000, MouseActivate = 0x0021, MouseActivateNo = 3;
    private static readonly DateTimeOffset s_start = new(2027, 1, 14, 21, 20, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(600, 10)]
    [InlineData(599, 10)]
    [InlineData(540, 9)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    [InlineData(-5, 0)]
    public void MinutesLeft_AreRoundedUp(int seconds, int expected)
    {
        Assert.Equal(expected, Model(new FixedTime(s_start), seconds).MinutesLeft);
    }

    [Fact]
    public void UntilNextChange_EndsWhenNumberChanges()
    {
        FixedTime time = new(s_start);
        WarningViewModel model = Model(time, 570);
        Assert.Equal(10, model.MinutesLeft);

        Assert.Equal(TimeSpan.FromSeconds(30), model.UntilNextChange);
        time.Now += model.UntilNextChange;

        Assert.Equal(9, model.MinutesLeft);
        Assert.Equal(TimeSpan.FromMinutes(1), model.UntilNextChange);
    }

    [Fact]
    public void Refresh_ClosesWarningOnlyWhenTimeRunsOut()
    {
        FixedTime time = new(s_start);
        WarningViewModel model = Model(time, 60);
        int closed = 0;
        model.CloseRequested += (_, _) => closed++;

        model.Refresh();
        Assert.Equal(0, closed);

        time.Now = s_start.AddSeconds(60);
        model.Refresh();
        Assert.Equal(1, closed);
    }

    [Fact]
    public void Limit_AfterLastExtensionShowsNewTimeWithoutButton()
    {
        WarningViewModel model = Model(new FixedTime(s_start), 600);
        Assert.True(model.CanExtend);

        model.Limit = new SessionLimit(s_start.AddMinutes(40), 0, TimeSpan.FromMinutes(30));

        Assert.Equal(40, model.MinutesLeft);
        Assert.False(model.CanExtend);
    }

    [Fact]
    public void Window_NeverTakesFocusFromGame() => Sta.Run(() =>
    {
        WarningWindow window = Window();
        window.Show();
        nint handle = new WindowInteropHelper(window).Handle;

        Assert.False(window.IsActive);
        Assert.NotEqual(0, GetWindowLong(handle, ExtendedStyle) & NoActivate);
        Assert.Equal(MouseActivateNo, SendMessage(handle, MouseActivate, 0, 0));
        Assert.False(window.ExtendButton.Focusable);
        Assert.False(window.HideButton.Focusable);

        window.Close();
    });

    private static WarningWindow Window()
    {
        ResourceDictionary theme = (ResourceDictionary)Application.LoadComponent(new Uri("/Balancer;component/Theme/Theme.xaml", UriKind.Relative));
        if (Application.Current is null)
        {
            _ = new Application();
        }

        Application.Current!.Resources = theme;
        return new WarningWindow(Model(TimeProvider.System, 600, DateTimeOffset.UtcNow));
    }

    private static WarningViewModel Model(TimeProvider time, int seconds, DateTimeOffset? start = null) =>
        new(new SessionLimit((start ?? s_start).AddSeconds(seconds), 1, TimeSpan.FromMinutes(30)), time);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(nint window, int index);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, int message, nint wParam, nint lParam);

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
