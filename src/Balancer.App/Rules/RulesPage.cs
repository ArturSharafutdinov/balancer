using System.ComponentModel;
using System.Windows.Input;
using Balancer.App.Localization;
using Balancer.Core.Rules;

namespace Balancer.App.Rules;

/// <summary>One line at the bottom of a page: an unsaved change, a waiting one or the result of saving.</summary>
/// <param name="Title">What happened or what changes.</param>
/// <param name="Note">When it takes effect, or what to do.</param>
/// <param name="Details">More about the change, shown when the mouse is over the line.</param>
/// <param name="UndoText">The text of the first button, or null without buttons.</param>
/// <param name="Undo">What the first button does.</param>
/// <param name="Change">The waiting change that <paramref name="Undo"/> cancels.</param>
/// <param name="Save">What the second button does, or null without it.</param>
public sealed record ChangeLine(
    string Title, string Note, string? Details = null, string? UndoText = null, ICommand? Undo = null, Guid? Change = null, ICommand? Save = null);

/// <summary>
/// A page with some of the rules. It keeps the changes until the user saves them, and shows what the agent made of them.
/// Every page saves only its own rules.
/// </summary>
public abstract class RulesPage : INotifyPropertyChanged
{
    private readonly ActionCommand _save, _undo, _cancel, _reload;
    // The rules the user started from, and the same rules with the changes of this page.
    private RuleSet _before = new(), _draft = new();
    private Status _status;
    private Guid? _cancelling;

