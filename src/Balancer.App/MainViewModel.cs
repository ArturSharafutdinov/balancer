using Balancer.App.Messages;
using Balancer.App.Overview;
using Balancer.App.Rules;
using Balancer.App.Schedule;
using Balancer.App.Settings;
using Balancer.App.Statistics;

namespace Balancer.App;

/// <summary>The pages of the main window. They share the rules, and each keeps its unsaved changes while another one is open.</summary>
public sealed class MainViewModel
{
    // A timer can fire a little too early, while the clock still shows the old minute.
    private static readonly TimeSpan s_timerError = TimeSpan.FromMilliseconds(100);

    private readonly AgentRules _rules;

    /// <param name="preferencesPath">The file with settings of the interface.</param>
    /// <param name="rules">The rules.</param>
    /// <param name="messages">The messages of the block window.</param>
    /// <param name="dialogs">Asks the user for files.</param>
    /// <param name="steam">The autostart of Steam, or null to leave it alone.</param>
    public MainViewModel(string preferencesPath, AgentRules rules, MessageLibrary messages, FileDialogs dialogs, SteamAutostart? steam = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(dialogs);
        _rules = rules;
        Overview = new OverviewViewModel(new SteamOfferViewModel(preferencesPath, steam));
        Schedule = new ScheduleViewModel(rules);
        Rules = new RulesViewModel(rules, dialogs.PickProgram);
        Settings = new SettingsViewModel(preferencesPath, rules, dialogs);
        Messages = new MessagesViewModel(messages, dialogs);
        rules.Changed += (_, _) => UpdateHistory();
        Settings.Data.Restored += (_, _) => Messages.Load();
        rules.Load();
    }

    public OverviewViewModel Overview { get; }

    public StatisticsViewModel Statistics { get; } = new();

    public ScheduleViewModel Schedule { get; }

    public RulesViewModel Rules { get; }

    public SettingsViewModel Settings { get; }

    public MessagesViewModel Messages { get; }

    /// <summary>A command was sent, and the agent has not answered yet.</summary>
    public bool IsBusy => Settings.Data.IsBusy || Pages.Any(page => page.IsBusy);

    /// <summary>The pages with changes that are not saved, in the order of the menu.</summary>
    public IReadOnlyList<IEditablePage> Unsaved => [.. Pages.Where(page => page.HasChanges)];

    private IEditablePage[] Pages => [Schedule, Rules, Settings, Messages];

    /// <summary>Waits until the agent has answered every command.</summary>
    public Task FinishCommandsAsync() => Task.WhenAll([Settings.Data.LastCommand, .. Pages.Select(page => page.LastCommand)]);

    /// <summary>Saves the changes of all pages. Stops at the first page that could not be saved.</summary>
    public async Task SaveAllAsync()
    {
        foreach (IEditablePage page in Unsaved)
        {
            await page.SaveAsync();
            if (page.HasChanges)
            {
                return;
            }
        }
    }

    /// <summary>Reads everything again. The rules can change while the window is open, for example when a waiting change takes effect.</summary>
    public void Reload()
    {
        _rules.Load();
        Messages.Load();
    }

    /// <summary>Shows what has been played up to now.</summary>
    public void UpdateHistory()
    {
        PlayHistory? history = _rules.ReadHistory();
        Overview.Show(history);
        Statistics.Show(history);
    }

    /// <summary>Returns when to update the pages next: right after the minute changes, because they show no seconds.</summary>
    public TimeSpan UntilNextMinute() => TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(_rules.Now.Ticks % TimeSpan.TicksPerMinute) + s_timerError;

    /// <summary>Updates the texts after the language has changed.</summary>
    public void Refresh()
    {
        Overview.Refresh();
        Overview.SteamOffer.Refresh();
        Statistics.Refresh();
        Schedule.Refresh();
        Rules.Refresh();
        Settings.Refresh();
        Settings.Data.Refresh();
        Messages.Refresh();
    }
}
