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

function Send-Enter($Field) {
    $source = [System.Windows.PresentationSource]::FromVisual($Field)
    $keyEvent = [System.Windows.Input.KeyEventArgs]::new([System.Windows.Input.Keyboard]::PrimaryDevice, $source, 0, [System.Windows.Input.Key]::Enter)
    $keyEvent.RoutedEvent = [System.Windows.Input.Keyboard]::KeyDownEvent
    $Field.RaiseEvent($keyEvent)
}

function Send-Arrow($Field, $Key) {
    $source = [System.Windows.PresentationSource]::FromVisual($Field)
    $keyEvent = [System.Windows.Input.KeyEventArgs]::new([System.Windows.Input.Keyboard]::PrimaryDevice, $source, 0, [System.Windows.Input.Key]$Key)
    $keyEvent.RoutedEvent = [System.Windows.Input.Keyboard]::PreviewKeyDownEvent
    $Field.RaiseEvent($keyEvent)
}

function Get-LegendGradientCount($Canvas) {
    $visual = [System.Windows.Media.DrawingVisual]::new()
    $context = $visual.RenderOpen()
    [void][Pendulum.App.PendulumCanvasControl].GetMethod('OnRender', [System.Reflection.BindingFlags]'Instance,NonPublic').Invoke($Canvas, @($context))
    $context.Close()
    return @($visual.Drawing.Children | Where-Object {
        $_ -is [System.Windows.Media.GeometryDrawing] -and $_.Brush -is [System.Windows.Media.LinearGradientBrush]
    }).Count
}

function Send-Click($Button) {
    $Button.RaiseEvent([System.Windows.RoutedEventArgs]::new([System.Windows.Controls.Primitives.ButtonBase]::ClickEvent))
}

function Assert-GaugeMatchesPanel($Window, $ViewModel) {
    $panel = $ViewModel.SelectedPanel
    $state = $panel.Model.State
    $length = $panel.Model.Parameters.Length1Meters
    $horizontal = $length * [Math]::Cos($state.Theta1Rad) * $state.Omega1RadS
    $vertical = $length * [Math]::Sin($state.Theta1Rad) * $state.Omega1RadS
    Assert-Near 'upper bob horizontal velocity' $panel.HorizontalSpeed $horizontal
    Assert-Near 'upper bob vertical velocity' $panel.VerticalSpeed $vertical
    $horizontal = [Math]::Abs($horizontal)
    $vertical = [Math]::Abs($vertical)
    Assert-Near 'horizontal gauge value' $Window.FindName('HorizontalVelocityGauge').Value $horizontal
    Assert-Near 'vertical gauge value' $Window.FindName('VerticalVelocityGauge').Value $vertical
    $horizontalText = $Window.FindName('HorizontalVelocityReadout').Text.Replace(' m/s', '')
    $verticalText = $Window.FindName('VerticalVelocityReadout').Text.Replace(' m/s', '')
    if ([Math]::Abs([double]::Parse($horizontalText, [Globalization.CultureInfo]::GetCultureInfo('en-US')) - $horizontal) -gt 0.00051) { throw 'Horizontal readout differs from upper bob velocity' }
    if ([Math]::Abs([double]::Parse($verticalText, [Globalization.CultureInfo]::GetCultureInfo('en-US')) - $vertical) -gt 0.00051) { throw 'Vertical readout differs from upper bob velocity' }
}

function Assert-GaugeDrawing($Value, $ExpectedLeft, $ExpectedWidth) {
    $gauge = [Pendulum.App.VelocityGaugeControl]::new()
    $gauge.Value = $Value
    $gauge.Measure([System.Windows.Size]::new(200, 12))
    $gauge.Arrange([System.Windows.Rect]::new(0, 0, 200, 12))
    $visual = [System.Windows.Media.DrawingVisual]::new()
    $context = $visual.RenderOpen()
    $render = [Pendulum.App.VelocityGaugeControl].GetMethod('OnRender', [System.Reflection.BindingFlags]'Instance,NonPublic')
    [void]$render.Invoke($gauge, @($context))
    $context.Close()
    $drawings = @($visual.Drawing.Children)
    if ($ExpectedWidth -eq 0) {
        Assert-Equal 'zero gauge has no filled segment' $drawings.Count 1
    } else {
        Assert-Equal 'gauge has filled segment' $drawings.Count 2
        Assert-Near 'gauge fill starts at expected position' $drawings[1].Geometry.Bounds.X $ExpectedLeft
        Assert-Near 'gauge fill width' $drawings[1].Geometry.Bounds.Width $ExpectedWidth
    }
}

