using System.Globalization;
using System.IO;
using System.Windows.Controls;
using Balancer.App.Localization;
using Balancer.App.Settings;
using Balancer.App.Statistics;
using Balancer.Core.Messages;
using Balancer.Core.Rules;
using Balancer.Core.Sessions;
using Balancer.Data;
using Microsoft.Data.Sqlite;

namespace Balancer.App.Tests;

public sealed class DataTests : IDisposable
{
    private static readonly RuleSet s_strict = new() { DailyLimit = TimeSpan.FromHours(1), DayStart = TimeSpan.FromHours(5) };
    private static readonly RuleSet s_loose = s_strict with { DailyLimit = TimeSpan.FromHours(3) };
    private readonly string _folder = Directory.CreateTempSubdirectory("balancer-tests-").FullName;
    private string? _suggested;
    private DateTime? _asked;

    private string FilePath => Path.Combine(_folder, "file");

    public void Dispose()
    {
        Localizer.Current.Language = Language.English;
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Restore_ShowsWhenLooserRulesStart()
    {
        using FakeAgent other = new(s_loose), agent = new(s_strict);
        DataViewModel source = Create(other), data = Create(agent);
        source.BackUpCommand.Execute(null);
        Assert.Equal(("Balancer 2027-01-14", "Backup saved", true), (_suggested, source.BackupNote, source.IsBackupNoteNew));
        int restored = 0;
        data.Restored += (_, _) => restored++;

        data.RestoreCommand.Execute(null);
        Assert.Equal("Restoring…", data.BackupNote);
        Assert.False(data.RestoreCommand.CanExecute(null));
        await data.LastCommand;

        Assert.Equal(new DateTime(2027, 1, 14, 20, 20, 0), _asked);
        Assert.Equal("Backup restored. Looser rules start after 24 hours.", data.BackupNote);
        Assert.Equal((1, false), (restored, data.IsBusy));
        Assert.Equal(s_loose.DailyLimit, agent.Rules.Planned.DailyLimit);

        // The same backup changes nothing any more.
        data.RestoreCommand.Execute(null);
        await data.LastCommand;
        Assert.Equal("Backup restored", data.BackupNote);

        agent.Problem = "No";
        data.RestoreCommand.Execute(null);
        await data.LastCommand;
        Assert.Equal("Not restored. Background agent couldn't apply this change", data.BackupNote);
        data.Refresh();
        Assert.Equal(("Schedule, rules, messages and statistics in one file", false), (data.BackupNote, data.IsBackupNoteNew));
    }

    [Fact]
    public async Task Restore_WithoutAgentSaysSo()
    {
        using FakeAgent agent = new(s_strict, isRunning: false);
        DataViewModel data = Create(agent);
        data.BackUpCommand.Execute(null);

        data.RestoreCommand.Execute(null);
        await data.LastCommand;

        Assert.Equal("Not restored. Background agent isn't answering. Try again.", data.BackupNote);
    }

    [Fact]
    public void Restore_ChecksFileAndAsksFirst()
    {
        using FakeAgent agent = new(s_strict);
        DataViewModel data = Create(agent, FakeAgent.NoDialogs with { PickBackup = () => FilePath });
        File.WriteAllText(FilePath, "nonsense");
        data.RestoreCommand.Execute(null);
        Assert.Equal("This file isn't a Balancer backup", data.BackupNote);

        Assert.True(agent.Rules.BackUp(FilePath));
        data.Refresh();
        data.RestoreCommand.Execute(null);
        Assert.Equal((false, false), (data.IsBackupNoteNew, data.IsBusy));

        using (SqliteConnection file = Database.OpenForWriting(FilePath))
        using (SqliteCommand command = file.CreateCommand())
        {
            command.CommandText = "PRAGMA user_version = 1000";
            command.ExecuteNonQuery();
        }

        data.RestoreCommand.Execute(null);
        Assert.Equal("This backup is from a newer version. Update Balancer.", data.BackupNote);
        Assert.Empty(agent.Requests);
    }

    [Fact]
    public void ClosedDialogs_ChangeNothing()
    {
        using FakeAgent agent = new();
        DataViewModel data = Create(agent, FakeAgent.NoDialogs);
        data.BackUpCommand.Execute(null);
        data.RestoreCommand.Execute(null);
        data.ExportCommand.Execute(null);

        Assert.False(data.IsBackupNoteNew || data.IsExportNoteNew);
    }

    [Fact]
    public void Failures_AreShown()
    {
        using FakeAgent agent = new();
        // A folder with this name is in the way.
        Directory.CreateDirectory(FilePath);
        DataViewModel data = Create(agent);
        data.BackUpCommand.Execute(null);
        Assert.Equal("Couldn't save file", data.BackupNote);
        data.ExportCommand.Execute(null);
        Assert.Equal("Couldn't save file", data.ExportNote);

        File.WriteAllText(agent.DatabasePath, new string('x', 5000));
        data.ExportCommand.Execute(null);
        Assert.Equal("Couldn't read statistics", data.ExportNote);
        Assert.False(agent.Rules.BackUp(FilePath + "2"));
        File.Delete(agent.DatabasePath);
        Assert.False(agent.Rules.BackUp(FilePath + "2"));
        Assert.Empty(agent.Rules.ReadSessions()!);
    }

    [Fact]
    public void Export_WritesTableForSpreadsheet()
    {
        using FakeAgent agent = new();
        agent.Record(FakeAgent.Played("Игра", FakeAgent.At(13, 21), 90));
        DataViewModel data = Create(agent);
        data.ExportCommand.Execute(null);

        Assert.Equal(("Statistics exported", true), (data.ExportNote, data.IsExportNoteNew));
        Assert.Equal([0xEF, 0xBB, 0xBF], File.ReadAllBytes(FilePath)[..3]);
        Assert.Contains("Игра", File.ReadAllText(FilePath));
    }

    [Theory]
    [InlineData("en-US", "Game,Started,Ended,Minutes played,Ended by\r\nChess,2027-01-13 21:00:00,2027-01-13 22:30:30,90.5,Schedule\r\nGo,2027-01-14 20:00:00,,20,Playing\r\n")]
    [InlineData("ru-RU", "Игра;Начало;Конец;Сыграно, мин;Кто завершил\r\nChess;2027-01-13 21:00:00;2027-01-13 22:30:30;90,5;Расписание\r\nGo;2027-01-14 20:00:00;;20;Идёт игра\r\n")]
    public void Table_FollowsLanguageAndRegion(string culture, string expected)
    {
        Localizer.Current.Language = Language.All.Single(language => culture.StartsWith(language.Code, StringComparison.Ordinal));
        Session chess = FakeAgent.Played("Chess", FakeAgent.At(13, 21), 0, SessionEndReason.Schedule);
        TimeSpan played = TimeSpan.FromMinutes(90.5);
        chess = chess with { Segments = [new PlaySegment(chess.Start, played)], LastSeen = new Moment(chess.Start + played, played) };
        Session quick = FakeAgent.Played("Quick", FakeAgent.At(14, 10), 0), running = FakeAgent.Played("Go", FakeAgent.At(14, 20), 20, null);

        Assert.Equal(expected, SessionExport.Create([chess, quick, running], FakeAgent.Now, TimeZoneInfo.CreateCustomTimeZone("Test", FakeAgent.Now.Offset, "Test", "Test"), new CultureInfo(culture, useUserOverride: false)));
    }

    [Fact]
    public Task Window_RestoresFromSettings() => Sta.RunAsync(async () =>
    {
        using FakeAgent agent = new(s_strict);
        Assert.True(agent.Rules.BackUp(FilePath));
        MainViewModel model = new(Path.Combine(_folder, "app.json"), agent.Rules, agent.Messages, Dialogs);
        MainWindow window = new(model, _ => UnsavedChoice.Discard);
        Sta.ShowHidden(window);
        window.SettingsTab.IsChecked = true;
        Sta.FinishLayout();
        // The user changes the messages after the backup. The window must read them again.
        await agent.Messages.SaveAsync(MessageSet.LimitReached, Language.English, [new Message("Changed", "")]);

        Button restore = Visuals.Find<Button>(window).Single(button => Equals(button.Content, "Restore"));
        restore.Command.Execute(null);
        Assert.True(model.IsBusy);
        await model.FinishCommandsAsync();
        Sta.FinishLayout();

        Assert.Contains("Backup restored", Visuals.Texts(window));
        Localizer.Current.Language = Language.All.Single(language => language.Code == "ru");
        Sta.FinishLayout();
        Assert.Contains("Расписание, правила, сообщения и статистика в одном файле", Visuals.Texts(window));
        window.Close();
    });

    [Fact]
    public void Question_IsAnsweredOnlyByItsButton() => Sta.Run(() =>
    {
        RestoreWindow window = new(new DateTime(2027, 1, 14, 20, 20, 0));
        Sta.ShowHidden(window);
        Assert.Contains("Made January 14, 2027, 20:20", Visuals.Texts(window));
        Assert.True(window.CancelButton.IsDefault && window.CancelButton.IsCancel);
        Assert.False(window.IsConfirmed);

        Visuals.Click(window.RestoreButton);

        Assert.True(window.IsConfirmed);
    });

    private FileDialogs Dialogs => new(() => null, () => null, _ => null, () => FilePath, Pick, Pick, made =>
    {
        _asked = made;
        return true;
    });

    private string Pick(string suggested)
    {
        _suggested = suggested;
        return FilePath;
    }

    private DataViewModel Create(FakeAgent agent, FileDialogs? dialogs = null)
    {
        agent.Rules.Load();
        return new DataViewModel(agent.Rules, dialogs ?? Dialogs);
    }
}
