param(
    [string]$BuildDirectory = (Join-Path (Split-Path $PSScriptRoot -Parent) 'bin/Debug/net8.0-windows')
)

$ErrorActionPreference = 'Stop'
if ([System.Threading.Thread]::CurrentThread.ApartmentState -ne 'STA') {
    throw 'Run this check in an STA PowerShell session.'
}

Add-Type -AssemblyName PresentationFramework
Add-Type -Path (Join-Path $BuildDirectory 'Pendulum.App.dll')
$application = [Pendulum.App.App]::new()
$application.InitializeComponent()
$window = [Pendulum.App.MainWindow]::new()

function Assert-Equal($Name, $Actual, $Expected) {
    if ($Actual -ne $Expected) {
        throw "${Name}: expected '$Expected', got '$Actual'"
    }
}

function Assert-Near($Name, $Actual, $Expected) {
    if ([Math]::Abs($Actual - $Expected) -gt 1e-9) {
        throw "${Name}: expected '$Expected', got '$Actual'"
    }
}

function Get-MassRadii($Canvas) {
    $visual = [System.Windows.Media.DrawingVisual]::new()
    $context = $visual.RenderOpen()
    $render = [Pendulum.App.PendulumCanvasControl].GetMethod('OnRender', [System.Reflection.BindingFlags]'Instance,NonPublic')
    [void]$render.Invoke($Canvas, @($context))
    $context.Close()
    $ellipses = @($visual.Drawing.Children | Where-Object {
        $_ -is [System.Windows.Media.GeometryDrawing] -and $_.Geometry -is [System.Windows.Media.EllipseGeometry]
    })
    Assert-Equal 'rendered pivot and masses' $ellipses.Count 3
    return @($ellipses[1].Geometry.RadiusX, $ellipses[2].Geometry.RadiusX)
}

function Get-VisualChildren($Parent) {
    for ($index = 0; $index -lt [System.Windows.Media.VisualTreeHelper]::GetChildrenCount($Parent); $index++) {
        $child = [System.Windows.Media.VisualTreeHelper]::GetChild($Parent, $index)
        $child
        Get-VisualChildren $child
    }
}

