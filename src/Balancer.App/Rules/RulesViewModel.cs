using System.IO;
using System.Windows.Input;
using Balancer.App.Localization;
using Balancer.Core.Rules;

namespace Balancer.App.Rules;

/// <summary>A program on the list of blocked programs.</summary>
/// <param name="Name">The file name.</param>
/// <param name="Note">The folder.</param>
/// <param name="Path">The full path, or null for Steam, which cannot be removed.</param>
/// <param name="RemoveName">The name of the button for screen readers.</param>
public sealed record ProgramLine(string Name, string Note, string? Path, string RemoveName);

/// <summary>The Rules page: limits, warning, extensions and blocked programs.</summary>
public sealed class RulesViewModel : RulesPage
{
    private static readonly string s_windowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    private static readonly TimeSpan s_firstDailyLimit = TimeSpan.FromHours(3), s_firstWeeklyLimit = TimeSpan.FromHours(12);
    // What a limit returns to when it is turned off and on again.
    private TimeSpan _dailyLimit = s_firstDailyLimit, _weeklyLimit = s_firstWeeklyLimit;
    private ProgramProblem _programProblem;

    /// <param name="rules">The rules.</param>
    /// <param name="pickProgram">Asks the user for a program. Returns its path, or null if the user has changed their mind.</param>
    public RulesViewModel(AgentRules rules, Func<string?> pickProgram)
        : base(rules)
    {
        ArgumentNullException.ThrowIfNull(pickProgram);
        DailyLimit = new StepperViewModel(() => Minutes(Draft.DailyLimit), value => Edit(Draft with { DailyLimit = TimeSpan.FromMinutes(value) }), ShowLimit, 15, 15, 12 * 60);
        WeeklyLimit = new StepperViewModel(() => Minutes(Draft.WeeklyLimit), value => Edit(Draft with { WeeklyLimit = TimeSpan.FromMinutes(value) }), ShowLimit, 30, 30, 84 * 60);
        Warning = new StepperViewModel(() => Minutes(Draft.Warning), value => Edit(Draft with { Warning = TimeSpan.FromMinutes(value) }), ShowMinutes, 5, 5, 30);
        ExtensionCount = new StepperViewModel(
            () => Draft.Extensions.Count, value => Edit(Draft with { Extensions = Draft.Extensions with { Count = value } }),
            value => value > 0 ? value.Value.ToString(Texts.Culture) : Texts["Rules_ExtensionNone"], 1, 0, 5);
        ExtensionLength = new StepperViewModel(
            () => Minutes(Draft.Extensions.Length), value => Edit(Draft with { Extensions = Draft.Extensions with { Length = TimeSpan.FromMinutes(value) } }), ShowMinutes, 5, 5, 60);
        AddProgram = new ActionCommand(() =>
        {
            if (pickProgram() is not { } path)
            {
                return;
            }

            _programProblem = BlockedPrograms.Check(path, s_windowsFolder);
            if (_programProblem is ProgramProblem.None && !Draft.Blocks(path))
            {
                Edit(Draft with { Programs = [.. Draft.Programs, path] });
            }
            else
            {
                Refresh();
            }
        });
        RemoveProgram = new ActionCommand(path => Edit(Draft with { Programs = [.. Draft.Programs.Where(program => program != (string?)path)] }));
        Refresh();
    }

    public StepperViewModel DailyLimit { get; }

    public StepperViewModel WeeklyLimit { get; }

    public StepperViewModel Warning { get; }

    public StepperViewModel ExtensionCount { get; }

    public StepperViewModel ExtensionLength { get; }

    public ICommand AddProgram { get; }

    public ICommand RemoveProgram { get; }

    public bool HasDailyLimit
    {
        get => Draft.DailyLimit is not null;
        set
        {
            _dailyLimit = Draft.DailyLimit ?? _dailyLimit;
            Edit(Draft with { DailyLimit = value ? _dailyLimit : null });
        }
    }

    public bool HasWeeklyLimit
    {
        get => Draft.WeeklyLimit is not null;
        set
        {
            _weeklyLimit = Draft.WeeklyLimit ?? _weeklyLimit;
            Edit(Draft with { WeeklyLimit = value ? _weeklyLimit : null });
        }
    }

    public bool HasExtensions => Draft.Extensions.Count > 0;

