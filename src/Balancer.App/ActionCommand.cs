using System.Windows.Input;

namespace Balancer.App;

/// <summary>A command of a button.</summary>
internal sealed class ActionCommand(Action<object?> execute, Func<bool>? canExecute = null) : ICommand
{
    public ActionCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute)
    {
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => execute(parameter);

    /// <summary>Tells the buttons to check again whether they are available.</summary>
    public void Refresh() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
