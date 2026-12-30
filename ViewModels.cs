using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Pendulum.App;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (!Equals(field, value))
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    protected void Notify([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class PendulumPanelViewModel : ObservableObject
{
    private readonly DualPendulumModel _model;
    private bool _isSelected;
    private bool _secondArmEnabled;
    private double _angle1Degrees;
    private double _angle2Degrees;
    private double _heightMillimeters;
    private double _horizontalSpeed;
    private double _verticalSpeed;

    public PendulumPanelViewModel(int number, DualPendulumModel model)
    {
        Number = number;
        _model = model;
        Refresh();
    }

    public int Number { get; }
    public DualPendulumModel Model => _model;

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }

    public bool SecondArmEnabled
    {
        get => _secondArmEnabled;
        set
        {
            if (SetAndReturn(ref _secondArmEnabled, value))
            {
                Notify(nameof(Mode));
            }
        }
    }

    public PendulumMode Mode => SecondArmEnabled ? PendulumMode.FullDual : PendulumMode.UpperArmOnly;

    public double Angle1Degrees { get => _angle1Degrees; private set => Set(ref _angle1Degrees, value); }
    public double Angle2Degrees { get => _angle2Degrees; private set => Set(ref _angle2Degrees, value); }
    public double HeightMillimeters { get => _heightMillimeters; private set => Set(ref _heightMillimeters, value); }
    public double HorizontalSpeed { get => _horizontalSpeed; private set => Set(ref _horizontalSpeed, value); }
    public double VerticalSpeed { get => _verticalSpeed; private set => Set(ref _verticalSpeed, value); }

    public void Refresh()
    {
        var kinematics = _model.GetKinematics(Mode);
        Angle1Degrees = kinematics.Angle1Degrees;
        Angle2Degrees = kinematics.Angle2Degrees;
        HeightMillimeters = kinematics.HeightMeters * 1000.0;
        var state = _model.State;
        var length = _model.Parameters.Length1Meters;
        HorizontalSpeed = length * Math.Cos(state.Theta1Rad) * state.Omega1RadS;
        VerticalSpeed = length * Math.Sin(state.Theta1Rad) * state.Omega1RadS;
    }

    private bool SetAndReturn<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        Notify(name);
        return true;
    }
}

public sealed class GaugeViewModel : ObservableObject
{
    private double _value;

    public double Value
    {
        get => _value;
        set
        {
            Set(ref _value, value);
            Notify(nameof(Percentage));
            Notify(nameof(IsOutOfRange));
        }
    }

    public double Minimum { get; init; } = 0;
    public double Maximum { get; init; } = 5;
    public double Percentage => Math.Clamp((_value - Minimum) / (Maximum - Minimum) * 100.0, 0, 100);
    public bool IsOutOfRange => _value < Minimum || _value > Maximum;
}

public sealed class MainViewModel : ObservableObject
{
    private double _simulationSpeed = 1.0;
    private double _length1Millimeters = 500;
    private double _length2Millimeters = 300;
    private double _weight1Kg = 1;
    private double _weight2Kg = 0.4;
    private double _startingAngleDegrees = 80;
    private double _delta;
    private string _deltaSelector = "Angle 1";
    private double _friction;
    private bool _gaugesVisible;
    private bool _colorBySpeed;
    private bool _panel2Visible;
    private bool _isRunning;
    private double _frameFps;
    private double _selectedHeight;

    private readonly PendulumPanelViewModel[] _panels;
    private PendulumPanelViewModel _selectedPanel;

