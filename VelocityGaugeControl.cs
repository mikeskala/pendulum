using System;
using System.Windows;
using System.Windows.Media;

namespace Pendulum.App;

public sealed class VelocityGaugeControl : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(VelocityGaugeControl),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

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

        double center = width / 2;
        double distance = Math.Clamp(Value / 5.0, -1.0, 1.0) * center;
        drawingContext.DrawRectangle(new SolidColorBrush(Color.FromRgb(37, 50, 74)), null, new Rect(0, 0, width, height));
        if (double.IsFinite(distance) && distance != 0)
        {
            drawingContext.DrawRectangle(new SolidColorBrush(Color.FromRgb(80, 167, 255)), null,
                new Rect(Math.Min(center, center + distance), 0, Math.Abs(distance), height));
        }
        drawingContext.DrawRectangle(Brushes.White, null, new Rect(Math.Max(0, center - 0.5), 0, 1, height));
    }
}