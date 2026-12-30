# Dual Pendulum Windows Application — Implementation Plan

## 1. Objective
Build a WPF / .NET 8 desktop application that simulates linked dual pendulums in two side-by-side panels. The panels use the same initial configuration but can develop differences through a configured delta or numerical chaos.

## 2. Confirmed Decisions
- UI framework: WPF + .NET 8.
- Physics: two linked arms and point masses.
- Angles: degrees measured from the downward vertical; 0° hangs down.
- Starting angle: one common input, default 80°, initializes both arms in both panels before any panel-2 delta.
- Default lower arm: 300 mm long and 0.4 kg; default delta is 0.
- Second-arm off: simulates and shows only the upper arm.
- Delta: adds the selected parameter difference to panel 2 only.
- Height: center-of-gravity height in millimeters above the fixed pivot, positive upward.
- Panel selection: clicking a panel selects it for telemetry and gauges.
- Velocity telemetry: absolute horizontal and vertical velocity of the selected panel's upper bob. Gauges show 0 to 5 m/s and flag values above that range; numerical readouts retain the actual magnitudes.
- Read-only values: angles, heights, and speeds remain display-only during simulation.
- Reset: stops simulation and restores default parameters and initial states.
- Current reset implementation stops and resets states using the current settings; restoring all defaults remains outstanding.

## 3. Technology and Architecture
- Use a WPF MVVM structure.
- Use custom `Canvas` or `DrawingVisual` rendering for efficient 60+ FPS visuals.
- Keep physics in SI units internally: meters, kilograms, radians, and seconds.
- Separate simulation timing from WPF rendering.
- Use fixed-time-step integration with accumulated elapsed time.
- Interpolate or use the latest fixed-step state for rendering.
- Use observable properties and `ICommand` implementations for binding.
- Support DPI scaling and resize events.

Current layout: one root-level `Pendulum.App.csproj` WPF project, with view models, simulation, and rendering in root-level source files. `SimulationSettings` owns the editable inputs, their limits, and conversion to model parameters; `NumericStepper` is the shared number field; `SpeedScale` holds the range and colors shared by gauges and speed coloring. Regression checks live in `tests/physics-checks.ps1` and `tests/controls-checks.ps1`.

## 4. Physics Design

### 4.1 Internal model
Implement a rigid double-pendulum model with:
- Arm 1 length and mass.
- Arm 2 length and mass.
- Arm 1 angle and angular velocity.
- Arm 2 angle and angular velocity.
- Optional damping rate.
- Elapsed simulation time.

Use angles in radians internally. Convert angles to degrees only for UI display and input.

### 4.2 Modes
- `SecondArmEnabled`: full linked double-pendulum equations.
- `UpperArmOnly`: remove arm 2 from simulation and rendering.

### 4.3 Numerics
- Use a fixed-step solver, recommended RK4 or a well-tested semi-implicit solver.
- Physics uses a fixed 240 Hz integration step, independent of the playback time scale.
- Playback time scale ranges from 0.1× to 4.0× real time, defaults to 1.0×, and has 0.1× step buttons.
- Clamp invalid values and prevent numerical instability from extreme user input.
- Normalize or safely handle angle overflow.
- Apply friction as an angular-velocity damping rate in all modes, in inverse seconds. Each physics step multiplies angular velocities by exp(-friction * step); the accepted range is 0 to 20 s^-1.

### 4.4 Kinematics
Calculate:
- Pivot-relative positions of both masses.
- System center of gravity.
- Horizontal and vertical COM velocity.
- Selected panel upper-bob horizontal and vertical velocity.
- Selected panel live angle and height readouts.

## 5. Delta Behavior
The delta selector chooses one parameter:
- Length 1.
- Length 2.
- Weight 1.
- Weight 2.
- Angle 1.

A signed delta is added to panel 2 only. Panel 1 remains at the common entered value. Resulting lengths and weights are floored at 10 mm and 0.001 kg, respectively; the entered delta itself is retained.

Examples:
- Length 1 = 500 mm, delta = 1 mm: panel 1 uses 500 mm and panel 2 uses 501 mm.
- Angle 1 = 80°, delta = -0.1°: panel 1 starts at 80° and panel 2 starts at 79.9°.

The common starting angle applies to both arms. Selecting Angle 1 adds delta only to the upper arm in panel 2, so the two panel-2 starting angles may differ. The current reset reconstructs states using current values and delta; the intended reset-to-default behavior is still outstanding.

