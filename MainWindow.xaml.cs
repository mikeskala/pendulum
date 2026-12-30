using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Pendulum.App;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private TimeSpan _lastFrameClock;
    private TimeSpan? _lastRenderingTime;
    private TimeSpan _fpsWindowStart;
    private int _fpsFrameCount;
    private NumericStepper? _messageField;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
        _fpsWindowStart = _clock.Elapsed;
        _lastFrameClock = _fpsWindowStart;
        CompositionTarget.Rendering += OnRendering;
        Closed += (_, _) => CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        // WPF can raise Rendering several times for one frame; repeats carry the same RenderingTime.
        if (e is RenderingEventArgs rendering)
        {
            if (rendering.RenderingTime == _lastRenderingTime) return;
            _lastRenderingTime = rendering.RenderingTime;
        }

        TimeSpan now = _clock.Elapsed;
        double elapsed = (now - _lastFrameClock).TotalSeconds;
        _lastFrameClock = now;

        // A stopped simulation needs no redraw, and a minimized window only needs the physics to continue.
        if (_viewModel.IsRunning)
            _viewModel.Advance(elapsed, refreshDisplay: WindowState != WindowState.Minimized);

        _fpsFrameCount++;
        double fpsElapsed = (now - _fpsWindowStart).TotalSeconds;
        if (fpsElapsed >= 0.5)
        {
            _viewModel.FrameFps = _fpsFrameCount / fpsElapsed;
            _fpsFrameCount = 0;
            _fpsWindowStart = now;
        }
    }

    // One line shows the latest message; accepting a value only clears that field's own message.
    private void OnFieldMessageChanged(object sender, RoutedEventArgs e)
    {
        var field = (NumericStepper)e.OriginalSource;
        if (field.Message == "")
        {
            if (field != _messageField) return;
            _messageField = null;
            FieldMessage.Text = "";
            return;
        }

        if (field != _messageField) _messageField?.ClearMessage();
        _messageField = field;
        FieldMessage.Text = $"{field.Label}: {field.Message}";
    }

    private void SelectPanel1(object sender, MouseButtonEventArgs e)
        => _viewModel.SelectPanel(1);

    private void SelectPanel2(object sender, MouseButtonEventArgs e)
        => _viewModel.SelectPanel(2);
}