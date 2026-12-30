using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Pendulum.App;

public sealed class PendulumCanvasControl : FrameworkElement
{
    public static readonly DependencyProperty ModelProperty =
        DependencyProperty.Register(nameof(Model), typeof(DualPendulumModel), typeof(PendulumCanvasControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ModeProperty =
        DependencyProperty.Register(nameof(Mode), typeof(PendulumMode), typeof(PendulumCanvasControl),
            new FrameworkPropertyMetadata(PendulumMode.FullDual, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsSelectedProperty =
        DependencyProperty.Register(nameof(IsSelected), typeof(bool), typeof(PendulumCanvasControl),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ColorBySpeedProperty =
        DependencyProperty.Register(nameof(ColorBySpeed), typeof(bool), typeof(PendulumCanvasControl),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double OneKilogramRadius = 15;
    private const double MinimumMassRadius = 3;

    public PendulumCanvasControl()
    {
        ClipToBounds = true;
    }

    public DualPendulumModel? Model
    {
        get => (DualPendulumModel?)GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    public PendulumMode Mode
    {
        get => (PendulumMode)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    public bool IsSelected
    {
        get => (bool)GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    public bool ColorBySpeed
    {
        get => (bool)GetValue(ColorBySpeedProperty);
        set => SetValue(ColorBySpeedProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var rect = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(10, 18, 32)), null, rect);

        if (IsSelected)
        {
            var border = new Pen(new SolidColorBrush(Color.FromRgb(80, 170, 255)), 3);
            dc.DrawRectangle(null, border, new Rect(1.5, 1.5, Math.Max(0, ActualWidth - 3), Math.Max(0, ActualHeight - 3)));
        }

        if (Model == null || ActualWidth <= 20 || ActualHeight <= 20) return;

        DrawPendulum(dc, Model);
        if (ColorBySpeed) DrawSpeedLegend(dc);
    }

    private void DrawSpeedLegend(DrawingContext dc)
    {
        const double margin = 12;
        const double barWidth = 100;
        const double barHeight = 8;
        double left = ActualWidth - margin - barWidth;
        double top = ActualHeight - margin - barHeight;

        var gradient = new LinearGradientBrush(SpeedScale.ColorFor(0), SpeedScale.ColorFor(SpeedScale.MaximumMps), 0);
        dc.DrawRectangle(gradient, null, new Rect(left, top, barWidth, barHeight));

        var minimum = CreateLegendText("0");
        var maximum = CreateLegendText($"{SpeedScale.MaximumMps:0}+ m/s");
        dc.DrawText(minimum, new Point(left, top - minimum.Height - 2));
        dc.DrawText(maximum, new Point(left + barWidth - maximum.Width, top - maximum.Height - 2));
    }

    private FormattedText CreateLegendText(string text)
        => new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11,
            new SolidColorBrush(Color.FromRgb(169, 181, 199)), VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private void DrawPendulum(DrawingContext dc, DualPendulumModel model)
    {
        var state = model.State;
        var parameters = model.Parameters;
        var kinematics = model.GetKinematics(Mode);

        double pivotX = ActualWidth * 0.5;
        double pivotY = ActualHeight * 0.34;
        double totalLengthMeters = parameters.Length1Meters + (Mode == PendulumMode.UpperArmOnly ? 0 : parameters.Length2Meters);
        double scale = Math.Min(ActualWidth * 0.38, ActualHeight * 0.50) / Math.Max(totalLengthMeters, 0.01);
        double l1Pixels = parameters.Length1Meters * scale;
        double l2Pixels = parameters.Length2Meters * scale;

        double x1 = pivotX + l1Pixels * Math.Sin(state.Theta1Rad);
        double y1 = pivotY + l1Pixels * Math.Cos(state.Theta1Rad);

        double maximumRadius = Math.Max(MinimumMassRadius, Math.Min(ActualWidth, ActualHeight) * 0.2);
        double mass1Radius = MassRadius(parameters.Mass1Kg, maximumRadius);
        double mass2Radius = MassRadius(parameters.Mass2Kg, maximumRadius);

        var armBrush = new SolidColorBrush(Color.FromRgb(210, 225, 242));
        var armPen = new Pen(armBrush, 5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(235, 245, 255)), null, new Point(pivotX, pivotY), 5, 5);
        dc.DrawLine(armPen, new Point(pivotX, pivotY), new Point(x1, y1));

        Color mass1Color = ColorBySpeed
            ? SpeedScale.ColorFor(Math.Abs(kinematics.HorizontalSpeedMps) + Math.Abs(kinematics.VerticalSpeedMps))
            : Color.FromRgb(69, 156, 240);

        dc.DrawEllipse(new SolidColorBrush(mass1Color), null, new Point(x1, y1), mass1Radius, mass1Radius);

        if (Mode == PendulumMode.UpperArmOnly)
        {
            return;
        }

        double x2;
        double y2;

        x2 = x1 + l2Pixels * Math.Sin(state.Theta2Rad);
        y2 = y1 + l2Pixels * Math.Cos(state.Theta2Rad);

        dc.DrawLine(armPen, new Point(x1, y1), new Point(x2, y2));

        Color mass2Color = ColorBySpeed
            ? SpeedScale.ColorFor(Math.Abs(kinematics.HorizontalSpeedMps) + Math.Abs(kinematics.VerticalSpeedMps))
            : Color.FromRgb(255, 159, 67);

        dc.DrawEllipse(new SolidColorBrush(mass2Color), null, new Point(x2, y2), mass2Radius, mass2Radius);
    }

    // Radius of a uniform solid ball grows with the cube root of its mass; limits keep it visible and inside the canvas.
    private static double MassRadius(double massKg, double maximumRadius)
        => Math.Clamp(OneKilogramRadius * Math.Cbrt(massKg), MinimumMassRadius, maximumRadius);
}
