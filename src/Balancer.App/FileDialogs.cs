using System.Windows;
using Balancer.App.Localization;
using Balancer.Data;
using Microsoft.Win32;

namespace Balancer.App;

/// <summary>The questions about files. Each returns null if the user closes the dialog. Suggested names have no extension.</summary>
/// <param name="PickProgram">Asks for a program to block.</param>
/// <param name="PickMessages">Asks for a file with messages.</param>
/// <param name="PickExport">Asks where to save messages. Receives the suggested name.</param>
/// <param name="PickBackup">Asks for a backup to restore.</param>
/// <param name="PickBackupTarget">Asks where to save a backup. Receives the suggested name.</param>
/// <param name="PickTable">Asks where to save the statistics. Receives the suggested name.</param>
/// <param name="ConfirmRestore">Asks whether to restore the backup. Receives the time when it was made.</param>
public sealed record FileDialogs(
    Func<string?> PickProgram,
    Func<string?> PickMessages,
    Func<string, string?> PickExport,
    Func<string?> PickBackup,
    Func<string, string?> PickBackupTarget,
    Func<string, string?> PickTable,
    Func<DateTime, bool> ConfirmRestore)
{
    public static FileDialogs Windows { get; } = new(
        () => Ask(new OpenFileDialog { Title = Localizer.Current["Rules_AddProgram"], Filter = Localizer.Current["Rules_ProgramFilter"] + "|*.exe" }),
        () => Ask(new OpenFileDialog { Title = Localizer.Current["Messages_ImportTitle"], Filter = TextFiles }),
        name => Ask(new SaveFileDialog { Title = Localizer.Current["Messages_ExportTitle"], Filter = TextFiles, FileName = name }),
        () => Ask(new OpenFileDialog { Title = Localizer.Current["Backup_RestoreTitle"], Filter = Backups }),
        name => Ask(new SaveFileDialog { Title = Localizer.Current["Backup_SaveTitle"], Filter = Backups, FileName = name }),
        name => Ask(new SaveFileDialog { Title = Localizer.Current["Settings_Export"], Filter = Localizer.Current["Export_Filter"] + "|*.csv", FileName = name }),
        made => RestoreWindow.Ask(Application.Current.MainWindow, made));

    private static string Backups => $"{Localizer.Current["Backup_Filter"]}|*{BackupFile.Extension}";

    private static string TextFiles => Localizer.Current["Messages_TextFilter"] + "|*.txt";

    private static string? Ask(FileDialog dialog) => dialog.ShowDialog() is true ? dialog.FileName : null;
}
