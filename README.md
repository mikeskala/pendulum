# Dual Pendulum Laboratory

A Windows desktop app that simulates double pendulums. Run two side by side with a tiny difference between them and watch chaotic motion pull them apart.

Built with C#, WPF and .NET 8.

## Features

- Two independent pendulum panels, each with a second arm that can be switched off
- A signed **delta** applied to one parameter of panel 2
- Live angle and center-of-gravity height for each pendulum
- Upper bob horizontal and vertical speed, with optional gauges, for the selected panel
- Optional coloring by speed, with a legend
- Adjustable lengths, weights, starting angle, damping and playback speed
- Resizable window and rendered FPS readout

## Requirements

- Windows
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) or later, with the .NET 8 Desktop Runtime
- [PowerShell 7.4](https://learn.microsoft.com/powershell/scripting/install/installing-powershell-on-windows) or later, only for the tests

## Build and run

From the repository folder:

```powershell
dotnet run
```

In VS Code, use the **Launch Pendulum.App** configuration.

## See the chaos

The app starts with one panel and a single arm. To compare two double pendulums:

1. Tick **Show panel 2**.
2. Tick **Second arm** under both panels.
3. Leave **Apply delta on** at **Angle Pen1** and set **Delta °** to `0.1`.
4. Press **Start**.

The two pendulums move together at first, then drift apart.

## Controls

**Panel 1** and **Panel 2** are the two simulations. **Pen1** and **Pen2** in the settings are the upper and lower arm.

| Setting | Default | Range |
| --- | --- | --- |
| Length Pen1 / Pen2 | 500 / 300 mm | 10 to 2000 mm |
| Weight Pen1 / Pen2 | 1 / 0.4 kg | 0.001 to 100 kg |
| Angle (both arms, 0° hangs down) | 80° | -180° to 180° |
| Delta (panel 2 only) | 0 | Any signed number |
| Damping | 0 per second | 0 to 20 per second |
| Time scale | 1× | 0.1× to 4× |

- Type a value and press **Enter**, or move to another field. Use a point for decimals.
- Use the **−** and **＋** buttons, or the **Up** and **Down** arrow keys, to step a value.
- Values outside the range are limited to it, and a message explains why.
- Click a panel to show its speeds.
- Changes to lengths, weights and damping apply while the simulation runs. Changes to the starting angle apply on **Reset**, or immediately before the first start.
- **Reset** returns the pendulums to the starting angle. It keeps your settings.

## Simulation

- Rigid arms with point masses, without air drag. Damping reduces angular velocity exponentially.
- Fourth-order Runge-Kutta integration at a fixed 240 Hz, independent of the frame rate.
- **Height** is measured from the pivot to the center of gravity, so it is negative below the pivot.
- Gauges show the upper bob's speed on a 0 to 5 m/s scale. Color by speed uses the speed of the center of gravity.

## Tests

Build first, then run both check scripts:

```powershell
dotnet build
pwsh -NoProfile -File tests\physics-checks.ps1
pwsh -NoProfile -STA -File tests\controls-checks.ps1
```

The control checks open the app window briefly.

## Project layout

| File | Contents |
| --- | --- |
| `Models.cs` | Pendulum parameters, equations of motion and kinematics |
| `SimulationEngine.cs` | Fixed-step timing |
| `SimulationSettings.cs` | Editable inputs, limits and delta |
| `ViewModels.cs` | Panel, gauge and window state |
| `MainWindow.xaml` | Window layout |
| `NumericStepper.xaml` | Number field with step buttons |
| `PendulumCanvasControl.cs` | Pendulum drawing |
| `VelocityGaugeControl.cs` | Speed gauge drawing |
| `SpeedScale.cs` | Speed range and colors |
| `tests/` | Physics and control checks |

See [plan.md](plan.md) for the design.

## Known limitations

- Reset does not restore the default settings.
- Extreme combinations, such as very short arms with very different weights, can make the simulation unstable. Press **Reset** after choosing safer values.
- Motion can look uneven at low time scales.
- Arms that swing far above the pivot can leave the visible area.
- The **Second arm** label is cut off when both panels are shown in a narrow window.