    public MainViewModel()
    {
        var panel1Parameters = CreateParameters(1);
        var panel2Parameters = CreateParameters(2);
        var panel1 = new DualPendulumModel(panel1Parameters);
        var panel2 = new DualPendulumModel(panel2Parameters);

        Engine = new SimulationEngine(panel1, panel2);
        _panels = new[]
        {
            new PendulumPanelViewModel(1, panel1),
            new PendulumPanelViewModel(2, panel2)
        };
        _selectedPanel = _panels[0];
        _selectedPanel.IsSelected = true;

        HorizontalGauge = new GaugeViewModel { Minimum = 0, Maximum = 5 };
        VerticalGauge = new GaugeViewModel { Minimum = 0, Maximum = 5 };

        StartCommand = new RelayCommand(_ => { Engine.Start(); IsRunning = true; });
        StopCommand = new RelayCommand(_ => { Engine.Stop(); IsRunning = false; });
        ToggleRunCommand = new RelayCommand(_ =>
        {
            if (IsRunning) StopCommand.Execute(null);
            else StartCommand.Execute(null);
        });
        ResetCommand = new RelayCommand(_ => Reset());
        SelectPanelCommand = new RelayCommand(parameter => SelectPanel(Convert.ToInt32(parameter)));
        StepCommand = new RelayCommand(StepNumeric); 
    }

    public SimulationEngine Engine { get; }
    public PendulumPanelViewModel[] Panels => _panels;

    public PendulumPanelViewModel SelectedPanel
    {
        get => _selectedPanel;
        private set
        {
            if (SetAndReturn(ref _selectedPanel, value))
            {
                foreach (var panel in _panels)
                    panel.IsSelected = ReferenceEquals(panel, value);
                RefreshSelected();
            }
        }
    }

    public GaugeViewModel HorizontalGauge { get; }
    public GaugeViewModel VerticalGauge { get; }

    public RelayCommand StartCommand { get; }
    public RelayCommand StopCommand { get; }
    public RelayCommand ToggleRunCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand SelectPanelCommand { get; }
    public RelayCommand StepCommand { get; }

    public double SimulationSpeed
    {
        get => _simulationSpeed;
        set
        {
            if (SetFinite(ref _simulationSpeed, value, 0.1, 4.0))
                Engine.SimulationSpeed = _simulationSpeed;
        }
    }

    public double Length1Millimeters
    {
        get => _length1Millimeters;
        set { if (SetFinite(ref _length1Millimeters, value, 10, 2000)) RebuildParameters(); }
    }

    public double Length2Millimeters
    {
        get => _length2Millimeters;
        set { if (SetFinite(ref _length2Millimeters, value, 10, 2000)) RebuildParameters(); }
    }

    public double Weight1Kg
    {
        get => _weight1Kg;
        set { if (SetFinite(ref _weight1Kg, value, 0.001, 100)) RebuildParameters(); }
    }

    public double Weight2Kg
    {
        get => _weight2Kg;
        set { if (SetFinite(ref _weight2Kg, value, 0.001, 100)) RebuildParameters(); }
    }

    public double StartingAngleDegrees
    {
        get => _startingAngleDegrees;
        set { if (SetFinite(ref _startingAngleDegrees, value, -180, 180)) RebuildParameters(); }
    }

    public double Delta
    {
        get => _delta;
        set { if (SetFinite(ref _delta, value, double.MinValue, double.MaxValue)) RebuildParameters(); }
    }

    public string DeltaSelector
    {
        get => _deltaSelector;
        set
        {
            if (SetAndReturn(ref _deltaSelector, value))
            {
                Notify(nameof(DeltaUnit));
                RebuildParameters();
            }
        }
    }

    public string DeltaUnit => _deltaSelector switch
    {
        "Length 1" or "Length 2" => "mm",
        "Weight 1" or "Weight 2" => "kg",
        "Angle 1" => "°",
        _ => ""
    };

    public double Friction
    {
        get => _friction;
        set { if (SetFinite(ref _friction, value, 0, PendulumParameters.MaximumFriction)) RebuildParameters(); }
    }

    public bool GaugesVisible { get => _gaugesVisible; set => Set(ref _gaugesVisible, value); }
    public bool ColorBySpeed { get => _colorBySpeed; set => Set(ref _colorBySpeed, value); }
    public bool Panel2Visible
    {
        get => _panel2Visible;
        set
        {
            Set(ref _panel2Visible, value);
            if (!value) SelectPanel(1); // Telemetry must not follow a hidden panel.
        }
    }
    public bool IsRunning { get => _isRunning; private set => Set(ref _isRunning, value); }

    public double FrameFps
    {
        get => _frameFps;
        set => Set(ref _frameFps, value);
    }

