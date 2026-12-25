using System;

namespace Pendulum.App;

public enum PendulumMode
{
    FullDual,
    UpperArmOnly,
    LockedRigid
}

public sealed class PendulumParameters
{
    public double Length1Meters { get; init; }
    public double Length2Meters { get; init; }
    public double Mass1Kg { get; init; }
    public double Mass2Kg { get; init; }
    public double Angle1Degrees { get; init; }
    public double Angle2Degrees { get; init; }
    public double Friction { get; init; }
}

public struct PendulumState
{
    public double Theta1Rad;
    public double Theta2Rad;
    public double Omega1RadS;
    public double Omega2RadS;
    public double ElapsedSeconds;
}

public sealed record Kinematics(
    double Angle1Degrees,
    double Angle2Degrees,
    double HeightMeters,
    double HorizontalSpeedMps,
    double VerticalSpeedMps,
    double Theta1Rad,
    double Theta2Rad);

public sealed class DualPendulumModel
{
    private PendulumParameters _parameters;
    private PendulumState _state;

    public DualPendulumModel(PendulumParameters parameters)
    {
        _parameters = parameters;
        _state = new PendulumState
        {
            Theta1Rad = parameters.Angle1Degrees * Math.PI / 180.0,
            Theta2Rad = parameters.Angle2Degrees * Math.PI / 180.0
        };
    }

    public PendulumParameters Parameters => _parameters;
    public PendulumState State => _state;

    public void ReplaceParameters(PendulumParameters parameters)
    {
        _parameters = parameters;
        Reset();
    }

    public void Reset()
    {
        _state = new PendulumState
        {
            Theta1Rad = _parameters.Angle1Degrees * Math.PI / 180.0,
            Theta2Rad = _parameters.Angle2Degrees * Math.PI / 180.0
        };
    }

    public void Step(double dt, PendulumMode mode)
    {
        if (mode == PendulumMode.UpperArmOnly)
        {
            StepUpperArm(dt);
        }
        else if (mode == PendulumMode.LockedRigid)
        {
            StepLockedRigid(dt);
        }
        else
        {
            StepFullDual(dt);
        }

        _state.ElapsedSeconds += dt;
    }

    private void StepUpperArm(double dt)
    {
        const double g = 9.81;
        double momentArm = _parameters.Length1Meters;
        double mass = Math.Max(_parameters.Mass1Kg, 0.001);
        double inertia = mass * momentArm * momentArm;
        double torque = -mass * g * momentArm * Math.Sin(_state.Theta1Rad);
        double dampingTorque = -_parameters.Friction * _state.Omega1RadS;

        double omega = _state.Omega1RadS + (torque + dampingTorque) / inertia * dt;
        double theta = _state.Theta1Rad + omega * dt;

        _state.Omega1RadS = omega;
        _state.Theta1Rad = theta;
        _state.Omega2RadS = 0;
        _state.Theta2Rad = theta;
    }

    private void StepLockedRigid(double dt)
    {
        const double g = 9.81;
        double l1 = _parameters.Length1Meters;
        double l2 = _parameters.Length2Meters;
        double m1 = _parameters.Mass1Kg;
        double m2 = _parameters.Mass2Kg;
        double rigidLength = l1 + l2;
        double inertia = m1 * l1 * l1 + m2 * rigidLength * rigidLength;
        double torque = -(m1 * g * l1 + m2 * g * rigidLength) * Math.Sin(_state.Theta1Rad);
        double dampingTorque = -_parameters.Friction * _state.Omega1RadS;

        double omega = _state.Omega1RadS + (torque + dampingTorque) / Math.Max(inertia, 0.0001) * dt;
        double theta = _state.Theta1Rad + omega * dt;

        _state.Omega1RadS = omega;
        _state.Theta1Rad = theta;
        _state.Omega2RadS = omega;
        _state.Theta2Rad = theta;
    }

    private void StepFullDual(double dt)
    {
        _state = Rk4(_state, dt);

        double velocityDamping = Math.Exp(-Math.Max(_parameters.Friction, 0) * dt);
        _state.Omega1RadS *= velocityDamping;
        _state.Omega2RadS *= velocityDamping;
    }

