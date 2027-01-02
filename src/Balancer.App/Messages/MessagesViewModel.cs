using System.ComponentModel;
using System.Windows.Input;
using Balancer.App.Localization;
using Balancer.Core.Messages;

namespace Balancer.App.Messages;

/// <summary>The Messages page, which opens from Settings.</summary>
public sealed class MessagesViewModel : IEditablePage, INotifyPropertyChanged
{
    private readonly MessageLibrary _library;
    private MessageListViewModel[] _lists;
    // Changes that were sent before the language changed.
    private Task _earlier = Task.CompletedTask;
    private MessageSet _set;

    public MessagesViewModel(MessageLibrary library, FileDialogs dialogs)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        _library = library;
        _lists = CreateLists();
        Add = new ActionCommand(async () =>
        {
            IsImporting = false;
            Notify();
            await Selected.AddAsync();
        });
        Import = new ActionCommand(() =>
        {
            IsImporting = !IsImporting;
            Notify();
        });
        ChooseFile = new ActionCommand(async () =>
        {
            if (dialogs.PickMessages() is { } path)
            {
                IsImporting = false;
                Notify();
                await Selected.ImportAsync(path);
            }
        });
        Export = new ActionCommand(async () =>
        {
            if (dialogs.PickExport(Selected.Name) is { } path)
            {
                await Selected.ExportAsync(path);
            }
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name => Localizer.Current["Section_Messages"];

    /// <summary>The set that is shown.</summary>
    public MessageListViewModel Selected => _lists[(int)_set];

    public bool IsOutsideSchedule { get => _set is MessageSet.OutsideSchedule; set => Select(value, MessageSet.OutsideSchedule); }

    public bool IsLimitReached { get => _set is MessageSet.LimitReached; set => Select(value, MessageSet.LimitReached); }

    public bool IsEndOfSession { get => _set is MessageSet.EndOfSession; set => Select(value, MessageSet.EndOfSession); }

    /// <summary>The explanation of the file is open.</summary>
    public bool IsImporting { get; private set; }

    public string ImportTarget => Localizer.Current.Format("Messages_ImportTarget", Selected.Name);

    public ICommand Add { get; }

    public ICommand Import { get; }

    public ICommand ChooseFile { get; }

    public ICommand Export { get; }

    public bool IsBusy => !LastCommand.IsCompleted;

    public bool HasChanges => _lists.Any(list => list.HasChanges);

    public Task LastCommand => Task.WhenAll([_earlier, .. _lists.Select(list => list.LastCommand)]);

    /// <summary>Saves the messages that are open. If that fails, shows the first one that is still open.</summary>
    public async Task SaveAsync()
    {
        await Task.WhenAll(_lists.Select(list => list.CloseEditorAsync()));
        if (_lists.FirstOrDefault(list => list.HasChanges) is { } unsaved)
        {
            _set = unsaved.Set;
            Notify();
        }
    }

    /// <summary>Reads the messages again.</summary>
    public void Load()
    {
        foreach (MessageListViewModel list in _lists)
        {
            list.Load();
        }
    }

    /// <summary>Shows the messages of the new language. What was typed in the old one is saved there.</summary>
    public void Refresh()
    {
        _earlier = Task.WhenAll([_earlier, .. _lists.Select(list => list.CloseEditorAsync())]);
        _lists = CreateLists();
        Notify();
    }

    private MessageListViewModel[] CreateLists() => [.. Enum.GetValues<MessageSet>().Select(set => new MessageListViewModel(_library, set, Localizer.Current.Language))];

    private void Select(bool isSelected, MessageSet set)
    {
        if (isSelected && _set != set)
        {
            _set = set;
            Notify();
        }
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
