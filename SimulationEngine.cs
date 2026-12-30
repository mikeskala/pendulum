using System;

namespace Pendulum.App;

public sealed class SimulationEngine
{
    private const double FixedStep = 1.0 / 240.0;
    private const double MaximumFrameSeconds = 0.25;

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

    // Simulated time not yet integrated; always less than one fixed step after Advance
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

        // Time beyond the cap is dropped, which bounds the steps per frame and leaves no backlog after a stall.
        AccumulatedSeconds += Math.Clamp(realElapsedSeconds * SimulationSpeed, 0, MaximumFrameSeconds);

        while (AccumulatedSeconds >= FixedStep)
        {
            _panel1.Step(FixedStep, panel1Mode);
            _panel2.Step(FixedStep, panel2Mode);
            AccumulatedSeconds -= FixedStep;
        }
    }
}
