using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Balancer.App.Localization;
using Balancer.App.Messages;
using Balancer.Core.Commands;
using Balancer.Core.Messages;
using Balancer.Data;
using Microsoft.Data.Sqlite;

namespace Balancer.App.Tests;

public sealed class MessagesTests : IDisposable
{
    private static readonly Message[] s_neutral = [.. MessagePack.Load(MessageSet.OutsideSchedule, Language.English)];
    private readonly FakeAgent _agent = new();
    private string? _import, _export;

    private string FilePath => Path.Combine(Path.GetDirectoryName(_agent.DatabasePath)!, "messages.txt");

    public void Dispose()
    {
        _agent.Dispose();
        Sta.Run(() =>
        {
            foreach (Window window in Application.Current.Windows.Cast<Window>().ToArray())
            {
                window.Close();
            }

            Localizer.Current.Language = Language.English;
        });
    }

    [Fact]
    public async Task Switch_IsSavedAtOnceTogetherWithNeutralMessages()
    {
        MessageListViewModel list = Create().Selected;
        Assert.Equal(s_neutral.Select(message => message.Reason), list.Items.Select(item => item.Reason));
        Assert.Null(Stored());

        list.Items[1].IsEnabled = false;
        list.Items[2].IsEnabled = false;
        await list.LastCommand;

        Message[] expected = [.. s_neutral.Select((message, i) => message with { IsEnabled = i is not (1 or 2) })];
        Assert.Equal(expected, Stored());
        Assert.Equal(expected, Create().Selected.Items.Select(item => item.Saved));
        Assert.Equal("Shown at game launch", list.Note);
        Assert.Null(Stored(MessageSet.LimitReached));
    }

    [Fact]
    public async Task Switch_ReturnsIfNotSaved()
    {
        _agent.Problem = "The disk is full.";
        MessageListViewModel list = Create().Selected;

        list.Items[0].IsEnabled = false;
        await list.LastCommand;

        Assert.True(list.Items[0].IsEnabled);
        Assert.Equal("Not saved. Background agent couldn't apply this change", list.Note);
        Assert.True(list.IsNoteNew);
    }

    [Fact]
    public async Task Edit_IsSavedWhenAnotherMessageOpens()
    {
        MessagesViewModel page = Create();
        MessageListViewModel list = page.Selected;
        await list.OpenAsync(list.Items[0]);
        Assert.False(page.HasChanges);
        list.Items[0].ReasonDraft = "  My reason ";
        Assert.True(page.HasChanges);

        await list.OpenAsync(list.Items[1]);

        Assert.Equal(new Message("My reason", s_neutral[0].Activity), Stored()![0]);
        Assert.Equal([false, true], list.Items.Take(2).Select(item => item.IsEditing));
        Assert.False(page.HasChanges);
        int requests = _agent.Requests.Count;
        await list.CloseEditorAsync();
        Assert.Equal(requests, _agent.Requests.Count);
        Assert.DoesNotContain(list.Items, item => item.IsEditing);
    }

    [Fact]
    public async Task Edit_StaysOpenIfNotSaved()
    {
        MessagesViewModel page = Create();
        MessageItem item = page.Selected.Items[0];
        await page.Selected.OpenAsync(item);
        item.ActivityDraft = "Call a friend.";

        _agent.Problem = "The disk is full.";
        await page.Selected.OpenAsync(page.Selected.Items[1]);
        Assert.True(item.IsEditing);
        Assert.Equal("Call a friend.", item.ActivityDraft);

        // Reading the messages again does not touch the one that is being typed.
        page.Load();
        _agent.Problem = null;
        await page.SaveAsync();
        Assert.Equal("Call a friend.", Stored()![0].Activity);
        Assert.False(item.IsEditing);
    }

    [Fact]
    public async Task Edit_NeedsReason()
    {
        MessageListViewModel list = Create().Selected;
        await list.OpenAsync(list.Items[0]);
        list.Items[0].ReasonDraft = " ";

        await list.CloseEditorAsync();
        Assert.Equal("Reason is empty", list.Note);
        Assert.True(list.Items[0].IsEditing);

        await list.CancelEditingAsync();
        Assert.Equal(s_neutral[0].Reason, list.Items[0].Reason);
        Assert.Equal("Shown at game launch", list.Note);
        Assert.Empty(_agent.Requests);
    }

