using Balancer.Core.Rules;

namespace Balancer.Core.Tests.Rules;

public class RuleBookTests
{
    private const string Minecraft = @"C:\Games\Minecraft.exe", Epic = @"C:\Epic\Launcher.exe";
    private static readonly DateTimeOffset s_now = new(2027, 1, 14, 20, 0, 0, TimeSpan.FromHours(3));
    private static readonly RuleSet s_rules = new()
    {
        Schedule = [Evening(18, 3)],
        DailyLimit = TimeSpan.FromHours(3),
        WeeklyLimit = TimeSpan.FromHours(12),
        Programs = [Minecraft],
    };

    private static readonly RuleBook s_book = new(s_rules, [], RuleGroups.All);

    public static TheoryData<string, RuleSet, bool> Changes => new()
    {
        { "nothing", s_rules, false },
        { "a shorter interval", s_rules with { Schedule = [Evening(19, 1)] }, false },
        { "the same interval in two parts", s_rules with { Schedule = [Evening(18, 1), Evening(19, 2)] }, false },
        { "a longer interval", s_rules with { Schedule = [Evening(18, 3.25)] }, true },
        { "a moved interval", s_rules with { Schedule = [Evening(17, 3)] }, true },
        { "no schedule", s_rules with { Schedule = null }, true },
        { "an empty schedule", s_rules with { Schedule = [] }, false },
        { "a lower daily limit", s_rules with { DailyLimit = TimeSpan.FromHours(2) }, false },
        { "a higher daily limit", s_rules with { DailyLimit = TimeSpan.FromHours(4) }, true },
        { "no weekly limit", s_rules with { WeeklyLimit = null }, true },
        { "another warning time", s_rules with { Warning = TimeSpan.FromMinutes(5) }, false },
        { "no extensions", s_rules with { Extensions = s_rules.Extensions with { Count = 0 } }, false },
        { "a longer extension", s_rules with { Extensions = s_rules.Extensions with { Length = TimeSpan.FromHours(1) } }, true },
        { "a daily extension", s_rules with { Extensions = s_rules.Extensions with { Per = ExtensionPeriod.Day } }, true },
        { "another program", s_rules with { Programs = [Minecraft, Epic] }, false },
        { "the same program in capitals", s_rules with { Programs = [Minecraft.ToUpperInvariant()] }, false },
        { "no programs", s_rules with { Programs = [] }, true },
        { "another start of the day", s_rules with { DayStart = TimeSpan.FromHours(5) }, true },
        { "no autostart", s_rules with { StartsWithWindows = false }, true },
        { "a stricter and a looser part", s_rules with { DailyLimit = TimeSpan.FromHours(1), WeeklyLimit = TimeSpan.FromHours(20) }, true },
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public void Only_looser_rules_wait_for_24_hours(string change, RuleSet after, bool waits)
    {
        RuleBook book = s_book.Save(s_rules, after, s_now);

        if (waits)
        {
            Assert.Same(s_rules, book.Current);
            Assert.Equal(s_now.AddHours(24), Assert.Single(book.Pending).EffectiveAt);
            Assert.True(RulesComparison.AreSame(s_rules, book.ApplyDue(s_now.AddHours(24).AddTicks(-1)).Current!), change);
            book = book.ApplyDue(s_now.AddHours(24));
        }

        Assert.Empty(book.Pending);
        Assert.True(RulesComparison.AreSame(after, book.Current!), change);
    }

    [Fact]
    public void The_first_rules_apply_at_once()
    {
        RuleBook book = RuleBook.Empty.Save(new RuleSet(), s_rules, s_now);

        Assert.Same(s_rules, book.Current);
        Assert.Empty(book.Pending);
    }

    [Fact]
    public void The_first_setup_of_each_group_applies_at_once()
    {
        // The schedule was saved first. It does not use up the first setup of the other rules.
        RuleSet rules = new() { Schedule = [Evening(18, 3)] };
        RuleBook book = RuleBook.Empty.Save(new RuleSet(), rules, s_now);
        Assert.Equal(RuleGroups.None, book.SetUp);

        RuleSet more = rules with { Extensions = new ExtensionRules(3, ExtensionPeriod.Day, TimeSpan.FromMinutes(30)) };
        book = book.Save(rules, more, s_now);
        Assert.Empty(book.Pending);
        Assert.Equal(RuleGroups.Limits, book.SetUp);

        book = book.Save(more, more with { StartsWithWindows = false }, s_now);
        Assert.Empty(book.Pending);
        Assert.Equal((3, false), (book.Current!.Extensions.Count, book.Current.StartsWithWindows));
        Assert.Equal(RuleGroups.All, book.SetUp);
    }

    [Theory]
    [InlineData(23.9, false)]
    [InlineData(24, true)]
    public void The_first_setup_waits_if_it_comes_a_day_after_the_first_rules(double hours, bool waits)
    {
        RuleSet rules = new() { Schedule = [Evening(18, 3)] };
        RuleBook book = RuleBook.Empty.Save(new RuleSet(), rules, s_now);
        // A stricter change in between does not prolong the time.
        RuleSet stricter = rules with { Schedule = [Evening(18, 2)] };
        book = book.Save(rules, stricter, s_now.AddHours(20));
        DateTimeOffset later = s_now.AddHours(hours);

        Assert.Equal(waits ? 1 : 0, book.Save(stricter, stricter with { StartsWithWindows = false }, later).Pending.Count);
        Assert.Equal(waits ? 1 : 0, book.Save(stricter, stricter with { Extensions = s_rules.Extensions with { Count = 3 } }, later).Pending.Count);
        Assert.Empty(book.Save(stricter, stricter with { DailyLimit = TimeSpan.FromHours(3) }, later).Pending);
    }

    [Fact]
    public void The_first_setup_cannot_be_repeated_by_going_back_to_the_defaults()
    {
        RuleSet rules = new() { Schedule = [Evening(18, 3)] }, more = rules with { Extensions = new ExtensionRules(3, ExtensionPeriod.Week, TimeSpan.FromMinutes(30)) };
        RuleBook book = RuleBook.Empty.Save(new RuleSet(), rules, s_now).Save(rules, more, s_now).Save(more, rules, s_now);
        Assert.Empty(book.Pending);

        Assert.Single(book.Save(rules, more, s_now).Pending);
    }

    [Fact]
    public void The_first_setup_does_not_let_a_longer_schedule_through()
    {
        RuleSet rules = new() { Schedule = [Evening(18, 3)] };
        RuleBook book = RuleBook.Empty.Save(new RuleSet(), rules, s_now);

        Assert.Single(book.Save(rules, rules with { Schedule = null }, s_now).Pending);
        Assert.Single(book.Save(rules, rules with { Schedule = [Evening(18, 4)] }, s_now).Pending);
    }

    [Fact]
    public void Seven_weekly_extensions_are_looser_than_one_a_day()
    {
        RuleSet daily = s_rules with { Extensions = new ExtensionRules(1, ExtensionPeriod.Day, TimeSpan.FromMinutes(30)) },
            weekly = s_rules with { Extensions = new ExtensionRules(7, ExtensionPeriod.Week, TimeSpan.FromMinutes(30)) };

        Assert.True(RulesComparison.IsLooser(daily, weekly));
        Assert.False(RulesComparison.IsLooser(weekly, daily));
    }

    [Fact]
    public void A_waiting_change_can_be_cancelled()
    {
        RuleBook book = s_book.Save(s_rules, s_rules with { DailyLimit = null }, s_now);

        book = book.Cancel(book.Pending[0].Id);

        Assert.Empty(book.Pending);
        Assert.Same(s_rules, book.Current);
    }

    [Fact]
    public void A_stricter_change_keeps_other_waiting_changes()
    {
        RuleBook book = s_book.Save(s_rules, s_rules with { Schedule = [Evening(18, 5)] }, s_now);
        book = book.Save(book.Current!, book.Current! with { DailyLimit = TimeSpan.FromHours(1) }, s_now.AddHours(1));

        Assert.Equal(TimeSpan.FromHours(1), book.Current!.DailyLimit);
        book = book.ApplyDue(s_now.AddHours(24));

        RuleSet expected = s_rules with { Schedule = [Evening(18, 5)], DailyLimit = TimeSpan.FromHours(1) };
        Assert.True(RulesComparison.AreSame(expected, book.Current!));
    }

    [Fact]
    public void A_new_decision_replaces_a_waiting_one_about_the_same_setting()
    {
        RuleBook book = s_book.Save(s_rules, s_rules with { DailyLimit = TimeSpan.FromHours(5) }, s_now);
        book = book.Save(book.Current!, book.Current! with { DailyLimit = TimeSpan.FromHours(2) }, s_now.AddHours(1));

        Assert.Empty(book.Pending);
        Assert.Equal(TimeSpan.FromHours(2), book.Current!.DailyLimit);
    }

    [Fact]
    public void Two_looser_changes_wait_separately()
    {
        RuleBook book = s_book.Save(s_rules, s_rules with { DailyLimit = TimeSpan.FromHours(5) }, s_now);
        book = book.Save(book.Current!, book.Current! with { WeeklyLimit = TimeSpan.FromHours(20) }, s_now.AddHours(2));
        Assert.Equal(2, book.Pending.Count);

        book = book.ApplyDue(s_now.AddHours(24));
        Assert.Equal(TimeSpan.FromHours(5), book.Current!.DailyLimit);
        Assert.Equal(TimeSpan.FromHours(12), book.Current!.WeeklyLimit);

        book = book.ApplyDue(s_now.AddHours(26));
        Assert.Equal(TimeSpan.FromHours(20), book.Current!.WeeklyLimit);
        Assert.Equal(TimeSpan.FromHours(5), book.Current!.DailyLimit);
    }

    [Fact]
    public void Programs_are_added_and_removed_one_by_one()
    {
        RuleBook book = s_book.Save(s_rules, s_rules with { Programs = [] }, s_now);
        book = book.Save(book.Current!, book.Current! with { Programs = [Minecraft, Epic] }, s_now.AddHours(1));
        Assert.Equal([Minecraft, Epic], book.Current!.Programs);

        Assert.Equal([Epic], book.ApplyDue(s_now.AddHours(24)).Current!.Programs);
    }

    [Fact]
    public void A_window_opened_before_another_change_does_not_undo_it()
    {
        RuleBook book = s_book.Save(s_rules, s_rules with { DailyLimit = TimeSpan.FromHours(1) }, s_now);

        // The user still sees a limit of 3 hours and changes only the warning.
        book = book.Save(s_rules, s_rules with { Warning = TimeSpan.FromMinutes(15) }, s_now);

        Assert.Equal(TimeSpan.FromHours(1), book.Current!.DailyLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), book.Current!.Warning);
    }

