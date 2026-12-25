using System;

namespace Pendulum.App;

public sealed class SimulationEngine
{
    private readonly DualPendulumModel _panel1;
    private readonly DualPendulumModel _panel2;

    public SimulationEngine(DualPendulumModel panel1, DualPendulumModel panel2)
    {
        _panel1 = panel1;
        _panel2 = panel2;
    }

    public bool IsRunning { get; private set; }
    public double SimulationSpeed { get; set; } = 1.0;
    public DualPendulumModel Panel1 => _panel1;
    public DualPendulumModel Panel2 => _panel2;

    // Accumulated time in seconds for the simulation, confirming fixed-step playback semantics
    public double AccumulatedSeconds { get; private set; }

    public void Start() => IsRunning = true;

    public void Stop() => IsRunning = false;

    public void Reset()
    {
        Stop();
        AccumulatedSeconds = 0;
        _panel1.Reset();
        _panel2.Reset();
    }

    public void Advance(double realElapsedSeconds, PendulumMode panel1Mode, PendulumMode panel2Mode)
    {
        if (!IsRunning) return;

        AccumulatedSeconds += Math.Min(Math.Max(realElapsedSeconds * SimulationSpeed, 0), 0.25);
        double fixedStep = 1.0 / 240.0; // Fixed physics sample interval set to 240 Hz

        int safetyLimit = 20;
        while (AccumulatedSeconds >= fixedStep && safetyLimit-- > 0)
        {
            _panel1.Step(fixedStep, panel1Mode);
            _panel2.Step(fixedStep, panel2Mode);
            AccumulatedSeconds -= fixedStep;
        }
    }
}