    [Fact]
    public async Task NewMessage_GoesFirstAndEmptyOneDisappears()
    {
        MessagesViewModel page = Create();
        MessageListViewModel list = page.Selected;
        await list.AddAsync();
        Assert.Equal(s_neutral.Length + 1, list.Items.Count);
        await list.CloseEditorAsync();
        await list.AddAsync();
        await list.DeleteAsync(list.Items[0]);
        await list.AddAsync();
        await list.CancelEditingAsync();
        Assert.Equal(s_neutral.Length, list.Items.Count);
        Assert.Empty(_agent.Requests);

        await list.AddAsync();
        (list.Items[0].ReasonDraft, list.Items[0].ActivityDraft) = ("Mine", "Walk");
        // Another message can be switched while the new one is open.
        list.Items[1].IsEnabled = false;
        await list.LastCommand;
        Assert.True(list.Items[0].IsEditing);
        await list.CloseEditorAsync();

        Assert.Equal([new Message("Mine", "Walk"), s_neutral[0] with { IsEnabled = false }, .. s_neutral[1..]], Stored()!);
        Assert.Equal("Mine", list.Items[0].Reason);
    }

    [Fact]
    public async Task Delete_CanBeUndone()
    {
        MessageListViewModel list = Create().Selected;
        await list.OpenAsync(list.Items[1]);

        await list.DeleteAsync(list.Items[1]);
        Assert.Equal([s_neutral[0], .. s_neutral[2..]], Stored()!);
        Assert.Equal("Message deleted", list.Note);
        Assert.True(list.CanUndo);

        await list.UndoAsync();
        Assert.Equal(s_neutral, Stored());
        Assert.Equal(s_neutral, list.Items.Select(item => item.Saved));
        Assert.DoesNotContain(list.Items, item => item.IsEditing);
        Assert.False(list.CanUndo);
    }

    [Fact]
    public async Task WithoutMessages_NoteTellsWhatHappens()
    {
        MessageListViewModel list = Create().Selected;
        foreach (MessageItem item in list.Items)
        {
            item.IsEnabled = false;
        }

        await list.LastCommand;
        Assert.Equal("No active messages, window appears without them", list.Note);
    }

    [Fact]
    public async Task Import_AddsNewMessagesToOpenSet()
    {
        MessagesViewModel page = Create();
        page.IsLimitReached = true;
        page.Import.Execute(null);
        Assert.True(page.IsImporting);
        Assert.Equal("New messages go to “Limit reached”, existing ones stay", page.ImportTarget);
        // The user has closed the dialog.
        page.ChooseFile.Execute(null);
        Assert.True(page.IsImporting);

        Message known = MessagePack.Load(MessageSet.LimitReached, Language.English)[0];
        await File.WriteAllTextAsync(FilePath, $"One\nTwo\n\n{known.Reason}\n{known.Activity}\n\nThree\nFour\n\n{new string('a', 300)}\n", TestContext.Current.CancellationToken);
        _import = FilePath;
        page.ChooseFile.Execute(null);
        await page.LastCommand;

        Assert.False(page.IsImporting);
        Assert.Equal("2 messages added, too long: 1", page.Selected.Note);
        Message[] imported = [new("One", "Two"), new("Three", "Four")];
        Assert.Equal([.. imported, .. MessagePack.Load(MessageSet.LimitReached, Language.English)], Stored(MessageSet.LimitReached)!);
        Assert.Null(Stored());

        await page.Selected.ImportAsync(FilePath);
        Assert.Equal("No new messages in file, too long: 1", page.Selected.Note);
        Assert.False(page.Selected.CanUndo);
    }

    [Fact]
    public async Task Import_CanBeUndone()
    {
        MessageListViewModel list = Create().Selected;
        await File.WriteAllTextAsync(FilePath, "One\nTwo", TestContext.Current.CancellationToken);
        await list.ImportAsync(FilePath);
        Assert.Equal("1 message added", list.Note);

        await list.UndoAsync();
        Assert.Equal(s_neutral, Stored());

        await list.ImportAsync(FilePath + ".missing");
        Assert.Equal("Couldn't read file", list.Note);
    }