    [Fact]
    public void Changes_that_are_due_apply_before_a_new_one_is_compared()
    {
        RuleBook book = s_book.Save(s_rules, s_rules with { DailyLimit = TimeSpan.FromHours(5) }, s_now);

        // Nothing has asked the agent for a day, so the change is due but not applied yet.
        book = book.Save(s_rules with { DailyLimit = TimeSpan.FromHours(5) }, s_rules with { DailyLimit = TimeSpan.FromHours(4) }, s_now.AddHours(30));

        Assert.Equal(TimeSpan.FromHours(4), book.Current!.DailyLimit);
        Assert.Empty(book.Pending);
    }

    [Fact]
    public void Planned_rules_include_everything_that_waits()
    {
        RuleBook book = s_book.Save(s_rules, s_rules with { DailyLimit = TimeSpan.FromHours(5) }, s_now)
            .Save(s_rules, s_rules with { Programs = [] }, s_now.AddHours(1));

        Assert.Equal(TimeSpan.FromHours(5), book.Planned!.DailyLimit);
        Assert.Empty(book.Planned.Programs);
        Assert.Equal(TimeSpan.FromHours(3), book.Current!.DailyLimit);
        Assert.Null(RuleBook.Empty.Planned);
    }

    private static ScheduleInterval Evening(double hour, double hours) => new(DayOfWeek.Thursday, TimeSpan.FromHours(hour), TimeSpan.FromHours(hours));
}
