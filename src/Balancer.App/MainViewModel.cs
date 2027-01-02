using Balancer.App.Rules;
using Balancer.App.Schedule;
using Balancer.App.Settings;

namespace Balancer.App;

/// <summary>The pages of the main window. They share the rules, and each keeps its unsaved changes while another one is open.</summary>
public sealed class MainViewModel
{
    private readonly AgentRules _rules;

    /// <param name="preferencesPath">The file with settings of the interface.</param>
    /// <param name="rules">The rules.</param>
    /// <param name="pickProgram">Asks the user for a program to block.</param>
    public MainViewModel(string preferencesPath, AgentRules rules, Func<string?> pickProgram)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _rules = rules;
        Schedule = new ScheduleViewModel(rules);
        Rules = new RulesViewModel(rules, pickProgram);
        Settings = new SettingsViewModel(preferencesPath, rules);
        rules.Load();
    }

    public ScheduleViewModel Schedule { get; }

    public RulesViewModel Rules { get; }

    public SettingsViewModel Settings { get; }

    /// <summary>Reads the rules again. They can change while the window is open, for example when a waiting change takes effect.</summary>
    public void Reload() => _rules.Load();

    /// <summary>Updates the texts after the language has changed.</summary>
    public void Refresh()
    {
        Schedule.Refresh();
        Rules.Refresh();
        Settings.Refresh();
    }
}