Parameter edits preserve both simulations' current positions, velocities, and elapsed time after they have started. New lengths, weights, friction, and non-angle deltas apply immediately; starting-angle changes and angle deltas take effect when the simulation is reset. Before the first run, changes update the initial preview. Delta uses millimeters for length, kilograms for weight, and degrees for angle.

## 6. Timing and Display
- The combined `Start`/`Stop` button starts fixed-step accumulation or pauses it while preserving the current state.
- `Reset` stops the engine and restores parameters and initial angles.
- Physics ticks remain independent of actual rendering FPS.
- Each frame runs all due physics steps, up to 0.25 simulated seconds. Time beyond that cap is dropped rather than queued, so 4.0× playback keeps up down to 16 FPS.
- The FPS readout reports actual rendered frames, not requested physics ticks.
- Panels redraw only when their state or display options change. While minimized, physics continues without display updates.
- Preserve at least 60 rendered frames per second where hardware permits.

## 7. Class Design

The following diagram is conceptual; solver and kinematics responsibilities currently live in the model rather than separate projects or classes.

```mermaid
classDiagram
    class MainViewModel {
      +ObservableCollection~PendulumPanelViewModel~ Panels
      +PendulumPanelViewModel SelectedPanel
      +SimulationEngine Engine
      +Start()
      +Stop()
      +Reset()
    }

    class PendulumPanelViewModel {
      +int PanelNumber
      +bool IsSelected
      +double Angle1Deg
      +double Angle2Deg
      +double HeightMm
      +double HorizontalSpeedMps
      +double VerticalSpeedMps
      +Select()
    }

    class SimulationEngine {
      +bool IsRunning
      +double SimulationSpeed
      +double FrameFps
      +Start()
      +Stop()
      +Reset()
      +AdvanceFixedStep()
    }

    class DualPendulumModel {
      +PendulumParameters Parameters
      +PendulumState State
      +PendulumMode Mode
      +Advance(double dt)
      +GetLiveKinematics()
    }

    class PendulumSolver {
      +Step(DualPendulumModel model, double dt)
    }

    class KinematicsCalculator {
      +ComputePositions()
      +ComputeVelocity()
      +ComputeCenterOfGravity()
    }

    class PendulumParameters {
      +double Length1M
      +double Length2M
      +double Mass1Kg
      +double Mass2Kg
      +double Angle1Deg
      +double Angle2Deg
      +double Damping
    }

    class PendulumState {
      +double Theta1Rad
      +double Theta2Rad
      +double Omega1RadS
      +double Omega2RadS
      +double ElapsedTime
    }

    class PendulumCanvasControl {
      +Render(PendulumState state, PendulumParameters parameters)
      +OnResize()
    }

    class GaugeViewModel {
      +double Minimum
      +double Maximum
      +double Value
      +double Percentage
    }

    MainViewModel "1" *-- "2" PendulumPanelViewModel
    MainViewModel "1" *-- "1" SimulationEngine
    SimulationEngine "1" *-- "2" DualPendulumModel
    DualPendulumModel "1" *-- "1" PendulumParameters
    DualPendulumModel "1" *-- "1" PendulumState
    DualPendulumModel "1" *-- "1" PendulumSolver
    DualPendulumModel "1" *-- "1" KinematicsCalculator
    PendulumPanelViewModel ..> PendulumCanvasControl
    PendulumPanelViewModel "1" *-- "2" GaugeViewModel
```

## 8. UI Layout

```text
┌──────────────────────── Dual Pendulum ────────────────────────┐
│                                                               │
│  ┌─ Panel 1 ─────────────────┐  ┌─ Panel 2 ───────────────┐  │
│  │                           │  │                         │  │
│  │      Pendulum canvas      │  │     Pendulum canvas     │  │
│  │                           │  │                         │  │
│  │  Angle: [read-only]       │  │ Angle: [read-only]      │  │
│  │  Height: [read-only]      │  │ Height: [read-only]     │  │
│  │  [Second arm]             │  │ [Second arm]            │  │
│  └───────────────────────────┘  └─────────────────────────┘  │
│                                                               │
│  ┌─ Selected Pendulum ──────┐  ┌─ Common Controls ────────┐  │
│  │ H speed [value][gauge]    │  │ [Start/Stop] [Reset]     │  │
│  │ V speed [value][gauge]    │  │ Time scale: [-][×][+]   │  │
│  │ FPS: [value]              │  │ Length 1/2: [-][mm][+]   │  │
│  │                           │  │ Weight 1/2: [-][kg][+]   │  │
│  │                           │  │ Angle: [-][°][+]         │  │
│  └───────────────────────────┘  │ Delta: [-][value][+]     │  │
│                                 │ Apply delta to: [list]   │  │
│                                 │ Damping: [-][value][+]   │  │
│                                 │ [Gauges] [Color by speed]│  │
│                                 └──────────────────────────┘  │
└───────────────────────────────────────────────────────────────┘
```

