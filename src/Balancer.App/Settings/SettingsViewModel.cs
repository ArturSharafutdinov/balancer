using System.Reflection;
using Balancer.App.Localization;
using Balancer.App.Rules;
using Balancer.Core.Rules;

namespace Balancer.App.Settings;

/// <summary>The Settings page. The language belongs to the interface and changes at once, the rest are rules and have to be saved.</summary>
public sealed class SettingsViewModel : RulesPage
{
    private readonly string _preferencesPath;

    public SettingsViewModel(string preferencesPath, AgentRules rules, FileDialogs dialogs)
        : base(rules)
    {
        _preferencesPath = preferencesPath;
        Data = new DataViewModel(rules, dialogs);
        DayStart = new StepperViewModel(
            () => (int)Draft.DayStart.TotalMinutes, value => Edit(Draft with { DayStart = TimeSpan.FromMinutes(value) }),
            value => Localizer.Clock(TimeSpan.FromMinutes(value ?? 0)), 60, 0, 12 * 60);
        Refresh();
    }

    public static IReadOnlyList<Language> Languages => Language.All;

    public static string Version { get; } = typeof(SettingsViewModel).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>() is { } file
        ? System.Version.Parse(file.Version).ToString(2)
        : "";

    /// <summary>The language of the interface. A change is visible and saved at once.</summary>
    public Language SelectedLanguage
    {
        get => Localizer.Current.Language;
        set
        {
            if (value is null || value == Localizer.Current.Language)
            {
                return;
            }

            Localizer.Current.Language = value;
            (Preferences.Load(_preferencesPath) with { Language = value.Code }).Save(_preferencesPath);
        }
    }

#pragma warning disable CA1822 // A binding to a static property would not notice that the language has changed.
    public string VersionText => Texts.Format("Settings_Version", Version);
#pragma warning restore CA1822

    public bool StartsWithWindows
    {
        get => Draft.StartsWithWindows;
        set => Edit(Draft with { StartsWithWindows = value });
    }

    /// <summary>When a new day starts for the limits.</summary>
    public StepperViewModel DayStart { get; }

    public DataViewModel Data { get; }

    public override string Name => Texts["Section_Settings"];

    protected override string OldRulesText => Texts["Settings_Old"];

    protected override string NewRulesText => Texts["Settings_Saved"];

    public override void Refresh()
    {
        base.Refresh();
        DayStart.Refresh();
    }

    protected override RuleSet Copy(RuleSet source, RuleSet target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        return target with { DayStart = source.DayStart, StartsWithWindows = source.StartsWithWindows };
    }

    protected override IEnumerable<string> Describe(RuleSet before, RuleSet after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (before.StartsWithWindows != after.StartsWithWindows)
        {
            yield return Texts[after.StartsWithWindows ? "Change_AutostartOn" : "Change_AutostartOff"];
        }

        if (before.DayStart != after.DayStart)
        {
            yield return Texts.Format("Change_DayStart", Localizer.Clock(before.DayStart), Localizer.Clock(after.DayStart));
        }
    }
}
