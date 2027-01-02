using System.ComponentModel;
using System.Windows.Input;

namespace Balancer.App.Rules;

/// <summary>A number between two buttons. The buttons move it to the next multiple of the step.</summary>
public sealed class StepperViewModel : INotifyPropertyChanged
{
    private readonly Func<int?> _get;
    private readonly Func<int?, string> _show;
    private readonly int _min, _max;
    private readonly ActionCommand _less, _more;

    /// <param name="get">Returns the number, or null if it is turned off.</param>
    /// <param name="set">Receives the new number.</param>
    /// <param name="show">Writes the number for the user.</param>
    /// <param name="step">How much one click changes.</param>
    /// <param name="min">The lowest number the buttons can reach.</param>
    /// <param name="max">The highest number the buttons can reach.</param>
    public StepperViewModel(Func<int?> get, Action<int> set, Func<int?, string> show, int step, int min, int max)
    {
        _get = get;
        _show = show;
        _min = min;
        _max = max;
        // Rules can also be set by a command, so the number is not always a multiple of the step.
        _less = new ActionCommand(() => set(Math.Max(min, ((get()!.Value + step - 1) / step * step) - step)), () => CanLess);
        _more = new ActionCommand(() => set(Math.Min(max, (get()!.Value / step * step) + step)), () => CanMore);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Text => _show(_get());

    public bool IsOn => _get() is not null;

    public bool CanLess => _get() > _min;

    public bool CanMore => _get() < _max;

    public ICommand Less => _less;

    public ICommand More => _more;

    public void Refresh()
    {
        _less.Refresh();
        _more.Refresh();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}
