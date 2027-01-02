using System.Windows;
using Balancer.App.Controls;
using Balancer.App.Localization;

namespace Balancer.App;

/// <summary>Asks whether to restore a backup, because this replaces the rules and the messages. Enter and Escape change nothing.</summary>
public partial class RestoreWindow : Window
{
    /// <param name="made">When the backup was made.</param>
    public RestoreWindow(DateTime made)
    {
        InitializeComponent();
        Localizer texts = Localizer.Current;
        Made.Text = texts.Format("Restore_Made", made.ToString(texts["Restore_DateFormat"], texts.Culture), Localizer.Time(made));
        WindowLook.Apply(this);
        // WPF measures a window with a custom title bar before the frame is removed, which leaves an empty strip.
        SourceInitialized += (_, _) => InvalidateMeasure();
    }

    public bool IsConfirmed { get; private set; }

    public static bool Ask(Window? owner, DateTime made)
    {
        RestoreWindow window = new(made) { Owner = owner };
        window.ShowDialog();
        return window.IsConfirmed;
    }

    private void OnRestore(object sender, RoutedEventArgs e)
    {
        IsConfirmed = true;
        Close();
    }
}