Each panel has its own second-arm toggle. Lock controls, in-canvas angle/height overlays, and the selected-height display in the common controls are intentionally absent.

## 9. Controls and Validation

### Editable inputs
- Simulation playback multiplier.
- Length 1 and length 2 in mm.
- Weight 1 and weight 2 in kg.
- One common starting angle in degrees for both arms.
- Delta value.
- Damping.

### Numeric steppers
- Add minus and plus buttons to every editable input.
- Support keyboard arrow keys for increment/decrement.
- Use explicit step values per control.
- Typed values apply on Enter or when the field loses focus, then are clamped to the defined bounds.
- Out-of-range values are limited to the nearest allowed value; text that is not a number is refused. Either case highlights the field and shows a message beside the Start and Reset buttons.

Recommended initial ranges:
- Time scale: 0.1×–4.0×, default 1.0×, step 0.1×.
- Length: 10–2000 mm.
- Weight: 0.001–100 kg.
- Angles: −180° to 180°.
- Delta: positive or negative; resulting panel-2 lengths and weights have minimum values as described above.
- Damping: angular-velocity damping rate from 0 to 20 s^-1.

### Read-only outputs
- Pendulum 1 angle.
- Pendulum 1 height above the pivot.
- Pendulum 2 angle, if second-arm controls require it.
- Selected panel upper-bob horizontal velocity.
- Selected panel upper-bob vertical velocity.
- Rendered FPS.

All controls receive tooltips explaining units, behavior, and keyboard operation.

## 10. Toggles
- Second pendulum arm on/off.
- Gauges on/off.
- Pendulum color by speed on/off.

When color-by-speed is enabled:
- Map absolute or magnitude-based COM speed to a bounded gradient.
- Show a gradient legend in the lower-right corner of each canvas while the option is on.
- Preserve the selected pendulum visual treatment.

## 11. Rendering
- Draw a fixed pivot, arm segments, joints, and mass discs.
- Draw both mass discs with radius proportional to the cube root of weight using the same scale in each panel (15 pixels at 1 kg), limited to between 3 pixels and 20% of the smaller canvas dimension.
- Clip all drawing to the canvas. Arms that swing far above the pivot can leave the visible area.
- Scale millimeter lengths to fit the available canvas.
- Preserve aspect ratio and avoid visual distortion after resize.
- Recalculate scale when window or DPI changes.
- Highlight the selected panel with a clear border.
- Hide the lower arm and joint in upper-arm-only mode.
- Optionally draw a short motion trail, but exclude it from initial scope unless requested.

## 12. Validation and Testing

### Unit tests
- Small-angle approximation matches pendulum behavior.
- Zero-friction energy remains bounded and does not drift excessively.
- Equal starting parameters produce identical states until a delta is applied.
- Upper-arm-only modes match their expected equations.
- Unit conversion between mm, m, degrees, and radians is correct.

### Integration tests
- `Start`, `Stop`, and `Reset` maintain the intended state.
- Delta affects the selected parameter on panel 2 only.
- Physics advance remains stable across playback-speed behavior.
- Frame rendering remains responsive while physics runs.
- Invalid text input cannot corrupt simulation state.

### Manual checks
- Window resize at small and large sizes.
- DPI scaling on an external monitor.
- Tooltips and keyboard controls.
- Second-arm toggles.
- Gauge visibility and speed coloring.
- FPS readout stability.

## 13. Implementation Steps
1. Create the WPF solution and project structure.
2. Add MVVM and dependency infrastructure.
3. Implement immutable parameter and runtime state types.
4. Implement fixed-step simulation and SI unit conversion.
5. Implement full and upper-arm-only models.
6. Implement kinematics and selected-panel telemetry.
7. Implement the render loop and custom canvas control.
8. Build the main window and responsive layout.
9. Add common controls, numeric steppers, validation, and tooltips.
10. Add gauges and selected-panel behavior.
11. Add tests and tune stability.
12. Add final documentation and run manual UX checks.

## 14. Explicitly Out of Scope for the First Version
- 3D rendering.
- Audio or haptic output.
- Export to video or scientific data files.
- Preset library and saved sessions.
- Network synchronization.
- Multiple linked pendulum chains beyond two arms.
- Scientific uncertainty analysis.