    [Fact]
    public async Task Export_WritesFileThatCanBeImported()
    {
        MessagesViewModel page = Create();
        page.Export.Execute(null);
        await page.LastCommand;
        Assert.Equal("Shown at game launch", page.Selected.Note);

        _export = FilePath;
        page.Export.Execute(null);
        await page.LastCommand;
        Assert.Equal("Messages exported", page.Selected.Note);
        Assert.Equal(s_neutral, Message.Parse(MessageFile.Read(FilePath)!));

        await page.Selected.ExportAsync(Path.Combine(FilePath, "no-folder"));
        Assert.Equal("Couldn't save file", page.Selected.Note);
    }

    [Fact]
    public void File_IsReadInAnyUsualEncoding()
    {
        const string Text = "Скука — не повод играть.";
        Encoding windows = CodePagesEncodingProvider.Instance.GetEncoding(1251)!;
        foreach (Encoding encoding in new[] { Encoding.UTF8, new UTF8Encoding(false), Encoding.Unicode, Encoding.BigEndianUnicode, windows })
        {
            File.WriteAllText(FilePath, Text, encoding);
            Assert.Equal(Text, MessageFile.Read(FilePath, windows));
        }

        File.WriteAllBytes(FilePath, [0x89, 0x50, 0, 0, 1]);
        Assert.Null(MessageFile.Read(FilePath));
        File.WriteAllText(FilePath, new string('a', (1024 * 1024) + 1));
        Assert.Null(MessageFile.Read(FilePath));
    }

    [Fact]
    public async Task LostAnswer_DoesNotLookLikeFailure()
    {
        _agent.LosesAnswers = true;
        MessageListViewModel list = Create().Selected;

        list.Items[0].IsEnabled = false;
        await list.LastCommand;

        Assert.False(list.Items[0].IsEnabled);
        Assert.False(list.IsNoteNew);
    }

    [Fact]
    public async Task WithoutAgent_NothingChanges()
    {
        using FakeAgent agent = new(isRunning: false);
        MessageListViewModel list = new MessagesViewModel(agent.Messages, FakeAgent.NoDialogs).Selected;

        await list.DeleteAsync(list.Items[0]);

        Assert.Equal(s_neutral.Length, list.Items.Count);
        Assert.Equal("Not saved. Background agent isn't answering. Try again.", list.Note);
    }

    [Fact]
    public async Task UnreadableDatabase_TurnsEditingOffUntilItCanBeRead()
    {
        using (SqliteConnection database = Database.OpenForWriting(_agent.DatabasePath))
        {
            Execute(database, "ALTER TABLE message_sets RENAME TO hidden");
        }

        MessagesViewModel page = Create();
        Assert.False(page.Selected.IsRead);
        Assert.Equal("Couldn't read messages", page.Selected.Note);
        await page.Selected.AddAsync();
        Assert.Empty(page.Selected.Items);

        using (SqliteConnection database = Database.OpenForWriting(_agent.DatabasePath))
        {
            Execute(database, "ALTER TABLE hidden RENAME TO message_sets");
        }

        page.Load();
        Assert.Equal(s_neutral.Length, page.Selected.Items.Count);

        static void Execute(SqliteConnection database, string sql)
        {
            using SqliteCommand command = database.CreateCommand();
#pragma warning disable CA2100 // The SQL is written in this test.
            command.CommandText = sql;
#pragma warning restore CA2100
            command.ExecuteNonQuery();
        }
    }

