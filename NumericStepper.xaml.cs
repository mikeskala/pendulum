using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Pendulum.App;

/// <summary>
/// Labeled number field with decrease and increase buttons. Typed text applies on Enter or lost focus.
/// </summary>
public partial class NumericStepper : UserControl
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(NumericStepper),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnDisplayChanged));

    public static readonly DependencyProperty FormatProperty = DependencyProperty.Register(
        nameof(Format), typeof(string), typeof(NumericStepper), new PropertyMetadata("F1", OnDisplayChanged));

    public static readonly DependencyProperty RangeProperty = DependencyProperty.Register(
        nameof(Range), typeof(NumericRange), typeof(NumericStepper), new PropertyMetadata(NumericRange.Unlimited));

    public static readonly DependencyProperty StepProperty = DependencyProperty.Register(
        nameof(Step), typeof(double), typeof(NumericStepper), new PropertyMetadata(1.0, OnStepDescriptionChanged));

    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(
        nameof(Unit), typeof(string), typeof(NumericStepper), new PropertyMetadata("", OnStepDescriptionChanged));

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(NumericStepper), new PropertyMetadata(""));

    public static readonly DependencyProperty LabelNoteProperty = DependencyProperty.Register(
        nameof(LabelNote), typeof(string), typeof(NumericStepper), new PropertyMetadata(""));

    public static readonly DependencyProperty FieldToolTipProperty = DependencyProperty.Register(
        nameof(FieldToolTip), typeof(string), typeof(NumericStepper), new PropertyMetadata(null));

    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(object), typeof(NumericStepper), new PropertyMetadata(null));

    public NumericStepper()
    {
        InitializeComponent();
        ShowValue();
        ShowStepDescription();
    }

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Format { get => (string)GetValue(FormatProperty); set => SetValue(FormatProperty, value); }
    public NumericRange Range { get => (NumericRange)GetValue(RangeProperty); set => SetValue(RangeProperty, value); }
    public double Step { get => (double)GetValue(StepProperty); set => SetValue(StepProperty, value); }
    public string Unit { get => (string)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string LabelNote { get => (string)GetValue(LabelNoteProperty); set => SetValue(LabelNoteProperty, value); }
    public string? FieldToolTip { get => (string?)GetValue(FieldToolTipProperty); set => SetValue(FieldToolTipProperty, value); }
    public object? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }

    private string DisplayText => Value.ToString(Format, CultureInfo.InvariantCulture);

    private static void OnDisplayChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        => ((NumericStepper)sender).ShowValue();

    private static void OnStepDescriptionChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        => ((NumericStepper)sender).ShowStepDescription();

    private void ShowStepDescription()
    {
        string step = WithUnit(Step.ToString("0.###", CultureInfo.InvariantCulture));
        DecreaseButton.ToolTip = $"Decrease by {step}.";
        IncreaseButton.ToolTip = $"Increase by {step}.";
    }

    private string WithUnit(string number) => Unit is "" or "°" or "×" ? number + Unit : $"{number} {Unit}";

    private void ShowValue() => ValueBox.Text = DisplayText;

    private void Commit()
    {
        // Unedited text may be rounded, so parsing it would lose precision.
        if (ValueBox.Text == DisplayText) return;

        if (double.TryParse(ValueBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double entered) && double.IsFinite(entered))
            Apply(entered);
        ShowValue();
    }

    private void StepBy(double amount)
    {
        Commit();
        Apply(Value + amount);
    }

    // SetCurrentValue keeps the binding in place.
    private void Apply(double value) => SetCurrentValue(ValueProperty, Range.Clamp(value));

    private void OnFieldLostFocus(object sender, RoutedEventArgs e) => Commit();

    private void OnFieldKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Commit();
        ValueBox.SelectAll();
        e.Handled = true;
    }

    private void OnDecrease(object sender, RoutedEventArgs e) => StepBy(-Step);

    private void OnIncrease(object sender, RoutedEventArgs e) => StepBy(Step);
}
