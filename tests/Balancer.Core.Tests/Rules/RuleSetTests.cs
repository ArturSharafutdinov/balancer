using Balancer.Core.Rules;

namespace Balancer.Core.Tests.Rules;

public class RuleSetTests
{
    public static TheoryData<RuleSet> Wrong =>
    [
        new RuleSet { Schedule = [new ScheduleInterval(DayOfWeek.Monday, TimeSpan.FromHours(24), TimeSpan.FromHours(1))] },
        new RuleSet { Schedule = [new ScheduleInterval(DayOfWeek.Monday, TimeSpan.FromHours(1), TimeSpan.Zero)] },
        new RuleSet { Schedule = [new ScheduleInterval(DayOfWeek.Monday, TimeSpan.FromHours(1), TimeSpan.FromHours(25))] },
        new RuleSet { Schedule = [new ScheduleInterval((DayOfWeek)7, TimeSpan.FromHours(1), TimeSpan.FromHours(1))] },
        new RuleSet { DailyLimit = TimeSpan.Zero },
        new RuleSet { WeeklyLimit = TimeSpan.FromDays(8) },
        new RuleSet { Warning = TimeSpan.FromMinutes(-1) },
        new RuleSet { Extensions = new ExtensionRules(-1, ExtensionPeriod.Day, TimeSpan.FromMinutes(30)) },
        new RuleSet { Extensions = null! },
        new RuleSet { Programs = ["game.exe"] },
        new RuleSet { Programs = null! },
        new RuleSet { DayStart = TimeSpan.FromHours(24) },
    ];

    [Fact]
    public void The_default_rules_are_valid() => Assert.True(new RuleSet().IsValid(out _));

    [Theory]
    [MemberData(nameof(Wrong))]
    public void Wrong_rules_are_rejected_with_a_reason(RuleSet rules)
    {
        Assert.False(rules.IsValid(out string? problem));
        Assert.NotEmpty(problem);
    }

    [Fact]
    public void A_program_is_found_by_its_path_in_any_case()
    {
        RuleSet rules = new() { Programs = [@"C:\Games\Minecraft.exe"] };

        Assert.True(rules.Blocks(@"c:\games\minecraft.EXE"));
        Assert.False(rules.Blocks(@"C:\Other\Minecraft.exe"));
    }
}