    [Theory]
    [InlineData("en", "Messages", "Outside schedule", "Limit reached", "Time's up", "Shown after games are closed", "Import from text file")]
    [InlineData("ru", "Сообщения", "Вне расписания", "Лимит исчерпан", "Время вышло", "Появляется после закрытия игр", "Импорт из текстового файла")]
    public void Page_OpensFromSettingsInBothLanguages(string language, string title, string outside, string limit, string end, string note, string import) => Sta.Run(() =>
    {
        MainWindow window = Open();
        Localizer.Current.Language = Language.All.Single(l => l.Code == language);
        MessagesView page = OpenPage(window);

        Assert.Equal(Visibility.Collapsed, window.SettingsPage.Visibility);
        Assert.Contains(title, Visuals.Texts(page));
        Assert.Equal([outside, limit, end], Visuals.Find<RadioButton>(page).Select(button => button.Content));
        Assert.Contains(MessagePack.Load(MessageSet.OutsideSchedule, Localizer.Current.Language)[0].Reason, Visuals.Texts(page));

        page.EndOfSession.IsChecked = true;
        page.ImportButton.Command.Execute(null);
        Sta.FinishLayout();
        Assert.Contains(note, Visuals.Texts(page));
        Assert.Contains(import, Visuals.Texts(page));
        Assert.Contains(MessagePack.Load(MessageSet.EndOfSession, Localizer.Current.Language)[0].Activity, Visuals.Texts(page));
        Assert.True(page.ChooseFileButton.IsVisible);
        // Black is the colour of a text without a style, and it cannot be seen on the dark background.
        Assert.DoesNotContain(Visuals.Find<TextBlock>(page), text => ((SolidColorBrush)text.Foreground).Color == Colors.Black);

        Visuals.Click(page.BackButton);
        Sta.FinishLayout();
        Assert.Equal(Visibility.Visible, window.SettingsPage.Visibility);
        Assert.Equal(Visibility.Collapsed, page.Visibility);
        OpenPage(window);
        Visuals.Click(window.SettingsTab);
        Assert.Equal(Visibility.Collapsed, page.Visibility);
    });

    [Fact]
    public async Task Page_EditsMessageInPlace() => await Sta.RunAsync(async () =>
    {
        MainWindow window = Open();
        MessagesView page = OpenPage(window);
        MessageListViewModel list = ((MessagesViewModel)page.DataContext).Selected;
        Button line = Visuals.Find<Button>(page.List).First(button => button.Name == "OpenButton");
        Assert.Equal(s_neutral[0].Reason, AutomationProperties.GetName(line));
        Assert.Equal("Show message: " + s_neutral[0].Reason, AutomationProperties.GetName(Visuals.Find<CheckBox>(page.List).First()));
        Assert.Equal(s_neutral.Length, Visuals.Find<CheckBox>(page.List).Count(box => box.IsVisible));

        line.Command.Execute(null);
        Sta.FinishLayout();
        TextBox[] boxes = [.. Visuals.Find<TextBox>(page.List).Where(box => box.IsVisible)];
        Assert.Equal([s_neutral[0].Reason, s_neutral[0].Activity], boxes.Select(box => box.Text));
        Assert.False(line.IsVisible);

        boxes[1].Text = "Call a friend.";
        StackPanel editor = (StackPanel)boxes[1].Parent;
        editor.InputBindings.Cast<KeyBinding>().Single(binding => binding.Key is Key.Enter).Command.Execute(null);
        await list.LastCommand;
        Sta.FinishLayout();
        Assert.True(line.IsVisible);
        Assert.Contains("Call a friend.", Visuals.Texts(line));

        Visuals.Find<CheckBox>(page.List).First().IsChecked = false;
        await list.LastCommand;
        Assert.Equal(new Message(s_neutral[0].Reason, "Call a friend.", false), Stored()![0]);

        await list.DeleteAsync(list.Items[0]);
        Sta.FinishLayout();
        Assert.Equal("Message deleted", page.Note.Text);
        Assert.True(page.UndoButton.IsVisible);
    });

    [Fact]
    public async Task Page_MovesKeyboardIntoOpenMessageAndBack() => await Sta.RunAsync(async () =>
    {
        MainWindow window = Open();
        MessagesView page = OpenPage(window);
        Assert.Same(page.BackButton, FocusManager.GetFocusedElement(window));
        MessageListViewModel list = ((MessagesViewModel)page.DataContext).Selected;

        page.AddButton.Command.Execute(null);
        Sta.FinishLayout();
        TextBox reason = Assert.IsType<TextBox>(FocusManager.GetFocusedElement(window));
        Assert.Equal("Reason", AutomationProperties.GetName(reason));
        Assert.Same(list.Items[0], reason.DataContext);

        await list.OpenAsync(list.Items[3]);
        Sta.FinishLayout();
        Assert.Same(list.Items[2], ((FrameworkElement)FocusManager.GetFocusedElement(window)).DataContext);
        await list.CloseEditorAsync();
        Sta.FinishLayout();
        Assert.Same(list.Items[2], Assert.IsType<Button>(FocusManager.GetFocusedElement(window)).DataContext);
    });