    private PendulumState Rk4(PendulumState initial, double dt)
    {
        var k1 = Derivatives(initial);
        var s2 = Add(initial, k1, dt * 0.5);
        var k2 = Derivatives(s2);
        var s3 = Add(initial, k2, dt * 0.5);
        var k3 = Derivatives(s3);
        var s4 = Add(initial, k3, dt);
        var k4 = Derivatives(s4);

        initial.Theta1Rad += dt / 6.0 * (k1.D1 + 2 * k2.D1 + 2 * k3.D1 + k4.D1);
        initial.Theta2Rad += dt / 6.0 * (k1.D2 + 2 * k2.D2 + 2 * k3.D2 + k4.D2);
        initial.Omega1RadS += dt / 6.0 * (k1.W1 + 2 * k2.W1 + 2 * k3.W1 + k4.W1);
        initial.Omega2RadS += dt / 6.0 * (k1.W2 + 2 * k2.W2 + 2 * k3.W2 + k4.W2);
        return initial;
    }

    private PendulumDerivative Derivatives(PendulumState s)
    {
        const double g = 9.81;
        double l1 = _parameters.Length1Meters;
        double l2 = _parameters.Length2Meters;
        double m1 = _parameters.Mass1Kg;
        double m2 = _parameters.Mass2Kg;
        double d = s.Theta1Rad - s.Theta2Rad;
        double sinD = Math.Sin(d);
        double cosD = Math.Cos(d);

        double denominator1 = (m1 + m2) * l1 - m2 * l1 * cosD * cosD;
        double denominator2 = (m1 + m2) * l2 - m2 * l2 * cosD * cosD;

        double alpha1 = (
            -m2 * l1 * s.Omega1RadS * s.Omega1RadS * sinD * cosD
            + m2 * g * Math.Sin(s.Theta2Rad) * cosD
            - m2 * l2 * s.Omega2RadS * s.Omega2RadS * sinD
            - (m1 + m2) * g * Math.Sin(s.Theta1Rad)
        ) / denominator1;

        double alpha2 = (
            m2 * l2 * s.Omega2RadS * s.Omega2RadS * sinD * cosD
            + (m1 + m2) * (
                g * Math.Sin(s.Theta1Rad) * cosD
                + l1 * s.Omega1RadS * s.Omega1RadS * sinD
                - g * Math.Sin(s.Theta2Rad))
        ) / denominator2;

        return new PendulumDerivative(s.Omega1RadS, s.Omega2RadS, alpha1, alpha2);
    }

    private static PendulumState Add(PendulumState s, PendulumDerivative d, double scale)
    {
        s.Theta1Rad += d.D1 * scale;
        s.Theta2Rad += d.D2 * scale;
        s.Omega1RadS += d.W1 * scale;
        s.Omega2RadS += d.W2 * scale;
        return s;
    }

    public Kinematics GetKinematics(PendulumMode mode)
    {
        double l1 = _parameters.Length1Meters;
        double l2 = _parameters.Length2Meters;
        double theta1 = _state.Theta1Rad;
        double theta2 = mode == PendulumMode.UpperArmOnly ? theta1 : _state.Theta2Rad;

        double x1 = l1 * Math.Sin(theta1);
        double y1 = l1 * Math.Cos(theta1);
        double x2 = x1 + l2 * Math.Sin(theta2);
        double y2 = y1 + l2 * Math.Cos(theta2);

        double xCom;
        double yCom;
        double vxCom;
        double vyCom;

        if (mode == PendulumMode.UpperArmOnly)
        {
            xCom = x1;
            yCom = y1;
            vxCom = l1 * Math.Cos(theta1) * _state.Omega1RadS;
            vyCom = -l1 * Math.Sin(theta1) * _state.Omega1RadS;
        }
        else
        {
            double m1 = _parameters.Mass1Kg;
            double m2 = _parameters.Mass2Kg;
            double total = m1 + m2;

            xCom = (m1 * x1 + m2 * x2) / total;
            yCom = (m1 * y1 + m2 * y2) / total;

            double vx1 = l1 * Math.Cos(theta1) * _state.Omega1RadS;
            double vy1 = -l1 * Math.Sin(theta1) * _state.Omega1RadS;
            double vx2 = vx1 + l2 * Math.Cos(theta2) * _state.Omega2RadS;
            double vy2 = vy1 - l2 * Math.Sin(theta2) * _state.Omega2RadS;

            vxCom = (m1 * vx1 + m2 * vx2) / total;
            vyCom = (m1 * vy1 + m2 * vy2) / total;
        }

        return new Kinematics(
            theta1 * 180.0 / Math.PI,
            theta2 * 180.0 / Math.PI,
            -yCom,
            vxCom,
            -vyCom,
            theta1,
            theta2);
    }

    private readonly record struct PendulumDerivative(
        double D1,
        double D2,
        double W1,
        double W2);
}