try {
    $window.Show()
    $window.Width = $window.MinWidth
    $window.Height = $window.MinHeight
    $window.UpdateLayout()
    $selector = $window.FindName('DeltaSelectorControl')
    $viewModel = $window.DataContext
    Assert-Equal 'default selection' $selector.SelectedValue 'Angle 1'
    Assert-Equal 'default starting angle' $viewModel.StartingAngleDegrees 80
    Assert-Equal 'default lower length' $viewModel.Length2Millimeters 300
    Assert-Equal 'default lower weight' $viewModel.Weight2Kg 0.4
    Assert-Equal 'default delta' $viewModel.Delta 0
    Assert-Equal 'selector option count' $selector.Items.Count 5
    Assert-Equal 'selector labels' (($selector.Items | ForEach-Object Content) -join ',') 'Length Pen1,Length Pen2,Weight Pen1,Weight Pen2,Angle Pen1'
    Assert-Equal 'start button bold' $window.FindName('StartButtonControl').FontWeight ([System.Windows.FontWeights]::Bold)
    $runButton = $window.FindName('StartButtonControl')
    Assert-Equal 'initial button label' $runButton.Content '▶ Start'
    $runButton.Command.Execute($runButton.CommandParameter)
    Assert-Equal 'engine starts' $viewModel.Engine.IsRunning $true
    Assert-Equal 'running label' $runButton.Content '■ Stop'
    $viewModel.Advance(0.05)
    $runButton.Command.Execute($runButton.CommandParameter)
    Assert-Equal 'engine stops' $viewModel.Engine.IsRunning $false
    Assert-Equal 'stopped label' $runButton.Content '▶ Start'
    $elapsed = $viewModel.Panels[0].Model.State.ElapsedSeconds
    if ($elapsed -le 0) { throw 'Simulation did not advance while running' }
    $viewModel.Advance(0.05)
    Assert-Near 'stop preserves simulation state' $viewModel.Panels[0].Model.State.ElapsedSeconds $elapsed
    $runButton.Command.Execute($runButton.CommandParameter)
    $viewModel.Advance(0.05)
    if ($viewModel.Panels[0].Model.State.ElapsedSeconds -le $elapsed) { throw 'Simulation did not resume' }
    $viewModel.ResetCommand.Execute($null)
    Assert-Equal 'reset stops engine' $viewModel.Engine.IsRunning $false
    Assert-Equal 'reset clears running state' $viewModel.IsRunning $false
    Assert-Equal 'reset restores start label' $runButton.Content '▶ Start'
    if ($null -eq $window.Icon -or $window.Icon.Width -le 0) { throw 'Application window icon is missing' }
    if ($selector.ActualWidth -gt 140 -or $selector.ActualWidth -lt 100) { throw 'Delta selector width is incorrect' }

    $fields = @{}
    foreach ($child in (Get-VisualChildren $window)) {
        if ($child -is [System.Windows.Controls.TextBox]) {
            $binding = $child.GetBindingExpression([System.Windows.Controls.TextBox]::TextProperty)
            if ($null -ne $binding) { $fields[$binding.ParentBinding.Path.Path] = $child }
        }
    }
    foreach ($pair in @(@('Length1Millimeters', 'Length2Millimeters'), @('Weight1Kg', 'Weight2Kg'))) {
        $firstPosition = $fields[$pair[0]].TranslatePoint([System.Windows.Point]::new(0, 0), $window)
        $secondPosition = $fields[$pair[1]].TranslatePoint([System.Windows.Point]::new(0, 0), $window)
        Assert-Near "aligned $($pair[0]) and $($pair[1])" $firstPosition.X $secondPosition.X
        if ($firstPosition.Y -ge $secondPosition.Y) { throw "$($pair[0]) must appear above $($pair[1])" }
    }
    foreach ($column in @(@('Length1Millimeters', 'Length2Millimeters', 'StartingAngleDegrees', 'Delta', 'Friction'), @('Weight1Kg', 'Weight2Kg', 'SimulationSpeed'))) {
        $expectedX = $fields[$column[0]].TranslatePoint([System.Windows.Point]::new(0, 0), $window).X
        foreach ($name in $column) {
            $field = $fields[$name]
            Assert-Near "aligned $name" ($field.TranslatePoint([System.Windows.Point]::new(0, 0), $window).X) $expectedX
            if ($field.ActualWidth -lt 70 -or $field.ActualHeight -lt 20) { throw "$name is too small at minimum window size" }
            $stepper = @($field.Parent.Children | Where-Object { $_ -is [System.Windows.Controls.StackPanel] -and [System.Windows.Controls.Grid]::GetColumn($_) -eq 2 })[0]
            $icon = $stepper.Children[0]
            $iconSlot = [System.Windows.Controls.Primitives.LayoutInformation]::GetLayoutSlot($icon)
            if ($iconSlot.Width -lt 32) { throw "$name icon slot is too small" }
            if ($null -ne $icon.ToolTip) { throw "$name icon must not have a tooltip" }
            if ($name -like 'Weight*') {
                if ($icon -isnot [System.Windows.Controls.Image] -or $null -eq $icon.Source) { throw "$name weight icon is missing" }
                if ($icon.ActualHeight -lt 15 -or $icon.ActualHeight -gt 16) { throw "$name weight icon size is incorrect" }
            } elseif ($icon -isnot [System.Windows.Controls.TextBlock] -or $icon.FontSize -lt 26 -or $icon.ActualHeight -lt 26) { throw "$name icon font is too small" }
            $fieldRight = $field.TranslatePoint([System.Windows.Point]::new($field.ActualWidth, 0), $window).X
            $iconLeft = $stepper.TranslatePoint([System.Windows.Point]::new($iconSlot.X, 0), $window).X
            Assert-Near "$name icon follows textbox" $iconLeft $fieldRight
            if ($stepper.ActualWidth + 0.1 -lt $stepper.DesiredSize.Width) { throw "$name stepper is clipped" }
            foreach ($label in @($field.Parent.Children | Where-Object { $_ -is [System.Windows.Controls.TextBlock] })) {
                if ($label.ActualWidth + $label.Margin.Left + $label.Margin.Right + 0.1 -lt $label.DesiredSize.Width) { throw "$name label is clipped" }
            }
        }
    }

    $canvas = $window.FindName('Panel1Canvas')
    $firstRadii = Get-MassRadii $canvas
    Assert-Near 'mass radii reflect default weights' ($firstRadii[1] / $firstRadii[0]) 0.4

    $viewModel.StartingAngleDegrees = 45
    $viewModel.Delta = 2
    foreach ($choice in @('Length 1', 'Length 2', 'Weight 1', 'Weight 2', 'Angle 1')) {
        $selector.SelectedValue = $choice
        Assert-Equal 'selection updates view model' $viewModel.DeltaSelector $choice
        $first = $viewModel.Panels[0].Model.Parameters
        $second = $viewModel.Panels[1].Model.Parameters
        Assert-Equal 'panel 1 upper angle' $first.Angle1Degrees 45
        Assert-Equal 'panel 1 lower angle' $first.Angle2Degrees 45
        Assert-Equal 'panel 2 upper angle' $second.Angle1Degrees $(if ($choice -eq 'Angle 1') { 47 } else { 45 })
        Assert-Equal 'panel 2 lower angle' $second.Angle2Degrees 45
        Assert-Equal 'panel 2 upper length' $second.Length1Meters $(if ($choice -eq 'Length 1') { 0.502 } else { 0.5 })
        Assert-Near 'panel 2 lower length' $second.Length2Meters $(if ($choice -eq 'Length 2') { 0.302 } else { 0.3 })
        Assert-Equal 'panel 2 upper weight' $second.Mass1Kg $(if ($choice -eq 'Weight 1') { 3 } else { 1 })
        Assert-Near 'panel 2 lower weight' $second.Mass2Kg $(if ($choice -eq 'Weight 2') { 2.4 } else { 0.4 })
    }

    $selector.SelectedValue = 'Weight 2'
    $secondRadii = Get-MassRadii ($window.FindName('Panel2Canvas'))
    Assert-Near 'equal masses have equal radii across panels' $secondRadii[0] $firstRadii[0]
    Assert-Near 'changed weight has proportional radius' ($secondRadii[1] / $secondRadii[0]) 2.4

    $selector.SelectedValue = 'Angle 1'
    $viewModel.Delta = -0.2
    Assert-Near 'negative delta is retained' $viewModel.Delta -0.2
    Assert-Near 'negative angle delta' $viewModel.Panels[1].Model.Parameters.Angle1Degrees 44.8
    $selector.SelectedValue = 'Weight 2'
    Assert-Near 'negative weight delta' $viewModel.Panels[1].Model.Parameters.Mass2Kg 0.2
    Assert-Near 'panel 1 weight unchanged' $viewModel.Panels[0].Model.Parameters.Mass2Kg 0.4
    $viewModel.Delta = -10
    Assert-Near 'minimum weight' $viewModel.Panels[1].Model.Parameters.Mass2Kg 0.001
    $selector.SelectedValue = 'Length 2'
    $viewModel.Delta = -400
    Assert-Near 'minimum length' $viewModel.Panels[1].Model.Parameters.Length2Meters 0.01
    $viewModel.Delta = 0
    $viewModel.StepCommand.Execute('Delta:-0.1')
    Assert-Near 'negative delta stepper' $viewModel.Delta -0.1

    $viewModel.StepCommand.Execute('StartingAngle:1')
    Assert-Equal 'starting angle stepper' $viewModel.StartingAngleDegrees 46
    $viewModel.DeltaSelector = 'Weight 1'
    Assert-Equal 'view model updates selection' $selector.SelectedValue 'Weight 1'
    $selector.IsDropDownOpen = $true
    $window.UpdateLayout()
    Assert-Equal 'dropdown opens' $selector.IsDropDownOpen $true
    Write-Output 'WPF control checks passed.'
}
finally {
    $window.Close()
    $application.Shutdown()
}