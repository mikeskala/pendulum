using System;
using System.Windows;
using System.Windows.Media;

namespace Pendulum.App;

public sealed class VelocityGaugeControl : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(VelocityGaugeControl),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Brush TrackBrush = SpeedScale.FrozenBrush(Color.FromRgb(37, 50, 74));
    private static readonly Brush FillBrush = SpeedScale.FrozenBrush(Color.FromRgb(80, 167, 255));

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 0 || height <= 0) return;

        double distance = SpeedScale.Fraction(Value) * width;
        drawingContext.DrawRectangle(TrackBrush, null, new Rect(0, 0, width, height));
        if (double.IsFinite(distance) && distance != 0)
        {
            drawingContext.DrawRectangle(FillBrush, null,
            new Rect(0, 0, distance, height));
        }
    }
}