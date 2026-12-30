using System;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Pendulum.App;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private TimeSpan _lastRenderingTime;
    private TimeSpan _fpsWindowStart;
    private int _fpsFrameCount;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
        _fpsWindowStart = _clock.Elapsed;
        _lastRenderingTime = _fpsWindowStart;
        CompositionTarget.Rendering += OnRendering;
        Closed += (_, _) => CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        TimeSpan now = _clock.Elapsed;
        double elapsed = (now - _lastRenderingTime).TotalSeconds;
        _lastRenderingTime = now;

        _viewModel.Advance(elapsed);
        Panel1Canvas.InvalidateVisual();
        Panel2Canvas.InvalidateVisual();

        _fpsFrameCount++;
        double fpsElapsed = (now - _fpsWindowStart).TotalSeconds;
        if (fpsElapsed >= 0.5)
        {
            _viewModel.FrameFps = _fpsFrameCount / fpsElapsed;
            _fpsFrameCount = 0;
            _fpsWindowStart = now;
        }
    }

    private void CommitFieldOnEnter(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.OriginalSource is not TextBox field) return;

        field.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        field.SelectAll();
        e.Handled = true;
    }

    private void SelectPanel1(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => _viewModel.SelectPanel(1);

    private void SelectPanel2(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => _viewModel.SelectPanel(2);
}