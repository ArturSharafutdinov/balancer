using System.ComponentModel;
using System.Windows;
using Balancer.App.Controls;
using Balancer.App.Localization;

namespace Balancer.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _model;

    public MainWindow(MainViewModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        DataContext = _model = model;
        InitializeComponent();
        WindowLook.Apply(this);
        // A maximized window extends past the screen by the width of its frame.
        StateChanged += (_, _) => Root.Margin = WindowState is WindowState.Maximized ? SystemParameters.WindowResizeBorderThickness : default;
        // A waiting change can take effect while another window is in front.
        Activated += (_, _) => model.Reload();
        Localizer.Current.PropertyChanged += OnLanguageChanged;
        Closed += (_, _) => Localizer.Current.PropertyChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Localizer.Language))
        {
            _model.Refresh();
        }
    }
}