    public double SelectedHeightMillimeters
    {
        get => _selectedHeight;
        private set => Set(ref _selectedHeight, value);
    }

    public void Advance(double elapsedSeconds)
    {
        Engine.Advance(elapsedSeconds, _panels[0].Mode, _panels[1].Mode);
        foreach (var panel in _panels) panel.Refresh();
        RefreshSelected();
    }

    public void SelectPanel(int number)
    {
        var panel = Array.Find(_panels, p => p.Number == number);
        if (panel != null) SelectedPanel = panel;
    }

    public void Reset()
    {
        Engine.Reset();
        IsRunning = false;
        RebuildParameters(resetStates: true);
        foreach (var panel in _panels) panel.Refresh();
        RefreshSelected();
        FrameFps = 0;
    }

    private void RefreshSelected()
    {
        SelectedHeightMillimeters = SelectedPanel.HeightMillimeters;
        HorizontalGauge.Value = Math.Abs(SelectedPanel.HorizontalSpeed);
        VerticalGauge.Value = Math.Abs(SelectedPanel.VerticalSpeed);
    }

    private PendulumParameters CreateParameters(int panelNumber)
    {
        double l1 = _length1Millimeters / 1000.0;
        double l2 = _length2Millimeters / 1000.0;
        double m1 = _weight1Kg;
        double m2 = _weight2Kg;
        double a1 = _startingAngleDegrees;
        double a2 = _startingAngleDegrees;

        if (panelNumber == 2)
        {
            switch (_deltaSelector)
            {
                case "Length 1": l1 = Math.Max(0.01, l1 + _delta / 1000.0); break;
                case "Length 2": l2 = Math.Max(0.01, l2 + _delta / 1000.0); break;
                case "Weight 1": m1 = Math.Max(0.001, m1 + _delta); break;
                case "Weight 2": m2 = Math.Max(0.001, m2 + _delta); break;
                case "Angle 1": a1 += _delta; break;
            }
        }

        return new PendulumParameters
        {
            Length1Meters = l1,
            Length2Meters = l2,
            Mass1Kg = m1,
            Mass2Kg = m2,
            Angle1Degrees = a1,
            Angle2Degrees = a2,
            Friction = _friction
        };
    }

    private void RebuildParameters(bool resetStates = false)
    {
        ReplaceModel(_panels[0].Model, CreateParameters(1));
        ReplaceModel(_panels[1].Model, CreateParameters(2));
        if (resetStates || (!Engine.IsRunning && _panels[0].Model.State.ElapsedSeconds == 0 && _panels[1].Model.State.ElapsedSeconds == 0))
            Engine.Reset();
        foreach (var panel in _panels) panel.Refresh();
        RefreshSelected();
    }

    private static void ReplaceModel(DualPendulumModel target, PendulumParameters parameters)
    {
        target.ReplaceParameters(parameters);
    }

    // Clamps and stores a finite value; NaN and infinities are rejected so they cannot reach the simulation.
    private bool SetFinite(ref double field, double value, double minimum, double maximum, [CallerMemberName] string? name = null)
    {
        if (!double.IsFinite(value)) return false;
        Set(ref field, Math.Clamp(value, minimum, maximum), name);
        return true;
    }

    private void StepNumeric(object? parameter)
    {
        if (parameter is not string text) return;
        var parts = text.Split(':');
        if (parts.Length != 2 || !double.TryParse(parts[1], out double amount)) return;

        switch (parts[0])
        {
            case "Length1": Length1Millimeters += amount; break;
            case "Length2": Length2Millimeters += amount; break;
            case "Weight1": Weight1Kg += amount; break;
            case "Weight2": Weight2Kg += amount; break;
            case "StartingAngle": StartingAngleDegrees += amount; break;
            case "Delta": Delta += amount; break;
            case "Friction": Friction += amount; break;
            case "SimulationSpeed": SimulationSpeed += amount; break;
            case "TimeScale": SimulationSpeed += amount; break;
        }
    }

    private bool SetAndReturn<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        Notify(name);
        return true;
    }
}
