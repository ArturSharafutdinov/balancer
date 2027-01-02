using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Balancer.App.Localization;

namespace Balancer.App.Controls;

/// <summary>A value with the buttons "less" and "more".</summary>
public partial class Stepper : UserControl
{
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(Stepper), new PropertyMetadata("", (stepper, _) => ((Stepper)stepper).NameButtons()));

    public static readonly DependencyProperty ValueWidthProperty = DependencyProperty.Register(
        nameof(ValueWidth), typeof(double), typeof(Stepper), new PropertyMetadata(92.0));

    public Stepper() => InitializeComponent();

    /// <summary>What the value is, for screen readers.</summary>
    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public double ValueWidth
    {
        get => (double)GetValue(ValueWidthProperty);
        set => SetValue(ValueWidthProperty, value);
    }

    private void NameButtons()
    {
        AutomationProperties.SetName(LessButton, Localizer.Current.Format("Rules_Less", Label));
        AutomationProperties.SetName(MoreButton, Localizer.Current.Format("Rules_More", Label));
        BindingOperations.SetBinding(Value, AutomationProperties.NameProperty, new Binding("Text") { StringFormat = Label.Replace("{", "{{", StringComparison.Ordinal) + ": {0}" });
    }
}
