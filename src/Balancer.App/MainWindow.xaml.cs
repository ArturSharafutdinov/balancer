using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using Balancer.App.Controls;
using Balancer.App.Localization;

namespace Balancer.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _model;
    private readonly Func<MainWindow, UnsavedChoice> _askAboutUnsaved;
    private readonly DispatcherTimer _minute = new();
    private bool _isFinishing, _isSessionEnding;

    /// <param name="model">The pages.</param>
    /// <param name="askAboutUnsaved">Asks what to do with unsaved changes. By default, a dialog does this.</param>
    public MainWindow(MainViewModel model, Func<MainWindow, UnsavedChoice>? askAboutUnsaved = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        DataContext = _model = model;
        _askAboutUnsaved = askAboutUnsaved ?? (window => UnsavedWindow.Ask(window, model.Unsaved.Select(page => page.Name)));
        InitializeComponent();
        WindowLook.Apply(this);
        // A maximized window extends past the screen by the width of its frame.
        StateChanged += (_, _) =>
        {
            Root.Margin = WindowState is WindowState.Maximized ? SystemParameters.WindowResizeBorderThickness : default;
            _minute.IsEnabled = WindowState is not WindowState.Minimized;
        };
        // The clock and the play time move on while somebody looks at them.
        _minute.Interval = model.UntilNextMinute();
        _minute.Tick += (_, _) =>
        {
            model.UpdateHistory();
            _minute.Interval = model.UntilNextMinute();
        };
        _minute.Start();
        OverviewPage.SetScheduleButton.Click += (_, _) => ScheduleTab.IsChecked = true;
        SettingsPage.MessagesButton.Click += (_, _) => ShowMessages(true);
        MessagesPage.BackButton.Click += (_, _) => ShowMessages(false);
        SettingsTab.Click += (_, _) => ShowMessages(false);
        // A waiting change can take effect while another window is in front.
        Activated += (_, _) => model.Reload();
        Localizer.Current.PropertyChanged += OnLanguageChanged;
        Application.Current.SessionEnding += OnSessionEnding;
        Closed += (_, _) =>
        {
            _minute.Stop();
            Localizer.Current.PropertyChanged -= OnLanguageChanged;
            Application.Current.SessionEnding -= OnSessionEnding;
        };
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnClosing(e);
        if (_isSessionEnding)
        {
            return;
        }

        if (_isFinishing)
        {
            e.Cancel = true;
            return;
        }

        // Times that are still being typed are a change as well.
        _model.Schedule.CommitTimes();
        if (_model.IsBusy)
        {
            e.Cancel = true;
            CloseAfter(_model.FinishCommandsAsync);
        }
        else if (_model.Unsaved.Count > 0)
        {
            UnsavedChoice choice = _askAboutUnsaved(this);
            e.Cancel = choice is not UnsavedChoice.Discard;
            if (choice is UnsavedChoice.Save)
            {
                CloseAfter(_model.SaveAllAsync);
            }
        }
    }

    /// <summary>Waits for the agent and closes the window. If something could not be saved, the window stays and shows it.</summary>
    private async void CloseAfter(Func<Task> work)
    {
        _isFinishing = true;
        // The window cannot be closed again while it handles the first attempt.
        await System.Windows.Threading.Dispatcher.Yield();
        await work();
        _isFinishing = false;
        if (_model.Unsaved.Count == 0)
        {
            Close();
            return;
        }

        IEditablePage page = _model.Unsaved[0];
        (page == _model.Schedule ? ScheduleTab : page == _model.Rules ? RulesTab : SettingsTab).IsChecked = true;
        ShowMessages(page == _model.Messages);
    }

    /// <summary>Opens the Messages page in place of Settings or returns from it.</summary>
    private void ShowMessages(bool isOpen)
    {
        if (isOpen == MessagesPage.IsVisible)
        {
            return;
        }

        SettingsPage.Visibility = isOpen ? Visibility.Collapsed : Visibility.Visible;
        MessagesPage.Visibility = isOpen ? Visibility.Visible : Visibility.Collapsed;
        // The button that was pressed is gone, and the keyboard needs a place to go on from.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => (isOpen ? MessagesPage.BackButton : SettingsPage.MessagesButton).Focus());
    }

    /// <summary>Windows is shutting down and does not wait for an answer.</summary>
    private void OnSessionEnding(object sender, SessionEndingCancelEventArgs e) => _isSessionEnding = true;

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Localizer.Language))
        {
            _model.Refresh();
        }
    }
}
