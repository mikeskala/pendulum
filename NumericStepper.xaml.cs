using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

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

    public static readonly RoutedEvent MessageChangedEvent = EventManager.RegisterRoutedEvent(
        nameof(MessageChanged), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(NumericStepper));

    private static readonly Brush MessageBrush = CreateMessageBrush();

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

    public event RoutedEventHandler MessageChanged
    {
        add => AddHandler(MessageChangedEvent, value);
        remove => RemoveHandler(MessageChangedEvent, value);
    }

    /// <summary>Explains why the last entry was changed or refused; empty when it was accepted.</summary>
    public string Message { get; private set; } = "";

    private static Brush CreateMessageBrush()
    {
        var brush = new SolidColorBrush(Color.FromRgb(255, 185, 107));
        brush.Freeze();
        return brush;
    }

    private static string Plain(double number) => number.ToString("0.###", CultureInfo.InvariantCulture);

    private string DisplayText => Value.ToString(Format, CultureInfo.InvariantCulture);

    private static void OnDisplayChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        => ((NumericStepper)sender).ShowValue();

    private static void OnStepDescriptionChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        => ((NumericStepper)sender).ShowStepDescription();

    private void ShowStepDescription()
    {
        string step = WithUnit(Plain(Step));
        DecreaseButton.ToolTip = $"Decrease by {step} (Down arrow in the field).";
        IncreaseButton.ToolTip = $"Increase by {step} (Up arrow in the field).";
    }

    private string WithUnit(string number) => Unit is "" or "°" or "×" ? number + Unit : $"{number} {Unit}";

    private void ShowValue() => ValueBox.Text = DisplayText;

    private void Commit()
    {
        // Unedited text may be rounded, so parsing it would lose precision.
        if (ValueBox.Text == DisplayText) return;

        if (double.TryParse(ValueBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double entered) && double.IsFinite(entered))
            Apply(entered);
        else
            ShowMessage($"{(ValueBox.Text.Contains(',') ? "use a point for decimals" : "not a number")}, kept {DisplayText}.");
        ShowValue();
    }

    private void StepBy(double amount)
    {
        Commit();
        // Rounding stops repeated steps from accumulating errors that would overshoot a limit.
        Apply(Math.Round(Value + amount, 10));
    }

    private void Apply(double value)
    {
        double allowed = Range.Clamp(value);
        SetCurrentValue(ValueProperty, allowed); // Keeps the binding in place.
        ShowMessage(allowed == value ? "" : $"allowed range is {Plain(Range.Minimum)} to {WithUnit(Plain(Range.Maximum))}.");
    }

    /// <summary>Removes the message without notifying, for when another field's message replaces it.</summary>
    public void ClearMessage()
    {
        Message = "";
        ValueBox.ClearValue(BorderBrushProperty);
    }

    private void ShowMessage(string message)
    {
        if (Message == message) return;
        ClearMessage();
        Message = message;
        if (message != "") ValueBox.BorderBrush = MessageBrush;
        RaiseEvent(new RoutedEventArgs(MessageChangedEvent, this));
    }

    private void OnFieldLostFocus(object sender, RoutedEventArgs e) => Commit();

    private void OnFieldKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Commit();
        ValueBox.SelectAll();
        e.Handled = true;
    }

    // The text box handles arrow keys itself, so they are only available while tunneling.
    private void OnFieldPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Up or Key.Down)) return;
        StepBy(e.Key == Key.Up ? Step : -Step);
        ValueBox.CaretIndex = ValueBox.Text.Length;
        e.Handled = true;
    }

    private void OnDecrease(object sender, RoutedEventArgs e) => StepBy(-Step);

    private void OnIncrease(object sender, RoutedEventArgs e) => StepBy(Step);
}
