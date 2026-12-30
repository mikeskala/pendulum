using System;
using System.Windows.Media;

namespace Pendulum.App;

/// <summary>Speed range shared by the gauges and speed coloring.</summary>
public static class SpeedScale
{
    public const double MaximumMps = 5;

    private static readonly SolidColorBrush[] Palette = CreatePalette(256);

    public static double Fraction(double speedMps)
        => double.IsNaN(speedMps) ? 0 : Math.Clamp(speedMps / MaximumMps, 0, 1);

    public static Color ColorFor(double speedMps)
    {
        double t = Fraction(speedMps);
        byte r = (byte)(47 + t * 208);
        byte g = (byte)(220 - t * 160);
        byte b = (byte)(220 - t * 190);
        return Color.FromRgb(r, g, b);
    }

    /// <summary>Returns the nearest shared frozen brush, so rendering does not allocate one per frame.</summary>
    public static Brush BrushFor(double speedMps)
        => Palette[(int)Math.Round(Fraction(speedMps) * (Palette.Length - 1))];

    public static SolidColorBrush FrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush[] CreatePalette(int size)
    {
        var palette = new SolidColorBrush[size];
        for (int index = 0; index < size; index++)
            palette[index] = FrozenBrush(ColorFor(MaximumMps * index / (size - 1)));
        return palette;
    }
}