    public bool IsPerDay
    {
        get => Draft.Extensions.Per is ExtensionPeriod.Day;
        set => SetPeriod(value ? ExtensionPeriod.Day : ExtensionPeriod.Week);
    }

    public bool IsPerWeek
    {
        get => !IsPerDay;
        set => SetPeriod(value ? ExtensionPeriod.Week : ExtensionPeriod.Day);
    }

    public string DailyLimitNote => Texts.Format("Rules_DailyLimitNote", Localizer.Clock(Rules.Current.DayStart));

    public IReadOnlyList<ProgramLine> Programs { get; private set; } = [];

    /// <summary>Why the last program was not added, or an empty text.</summary>
    public string ProgramNote => _programProblem is ProgramProblem.None ? "" : Texts["Rules_Program" + _programProblem];

    public override string Name => Texts["Section_Rules"];

    protected override string OldRulesText => Texts["Rules_Old"];

    protected override string NewRulesText => Texts["Rules_Saved"];

    public override void Refresh()
    {
        ProgramLine[] programs =
        [
            new(Texts["Rules_Steam"], Texts["Rules_SteamNote"], null, ""),
            .. Draft.Programs.Select(path => new ProgramLine(
                Path.GetFileName(path), Path.GetDirectoryName(path) ?? path, path, Texts.Format("Rules_RemoveProgramName", Path.GetFileName(path)))),
        ];
        if (!programs.SequenceEqual(Programs))
        {
            Programs = programs;
        }

        base.Refresh();
        foreach (StepperViewModel stepper in (StepperViewModel[])[DailyLimit, WeeklyLimit, Warning, ExtensionCount, ExtensionLength])
        {
            stepper.Refresh();
        }
    }

    protected override void Edit(RuleSet draft)
    {
        _programProblem = ProgramProblem.None;
        base.Edit(draft);
    }

    protected override RuleSet Copy(RuleSet source, RuleSet target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        return target with
        {
            DailyLimit = source.DailyLimit,
            WeeklyLimit = source.WeeklyLimit,
            Warning = source.Warning,
            Extensions = source.Extensions,
            Programs = source.Programs,
        };
    }

    protected override IEnumerable<string> Describe(RuleSet before, RuleSet after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (before.DailyLimit != after.DailyLimit)
        {
            yield return Change("Rules_DailyLimit", Limit(before.DailyLimit), Limit(after.DailyLimit));
        }

        if (before.WeeklyLimit != after.WeeklyLimit)
        {
            yield return Change("Rules_WeeklyLimit", Limit(before.WeeklyLimit), Limit(after.WeeklyLimit));
        }

        if (before.Warning != after.Warning)
        {
            yield return Change("Rules_Warning", Texts.Duration(before.Warning), Texts.Duration(after.Warning));
        }

        if (before.Extensions != after.Extensions)
        {
            yield return after.Extensions.Count == 0
                ? Texts["Change_NoExtensions"]
                : Texts.Format(after.Extensions.Per is ExtensionPeriod.Day ? "Change_ExtensionsPerDay" : "Change_ExtensionsPerWeek",
                    after.Extensions.Count, Texts.Duration(after.Extensions.Length));
        }

        foreach (string path in after.Programs.Where(path => !before.Blocks(path)))
        {
            yield return Texts.Format("Change_ProgramAdded", Path.GetFileName(path));
        }

        foreach (string path in before.Programs.Where(path => !after.Blocks(path)))
        {
            yield return Texts.Format("Change_ProgramRemoved", Path.GetFileName(path));
        }
    }

    private static string Change(string name, string before, string after) => Texts.Format("Change_Value", Texts[name], before, after);

    private static string Limit(TimeSpan? limit) => limit is { } value ? Texts.Duration(value) : Texts["Rules_NoLimit"];

    private static string ShowLimit(int? minutes) => minutes is { } value ? ShowMinutes(value) : Texts.Capitalize(Texts["Rules_NoLimit"]);

    private static string ShowMinutes(int? minutes) => Texts.Duration(TimeSpan.FromMinutes(minutes ?? 0));

    private static int? Minutes(TimeSpan? time) => time is { } value ? (int)value.TotalMinutes : null;

    private void SetPeriod(ExtensionPeriod period)
    {
        // Both buttons report the same click.
        if (period != Draft.Extensions.Per)
        {
            Edit(Draft with { Extensions = Draft.Extensions with { Per = period } });
        }
    }
}
