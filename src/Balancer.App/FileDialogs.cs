using Balancer.App.Localization;
using Microsoft.Win32;

namespace Balancer.App;

/// <summary>The questions about files. Each returns null if the user closes the dialog.</summary>
/// <param name="PickProgram">Asks for a program to block.</param>
/// <param name="PickMessages">Asks for a file with messages.</param>
/// <param name="PickExport">Asks where to save messages. Receives the suggested name without an extension.</param>
public sealed record FileDialogs(Func<string?> PickProgram, Func<string?> PickMessages, Func<string, string?> PickExport)
{
    public static FileDialogs Windows { get; } = new(
        () => Ask(new OpenFileDialog { Title = Localizer.Current["Rules_AddProgram"], Filter = Localizer.Current["Rules_ProgramFilter"] + "|*.exe" }),
        () => Ask(new OpenFileDialog { Title = Localizer.Current["Messages_ImportTitle"], Filter = TextFiles }),
        name => Ask(new SaveFileDialog { Title = Localizer.Current["Messages_ExportTitle"], Filter = TextFiles, FileName = name }));

    private static string TextFiles => Localizer.Current["Messages_TextFilter"] + "|*.txt";

    private static string? Ask(FileDialog dialog) => dialog.ShowDialog() is true ? dialog.FileName : null;
}