try {
    Assert-Equal 'default window width' $window.Width 900
    Assert-Equal 'minimum window width' $window.MinWidth 860
    Assert-Equal 'panel 4 controls stretch for responsive spacing' $window.FindName('Panel4Controls').HorizontalAlignment ([System.Windows.HorizontalAlignment]::Stretch)
    Assert-Equal 'panel 4 checkboxes align left' $window.FindName('Panel4Options').HorizontalAlignment ([System.Windows.HorizontalAlignment]::Left)
    $window.Show()
    $window.Width = $window.MinWidth
    $window.Height = $window.MinHeight
    $window.UpdateLayout()
    if ($window.FindName('Panel3Border').ActualWidth -gt 240) { throw 'Telemetry panel must remain narrow' }
    $selector = $window.FindName('DeltaSelectorControl')
    $viewModel = $window.DataContext
    Assert-Equal 'gauges are off by default' $viewModel.GaugesVisible $false
    Assert-Equal 'horizontal gauge is hidden by default' $window.FindName('HorizontalVelocityGauge').IsVisible $false
    $viewModel.GaugesVisible = $true
    $window.UpdateLayout()
    Assert-Equal 'gauges can be enabled' $window.FindName('HorizontalVelocityGauge').IsVisible $true
    Assert-Equal 'default selection' $selector.SelectedValue 'Angle1'
    Assert-Equal 'default starting angle' $viewModel.Settings.StartingAngleDegrees 80
    Assert-Equal 'default lower length' $viewModel.Settings.Length2Millimeters 300
    Assert-Equal 'default lower weight' $viewModel.Settings.Weight2Kg 0.4
    Assert-Equal 'default delta' $viewModel.Settings.Delta 0
    Assert-Equal 'panel 2 hidden by default' $viewModel.Panel2Visible $false
    Assert-Equal 'panel 2 initially collapsed' $window.FindName('Panel2Canvas').IsVisible $false
    if ($window.FindName('Panel1Canvas').ActualWidth -lt $window.FindName('TopPanelsGrid').ActualWidth * 0.9) { throw 'Panel 1 must fill the top when panel 2 is hidden' }
    $viewModel.Panel2Visible = $true
    $window.UpdateLayout()
    Assert-Equal 'panel 2 can be shown' $window.FindName('Panel2Canvas').IsVisible $true
    if ($window.FindName('Panel1Canvas').ActualWidth -ge $window.FindName('TopPanelsGrid').ActualWidth * 0.6) { throw 'Panel 1 must return to one column when panel 2 is shown' }
    $viewModel.SelectPanel(2)
    $viewModel.Panel2Visible = $false
    $window.UpdateLayout()
    Assert-Equal 'hiding panel 2 selects panel 1' $viewModel.SelectedPanel.Number 1
    Assert-Equal 'panel 1 is highlighted after hiding panel 2' $viewModel.Panels[0].IsSelected $true
    Assert-Equal 'panel 2 is not highlighted after hiding' $viewModel.Panels[1].IsSelected $false
    foreach ($panel in $viewModel.Panels) {
        Assert-Equal "panel $($panel.Number) second arm defaults off" $panel.SecondArmEnabled $false
        Assert-Equal "panel $($panel.Number) defaults to upper-arm-only mode" $panel.Mode ([Pendulum.App.PendulumMode]::UpperArmOnly)
    }
    foreach ($canvasName in @('Panel1Canvas', 'Panel2Canvas')) {
        $visual = [System.Windows.Media.DrawingVisual]::new()
        $context = $visual.RenderOpen()
        $render = [Pendulum.App.PendulumCanvasControl].GetMethod('OnRender', [System.Reflection.BindingFlags]'Instance,NonPublic')
        [void]$render.Invoke($window.FindName($canvasName), @($context))
        $context.Close()
        $ellipses = @($visual.Drawing.Children | Where-Object {
            $_ -is [System.Windows.Media.GeometryDrawing] -and $_.Geometry -is [System.Windows.Media.EllipseGeometry]
        })
        Assert-Equal "$canvasName renders only the pivot and upper bob" $ellipses.Count 2
    }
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

    $privateInstance = [System.Reflection.BindingFlags]'Instance,NonPublic'
    $onRendering = [Pendulum.App.MainWindow].GetMethod('OnRendering', $privateInstance)
    $frameClock = [Pendulum.App.MainWindow].GetField('_lastFrameClock', $privateInstance)
    $renderingConstructor = [System.Windows.Media.RenderingEventArgs].GetConstructor($privateInstance, $null, [Type[]]@([TimeSpan]), $null)
    $firstFrame = $renderingConstructor.Invoke(@([TimeSpan]::FromDays(1)))
    [void]$onRendering.Invoke($window, @($null, $firstFrame))
    $clockAfterFrame = $frameClock.GetValue($window)
    [void]$onRendering.Invoke($window, @($null, $firstFrame))
    Assert-Equal 'repeated rendering event is ignored' $frameClock.GetValue($window) $clockAfterFrame
    $secondFrame = $renderingConstructor.Invoke(@([TimeSpan]::FromDays(2)))
    [void]$onRendering.Invoke($window, @($null, $secondFrame))
    if ($frameClock.GetValue($window) -le $clockAfterFrame) { throw 'A new rendering frame must be processed' }

    $timing = [Pendulum.App.MainViewModel]::new()
    $timing.Settings.SimulationSpeed = 4
    $timing.Start()
    for ($frame = 0; $frame -lt 300; $frame++) { $timing.Advance(1 / 30) }
    $fastElapsed = $timing.Panels[0].Model.State.ElapsedSeconds
    if ([Math]::Abs($fastElapsed - 40) -gt 0.01) { throw "4x playback at 30 FPS: expected 40 s, got $fastElapsed" }
    $timing.Advance(10)
    if ($timing.Engine.AccumulatedSeconds -ge 1 / 240) { throw 'A stalled frame must not leave a backlog' }
    $stalledElapsed = $timing.Panels[0].Model.State.ElapsedSeconds
    if ($stalledElapsed - $fastElapsed -gt 0.26) { throw 'A stalled frame must be capped' }
    $timing.Settings.SimulationSpeed = 0.1
    for ($frame = 0; $frame -lt 30; $frame++) { $timing.Advance(1 / 30) }
    if ([Math]::Abs($timing.Panels[0].Model.State.ElapsedSeconds - $stalledElapsed - 0.1) -gt 0.01) { throw 'A lower time scale must apply immediately' }

    Assert-GaugeDrawing 0 0 0
    Assert-GaugeDrawing 2.5 0 100
    Assert-GaugeDrawing -2.5 0 0
    Assert-GaugeDrawing 10 0 200
    Assert-GaugeDrawing -10 0 0
    $stateField = [Pendulum.App.DualPendulumModel].GetField('_state', [System.Reflection.BindingFlags]'Instance,NonPublic')
    $firstState = $viewModel.Panels[0].Model.State
    $firstState.Theta1Rad = 0.6
    $firstState.Omega1RadS = 2
    $firstState.Theta2Rad = -1.2
    $firstState.Omega2RadS = -4
    $stateField.SetValue($viewModel.Panels[0].Model, $firstState)
    $secondState = $viewModel.Panels[1].Model.State
    $secondState.Theta1Rad = -0.4
    $secondState.Omega1RadS = -3
    $secondState.Theta2Rad = 1.1
    $secondState.Omega2RadS = 4
    $stateField.SetValue($viewModel.Panels[1].Model, $secondState)
    $viewModel.Advance(0)
    Assert-GaugeMatchesPanel $window $viewModel
    $centerOfMass = $viewModel.Panels[0].Model.GetKinematics([Pendulum.App.PendulumMode]::FullDual)
    if ([Math]::Abs($centerOfMass.HorizontalSpeedMps - $viewModel.SelectedPanel.HorizontalSpeed) -lt 0.01) { throw 'Test setup must distinguish upper bob from center of mass' }
    $viewModel.SelectPanel(2)
    Assert-GaugeMatchesPanel $window $viewModel
    $viewModel.ToggleRunCommand.Execute($null)
    $viewModel.Advance(0.05)
    Assert-GaugeMatchesPanel $window $viewModel
    $viewModel.ToggleRunCommand.Execute($null)
    $viewModel.Advance(0.05)
    Assert-GaugeMatchesPanel $window $viewModel
    $secondState = $viewModel.Panels[1].Model.State
    $secondState.Theta1Rad = 0.7
    $secondState.Omega1RadS = 20
    $stateField.SetValue($viewModel.Panels[1].Model, $secondState)
    $viewModel.Advance(0)
    Assert-GaugeMatchesPanel $window $viewModel
    Assert-Equal 'horizontal overflow warning' $window.FindName('HorizontalRangeWarning').Visibility ([System.Windows.Visibility]::Visible)
    Assert-Equal 'vertical overflow warning' $window.FindName('VerticalRangeWarning').Visibility ([System.Windows.Visibility]::Visible)
    $secondState.Omega1RadS = -20
    $stateField.SetValue($viewModel.Panels[1].Model, $secondState)
    $viewModel.Advance(0)
    Assert-GaugeMatchesPanel $window $viewModel
    Assert-Equal 'negative horizontal overflow warning' $window.FindName('HorizontalRangeWarning').Visibility ([System.Windows.Visibility]::Visible)
    Assert-Equal 'negative vertical overflow warning' $window.FindName('VerticalRangeWarning').Visibility ([System.Windows.Visibility]::Visible)
    $viewModel.Settings.StartingAngleDegrees = 50
    Assert-GaugeMatchesPanel $window $viewModel
    if ($viewModel.HorizontalGauge.Value -eq 0) { throw 'Parameter change must preserve the current velocity' }
    $viewModel.ResetCommand.Execute($null)
    Assert-GaugeMatchesPanel $window $viewModel
    Assert-Equal 'horizontal warning clears on reset' $window.FindName('HorizontalRangeWarning').Visibility ([System.Windows.Visibility]::Collapsed)
    Assert-Equal 'vertical warning clears on reset' $window.FindName('VerticalRangeWarning').Visibility ([System.Windows.Visibility]::Collapsed)
    $viewModel.SelectPanel(1)
    $viewModel.Settings.StartingAngleDegrees = 80
    if ($null -eq $window.Icon -or $window.Icon.Width -le 0) { throw 'Application window icon is missing' }
    if ($selector.ActualWidth -gt 140 -or $selector.ActualWidth -lt 100) { throw 'Delta selector width is incorrect' }

    $interactiveTypes = @([System.Windows.Controls.Button], [System.Windows.Controls.TextBox], [System.Windows.Controls.CheckBox],
        [System.Windows.Controls.ComboBox], [Pendulum.App.VelocityGaugeControl], [Pendulum.App.PendulumCanvasControl])
    foreach ($control in (Get-VisualChildren $window)) {
        if ($interactiveTypes | Where-Object { $control -is $_ }) {
            if ([string]::IsNullOrWhiteSpace($control.ToolTip)) { throw "$($control.GetType().Name) '$($control.Name)' has no tooltip" }
        }
    }
    Assert-Equal 'stepper tooltip shows step and unit' $window.FindName('Length1Field').FindName('IncreaseButton').ToolTip 'Increase by 10 mm (Up arrow in the field).'
    Assert-Equal 'delta stepper tooltip shows unit' $window.FindName('DeltaField').FindName('DecreaseButton').ToolTip 'Decrease by 0.001° (Down arrow in the field).'

    $fields = @{}
    foreach ($child in (Get-VisualChildren $window)) {
        if ($child -is [Pendulum.App.NumericStepper]) {
            $binding = $child.GetBindingExpression([Pendulum.App.NumericStepper]::ValueProperty)
            $fields[$binding.ParentBinding.Path.Path.Replace('Settings.', '')] = $child.FindName('ValueBox')
        }
    }
    foreach ($pair in @(@('Length1Millimeters', 'Length2Millimeters'), @('Weight1Kg', 'Weight2Kg'))) {
        $firstPosition = $fields[$pair[0]].TranslatePoint([System.Windows.Point]::new(0, 0), $window)
        $secondPosition = $fields[$pair[1]].TranslatePoint([System.Windows.Point]::new(0, 0), $window)
        Assert-Near "aligned $($pair[0]) and $($pair[1])" $firstPosition.X $secondPosition.X
        if ($firstPosition.Y -ge $secondPosition.Y) { throw "$($pair[0]) must appear above $($pair[1])" }
    }
    $leftGroupX = $fields['Length1Millimeters'].TranslatePoint([System.Windows.Point]::new(0, 0), $window).X
    $rightGroupX = $fields['Weight1Kg'].TranslatePoint([System.Windows.Point]::new(0, 0), $window).X
    $groupGap = $rightGroupX - $fields['Length1Millimeters'].TranslatePoint([System.Windows.Point]::new($fields['Length1Millimeters'].ActualWidth, 0), $window).X
    $window.Width = 1000
    $window.UpdateLayout()
    $wideLeftGroupX = $fields['Length1Millimeters'].TranslatePoint([System.Windows.Point]::new(0, 0), $window).X
    $wideRightGroupX = $fields['Weight1Kg'].TranslatePoint([System.Windows.Point]::new(0, 0), $window).X
    $wideGroupGap = $wideRightGroupX - $fields['Length1Millimeters'].TranslatePoint([System.Windows.Point]::new($fields['Length1Millimeters'].ActualWidth, 0), $window).X
    if ($wideLeftGroupX -le $leftGroupX -or $wideRightGroupX -le $rightGroupX) { throw 'Both panel 4 control groups should move right as the window widens' }
    if ($wideGroupGap -le $groupGap) { throw 'Panel 4 should increase the gap between control groups when space is available' }
    $window.Width = $window.MinWidth
    $window.UpdateLayout()
    foreach ($column in @(@('Length1Millimeters', 'Length2Millimeters', 'StartingAngleDegrees', 'Delta', 'Friction'), @('Weight1Kg', 'Weight2Kg', 'SimulationSpeed'))) {
        $expectedX = $fields[$column[0]].TranslatePoint([System.Windows.Point]::new(0, 0), $window).X
        foreach ($name in $column) {
            $field = $fields[$name]
            Assert-Near "aligned $name" ($field.TranslatePoint([System.Windows.Point]::new(0, 0), $window).X) $expectedX
            if ($field.ActualWidth -lt 70 -or $field.ActualHeight -lt 20) { throw "$name is too small at minimum window size" }
            $stepper = @($field.Parent.Children | Where-Object { $_ -is [System.Windows.Controls.StackPanel] -and [System.Windows.Controls.Grid]::GetColumn($_) -eq 2 })[0]
            $icon = $stepper.Children[0].Content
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
            foreach ($label in $field.Parent.Children[0].Children) {
                if ($label.ActualWidth + $label.Margin.Left + $label.Margin.Right + 0.1 -lt $label.DesiredSize.Width) { throw "$name label is clipped" }
            }
        }
    }
    foreach ($name in @('Length1Millimeters', 'Length2Millimeters', 'Weight1Kg', 'Weight2Kg', 'StartingAngleDegrees', 'SimulationSpeed', 'Delta', 'Friction')) {
        Assert-Equal "$name value alignment" $fields[$name].HorizontalContentAlignment ([System.Windows.HorizontalAlignment]::Right)
    }
    if ($window.FindName('Panel4Controls').ActualWidth -gt $window.FindName('Panel4Border').ActualWidth - 20) { throw 'Panel 4 controls exceed the available panel width' }

    $viewModel.Settings.Friction = 100
    Assert-Near 'friction upper bound' $viewModel.Settings.Friction 20
    Assert-Near 'model receives bounded friction' $viewModel.Panels[0].Model.Parameters.Friction 20
    $viewModel.Settings.Friction = -1
    Assert-Near 'friction lower bound' $viewModel.Settings.Friction 0
    $viewModel.Settings.Friction = [double]::NaN
    Assert-Near 'non-finite friction is ignored' $viewModel.Settings.Friction 0
    $viewModel.Settings.Friction = [double]::PositiveInfinity
    Assert-Near 'infinite friction is ignored' $viewModel.Settings.Friction 0
    [void]$fields['Friction'].Focus()
    $fields['Friction'].Text = '100'
    Assert-Near 'friction is not applied while typing' $viewModel.Settings.Friction 0
    [void]$fields['Delta'].Focus()
    $window.UpdateLayout()
    Assert-Near 'entered friction is bounded' $viewModel.Settings.Friction 20
    Assert-Equal 'friction field shows applied bound' $fields['Friction'].Text '20.000'
    $viewModel.Settings.Friction = 0

    foreach ($name in @('Length1Millimeters', 'Length2Millimeters', 'Weight1Kg', 'Weight2Kg', 'StartingAngleDegrees', 'SimulationSpeed', 'Delta', 'Friction')) {
        $originalValue = $viewModel.Settings.$name
        $originalText = $fields[$name].Text
        foreach ($invalid in @([double]::NaN, [double]::PositiveInfinity, [double]::NegativeInfinity)) {
            $viewModel.Settings.$name = $invalid
            Assert-Equal "$name rejects $invalid" $viewModel.Settings.$name $originalValue
        }
        [void]$fields[$name].Focus()
        $fields[$name].Text = 'NaN'
        Send-Enter $fields[$name]
        Assert-Equal "$name rejects typed NaN" $viewModel.Settings.$name $originalValue
        Assert-Equal "$name field recovers from typed NaN" $fields[$name].Text $originalText
    }

    $lengthField = $fields['Length1Millimeters']
    [void]$lengthField.Focus()
    $lengthField.SelectAll()
    $lengthField.SelectedText = ''
    foreach ($character in '1', '5', '0', '0') {
        $lengthField.CaretIndex = $lengthField.Text.Length
        $lengthField.SelectedText = $character
        Assert-Near 'length is not applied while typing' $viewModel.Settings.Length1Millimeters 500
    }
    Assert-Equal 'typed text is not rewritten' $lengthField.Text '1500'
    Send-Enter $lengthField
    Assert-Near 'Enter applies typed length' $viewModel.Settings.Length1Millimeters 1500
    $lengthField.Text = '5000'
    Send-Enter $lengthField
    Assert-Near 'Enter clamps typed length' $viewModel.Settings.Length1Millimeters 2000
    $lengthField.Text = '6000'
    Send-Enter $lengthField
    Assert-Equal 'field shows bound when the value is unchanged' $lengthField.Text '2000.0'

    $message = $window.FindName('FieldMessage')
    Assert-Equal 'range message' $message.Text 'Length Pen1 mm: allowed range is 10 to 2000 mm.'
    $lengthField.Text = '500'
    Send-Enter $lengthField
    Assert-Equal 'valid entry clears its message' $message.Text ''
    Send-Arrow $lengthField 'Up'
    Assert-Near 'Up arrow increases the value' $viewModel.Settings.Length1Millimeters 510
    Send-Arrow $lengthField 'Down'
    Assert-Near 'Down arrow decreases the value' $viewModel.Settings.Length1Millimeters 500
    $lengthField.Text = '600'
    Send-Arrow $lengthField 'Up'
    Assert-Near 'arrow steps from the typed value' $viewModel.Settings.Length1Millimeters 610
    $viewModel.Settings.Length1Millimeters = 500

    [void]$fields['Weight1Kg'].Focus()
    $fields['Weight1Kg'].Text = '0,5'
    Send-Enter $fields['Weight1Kg']
    Assert-Near 'decimal comma is refused' $viewModel.Settings.Weight1Kg 1
    Assert-Equal 'decimal comma message' $message.Text 'Weight Pen1 kg: use a point for decimals, kept 1.000.'
    Send-Arrow $lengthField 'Up'
    Assert-Equal 'another valid field keeps the message' $message.Text 'Weight Pen1 kg: use a point for decimals, kept 1.000.'
    Send-Arrow $lengthField 'Down'
    $fields['Friction'].Text = 'abc'
    Send-Enter $fields['Friction']
    Assert-Equal 'latest message is shown' $message.Text 'Damping 1/s: not a number, kept 0.000.'
    Assert-Equal 'replaced message is cleared from its field' $window.FindName('Weight1Field').Message ''
    $fields['Friction'].Text = '0'
    Send-Enter $fields['Friction']
    Assert-Equal 'message is cleared' $message.Text ''

    $speedField = $window.FindName('TimeScaleField')
    for ($press = 0; $press -lt 30; $press++) { Send-Click $speedField.FindName('IncreaseButton') }
    Assert-Equal 'stepping exactly to the limit' $viewModel.Settings.SimulationSpeed 4
    Assert-Equal 'reaching the limit shows no message' $message.Text ''
    Send-Click $speedField.FindName('IncreaseButton')
    Assert-Equal 'stepping past the limit shows the range' $message.Text 'Time scale: allowed range is 0.1 to 4×.'
    $viewModel.Settings.SimulationSpeed = 1

    Assert-Equal 'legend is hidden by default' (Get-LegendGradientCount $window.FindName('Panel1Canvas')) 0
    $viewModel.ColorBySpeed = $true
    foreach ($canvasName in @('Panel1Canvas', 'Panel2Canvas')) {
        Assert-Equal "$canvasName shows the speed legend" (Get-LegendGradientCount $window.FindName($canvasName)) 1
    }
    $viewModel.ColorBySpeed = $false

    foreach ($panel in $viewModel.Panels) { $panel.SecondArmEnabled = $true }
    $canvas = $window.FindName('Panel1Canvas')
    $firstRadii = Get-MassRadii $canvas
    Assert-Near 'one kilogram radius' $firstRadii[0] 15
    Assert-Near 'mass radii reflect default weights' ($firstRadii[1] / $firstRadii[0]) ([Math]::Cbrt(0.4))
    foreach ($canvasName in @('Panel1Canvas', 'Panel2Canvas')) {
        Assert-Equal "$canvasName clips its drawing" $window.FindName($canvasName).ClipToBounds $true
    }
    $viewModel.Settings.Weight1Kg = 100
    $viewModel.Settings.Weight2Kg = 0.001
    $limitedRadii = Get-MassRadii $canvas
    Assert-Near 'heavy mass radius is limited' $limitedRadii[0] ([Math]::Min($canvas.ActualWidth, $canvas.ActualHeight) * 0.2)
    Assert-Near 'light mass stays visible' $limitedRadii[1] 3
    $viewModel.Settings.Weight1Kg = 1
    $viewModel.Settings.Weight2Kg = 0.4

    $viewModel.Settings.StartingAngleDegrees = 45
    $viewModel.Settings.Delta = 2
    foreach ($choice in @('Length1', 'Length2', 'Weight1', 'Weight2', 'Angle1')) {
        $selector.SelectedValue = [Pendulum.App.DeltaParameter]$choice
        Assert-Equal 'selection updates view model' $viewModel.Settings.DeltaSelector $choice
        $unit = if ($choice -like 'Length*') { 'mm' } elseif ($choice -like 'Weight*') { 'kg' } else { '°' }
        Assert-Equal 'delta unit follows selection' $window.FindName('DeltaField').Label "Delta $unit"
        $first = $viewModel.Panels[0].Model.Parameters
        $second = $viewModel.Panels[1].Model.Parameters
        Assert-Equal 'panel 1 upper angle' $first.Angle1Degrees 45
        Assert-Equal 'panel 1 lower angle' $first.Angle2Degrees 45
        Assert-Equal 'panel 2 upper angle' $second.Angle1Degrees $(if ($choice -eq 'Angle1') { 47 } else { 45 })
        Assert-Equal 'panel 2 lower angle' $second.Angle2Degrees 45
        Assert-Equal 'panel 2 upper length' $second.Length1Meters $(if ($choice -eq 'Length1') { 0.502 } else { 0.5 })
        Assert-Near 'panel 2 lower length' $second.Length2Meters $(if ($choice -eq 'Length2') { 0.302 } else { 0.3 })
        Assert-Equal 'panel 2 upper weight' $second.Mass1Kg $(if ($choice -eq 'Weight1') { 3 } else { 1 })
        Assert-Near 'panel 2 lower weight' $second.Mass2Kg $(if ($choice -eq 'Weight2') { 2.4 } else { 0.4 })
    }

    $selector.SelectedValue = [Pendulum.App.DeltaParameter]'Weight2'
    $secondRadii = Get-MassRadii ($window.FindName('Panel2Canvas'))
    Assert-Near 'equal masses have equal radii across panels' $secondRadii[0] $firstRadii[0]
    Assert-Near 'changed weight has cube-root radius' ($secondRadii[1] / $secondRadii[0]) ([Math]::Cbrt(2.4))

    $selector.SelectedValue = [Pendulum.App.DeltaParameter]'Angle1'
    $viewModel.Settings.Delta = -0.2
    Assert-Near 'negative delta is retained' $viewModel.Settings.Delta -0.2
    Assert-Near 'negative angle delta' $viewModel.Panels[1].Model.Parameters.Angle1Degrees 44.8
    $selector.SelectedValue = [Pendulum.App.DeltaParameter]'Weight2'
    Assert-Near 'negative weight delta' $viewModel.Panels[1].Model.Parameters.Mass2Kg 0.2
    Assert-Near 'panel 1 weight unchanged' $viewModel.Panels[0].Model.Parameters.Mass2Kg 0.4
    $viewModel.Settings.Delta = -10
    Assert-Near 'minimum weight' $viewModel.Panels[1].Model.Parameters.Mass2Kg 0.001
    $selector.SelectedValue = [Pendulum.App.DeltaParameter]'Length2'
    $viewModel.Settings.Delta = -400
    Assert-Near 'minimum length' $viewModel.Panels[1].Model.Parameters.Length2Meters 0.01
    $viewModel.Settings.Delta = 0
    $deltaStepper = @($fields['Delta'].Parent.Children | Where-Object { $_ -is [System.Windows.Controls.StackPanel] -and [System.Windows.Controls.Grid]::GetColumn($_) -eq 2 })[0]
    Send-Click $deltaStepper.Children[1]
    Assert-Near 'negative delta stepper' $viewModel.Settings.Delta -0.001
    Send-Click $deltaStepper.Children[2]
    Assert-Near 'positive delta stepper' $viewModel.Settings.Delta 0
    $fields['Delta'].Text = '0.00001'
    Send-Enter $fields['Delta']
    Assert-Near 'small delta is editable' $viewModel.Settings.Delta 0.00001
    Assert-Equal 'small delta is displayed' $fields['Delta'].Text '0.00001'

    $viewModel.Start()
    $viewModel.Advance(0.05)
    $firstStateBefore = $viewModel.Panels[0].Model.State
    $secondStateBefore = $viewModel.Panels[1].Model.State
    $viewModel.Settings.Length1Millimeters = 510
    $viewModel.Settings.Weight1Kg = 1.1
    $viewModel.Settings.Friction = 0.02
    $viewModel.Settings.StartingAngleDegrees = 45
    $viewModel.Settings.DeltaSelector = 'Weight1'
    $viewModel.Settings.Delta = 0.00001
    Assert-Near 'new length applies without resetting' $viewModel.Panels[0].Model.Parameters.Length1Meters 0.51
    Assert-Near 'small delta applies to selected parameter' $viewModel.Panels[1].Model.Parameters.Mass1Kg 1.10001
    foreach ($index in @(0, 1)) {
        $before = if ($index -eq 0) { $firstStateBefore } else { $secondStateBefore }
        $after = $viewModel.Panels[$index].Model.State
        foreach ($property in @('Theta1Rad', 'Theta2Rad', 'Omega1RadS', 'Omega2RadS', 'ElapsedSeconds')) {
            Assert-Near "running parameter change preserves panel $index $property" $after.$property $before.$property
        }
    }
    Assert-Equal 'parameter changes keep simulation running' $viewModel.Engine.IsRunning $true
    $viewModel.Advance(0.05)
    if ($viewModel.Panels[0].Model.State.ElapsedSeconds -le $firstStateBefore.ElapsedSeconds) { throw 'Simulation must continue after parameter changes' }
    $viewModel.Stop()
    $pausedElapsed = $viewModel.Panels[0].Model.State.ElapsedSeconds
    $viewModel.Settings.Length2Millimeters = 310
    Assert-Near 'paused parameter change preserves elapsed time' $viewModel.Panels[0].Model.State.ElapsedSeconds $pausedElapsed
    $viewModel.ResetCommand.Execute($null)
    Assert-Near 'reset clears elapsed time after parameter changes' $viewModel.Panels[0].Model.State.ElapsedSeconds 0
    Assert-Near 'reset uses updated starting angle' $viewModel.Panels[0].Model.State.Theta1Rad (45 * [Math]::PI / 180)

    Send-Click $window.FindName('StartingAngleField').FindName('IncreaseButton')
    Assert-Equal 'starting angle stepper' $viewModel.Settings.StartingAngleDegrees 46
    $viewModel.Settings.DeltaSelector = 'Weight1'
    Assert-Equal 'view model updates selection' $selector.SelectedValue 'Weight1'

    $panel = $viewModel.Panels[0]
    $canvas = $window.FindName('Panel1Canvas')
    $frameDay = 3
    function Invoke-Frame {
        Start-Sleep -Milliseconds 20
        $script:frameDay++
        [void]$onRendering.Invoke($window, @($null, $renderingConstructor.Invoke(@([TimeSpan]::FromDays($script:frameDay)))))
    }
    $version = $panel.StateVersion
    Invoke-Frame
    Assert-Equal 'stopped simulation does not redraw' $panel.StateVersion $version
    $height = $panel.HeightMillimeters
    $panel.SecondArmEnabled = -not $panel.SecondArmEnabled
    if ($panel.HeightMillimeters -eq $height) { throw 'Second arm toggle must update the height while stopped' }
    $panel.SecondArmEnabled = -not $panel.SecondArmEnabled
    $version = $panel.StateVersion
    $viewModel.Settings.Length1Millimeters += 10
    if ($panel.StateVersion -eq $version) { throw 'Parameter edits must redraw while stopped' }
    $viewModel.Start()
    $version = $panel.StateVersion
    Invoke-Frame
    if ($panel.StateVersion -eq $version) { throw 'Running simulation must redraw' }
    Assert-Equal 'canvas follows the panel state' $canvas.StateVersion $panel.StateVersion
    $window.WindowState = [System.Windows.WindowState]::Minimized
    $version = $panel.StateVersion
    $elapsed = $panel.Model.State.ElapsedSeconds
    Invoke-Frame
    Assert-Equal 'minimized window does not redraw' $panel.StateVersion $version
    if ($panel.Model.State.ElapsedSeconds -le $elapsed) { throw 'Physics must continue while minimized' }
    $window.WindowState = [System.Windows.WindowState]::Normal
    $viewModel.Stop()

    $viewModel.ColorBySpeed = $true
    $visual = [System.Windows.Media.DrawingVisual]::new()
    $context = $visual.RenderOpen()
    [void][Pendulum.App.PendulumCanvasControl].GetMethod('OnRender', $privateInstance).Invoke($canvas, @($context))
    $context.Close()
    foreach ($drawing in $visual.Drawing.Children) {
        if ($drawing -isnot [System.Windows.Media.GeometryDrawing]) { continue }
        if ($null -ne $drawing.Brush -and -not $drawing.Brush.IsFrozen) { throw 'Canvas brushes must be frozen' }
        if ($null -ne $drawing.Pen -and -not $drawing.Pen.IsFrozen) { throw 'Canvas pens must be frozen' }
    }

    $diagonal = $panel.Model.State
    $diagonal.Theta1Rad = [Math]::PI / 4
    $diagonal.Theta2Rad = [Math]::PI / 4
    $diagonal.Omega1RadS = 2.5 / $panel.Model.Parameters.Length1Meters
    $diagonal.Omega2RadS = 0
    $stateField.SetValue($panel.Model, $diagonal)
    $panel.SecondArmEnabled = $false
    $visual = [System.Windows.Media.DrawingVisual]::new()
    $context = $visual.RenderOpen()
    [void][Pendulum.App.PendulumCanvasControl].GetMethod('OnRender', $privateInstance).Invoke($canvas, @($context))
    $context.Close()
    $ellipses = @($visual.Drawing.Children | Where-Object {
        $_ -is [System.Windows.Media.GeometryDrawing] -and $_.Geometry -is [System.Windows.Media.EllipseGeometry]
    })
    Assert-Equal 'diagonal motion is colored by its true speed' $ellipses[1].Brush.Color ([Pendulum.App.SpeedScale]::BrushFor(2.5).Color)
    $panel.SecondArmEnabled = $true
    $viewModel.ColorBySpeed = $false
    [void][Pendulum.App.SpeedScale]::BrushFor([double]::NaN)
    [void][Pendulum.App.SpeedScale]::BrushFor([double]::PositiveInfinity)

    $gauge = [Pendulum.App.GaugeViewModel]::new()
    $notifications = [System.Collections.Generic.List[string]]::new()
    $gauge.add_PropertyChanged({ param($sender, $change) $notifications.Add($change.PropertyName) })
    $gauge.Value = 2
    $gauge.Value = 2
    $gauge.Value = 6
    Assert-Equal 'gauge notifies only about changes' ($notifications -join ',') 'Value,Value,IsOutOfRange'

    $selector.IsDropDownOpen = $true
    $window.UpdateLayout()
    Assert-Equal 'dropdown opens' $selector.IsDropDownOpen $true
    Write-Output 'WPF control checks passed.'
}
finally {
    $window.Close()
    $application.Shutdown()
}