    [Fact]
    public async Task Page_CreatesElementsOnlyForVisibleMessages() => await Sta.RunAsync(async () =>
    {
        await File.WriteAllTextAsync(FilePath, string.Join("\n\n", Enumerable.Range(0, 1000).Select(i => $"Reason {i}\nActivity {i}")));
        MainWindow window = Open();
        MessagesView page = OpenPage(window);
        MessageListViewModel list = ((MessagesViewModel)page.DataContext).Selected;
        await list.ImportAsync(FilePath);
        Sta.FinishLayout();

        Assert.Equal(1000 + s_neutral.Length, list.Items.Count);
        Assert.InRange(Visuals.Find<CheckBox>(page.List).Count(), 5, 60);

        ScrollViewer scroll = Visuals.Find<ScrollViewer>(page.List).First();
        scroll.ScrollToEnd();
        Sta.FinishLayout();
        Assert.True(scroll.VerticalOffset > 1000);
        Visuals.Click(page.AddButton);
        page.AddButton.Command.Execute(null);
        Sta.FinishLayout();
        Assert.Equal(0, scroll.VerticalOffset);
        Assert.Same(list.Items[0], Assert.IsType<TextBox>(FocusManager.GetFocusedElement(window)).DataContext);
    });

    [Fact]
    public async Task Closing_AsksAboutOpenMessageAndShowsItIfNotSaved() => await Sta.RunAsync(async () =>
    {
        MainWindow window = Open(_ => UnsavedChoice.Save);
        MainViewModel model = (MainViewModel)window.DataContext;
        model.Messages.IsEndOfSession = true;
        MessageListViewModel list = model.Messages.Selected;
        await list.OpenAsync(list.Items[0]);
        list.Items[0].ReasonDraft = "My reason";
        model.Messages.IsOutsideSchedule = true;
        Assert.Equal(["Messages"], model.Unsaved.Select(page => page.Name));

        _agent.Problem = "The disk is full.";
        window.Close();
        for (int i = 0; i < 600 && !window.MessagesPage.IsVisible; i++)
        {
            await Task.Delay(100);
        }

        Assert.True(window.MessagesPage.IsVisible);
        Assert.Same(list, model.Messages.Selected);

        _agent.Problem = null;
        TaskCompletionSource closed = new();
        window.Closed += (_, _) => closed.SetResult();
        window.Close();
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(60));
        Assert.Equal("My reason", Stored(MessageSet.EndOfSession)![0].Reason);
    });

    [Fact]
    public async Task OtherLanguage_HasItsOwnMessages() => await Sta.RunAsync(async () =>
    {
        MessagesViewModel page = Create();
        await page.Selected.OpenAsync(page.Selected.Items[0]);
        page.Selected.Items[0].ReasonDraft = "My reason";

        Localizer.Current.Language = Language.All.Single(language => language.Code == "ru");
        page.Refresh();
        await page.LastCommand;

        // What was typed is saved in the language it was typed in.
        Assert.Equal("My reason", Stored()![0].Reason);
        Assert.Equal(MessagePack.Load(MessageSet.OutsideSchedule, Localizer.Current.Language), page.Selected.Items.Select(item => item.Saved));
    });

    private MessagesViewModel Create() => new(_agent.Messages, FakeAgent.NoDialogs with { PickMessages = () => _import, PickExport = _ => _export });

    private Message[]? Stored(MessageSet set = MessageSet.OutsideSchedule)
    {
        using SqliteConnection database = Database.OpenForReading(_agent.DatabasePath)!;
        return new MessageStore(database).Find(set, "en")?.ToArray();
    }

    private MainWindow Open(Func<MainWindow, UnsavedChoice>? ask = null)
    {
        MainWindow window = new(
            new MainViewModel(Path.Combine(Path.GetDirectoryName(_agent.DatabasePath)!, "app.json"), _agent.Rules, _agent.Messages, FakeAgent.NoDialogs), ask ?? (_ => UnsavedChoice.Discard));
        Sta.ShowHidden(window);
        return window;
    }

    private static MessagesView OpenPage(MainWindow window)
    {
        window.SettingsTab.IsChecked = true;
        Visuals.Click(window.SettingsPage.MessagesButton);
        Sta.FinishLayout();
        Assert.True(window.MessagesPage.IsVisible);
        return window.MessagesPage;
    }
}
