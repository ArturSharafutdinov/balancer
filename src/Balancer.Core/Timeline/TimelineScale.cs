namespace Balancer.Core.Timeline;

/// <summary>A period shown on the timeline, such as open hours or a game session.</summary>
public sealed record TimelineSpan(DateTime Start, DateTime End, string Name = "");

/// <summary>A mark under the timeline. Labelled marks show the time.</summary>
public sealed record TimelineTick(DateTime Time, bool IsLabelled);

/// <summary>Chooses which part of the day the timeline shows and converts times to positions on it.</summary>
public sealed record TimelineScale(DateTime From, DateTime To)
{
    private static readonly TimeSpan s_margin = TimeSpan.FromMinutes(20);
    private static readonly TimeSpan s_shortest = TimeSpan.FromHours(3);
    private static readonly TimeSpan s_longestDetailed = TimeSpan.FromHours(8);

    /// <summary>Creates a scale that fits every span and the current time, with a small margin at both ends.</summary>
    /// <param name="now">The current time, always visible.</param>
    /// <param name="spans">Open hours and sessions.</param>
    /// <param name="timeAfterNow">How much time to show after <paramref name="now"/> at least.</param>
    /// <param name="day">If set, the scale does not go beyond this period.</param>
    public static TimelineScale Fit(DateTime now, IEnumerable<TimelineSpan> spans, TimeSpan timeAfterNow = default, TimelineSpan? day = null)
    {
        ArgumentNullException.ThrowIfNull(spans);
        DateTime first = now, last = now;
        foreach (TimelineSpan span in spans)
        {
            first = span.Start < first ? span.Start : first;
            last = span.End > last ? span.End : last;
        }

        DateTime from = RoundDown(first - s_margin);
        DateTime to = RoundUp(last + s_margin);
        DateTime required = RoundUp(now + timeAfterNow);
        to = to < required ? required : to;
        to = to - from < s_shortest ? from + s_shortest : to;
        if (day is not null)
        {
            to = to > day.End ? day.End : to;
            from = to - from < s_shortest ? to - s_shortest : from;
            from = from < day.Start ? day.Start : from;
            to = to - from < s_shortest && from + s_shortest <= day.End ? from + s_shortest : to;
        }

        return new TimelineScale(from, to);
    }

    /// <summary>Returns the position of a time on the timeline, from 0 at the start to 1 at the end.</summary>
    public double Position(DateTime time) => Math.Clamp((time - From) / (To - From), 0, 1);

    /// <summary>Returns the marks: every 10 minutes with hour labels, or every 30 minutes with a label every two hours on a long scale.</summary>
    public IEnumerable<TimelineTick> Ticks()
    {
        bool isDetailed = To - From <= s_longestDetailed;
        TimeSpan step = TimeSpan.FromMinutes(isDetailed ? 10 : 30);
        int labelEvery = isDetailed ? 1 : 2;
        for (DateTime time = From; time <= To; time += step)
        {
            yield return new TimelineTick(time, time.Minute == 0 && time.Hour % labelEvery == 0);
        }
    }

    private static DateTime RoundDown(DateTime time) => time.AddTicks(-(time.Ticks % TimeSpan.FromMinutes(30).Ticks));

    private static DateTime RoundUp(DateTime time)
    {
        DateTime down = RoundDown(time);
        return down == time ? time : down.AddMinutes(30);
    }
}
