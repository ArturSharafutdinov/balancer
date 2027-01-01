using System.Windows;
using Balancer.App.Controls;
using Balancer.App.Localization;
using Balancer.App.Messages;
using Balancer.Core.Messages;
using Balancer.Core.Timeline;

namespace Balancer.App.Popups;

/// <summary>Popups with made-up data, to look at the windows without playing.</summary>
internal static class SamplePopups
{
    public static Window Create(string name) => name switch
    {
        "warning" => Warning(),
        "schedule" => Blocked(BlockReason.Schedule, MessageSet.OutsideSchedule, new TimelineContent(At(17, 50), [Span(At(18, 30), At(21, 30))], []),
            At(18, 30), TimeSpan.FromHours(3), TimeSpan.Zero),
        "limit" => Blocked(BlockReason.DailyLimit, MessageSet.LimitReached,
            new TimelineContent(At(17, 50), [Span(At(14), At(17, 30))], [Span(At(14, 10), At(15, 40), "Factorio"), Span(At(16), At(17, 30), "Hades II")], IsBlockedAfterNow: true),
            At(14).AddDays(1), null, TimeSpan.FromHours(3)),
        "time-up" => Blocked(BlockReason.TimeUp, MessageSet.EndOfSession,
            new TimelineContent(At(21, 30), [Span(At(18, 30), At(21, 30))], [Span(At(18, 40), At(19, 15), "Stardew Valley"), Span(At(19, 25), At(21, 30), "Hades II")]),
            At(18, 30).AddDays(1), null, new TimeSpan(2, 40, 0)),
        _ => throw new ArgumentException($"Unknown popup '{name}'. Use warning, schedule, limit or time-up.", nameof(name)),
    };

    private static WarningWindow Warning()
    {
        WarningViewModel model = new(new SessionLimit(DateTimeOffset.UtcNow.AddMinutes(10), 1, TimeSpan.FromMinutes(30)), TimeProvider.System);
        model.ExtendRequested += (_, _) => model.Limit = model.Limit with
        {
            Deadline = model.Limit.Deadline + model.Limit.ExtensionLength,
            ExtensionsLeft = model.Limit.ExtensionsLeft - 1,
        };
        return new WarningWindow(model);
    }

    private static BlockedWindow Blocked(BlockReason reason, MessageSet set, TimelineContent timeline, DateTime unlocksAt, TimeSpan? left, TimeSpan played)
    {
        Message message = MessagePack.Load(set, Localizer.Current.Language)[0];
        return new BlockedWindow(new BlockedViewModel(new BlockedContent(reason, message.Reason, message.Activity, timeline, unlocksAt, left, played)));
    }

    private static DateTime At(int hour, int minute = 0) => DateTime.Today.AddHours(hour).AddMinutes(minute);

    private static TimelineSpan Span(DateTime start, DateTime end, string name = "") => new(start, end, name);
}