    protected RulesPage(AgentRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        Rules = rules;
        _save = new ActionCommand(async () => await SaveAsync(), () => !IsBusy);
        _undo = new ActionCommand(Undo, () => !IsBusy);
        _cancel = new ActionCommand(async change => await CancelAsync((Guid)change!), () => !IsBusy);
        _reload = new ActionCommand(rules.Load);
        rules.Changed += (_, _) => OnRulesRead();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private enum Status
    {
        None,
        Saving,
        Saved,
        NotSavedNoAnswer,
        NotSavedRefused,
        Cancelling,
        NotCancelledNoAnswer,
        NotCancelledRefused,
    }

    /// <summary>The lines at the bottom of the page. Usually there is one or none.</summary>
    public IReadOnlyList<ChangeLine> Lines { get; private set; } = [];

    /// <summary>False if the rules could not be read, so there is nothing to change.</summary>
    public bool CanEdit => Rules.IsRead;

    /// <summary>The name of the page.</summary>
    public abstract string Name { get; }

    /// <summary>A command was sent, and the agent has not answered yet.</summary>
    public bool IsBusy => _status is Status.Saving or Status.Cancelling;

    /// <summary>Ends when the agent has answered the last command.</summary>
    public Task LastCommand { get; private set; } = Task.CompletedTask;

    public bool HasChanges => !RulesComparison.AreSame(Before, After);

    protected static Localizer Texts => Localizer.Current;

    protected AgentRules Rules { get; }

    protected RuleSet Before => _before;

    /// <summary>The rules to save.</summary>
    protected RuleSet After => Copy(_draft, _before);

    protected abstract string OldRulesText { get; }

    protected abstract string NewRulesText { get; }

    public Task SaveAsync() => IsBusy || !HasChanges ? Task.CompletedTask : LastCommand = SendChangesAsync();

    public Task CancelAsync(Guid change) => IsBusy ? Task.CompletedTask : LastCommand = SendCancellationAsync(change);

    public void Undo()
    {
        _draft = _before;
        OnDraftReplaced();
        OnEditingEnded();
        SetStatus(Status.None);
    }

    /// <summary>Updates everything the page shows, for example after the language has changed.</summary>
    public virtual void Refresh()
    {
        IReadOnlyList<ChangeLine> lines = [.. CreateLines()];
        if (!lines.SequenceEqual(Lines))
        {
            // The same lines stay, so their buttons keep the focus.
            Lines = lines;
        }

        _save.Refresh();
        _undo.Refresh();
        _cancel.Refresh();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    protected RuleSet Draft => _draft;

    /// <summary>Changes the rules on the page. Nothing is saved yet.</summary>
    protected virtual void Edit(RuleSet draft)
    {
        _draft = draft;
        SetStatus(IsBusy ? _status : Status.None);
    }

    /// <summary>Returns <paramref name="target"/> with the rules of this page taken from <paramref name="source"/>.</summary>
    protected abstract RuleSet Copy(RuleSet source, RuleSet target);

    /// <summary>Describes changes of the rules of this page, one text for each.</summary>
    protected abstract IEnumerable<string> Describe(RuleSet before, RuleSet after);

    /// <summary>The rules on the page were replaced, not edited.</summary>
    protected virtual void OnDraftReplaced()
    {
    }

    /// <summary>The user has saved or undone all changes.</summary>
    protected virtual void OnEditingEnded()
    {
    }

    private async Task SendChangesAsync()
    {
        RuleSet after = After, draft = _draft;
        HashSet<Guid> known = [.. Rules.Book.Pending.Select(change => change.Id)];
        SetStatus(Status.Saving);
        AgentAnswer answer = await Rules.SaveAsync(Before, after);
        if (answer is not AgentAnswer.Done)
        {
            SetStatus(answer is AgentAnswer.NoAnswer ? Status.NotSavedNoAnswer : Status.NotSavedRefused);
            return;
        }

        // What the user changed while the agent was saving stays as the next change.
        bool isDraftSaved = ReferenceEquals(draft, _draft);
        _before = Rules.Planned;
        if (isDraftSaved)
        {
            _draft = _before;
            OnDraftReplaced();
            OnEditingEnded();
        }

        SetStatus(Rules.Book.Pending.Any(change => !known.Contains(change.Id)) ? Status.None : Status.Saved);
    }

    private async Task SendCancellationAsync(Guid change)
    {
        _cancelling = change;
        SetStatus(Status.Cancelling);
        SetStatus(await Rules.CancelAsync(change) switch
        {
            AgentAnswer.Done => Status.None,
            AgentAnswer.NoAnswer => Status.NotCancelledNoAnswer,
            _ => Status.NotCancelledRefused,
        });
    }

    private void OnRulesRead()
    {
        // Unsaved changes stay: the agent applies only what differs from the rules they started from.
        if (Rules.IsRead && _status is not Status.Saving && !HasChanges)
        {
            _before = _draft = Rules.Planned;
            OnDraftReplaced();
        }

        Refresh();
    }

    private void SetStatus(Status status)
    {
        _status = status;
        Refresh();
    }

    private IEnumerable<ChangeLine> CreateLines()
    {
        if (!Rules.IsRead)
        {
            yield return new ChangeLine(Texts["Change_NotRead"], Texts["Change_NotReadNote"], UndoText: Texts["Change_TryAgain"], Undo: _reload);
            yield break;
        }

        if (HasChanges)
        {
            yield return Unsaved();
            yield break;
        }

        if (_status is Status.Saved)
        {
            yield return new ChangeLine(Texts["Change_Saved"], NewRulesText);
        }

        (RuleChange Change, string[] Texts)[] waiting =
            [.. Rules.Book.Pending.Select(change => (change, Describe(change.Before, change.After).ToArray())).Where(change => change.Item2.Length > 0)];
        foreach ((RuleChange change, string[] texts) in waiting)
        {
            string starts = StartsAt(change.EffectiveAt), details = string.Join(Environment.NewLine, texts);
            // One waiting change needs no name, several have to be told apart.
            (string title, string note) = waiting.Length == 1 ? (starts, OldRulesText) : (Summary(texts), starts);
            if (_cancelling == change.Id)
            {
                (title, note) = _status switch
                {
                    Status.Cancelling => (title, Texts["Change_Cancelling"]),
                    Status.NotCancelledNoAnswer => (Texts["Change_NotCancelled"], Texts["Change_NoAnswer"]),
                    Status.NotCancelledRefused => (Texts["Change_NotCancelled"], Texts["Change_Refused"]),
                    _ => (title, note),
                };
            }

            yield return new ChangeLine(title, note, details, Texts["Change_Cancel"], _cancel, change.Id);
        }
    }

    private ChangeLine Unsaved()
    {
        string[] changes = [.. Describe(Before, After)];
        string time = (Rules.WouldWait(Before, After), changes.Length > 1) switch
        {
            (false, false) => "Change_StartsNow",
            (false, true) => "Change_AllStartNow",
            (true, false) => "Change_StartsLater",
            (true, true) => "Change_AllStartLater",
        };
        (string title, string note) = _status switch
        {
            Status.Saving => (Summary(changes), "Change_Saving"),
            Status.NotSavedNoAnswer => (Texts["Change_NotSaved"], "Change_NoAnswer"),
            Status.NotSavedRefused => (Texts["Change_NotSaved"], "Change_Refused"),
            _ => (Summary(changes), time),
        };
        return new ChangeLine(title, Texts[note], string.Join(Environment.NewLine, changes), Texts["Change_Undo"], _undo, Save: _save);
    }

    private static string Summary(string[] changes) => changes.Length == 1 ? changes[0] : Texts.Format("Change_Several", changes.Length);

    private string StartsAt(DateTimeOffset moment)
    {
        DateTime time = Rules.ToLocal(moment);
        string clock = Localizer.Time(time);
        return (time.Date - Rules.Now.Date).Days switch
        {
            0 => Texts.Format("Change_StartsToday", clock),
            1 => Texts.Format("Change_StartsTomorrow", clock),
            _ => Texts.Format("Change_StartsOn", clock, time.ToString(Texts["Change_DateFormat"], Texts.Culture)),
        };
    }
}
