using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Balancer.App.Controls;
using Balancer.Core.Timeline;

namespace Balancer.App.Tests;

public class DayTimelineTests
{
    private const int Width = 800, Height = 100;
    private static readonly DateTime s_day = new(2027, 1, 14);

    [Fact]
    public void Areas_AreDrawnAtTheirTime() => Sta.Run(() =>
    {
        TimelineSpan open = new(s_day.AddHours(14), s_day.AddHours(17.5)), session = new(s_day.AddHours(14.5), s_day.AddHours(15.5), "Factorio");
        TimelineContent content = new(s_day.AddHours(17).AddMinutes(50), [open], [session], IsBlockedAfterNow: true);
        TimelineScale scale = TimelineScale.Fit(content.Now, [open, session], TimeSpan.FromHours(2.5));

        Func<DateTime, int, Color> color = Render(content, scale);

        // The line is above the labels, inside both the open hours and the session.
        const int top = 27;
        Assert.Equal(Resource("AccentBrush"), color(session.Start + ((session.End - session.Start) / 2), top));
        Assert.Equal(Resource("OpenHoursBrush"), color(session.End.AddMinutes(30), top));
        Assert.Equal(Resource("WindowBrush"), color(content.Now.AddMinutes(30), top));
        Assert.Equal(Resource("TextBrush"), color(content.Now, 60));
    });

    [Fact]
    public void WithoutContent_NothingIsDrawn() => Sta.Run(() =>
    {
        TimelineScale scale = TimelineScale.Fit(s_day.AddHours(12), [], default);

        Assert.Equal(0, Render(null, scale)(s_day.AddHours(12), 30).A);
    });

    /// <summary>Draws the timeline and returns a function that gives the colour at a time and a height.</summary>
    private static Func<DateTime, int, Color> Render(TimelineContent? content, TimelineScale scale)
    {
        DayTimeline timeline = new() { Content = content };
        timeline.Measure(new Size(Width, Height));
        timeline.Arrange(new Rect(0, 0, Width, Height));
        RenderTargetBitmap bitmap = new(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(timeline);
        return (time, y) =>
        {
            byte[] pixel = new byte[4];
            int x = (int)Math.Clamp(Math.Round(scale.Position(time) * Width), 0, Width - 1);
            bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
            return Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
        };
    }

    private static Color Resource(string key) => ((SolidColorBrush)Application.Current.FindResource(key)).Color;
}
