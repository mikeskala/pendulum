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

    // The model changes in place, so its version number is what tells the canvas to redraw.
    public static readonly DependencyProperty StateVersionProperty =
        DependencyProperty.Register(nameof(StateVersion), typeof(int), typeof(PendulumCanvasControl),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double OneKilogramRadius = 15;
    private const double MinimumMassRadius = 3;

    private static readonly Brush BackgroundBrush = SpeedScale.FrozenBrush(Color.FromRgb(10, 18, 32));
    private static readonly Brush PivotBrush = SpeedScale.FrozenBrush(Color.FromRgb(235, 245, 255));
    private static readonly Brush Mass1Brush = SpeedScale.FrozenBrush(Color.FromRgb(69, 156, 240));
    private static readonly Brush Mass2Brush = SpeedScale.FrozenBrush(Color.FromRgb(255, 159, 67));
    private static readonly Brush LegendTextBrush = SpeedScale.FrozenBrush(Color.FromRgb(169, 181, 199));
    private static readonly Brush LegendBrush = CreateLegendBrush();
    private static readonly Pen SelectionPen = CreatePen(Color.FromRgb(80, 170, 255), 3, PenLineCap.Flat);
    private static readonly Pen ArmPen = CreatePen(Color.FromRgb(210, 225, 242), 5, PenLineCap.Round);

    private FormattedText? _legendMinimum;
    private FormattedText? _legendMaximum;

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

    public int StateVersion
    {
        get => (int)GetValue(StateVersionProperty);
        set => SetValue(StateVersionProperty, value);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        _legendMinimum = null;
        _legendMaximum = null;
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var rect = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(BackgroundBrush, null, rect);

        if (IsSelected)
        {
            dc.DrawRectangle(null, SelectionPen, new Rect(1.5, 1.5, Math.Max(0, ActualWidth - 3), Math.Max(0, ActualHeight - 3)));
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

        dc.DrawRectangle(LegendBrush, null, new Rect(left, top, barWidth, barHeight));

        var minimum = _legendMinimum ??= CreateLegendText("0");
        var maximum = _legendMaximum ??= CreateLegendText($"{SpeedScale.MaximumMps:0}+ m/s");
        dc.DrawText(minimum, new Point(left, top - minimum.Height - 2));
        dc.DrawText(maximum, new Point(left + barWidth - maximum.Width, top - maximum.Height - 2));
    }

    private FormattedText CreateLegendText(string text)
        => new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11,
            LegendTextBrush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static Brush CreateLegendBrush()
    {
        var brush = new LinearGradientBrush(SpeedScale.ColorFor(0), SpeedScale.ColorFor(SpeedScale.MaximumMps), 0);
        brush.Freeze();
        return brush;
    }

    private static Pen CreatePen(Color color, double thickness, PenLineCap cap)
    {
        var pen = new Pen(SpeedScale.FrozenBrush(color), thickness) { StartLineCap = cap, EndLineCap = cap };
        pen.Freeze();
        return pen;
    }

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

        dc.DrawEllipse(PivotBrush, null, new Point(pivotX, pivotY), 5, 5);
        dc.DrawLine(ArmPen, new Point(pivotX, pivotY), new Point(x1, y1));

        Brush? speedBrush = ColorBySpeed
            ? SpeedScale.BrushFor(Math.Sqrt(
                kinematics.HorizontalSpeedMps * kinematics.HorizontalSpeedMps
                + kinematics.VerticalSpeedMps * kinematics.VerticalSpeedMps))
            : null;

        dc.DrawEllipse(speedBrush ?? Mass1Brush, null, new Point(x1, y1), mass1Radius, mass1Radius);

        if (Mode == PendulumMode.UpperArmOnly)
        {
            return;
        }

        double x2;
        double y2;

        x2 = x1 + l2Pixels * Math.Sin(state.Theta2Rad);
        y2 = y1 + l2Pixels * Math.Cos(state.Theta2Rad);

        dc.DrawLine(ArmPen, new Point(x1, y1), new Point(x2, y2));
        dc.DrawEllipse(speedBrush ?? Mass2Brush, null, new Point(x2, y2), mass2Radius, mass2Radius);
    }

    // Radius of a uniform solid ball grows with the cube root of its mass; limits keep it visible and inside the canvas.
    private static double MassRadius(double massKg, double maximumRadius)
        => Math.Clamp(OneKilogramRadius * Math.Cbrt(massKg), MinimumMassRadius, maximumRadius);
}
