using Balancer.App.Controls;
using Balancer.App.Localization;

namespace Balancer.App.Popups;

/// <summary>Why Steam was closed.</summary>
public enum BlockReason
{
    Schedule,
    DailyLimit,
    WeeklyLimit,
    TimeUp,
}

/// <summary>What the block window shows.</summary>
/// <param name="Reason">Why Steam was closed.</param>
/// <param name="Why">The reason from the message.</param>
/// <param name="Instead">The activity from the message.</param>
/// <param name="Timeline">The day around the current time.</param>
/// <param name="UnlocksAt">When playing is allowed again, or null if the schedule is empty.</param>
/// <param name="LeftToday">Time left today, or null if there is none or no limit.</param>
/// <param name="PlayedToday">Time played today.</param>
/// <param name="Program">What was closed, or null for Steam.</param>
public sealed record BlockedContent(
    BlockReason Reason, string Why, string Instead, TimelineContent Timeline, DateTime? UnlocksAt, TimeSpan? LeftToday, TimeSpan PlayedToday,
    string? Program = null);

public sealed class BlockedViewModel(BlockedContent content)
{
    private static Localizer Texts => Localizer.Current;

    private string Program => content.Program ?? "Steam";

    public string Cause => Texts.Format("Blocked_" + content.Reason, Program);

    public string Why => content.Why;

    public string Instead => content.Instead;

    public TimelineContent Timeline => content.Timeline;

    public string Unlocks
    {
        get
        {
            if (content.UnlocksAt is not { } time)
            {
                return "";
            }

            string clock = Localizer.Time(time);
            return (time.Date - content.Timeline.Now.Date).Days switch
            {
                0 => Texts.Format("Blocked_UnlocksToday", clock, Program),
                1 => Texts.Format("Blocked_UnlocksTomorrow", clock, Program),
                < 7 => Texts.Format("Blocked_UnlocksLater", clock, time.ToString("dddd", Texts.Culture), Program),
                _ => Texts.Format("Blocked_UnlocksLater", clock, time.ToString("d MMMM", Texts.Culture), Program),
            };
        }
    }

    public string Today => content.LeftToday is { } left
        ? Texts.Format("Blocked_LeftToday", Texts.Duration(left))
        : Texts.Format("Blocked_PlayedToday", Texts.Duration(content.PlayedToday));

    /// <summary>The timeline in words, for screen readers.</summary>
    public string TimelineText => string.Join(". ",
        [Texts.Format("Timeline_Now", Localizer.Time(content.Timeline.Now)),
         .. content.Timeline.Sessions.Select(s => $"{s.Name} {Localizer.Time(s.Start)} – {Localizer.Time(s.End)}")]);
}
