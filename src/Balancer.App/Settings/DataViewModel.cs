using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows.Input;
using Balancer.App.Localization;
using Balancer.App.Rules;
using Balancer.App.Statistics;
using Balancer.Core.Sessions;
using Balancer.Data;

namespace Balancer.App.Settings;

/// <summary>The backup and the export of statistics on the Settings page. What has just happened replaces the note of the row.</summary>
public sealed class DataViewModel : INotifyPropertyChanged
{
    private readonly AgentRules _rules;
    private readonly FileDialogs _dialogs;
    private readonly ActionCommand _backUp, _restore, _export;
    private string? _backupResult, _exportResult;

    public DataViewModel(AgentRules rules, FileDialogs dialogs)
    {
        _rules = rules;
        _dialogs = dialogs;
        _backUp = new ActionCommand(BackUp, () => !IsBusy);
        _restore = new ActionCommand(async () => await RestoreAsync(), () => !IsBusy);
        _export = new ActionCommand(Export);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>A backup was restored, and everything on the pages can be different.</summary>
    public event EventHandler? Restored;

    public string BackupNote => _backupResult ?? Texts["Settings_BackupNote"];

    public bool IsBackupNoteNew => _backupResult is not null;

    public string ExportNote => _exportResult ?? Texts["Settings_ExportNote"];

    public bool IsExportNoteNew => _exportResult is not null;

    public ICommand BackUpCommand => _backUp;

    public ICommand RestoreCommand => _restore;

    public ICommand ExportCommand => _export;

    /// <summary>Ends when the agent has answered.</summary>
    public Task LastCommand { get; private set; } = Task.CompletedTask;

    public bool IsBusy => !LastCommand.IsCompleted;

    private static Localizer Texts => Localizer.Current;

    private string SuggestedName => $"Balancer {_rules.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

    /// <summary>Shows the usual notes again. The results were written in the old language.</summary>
    public void Refresh() => Show(null, null);

    private void BackUp()
    {
        if (_dialogs.PickBackupTarget(SuggestedName) is { } path)
        {
            Show(Texts[_rules.BackUp(path) ? "Backup_Saved" : "Messages_FileNotSaved"], null);
        }
    }

    private void Export()
    {
        if (_dialogs.PickTable(SuggestedName) is not { } path)
        {
            return;
        }

        if (_rules.ReadSessions() is not { } sessions)
        {
            Show(null, Texts["Export_NotRead"]);
            return;
        }

        Show(null, Texts[Write(path, sessions) ? "Export_Saved" : "Messages_FileNotSaved"]);
    }

    private bool Write(string path, IReadOnlyList<Session> sessions)
    {
        try
        {
            File.WriteAllText(path, SessionExport.Create(sessions, _rules.Now, _rules.Zone, CultureInfo.CurrentCulture), SessionExport.Encoding);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private Task RestoreAsync()
    {
        if (_dialogs.PickBackup() is not { } path)
        {
            return Task.CompletedTask;
        }

        if (BackupFile.Read(path) is not { } backup)
        {
            Show(Texts["Backup_Wrong"], null);
            return Task.CompletedTask;
        }

        if (!backup.IsSupported)
        {
            Show(Texts["Backup_TooNew"], null);
            return Task.CompletedTask;
        }

        return _dialogs.ConfirmRestore(_rules.ToLocal(backup.CreatedAt)) ? LastCommand = SendAsync(path) : Task.CompletedTask;
    }

    private async Task SendAsync(string path)
    {
        HashSet<Guid> known = [.. _rules.Book.Pending.Select(change => change.Id)];
        Show(Texts["Backup_Restoring"], null);
        AgentAnswer answer = await _rules.RestoreAsync(path);
        if (answer is AgentAnswer.Done)
        {
            Restored?.Invoke(this, EventArgs.Empty);
        }

        bool isWaiting = _rules.Book.Pending.Any(change => !known.Contains(change.Id));
        LastCommand = Task.CompletedTask;
        Show(answer switch
        {
            AgentAnswer.Done => Texts[isWaiting ? "Backup_RestoredLater" : "Backup_Restored"],
            AgentAnswer.NoAnswer => Texts.Format("Backup_NotRestored", Texts["Change_NoAnswer"]),
            _ => Texts.Format("Backup_NotRestored", Texts["Change_Refused"]),
        }, null);
    }

    private void Show(string? backup, string? export)
    {
        (_backupResult, _exportResult) = (backup, export);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        _backUp.Refresh();
        _restore.Refresh();
    }
}
