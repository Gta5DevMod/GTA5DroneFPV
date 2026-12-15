# GTA5DroneFPV

Standalone GTA V Story Mode FPV Racing & Freestyle Drone Simulation Lab.

## Highlights

- **240+ Hz 6-DoF Aerodynamic Physics:** Unit-quaternion rigid-body Euler dynamics with zero gimbal lock (`SET_ENTITY_QUATERNION` + `HARD_ATTACH_CAM_TO_ENTITY`) for smooth 360° backflips, frontflips, barrel rolls, split-S dives, powerloops, and Matty flips.
- **Quad-X Mixer & BLDC Propulsion:** Individual `M1–M4` motor mixing with toggleable Betaflight Airmode, first-order BLDC motor/prop lag, and explicit **Propeller Pitch & Blade Inertia** modeling (top speed, low-end throttle resolution, and amp draw).
- **Locked-In Aerodynamics:** Body-frame anisotropic Air Drag, rotor-disk **Air Grip / Corner Bite**, **Frame Lift / Downforce**, Ground Effect (<1.2m), and vortex-ring Propwash turbulence.
- **Electrical & Damage Modeling:** Real `1S / 4S / 6S` LiPo telemetry (per-cell voltage, internal-resistance sag, Amps, mAh, toggleable ON/OFF for endless practice) and optional Prop Damage on hard impacts.
- **Betaflight PID & All 3 Rate Systems:** PID rate controller with I-term Relax, filtered D-on-measurement, and Feedforward, plus exact **Actual Rates**, **Betaflight Rates**, **KISS Rates**, and **Throttle Mid / Expo**.
- **4 Pro-Tuned Airframes:** `5" Pro Race (6S)`, `5" Freestyle (6S)`, `3.5" Sub-250 Freestyle (4S)`, and `65mm Tiny Whoop (1S)`.
- **6 Modes & 11 Tracks Across San Andreas:** Freestyle, **Free Roam (Unlimited Range — take off where you stand)**, **Tactical Missions (12 Police/SWAT & Military Ops)**, 3-Lap MultiGP Race (`3-2-1-GO`, Holeshot, splits, Race Summary), Time Trial + **20 Hz Nemesis Ghost Drone**, and a **6-Module Educational Flight Training Curriculum** across LSIA Runway Pro Circuit, LS River Concrete Canal, Bando / Industrial Port Yard, Sandy Shores Airfield, McKenzie Field / Grapeseed, Redwood Lights Dirt Track, RON Alternates Wind Farm, Mount Chiliad Summit & Ridge, Galileo Observatory & Hills, Del Perro Pier & Vespucci Coast, and Dynamic Track (spawn anywhere).
- **12 Police / SWAT & Military Special Ops Missions (`F11` → `Tactical Missions >`):**
  - *LSPD / SWAT (6 Ops):* **1. Code 3 Pursuit Overwatch**, **2. Nighttime Thermal SAR**, **3. SWAT Barricaded Suspects**, **4. Undercover Tracker Perch** (silent moving-SUV roof landing & motor-kill upload), **8. Mile High Tower Siege** (vertical multi-floor assault up the Downtown construction skyscraper to the 304m crane while sparing hostages), **9. Highway 100 MPH Interceptor** (dual-supercar high-speed chase).
  - *Military Special Ops (6 Ops):* **5. Armored Convoy Ambush (C4)**, **6. Night Radar Strike (FPV Impact Warhead)**, **7. Rooftop Sniper Suppression (CAS)**, **10. Pacific Smuggler Boat Raid** (night over-water FLIR C4 run), **11. Airspace Intercept (Choppers)** (3D air-to-air helicopter hunt), **12. Blackout Airfield Blitz** (2-stage night runway raid).
  - Includes on-duty wanted immunity & remote pilot protection, automatic night shift/restore for NVG/FLIR ops, live mission countdown timers on high-stakes ops, `Iconic Map Spot` vs `Nearby (Here)` spawn toggle, Tactical Dispatch HUD + 3D Target Nav Arrow, and saved `S / A / B / C` After-Action ranks.
