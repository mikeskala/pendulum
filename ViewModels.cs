using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Pendulum.App;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Stores the value and raises a notification if it changed. Returns whether it changed.</summary>
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Notify(name);
        return true;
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
    private double _heightMillimeters;
    private double _horizontalSpeed;
    private double _verticalSpeed;
    private int _stateVersion;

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
            if (!Set(ref _secondArmEnabled, value)) return;
            Notify(nameof(Mode));
            Refresh(); // The height depends on the mode, and a stopped simulation does not refresh.
        }
    }

    /// <summary>Changes on every refresh so the canvas knows to redraw.</summary>
    public int StateVersion { get => _stateVersion; private set => Set(ref _stateVersion, value); }

    public PendulumMode Mode => SecondArmEnabled ? PendulumMode.FullDual : PendulumMode.UpperArmOnly;

    public double Angle1Degrees { get => _angle1Degrees; private set => Set(ref _angle1Degrees, value); }
    public double HeightMillimeters { get => _heightMillimeters; private set => Set(ref _heightMillimeters, value); }
    public double HorizontalSpeed { get => _horizontalSpeed; private set => Set(ref _horizontalSpeed, value); }
    public double VerticalSpeed { get => _verticalSpeed; private set => Set(ref _verticalSpeed, value); }

    public void Refresh()
    {
        var kinematics = _model.GetKinematics(Mode);
        Angle1Degrees = kinematics.Angle1Degrees;
        HeightMillimeters = kinematics.HeightMeters * 1000.0;
        HorizontalSpeed = kinematics.UpperBobHorizontalSpeedMps;
        VerticalSpeed = kinematics.UpperBobVerticalSpeedMps;
        StateVersion = unchecked(_stateVersion + 1);
    }
}

public sealed class GaugeViewModel : ObservableObject
{
    private double _value;
    private bool _isOutOfRange;

    public double Value
    {
        get => _value;
        set
        {
            if (Set(ref _value, value)) IsOutOfRange = value > Maximum;
        }
    }

    public double Maximum => SpeedScale.MaximumMps;
    public bool IsOutOfRange { get => _isOutOfRange; private set => Set(ref _isOutOfRange, value); }
}

public sealed class MainViewModel : ObservableObject
{
    private readonly PendulumPanelViewModel[] _panels;
    private PendulumPanelViewModel _selectedPanel;
    private bool _gaugesVisible;
    private bool _colorBySpeed;
    private bool _panel2Visible;
    private double _frameFps;

    public MainViewModel()
    {
        var panel1 = new DualPendulumModel(Settings.CreateParameters(applyDelta: false));
        var panel2 = new DualPendulumModel(Settings.CreateParameters(applyDelta: true));

        Engine = new SimulationEngine(panel1, panel2) { SimulationSpeed = Settings.SimulationSpeed };
        _panels = new[]
        {
            new PendulumPanelViewModel(1, panel1),
            new PendulumPanelViewModel(2, panel2)
        };
        _selectedPanel = _panels[0];
        _selectedPanel.IsSelected = true;

        ToggleRunCommand = new RelayCommand(() =>
        {
            if (IsRunning) Stop();
            else Start();
        });
        ResetCommand = new RelayCommand(Reset);
        Settings.PropertyChanged += OnSettingChanged;
    }

    public SimulationSettings Settings { get; } = new();
    public SimulationEngine Engine { get; }
    public PendulumPanelViewModel[] Panels => _panels;

    public PendulumPanelViewModel SelectedPanel
    {
        get => _selectedPanel;
        private set
        {
            if (Set(ref _selectedPanel, value))
            {
                foreach (var panel in _panels)
                    panel.IsSelected = ReferenceEquals(panel, value);
                RefreshSelected();
            }
        }
    }

    public GaugeViewModel HorizontalGauge { get; } = new();
    public GaugeViewModel VerticalGauge { get; } = new();

    public RelayCommand ToggleRunCommand { get; }
    public RelayCommand ResetCommand { get; }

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

    public bool IsRunning => Engine.IsRunning;

    public double FrameFps
    {
        get => _frameFps;
        set => Set(ref _frameFps, value);
    }

    public void Start()
    {
        Engine.Start();
        Notify(nameof(IsRunning));
    }

    public void Stop()
    {
        Engine.Stop();
        Notify(nameof(IsRunning));
    }

    public void Reset()
    {
        Engine.Reset();
        Notify(nameof(IsRunning));
        RefreshPanels();
        FrameFps = 0;
    }

    public void Advance(double elapsedSeconds, bool refreshDisplay = true)
    {
        Engine.Advance(elapsedSeconds, _panels[0].Mode, _panels[1].Mode);
        if (refreshDisplay) RefreshPanels();
    }

    public void SelectPanel(int number)
    {
        var panel = Array.Find(_panels, p => p.Number == number);
        if (panel != null) SelectedPanel = panel;
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(SimulationSettings.SimulationSpeed):
                Engine.SimulationSpeed = Settings.SimulationSpeed;
                break;
            case nameof(SimulationSettings.DeltaUnit):
                break;
            default:
                ApplyParameters();
                break;
        }
    }

    private void ApplyParameters()
    {
        _panels[0].Model.ReplaceParameters(Settings.CreateParameters(applyDelta: false));
        _panels[1].Model.ReplaceParameters(Settings.CreateParameters(applyDelta: true));

        // Before the first run, edits move the preview to the new starting position.
        if (!Engine.IsRunning && Array.TrueForAll(_panels, p => p.Model.State.ElapsedSeconds == 0))
            Engine.Reset();
        RefreshPanels();
    }

    private void RefreshPanels()
    {
        foreach (var panel in _panels) panel.Refresh();
        RefreshSelected();
    }

    private void RefreshSelected()
    {
        HorizontalGauge.Value = Math.Abs(SelectedPanel.HorizontalSpeed);
        VerticalGauge.Value = Math.Abs(SelectedPanel.VerticalSpeed);
    }
}
