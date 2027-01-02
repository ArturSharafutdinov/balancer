using System.ComponentModel;
using System.Windows.Input;
using Balancer.App.Localization;
using Balancer.App.Rules;
using Balancer.Core.Messages;

namespace Balancer.App.Messages;

/// <summary>
/// The messages of one set. Every change is sent to the agent at once. Changes wait for each other, and the page shows
/// only what the agent has saved, so a failure loses nothing but the last step.
/// </summary>
public sealed class MessageListViewModel : INotifyPropertyChanged
{
    private readonly MessageLibrary _library;
    private readonly Language _language;
    private readonly ActionCommand _undo;
    // What Undo brings back.
    private (MessageItem Item, Message Message)[]? _previous;
    private string? _note;

    internal MessageListViewModel(MessageLibrary library, MessageSet set, Language language)
    {
        _library = library;
        _language = language;
        Set = set;
        _undo = new ActionCommand(async () => await UndoAsync());
        Load();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public MessageSet Set { get; }

    public string Name => Texts["Messages_" + Set];

    public IReadOnlyList<MessageItem> Items { get; private set; } = [];

    /// <summary>False if the messages could not be read, so there is nothing to change.</summary>
    public bool IsRead { get; private set; }

    /// <summary>What has just happened, or when the messages are shown.</summary>
    public string Note => _note ?? (!IsRead ? Texts["Messages_NotRead"] : Saved.Any(line => line.Message.IsEnabled) ? Texts["Messages_" + Set + "Note"] : Texts["Messages_NoneOn"]);

    /// <summary>The note tells about something that has just happened.</summary>
    public bool IsNoteNew => _note is not null || !IsRead;

    public bool CanUndo => _previous is not null;

    public ICommand Undo => _undo;

    /// <summary>Ends when the agent has answered all commands.</summary>
    public Task LastCommand { get; private set; } = Task.CompletedTask;

    public bool IsBusy => !LastCommand.IsCompleted;

    /// <summary>A message is open, and its text is not saved.</summary>
    public bool HasChanges => Items.Any(item => item.HasChanges);

    private static Localizer Texts => Localizer.Current;

    private IEnumerable<(MessageItem Item, Message Message)> Saved => Items.Where(item => item.Saved is not null).Select(item => (item, item.Saved!));

    /// <summary>Reads the messages again, unless the user is changing them.</summary>
    public void Load()
    {
        if (IsBusy || Items.Any(item => item.IsEditing))
        {
            return;
        }

        IReadOnlyList<Message>? messages = _library.Read(Set, _language);
        IsRead = messages is not null;
        if (messages is not null && !messages.SequenceEqual(Saved.Select(line => line.Message)))
        {
            Items = [.. messages.Select(message => new MessageItem(this, message))];
            _previous = null;
            _note = null;
        }

        Notify();
    }

    /// <summary>Opens a message for editing. The one that was open before is saved.</summary>
    public Task OpenAsync(MessageItem item) => Enqueue(async () =>
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!item.IsEditing && await SaveEditorAsync())
        {
            item.Edit();
        }
    });

    /// <summary>Opens an empty message at the top of the list.</summary>
    public Task AddAsync() => Enqueue(async () =>
    {
        if (IsRead && await SaveEditorAsync())
        {
            MessageItem item = new(this, null);
            item.Edit();
            Items = [item, .. Items];
            Notify();
        }
    });

    /// <summary>Saves the open message and closes it.</summary>
    public Task CloseEditorAsync() => Enqueue(SaveEditorAsync);

    /// <summary>Closes the open message and forgets what was typed.</summary>
    public Task CancelEditingAsync() => Enqueue(() =>
    {
        CloseEditor();
        ShowNote(null);
        return Task.CompletedTask;
    });

    public Task DeleteAsync(MessageItem item) => Enqueue(async () =>
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Saved is null)
        {
            CloseEditor();
            ShowNote(null);
        }
        else if (Saved.Any(line => line.Item == item) && await SaveAsync(Saved.Where(line => line.Item != item), Texts["Messages_Deleted"]))
        {
            item.StopEditing();
        }
    });

    /// <summary>Adds the messages of a file that the set does not have yet.</summary>
    public Task ImportAsync(string path) => Enqueue(async () =>
    {
        if (!IsRead || !await SaveEditorAsync())
        {
            return;
        }

        if (MessageFile.Read(path) is not { } text)
        {
            ShowNote(Texts["Messages_FileNotRead"]);
            return;
        }

        MessageImport import = MessageImport.Read(text, Saved.Select(line => line.Message));
        string result = import.New.Count switch
        {
            0 => Texts["Messages_NoNew"],
            1 => Texts["Messages_AddedOne"],
            int count => Texts.Format("Messages_Added", count),
        };
        result += import.TooLong > 0 ? Texts.Format("Messages_TooLong", import.TooLong) : "";
        if (import.New.Count == 0)
        {
            ShowNote(result);
            return;
        }

        await SaveAsync([.. import.New.Select(message => (new MessageItem(this, null), message)), .. Saved], result);
    });

    /// <summary>Writes all messages of the set to a file that can be imported again.</summary>
    public Task ExportAsync(string path) => Enqueue(async () =>
    {
        // A message that is still open belongs to the file as well.
        if (await SaveEditorAsync())
        {
            ShowNote(Texts[MessageFile.Write(path, Message.Format(Saved.Select(line => line.Message))) ? "Messages_Exported" : "Messages_FileNotSaved"]);
        }
    });

    public Task UndoAsync() => Enqueue(async () =>
    {
        if (_previous is { } previous)
        {
            await SaveAsync(previous, null, canUndo: false);
        }
    });

    internal Task SaveSwitchAsync(MessageItem item) => Enqueue(async () =>
    {
        // A new message is saved together with its text.
        if (item.Saved is { } saved && saved.IsEnabled != item.IsEnabled)
        {
            Message message = saved with { IsEnabled = item.IsEnabled };
            if (!await SaveAsync(Saved.Select(line => line.Item == item ? (item, message) : line), null, canUndo: false))
            {
                item.ResetSwitch();
            }
        }
    });

    private Task Enqueue(Func<Task> work)
    {
        return LastCommand = RunAsync(LastCommand);

        async Task RunAsync(Task previous)
        {
            await previous;
            await work();
        }
    }

    /// <summary>Returns false if the open message could not be saved. It stays open then.</summary>
    private async Task<bool> SaveEditorAsync()
    {
        if (Items.FirstOrDefault(item => item.IsEditing) is not { HasChanges: true } editor)
        {
            CloseEditor();
            ShowNote(null);
            return true;
        }

        Message message = editor.Edited;
        if (message.Reason.Length == 0)
        {
            ShowNote(Texts["Messages_NoReason"]);
            return false;
        }

        IEnumerable<(MessageItem Item, Message Message)> lines =
            editor.Saved is null ? [(editor, message), .. Saved] : Saved.Select(line => line.Item == editor ? (editor, message) : line);
        if (!await SaveAsync(lines, null, canUndo: false))
        {
            return false;
        }

        editor.StopEditing();
        return true;
    }

    /// <summary>Closes the open message without saving. A new one disappears.</summary>
    private void CloseEditor()
    {
        if (Items.FirstOrDefault(item => item.IsEditing) is { } editor)
        {
            editor.StopEditing();
            Items = [.. Items.Where(item => item.Saved is not null)];
        }
    }

    private async Task<bool> SaveAsync(IEnumerable<(MessageItem Item, Message Message)> lines, string? note, bool canUndo = true)
    {
        (MessageItem Item, Message Message)[] before = [.. Saved], after = [.. lines];
        AgentAnswer answer = await _library.SaveAsync(Set, _language, [.. after.Select(line => line.Message)]);
        if (answer is not AgentAnswer.Done)
        {
            ShowNote(Texts.Format("Messages_NotSaved", Texts[answer is AgentAnswer.NoAnswer ? "Change_NoAnswer" : "Change_Refused"]));
            return false;
        }

        foreach ((MessageItem item, Message message) in after)
        {
            item.SetSaved(message);
        }

        // A new message that is still being typed stays at the top.
        Items = [.. Items.Where(item => item.Saved is null), .. after.Select(line => line.Item)];
        ShowNote(note, canUndo ? before : null);
        return true;
    }

    private void ShowNote(string? note, (MessageItem Item, Message Message)[]? previous = null)
    {
        // Undo belongs to the note that tells what can be undone.
        (_note, _previous) = (note, previous);
        Notify();
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