- **Sim Lab HUD:** Edge-of-screen 3D Gate Navigation Arrow, top-left Race/Lap/Holeshot stack, 360° quaternion Artificial Horizon, toggleable Twin-Gimbal Stick Visualizer & 4-Motor Mixer bars, per-cell V/Amps/mAh, and ELRS 250Hz LQ/RSSI.
- **Sandbox & Tactical Features:** Land and perch smoothly on parked or moving vehicles, **Overdrive Pursuit Boost (`LT` / `Shift`)**, **Night Vision & Thermal FLIR (`D-pad Right` / `N`)**, **Optical Camera Zoom `1x/2x/4x/8x` (`A` / `Z`)**, **Cruise / Speed Lock (`L3` / `C`)**, **Gimbal Pan/Tilt Belly Camera (`Hold RB`) with D-pad Precision Hover Nudge**, **AI Cam** with green/blue/red/cyan bounding boxes and **`LB` Autonomous Target Lock & Follow**, **Clean HUD Mode (`Hold D-pad Down` / `Hold M`)**, and selectable **Tactical Payloads** (`FPV Tracer Cannon`, `C4 Bomb Drop` with live **Top-Down Nadir Bomb Radar + 3D CCIP Ground Impact Ring**, `FPV Impact Warhead`).

## Controls

| Action | Keyboard / Mouse | Controller |
| --- | --- | --- |
| Open FPV Lab Menu | `F11` *(configurable in `GTA5DroneFPV.ini`)* | `Hold LB + D-pad Left` |
| Arm / Kill Motors | Hold `S + D` (Arm) / `S + A` (Kill Motors) | Hold `LS Down + Right` (Arm) / **Hold `LB` (0.5s)** or `LS Down + Left` (Kill Motors) |
| Overdrive Pursuit Boost | Hold `Left Shift` | Hold **`LT`** (Mode 2, analog) |
| Night Vision / Thermal (FLIR) | `N` | **`D-pad Right`** |
| Cruise / Autopilot Lock | `C` | **`L3`** (Left Stick Click) |
| Flight (Mode 2) | `W/S` Thr, `A/D` Yaw, `Arrows / Mouse` Pitch & Roll | `LS` Thr/Yaw, `RS` Pitch/Roll |
| Flight (Triggers Easy) | Same as above | `RT/LT` Up/Down, `LS` Pitch/Roll, `RS` Yaw (`L3`: Cruise/Kill) |
| Cycle Flight Mode | `Tab` | `Y / Triangle` |
| Toggle FPV/Chase / Gimbal + Nudge | **Tap `V`** (Toggle) / **Hold `V`** + Mouse (`IJKL`: Nudge) | **Tap `RB`** (Toggle) / **Hold `RB`** + `RS` (**D-pad**: Hover Nudge) |
| Optical Camera Zoom (`1x–8x`) | **`Z`** | **`A`** |
| Unstick Flip / Reset Pad | **Tap `R`** (Flip) / **Hold `R`** (Reset) | **Tap `X`** (Flip Over) / **Hold `X`** (Reset Pad) |
| Fire / Drop Equipped Payload | `Left Click` / `Space` | **`RT`** (Mode 2) / **`LB`** (Triggers Easy) |
| Sticks / Clean HUD Mode | **Tap `M`** (Sticks) / **Hold `M`** (Clean HUD) | **Tap `D-pad Down`** (Sticks) / **Hold `D-pad Down`** (Clean HUD) |
| Open Lab Menu in Flight | `F11` | `D-pad Up` |
| AI Cam / Lock & Follow / Exit | **`T`** (AI Cam) / **`G`** (Lock Target) / **Hold `Esc`** (Exit) | **Tap `B`** (AI Cam) / **`LB`** (Lock & Follow) / **Hold `B`** (Exit) |

## Requirements & Install

Requires ScriptHookV and ScriptHookVDotNet (v3) in GTA V Story Mode.
Copy to your GTA V `scripts/` folder:

- `bin/GTA5DroneFPV.dll` → `scripts/GTA5DroneFPV.dll`
- `GTA5DroneFPV.ini` → `scripts/GTA5DroneFPV.ini`
- `fonts/Orbitron.ttf` + `fonts/Orbitron-OFL.txt` → `scripts/GTA5DroneFPV/fonts/`

## License

Licensed under [CC BY-NC-SA 4.0](LICENSE).
The Orbitron font is distributed under the SIL Open Font License (`fonts/Orbitron-OFL.txt`).
