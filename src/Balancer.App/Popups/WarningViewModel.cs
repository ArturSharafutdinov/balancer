using System.ComponentModel;
using System.Windows.Input;
using Balancer.App.Localization;

namespace Balancer.App.Popups;

/// <summary>The state of the running session that the warning shows.</summary>
/// <param name="Deadline">When the game will be closed.</param>
/// <param name="ExtensionsLeft">How many extensions can still be used.</param>
/// <param name="ExtensionLength">How much time one extension adds.</param>
public sealed record SessionLimit(DateTimeOffset Deadline, int ExtensionsLeft, TimeSpan ExtensionLength);

/// <summary>Counts down to the end of the session and offers to extend it.</summary>
public sealed class WarningViewModel : INotifyPropertyChanged
{
    private readonly Localizer _texts = Localizer.Current;
    private readonly TimeProvider _time;
    private SessionLimit _limit;

    public WarningViewModel(SessionLimit limit, TimeProvider time)
    {
        _limit = limit;
        _time = time;
        ExtendCommand = new ActionCommand(() => ExtendRequested?.Invoke(this, EventArgs.Empty));
        HideCommand = new ActionCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The user wants more time. Whoever shows the window extends the session and sets the new <see cref="Limit"/>.</summary>
    public event EventHandler? ExtendRequested;

    /// <summary>The user hid the warning, or time ran out.</summary>
    public event EventHandler? CloseRequested;

    public ICommand ExtendCommand { get; }

    public ICommand HideCommand { get; }

    public SessionLimit Limit
    {
        get => _limit;
        set
        {
            _limit = value;
            Refresh();
        }
    }

    public bool CanExtend => _limit.ExtensionsLeft > 0;

    /// <summary>Minutes left, rounded up: the last minute is shown as 1.</summary>
    public int MinutesLeft => Math.Max(0, (int)Math.Ceiling(Left.TotalMinutes));

    // The number is larger than the words around it, and its place in the sentence depends on the language.
    public string TextBeforeMinutes => TimeLeftParts[0];

    public string TextAfterMinutes => TimeLeftParts[1];

    public string ExtendText => _texts.Format("Warning_Extend", (int)_limit.ExtensionLength.TotalMinutes);

    public string AccessibleName => _texts.Format("Warning_TimeLeft", MinutesLeft);

    /// <summary>The time until the shown number changes.</summary>
    public TimeSpan UntilNextChange => Left <= TimeSpan.Zero ? TimeSpan.Zero : Left - TimeSpan.FromMinutes(MinutesLeft - 1);

    private TimeSpan Left => _limit.Deadline - _time.GetUtcNow();

    private string[] TimeLeftParts => _texts["Warning_TimeLeft"].Split("{0}");

    /// <summary>Updates the number, and closes the warning when time has run out.</summary>
    public void Refresh()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        if (Left <= TimeSpan.Zero)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class ActionCommand(Action action) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => action();
    }
}
