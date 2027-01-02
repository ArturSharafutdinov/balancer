using System.ComponentModel;
using System.Windows.Input;
using Balancer.App.Localization;
using Balancer.Core.Messages;

namespace Balancer.App.Messages;

/// <summary>A message on the page. One message at a time can be open for editing.</summary>
public sealed class MessageItem : INotifyPropertyChanged
{
    private readonly MessageListViewModel _list;
    private bool _isEnabled;

    /// <param name="list">The list with the message.</param>
    /// <param name="saved">The message, or null for a new one.</param>
    internal MessageItem(MessageListViewModel list, Message? saved)
    {
        _list = list;
        Saved = saved;
        _isEnabled = saved?.IsEnabled ?? true;
        Open = new ActionCommand(async () => await list.OpenAsync(this));
        Done = new ActionCommand(async () => await list.CloseEditorAsync());
        Cancel = new ActionCommand(async () => await list.CancelEditingAsync());
        Delete = new ActionCommand(async () => await list.DeleteAsync(this));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public static int MaxLength => Message.MaxLength;

    /// <summary>The message in the database, or null if it has never been saved.</summary>
    public Message? Saved { get; private set; }

    public string Reason => Saved?.Reason ?? "";

    public string Activity => Saved?.Activity ?? "";

    public string SwitchName => Localizer.Current.Format("Messages_Show", Reason);

    /// <summary>Whether the message can be shown. A change is saved at once.</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled != value)
            {
                _isEnabled = value;
                Notify();
                _list.SaveSwitchAsync(this);
            }
        }
    }

    public bool IsEditing { get; private set; }

    /// <summary>The reason that is being typed.</summary>
    public string ReasonDraft { get; set; } = "";

    /// <summary>The activity that is being typed.</summary>
    public string ActivityDraft { get; set; } = "";

    public ICommand Open { get; }

    public ICommand Done { get; }

    public ICommand Cancel { get; }

    public ICommand Delete { get; }

    /// <summary>The message has just been opened, and the keyboard has to move to it. The page resets this.</summary>
    internal bool NeedsFocus { get; set; }

    /// <summary>The typed text differs from the saved message.</summary>
    internal bool HasChanges => IsEditing && (Edited.Reason != Reason || Edited.Activity != Activity);

    /// <summary>The message with the typed text.</summary>
    internal Message Edited => new(ReasonDraft.Trim(), ActivityDraft.Trim(), _isEnabled);

    internal void Edit()
    {
        (ReasonDraft, ActivityDraft, IsEditing, NeedsFocus) = (Reason, Activity, true, true);
        Notify();
    }

    internal void StopEditing()
    {
        IsEditing = false;
        Notify();
    }

    /// <summary>The message is in the database now.</summary>
    internal void SetSaved(Message message)
    {
        // The switch may have been used again while the agent was saving.
        Saved = message;
        Notify();
    }

    /// <summary>Returns the switch to its saved state.</summary>
    internal void ResetSwitch()
    {
        _isEnabled = Saved?.IsEnabled ?? true;
        Notify();
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
