using System;
using System.Runtime.CompilerServices;

namespace Pendulum.App;

public enum DeltaParameter
{
    Length1,
    Length2,
    Weight1,
    Weight2,
    Angle1
}

public readonly record struct NumericRange(double Minimum, double Maximum)
{
    public static readonly NumericRange Unlimited = new(double.MinValue, double.MaxValue);

    public double Clamp(double value) => Math.Clamp(value, Minimum, Maximum);
}

/// <summary>User-editable simulation inputs, their limits, and their conversion to model parameters.</summary>
public sealed class SimulationSettings : ObservableObject
{
    public static readonly NumericRange TimeScaleRange = new(0.1, 4);
    public static readonly NumericRange LengthRange = new(10, 2000);
    public static readonly NumericRange WeightRange = new(0.001, 100);
    public static readonly NumericRange AngleRange = new(-180, 180);
    public static readonly NumericRange FrictionRange = new(0, PendulumParameters.MaximumFriction);

    private double _simulationSpeed = 1.0;
    private double _length1Millimeters = 500;
    private double _length2Millimeters = 300;
    private double _weight1Kg = 1;
    private double _weight2Kg = 0.4;
    private double _startingAngleDegrees = 80;
    private double _delta;
    private DeltaParameter _deltaSelector = DeltaParameter.Angle1;
    private double _friction;

    public double SimulationSpeed { get => _simulationSpeed; set => SetFinite(ref _simulationSpeed, value, TimeScaleRange); }
    public double Length1Millimeters { get => _length1Millimeters; set => SetFinite(ref _length1Millimeters, value, LengthRange); }
    public double Length2Millimeters { get => _length2Millimeters; set => SetFinite(ref _length2Millimeters, value, LengthRange); }
    public double Weight1Kg { get => _weight1Kg; set => SetFinite(ref _weight1Kg, value, WeightRange); }
    public double Weight2Kg { get => _weight2Kg; set => SetFinite(ref _weight2Kg, value, WeightRange); }
    public double StartingAngleDegrees { get => _startingAngleDegrees; set => SetFinite(ref _startingAngleDegrees, value, AngleRange); }
    public double Delta { get => _delta; set => SetFinite(ref _delta, value, NumericRange.Unlimited); }
    public double Friction { get => _friction; set => SetFinite(ref _friction, value, FrictionRange); }

    public DeltaParameter DeltaSelector
    {
        get => _deltaSelector;
        set
        {
            if (Set(ref _deltaSelector, value)) Notify(nameof(DeltaUnit));
        }
    }

    public string DeltaUnit => _deltaSelector switch
    {
        DeltaParameter.Length1 or DeltaParameter.Length2 => "mm",
        DeltaParameter.Weight1 or DeltaParameter.Weight2 => "kg",
        _ => "°"
    };

    /// <summary>Creates model parameters in SI units. The delta applies only to the second panel.</summary>
    public PendulumParameters CreateParameters(bool applyDelta)
    {
        double length1 = _length1Millimeters;
        double length2 = _length2Millimeters;
        double mass1 = _weight1Kg;
        double mass2 = _weight2Kg;
        double angle1 = _startingAngleDegrees;

        if (applyDelta)
        {
            switch (_deltaSelector)
            {
                case DeltaParameter.Length1: length1 = Math.Max(LengthRange.Minimum, length1 + _delta); break;
                case DeltaParameter.Length2: length2 = Math.Max(LengthRange.Minimum, length2 + _delta); break;
                case DeltaParameter.Weight1: mass1 = Math.Max(WeightRange.Minimum, mass1 + _delta); break;
                case DeltaParameter.Weight2: mass2 = Math.Max(WeightRange.Minimum, mass2 + _delta); break;
                case DeltaParameter.Angle1: angle1 += _delta; break;
            }
        }

        return new PendulumParameters
        {
            Length1Meters = length1 / 1000.0,
            Length2Meters = length2 / 1000.0,
            Mass1Kg = mass1,
            Mass2Kg = mass2,
            Angle1Degrees = angle1,
            Angle2Degrees = _startingAngleDegrees,
            Friction = _friction
        };
    }

    // Clamps and stores a finite value; NaN and infinities are rejected so they cannot reach the simulation.
    private void SetFinite(ref double field, double value, NumericRange range, [CallerMemberName] string? name = null)
    {
        if (double.IsFinite(value)) Set(ref field, range.Clamp(value), name);
    }
}
