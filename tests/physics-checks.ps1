$ErrorActionPreference = 'Stop'
$modelPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'Models.cs'
$checks = @'

public static class PhysicsChecks
{
    private static void AssertNear(string name, double actual, double expected, double tolerance)
    {
        if (!System.Double.IsFinite(actual) || System.Math.Abs(actual - expected) > tolerance)
            throw new System.Exception($"{name}: expected {expected}, got {actual}");
    }

    private static double Energy(Pendulum.App.PendulumState state, Pendulum.App.PendulumParameters p)
    {
        double delta = state.Theta1Rad - state.Theta2Rad;
        return 0.5 * (p.Mass1Kg + p.Mass2Kg) * p.Length1Meters * p.Length1Meters * state.Omega1RadS * state.Omega1RadS
            + 0.5 * p.Mass2Kg * p.Length2Meters * p.Length2Meters * state.Omega2RadS * state.Omega2RadS
            + p.Mass2Kg * p.Length1Meters * p.Length2Meters * state.Omega1RadS * state.Omega2RadS * System.Math.Cos(delta)
            - 9.81 * ((p.Mass1Kg + p.Mass2Kg) * p.Length1Meters * System.Math.Cos(state.Theta1Rad)
                + p.Mass2Kg * p.Length2Meters * System.Math.Cos(state.Theta2Rad));
    }

    public static void Run()
    {
        var parameters = new Pendulum.App.PendulumParameters
        {
            Length1Meters = 0.7, Length2Meters = 0.4, Mass1Kg = 1.3, Mass2Kg = 0.8,
            Angle1Degrees = 60, Angle2Degrees = -25, Friction = 0
        };
        var model = new Pendulum.App.DualPendulumModel(parameters);
        var stateField = typeof(Pendulum.App.DualPendulumModel).GetField("_state", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var state = model.State;
        state.Omega1RadS = 1.2;
        state.Omega2RadS = -0.7;
        stateField.SetValue(model, state);

        double d = state.Theta1Rad - state.Theta2Rad;
        double sin = System.Math.Sin(d);
        double cos = System.Math.Cos(d);
        double totalMass = parameters.Mass1Kg + parameters.Mass2Kg;
        double upperForce = -totalMass * 9.81 * System.Math.Sin(state.Theta1Rad)
            - parameters.Mass2Kg * parameters.Length2Meters * state.Omega2RadS * state.Omega2RadS * sin;
        double lowerForce = -9.81 * System.Math.Sin(state.Theta2Rad)
            + parameters.Length1Meters * state.Omega1RadS * state.Omega1RadS * sin;
        double initialEnergy = Energy(state, parameters);
        var before = model.GetKinematics(Pendulum.App.PendulumMode.FullDual);
        const double tinyStep = 1e-6;
        model.Step(tinyStep, Pendulum.App.PendulumMode.FullDual);
        var after = model.State;
        double alpha1 = (after.Omega1RadS - state.Omega1RadS) / tinyStep;
        double alpha2 = (after.Omega2RadS - state.Omega2RadS) / tinyStep;
        AssertNear("upper equation", totalMass * parameters.Length1Meters * alpha1
            + parameters.Mass2Kg * parameters.Length2Meters * cos * alpha2, upperForce, 1e-4);
        AssertNear("lower equation", parameters.Length1Meters * cos * alpha1
            + parameters.Length2Meters * alpha2, lowerForce, 1e-4);
        var next = model.GetKinematics(Pendulum.App.PendulumMode.FullDual);
        AssertNear("vertical velocity", (next.HeightMeters - before.HeightMeters) / tinyStep, before.VerticalSpeedMps, 1e-5);

        for (int step = 0; step < 2400; step++)
            model.Step(1.0 / 240.0, Pendulum.App.PendulumMode.FullDual);
        AssertNear("energy conservation", Energy(model.State, parameters), initialEnergy, 1e-5);

        var single = new Pendulum.App.DualPendulumModel(parameters);
        var singleState = single.State;
        singleState.Omega1RadS = 1.2;
        stateField.SetValue(single, singleState);
        var singleBefore = single.GetKinematics(Pendulum.App.PendulumMode.UpperArmOnly);
        AssertNear("single-arm upward velocity", singleBefore.VerticalSpeedMps,
            parameters.Length1Meters * System.Math.Sin(singleState.Theta1Rad) * singleState.Omega1RadS, 1e-12);
        single.Step(tinyStep, Pendulum.App.PendulumMode.UpperArmOnly);
        var singleAfter = single.GetKinematics(Pendulum.App.PendulumMode.UpperArmOnly);
        AssertNear("single-arm height derivative", (singleAfter.HeightMeters - singleBefore.HeightMeters) / tinyStep,
            singleBefore.VerticalSpeedMps, 1e-5);

        var hanging = new Pendulum.App.DualPendulumModel(new Pendulum.App.PendulumParameters
        {
            Length1Meters = 0.5, Length2Meters = 0.5, Mass1Kg = 1, Mass2Kg = 1
        });
        AssertNear("hanging system height", hanging.GetKinematics(Pendulum.App.PendulumMode.FullDual).HeightMeters, -0.75, 1e-12);
        AssertNear("hanging single-arm height", hanging.GetKinematics(Pendulum.App.PendulumMode.UpperArmOnly).HeightMeters, -0.5, 1e-12);
        System.Console.WriteLine("Physics checks passed.");
    }
}
'@
$checkNamespace = 'PendulumChecks_' + [guid]::NewGuid().ToString('N')
$model = (Get-Content -Raw -LiteralPath $modelPath).Replace('namespace Pendulum.App;', "namespace $checkNamespace;")
$checks = $checks.Replace('Pendulum.App.', "$checkNamespace.")
$types = Add-Type -TypeDefinition ($model + $checks) -PassThru
($types | Where-Object Name -eq 'PhysicsChecks')::Run()