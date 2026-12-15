# GTA5DroneFPV

Standalone GTA V Story Mode FPV Racing & Freestyle Drone Simulation Lab.

## Highlights

- **240+ Hz 6-DoF Aerodynamic Physics:** Unit-quaternion rigid-body Euler dynamics with zero gimbal lock (`SET_ENTITY_QUATERNION` + `HARD_ATTACH_CAM_TO_ENTITY`) for smooth 360° backflips, frontflips, barrel rolls, split-S dives, powerloops, and Matty flips.
- **Quad-X Mixer & BLDC Propulsion:** Individual `M1–M4` motor mixing with toggleable Betaflight Airmode, first-order BLDC motor/prop lag, and explicit **Propeller Pitch & Blade Inertia** modeling (top speed, low-end throttle resolution, and amp draw).
- **Locked-In Aerodynamics:** Body-frame anisotropic Air Drag, rotor-disk **Air Grip / Corner Bite**, **Frame Lift / Downforce**, Ground Effect (<1.2m), and vortex-ring Propwash turbulence.
- **Electrical & Damage Modeling:** Real `1S / 4S / 6S` LiPo telemetry (per-cell voltage, internal-resistance sag, Amps, mAh, toggleable ON/OFF for endless practice) and optional Prop Damage on hard impacts.
- **Betaflight PID & All 3 Rate Systems:** PID rate controller with I-term Relax, filtered D-on-measurement, and Feedforward, plus exact **Actual Rates**, **Betaflight Rates**, **KISS Rates**, and **Throttle Mid / Expo**.
- **4 Pro-Tuned Airframes:** `5" Pro Race (6S)`, `5" Freestyle (6S)`, `3.5" Sub-250 Freestyle (4S)`, and `65mm Tiny Whoop (1S)`.
- **5 Modes & 11 Tracks Across San Andreas:** Freestyle, **Free Roam (Unlimited Range — take off where you stand)**, 3-Lap MultiGP Race (`3-2-1-GO`, Holeshot, splits, Race Summary), Time Trial + **20 Hz Nemesis Ghost Drone**, and a **6-Module Educational Flight Training Curriculum** across LSIA Runway Pro Circuit, LS River Concrete Canal, Bando / Industrial Port Yard, Sandy Shores Airfield, McKenzie Field / Grapeseed, Redwood Lights Dirt Track, RON Alternates Wind Farm, Mount Chiliad Summit & Ridge, Galileo Observatory & Hills, Del Perro Pier & Vespucci Coast, and Dynamic Track (spawn anywhere).
- **Sim Lab HUD:** Edge-of-screen 3D Gate Navigation Arrow, top-left Race/Lap/Holeshot stack, 360° quaternion Artificial Horizon, toggleable Twin-Gimbal Stick Visualizer & 4-Motor Mixer bars, per-cell V/Amps/mAh, and ELRS 250Hz LQ/RSSI.

## Controls

| Action | Keyboard / Mouse | Controller |
| --- | --- | --- |
| Open FPV Lab Menu | `F11` *(configurable in `GTA5DroneFPV.ini`)* | `Hold LB + D-pad Left` |
| Arm Motors (when Disarmed) | Hold `S + D` | Hold Left Stick `Down + Right` |
| Flight (Mode 2) | `W/S` Thr, `A/D` Yaw, `Arrows / Mouse` Pitch & Roll | `LS` Thr/Yaw, `RS` Pitch/Roll |
| Flight (Triggers Easy) | Same as above | `RT/LT` Up/Down, `LS` Pitch/Roll, `RS` Yaw |
| Cycle Flight Mode | `Tab` | `Y / Triangle` |
| Toggle FPV / Chase Cam | `V` | `RB` |
| Turtle Mode (inverted) / Reset Pad | `R` | `X / Square` |
| Toggle Stick Visualizer & Mixer | `M` | `D-pad Down` |
| Open Lab Menu in Flight | `F11` | `D-pad Up` |
| Exit Drone Flight | `Esc` / `Backspace` | `B / Circle` |

## Requirements & Install

Requires ScriptHookV and ScriptHookVDotNet (v3) in GTA V Story Mode.
Copy to your GTA V `scripts/` folder:

- `bin/GTA5DroneFPV.dll` → `scripts/GTA5DroneFPV.dll`
- `GTA5DroneFPV.ini` → `scripts/GTA5DroneFPV.ini`
- `fonts/Orbitron.ttf` + `fonts/Orbitron-OFL.txt` → `scripts/GTA5DroneFPV/fonts/`

## License

Licensed under [CC BY-NC-SA 4.0](LICENSE).
The Orbitron font is distributed under the SIL Open Font License (`fonts/Orbitron-OFL.txt`).
