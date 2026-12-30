using System;
using System.Windows.Media;

namespace Pendulum.App;

/// <summary>Speed range shared by the gauges and speed coloring.</summary>
public static class SpeedScale
{
    public const double MaximumMps = 5;

    public static double Fraction(double speedMps) => Math.Clamp(speedMps / MaximumMps, 0, 1);

    public static Color ColorFor(double speedMps)
    {
        double t = Fraction(speedMps);
        byte r = (byte)(47 + t * 208);
        byte g = (byte)(220 - t * 160);
        byte b = (byte)(220 - t * 190);
        return Color.FromRgb(r, g, b);
    }
}
