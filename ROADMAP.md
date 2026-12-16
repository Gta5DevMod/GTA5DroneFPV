# GTA5DroneFPV — Project Roadmap & Agent Handoff

This document tracks the architecture, implemented features, controls, mission roster, physics design, and planned milestones for **GTA5DroneFPV** so any developer or agent can jump in immediately without losing context.

## Build, Test & Compatibility Rules

- **Target:** Standalone GTA V Story Mode mod (`ScriptHookVDotNet3.dll`, .NET Framework 4.8).
- **Language Constraint:** Strict **C# 5** (`-langversion:5` enforced by `build-linux.sh` and `tests/run-tests.sh`).
  - No string interpolation (`$""`), no null-conditional (`?.`), no expression-bodied members (`=>`), no `nameof(...)`, no ValueTuples.
  - Never name a method `Resume` on the `Script` class (clashes with SHVDN3).
- **Output Artifacts:** `bin/GTA5DroneFPV.dll`, `GTA5DroneFPV.ini`, `fonts/Orbitron.ttf` (+ `Orbitron-OFL.txt`).
- **Testing:** Pure C# 5 unit test suite in `tests/DroneTests.cs` (`tests/run-tests.sh`) — must pass with `failures: 0` before installing or committing.
- **License & Privacy:** CC BY-NC-SA 4.0 (`LICENSE`). Keep repo free of local paths, personal names, emails, or external credits.
- **Never overwrite user `.save` or `.ini` files** when installing updates, and never install while GTA V is running.

---

## Architecture Overview (`src/`)

| File | Responsibility |
| --- | --- |
| `DroneScript.cs` | SHVDN3 `Script` entry point, `F11` / `LB + D-pad Left` menu opener, save/log lifecycle. |
| `DroneMath.cs` | Pure C# 5 `Vec3`, `Quat` (zero gimbal lock), 3D FPV screen projection, rate math (`Actual` / `Betaflight` / `KISS`, `Throttle Mid/Expo`). |
| `DronePhysics.cs` | 240+ Hz 6-DoF Euler flight physics, Quad-X mixer, BLDC lag, prop pitch/damage, anisotropic drag + Air Grip + Frame Lift, Ground Effect, Propwash, 1S/4S/6S LiPo sim, Overdrive boost, Cruise Lock, AI Target Follow, Gimbal hover/nudge, CCIP bomb prediction, disarmed ground friction. |
| `DroneSettings.cs` | Airframe classes, modes, tracks, payloads, vision modes, INI/SaveFile persistence, defaults (`Free Roam Unlimited` + `Battery OFF` + `Tracer Cannon`). |
| `DroneCourses.cs` | 11 curated & dynamic tracks across San Andreas, 3-Lap MultiGP Race, 20 Hz Nemesis Ghost recording/playback, 6-Module Training Curriculum. |
| `DroneMissions.cs` | Pure C# 5 Tactical Mission specs, runtime state, countdown timers, `S / A / B / C` grading, and personal-best save keys. |
| `DroneMissionWorld.cs` | Live GTA V world spawners, wanted-star immunity, remote pilot protection, night shift/restore, objective evaluators, target markers & nav arrows, full entity cleanup. |
| `DroneWorld.cs` | Live quaternion entity sync (`SET_ENTITY_QUATERNION`, `SET_ENTITY_COORDS_NO_OFFSET`), `HARD_ATTACH_CAM_TO_ENTITY`, collision & vehicle roof guard, payloads, AI Cam detection, C4 Nadir Radar scanner, optical zoom (`1x–8x`), input handling. |
| `DroneHud.cs` | Sim Lab HUD, 360° Artificial Horizon, 3D Target/Gate Nav Arrow, Stick Visualizer + Quad-X Mixer, C4 Nadir Bomb Radar Mini-Map, Clean HUD Mode, Tactical Dispatch Banner & After-Action Report. |
| `DroneMenu.cs` | Dark/neon-green Omarchy Menu (`F11`): streamlined 4-row Main Menu (`Launch FPV Drone`, `Missions >`, `Training >`, `Configuration >`) and dedicated 7-row In-Flight Pause Menu (`Resume Flight`, `Missions >`, `Quick Payload`, `Reset to Start Pad`, `Training >`, `Configuration >`, `Recall Drone & Exit`). |
| `PromptBox.cs` / `Notices.cs` / `SimpleMenu.cs` / `Theme.cs` / `UiArt.cs` / `Input.cs` / `SaveFile.cs` / `Icons.cs` | Shared UI framework with cross-mod `GTA5DEV_NOTICE_S0_V1` stacking and `GTA5DEV_ACTIVE_MENU` focus coordination. |

---

## Current Controls Reference (Xbox Controller — Mode 2 Default)

| Action | Xbox Controller (Mode 2) | Keyboard / Mouse |
| --- | --- | --- |
| Open Menu (on foot / in flight) | `Hold LB + D-pad Left` / `D-pad Up` | `F11` |
| Arm / Kill Motors | `Hold LS Down + Right` / `Hold LB (0.5s)` or `LS Down + Left` | `S + D` / `S + A` |
| Flight | `LS` Thr/Yaw, `RS` Pitch/Roll | `W/S/A/D` + `Arrows / Mouse` |
| Overdrive Pursuit Boost (`220+ MPH`) | `Hold LT` (analog) | `Hold Left Shift` |
| Fire / Drop Equipped Payload | `RT` | `Left Click` / `Space` |
| FPV/Chase Toggle & Gimbal Belly Cam | `Tap RB` / `Hold RB + RS` (`D-pad` micro-nudges hover!) | `Tap V` / `Hold V + Mouse` (`IJKL` nudge) |
| Optical Camera Zoom (`1x → 2x → 4x → 8x`) | `Tap A` | `Z` |
| Night Vision / Thermal FLIR | `D-pad Right` | `N` |
| Cruise / Autopilot Speed Lock | `L3` (Click Left Stick) | `C` |
| AI Cam / Lock & Follow / Recall Exit | `Tap B` / `Tap LB` / `Hold B (0.55s)` | `T` / `G` / `Hold Esc` |
| Unstick Flip / Reset Pad | `Tap X` / `Hold X (0.60s)` | `Tap R` / `Hold R` |
| Cycle Flight Mode (`ACRO/HORIZON/ANGLE`) | `Y` | `Tab` |
| Toggle Sticks / Clean HUD Mode | `Tap D-pad Down` / `Hold D-pad Down (0.45s)` | `Tap M` / `Hold M` |

*(Note: Menyoo gamepad bindings should stay off `RB + D-pad` — e.g. Spooner unbound `-1`, Menyoo on `R3 + D-pad Left`.)*

---

## Completed Milestones

- [x] **Core FPV Sim Lab:** 240+ Hz 6-DoF quaternion flight engine, 5 airframes (`5" Pro Race 6S`, `5" Freestyle 6S`, `3.5" Sub-250 4S`, `65mm Whoop 1S`, `Heavy-Lift Cargo 8S Winch`), Betaflight/Actual/KISS rates, 11 San Andreas tracks, 3-Lap MultiGP Race, 20 Hz Nemesis Ghost, 6-Module Training Lab, `Free Roam Unlimited`.
- [x] **Tactical Sandbox Suite:** Payloads (`FPV Tracer Cannon`, `C4 Bomb Drop` + live **45m Nadir Bomb Radar & 3D CCIP Ring**, `FPV Impact Warhead`), **AI Cam** (Green = Civ/Wildlife, **Blue = Friendly Police/SWAT/Military**, Red = Armed/Hostile, Cyan = Pilot/Vehicles) + **`LB` Autonomous Target Lock & Follow**, **Night Vision & Thermal FLIR**, **Optical Zoom (`1x–8x`)**, **Overdrive Boost**, **Cruise Lock**, **Gimbal Belly Cam + D-pad Hover Nudge**, **Clean HUD Mode**, **Disarmed Ground Friction & Upright Settle**, and **Pure-Physics Vehicle Roof Landings (solid roof guard with zero magnetic snap)**.
- [x] **16 Tactical Operations (Waves 1, 2 & 3 — Dry-Land Ped Verified & Scaled Difficulty):**
  - *LSPD / SWAT (8):* (1) Code 3 Pursuit Overwatch, (2) Nighttime Thermal SAR, (3) SWAT Barricaded Suspects (8 hostiles), (4) Undercover Tracker Drop (non-snapping roof landing), (8) Mile High Tower Siege (12 mercs up to 304m crane), (9) Highway 100 MPH Interceptor, (13) Maze Bank Skyline Siege (12 mercs up to 326m helipad), (14) Freeway Supercar Pack (4 supercars).
  - *Military Ops (8):* (5) Armored Convoy Ambush (C4), (6) Night Radar Strike (Warhead), (7) Rooftop Sniper Suppression (8 gunmen), (10) Pacific Smuggler Boat Raid, (11) Airspace Intercept (Choppers), (12) Blackout Airfield Blitz (10 guards), (15) High-Speed Boss Convoy, (16) Oilfield & Refinery Siege (12 mercs + 3 tankers).
- [x] **Heavy-Lift Cargo Drone (`8S Winch`) & 5 Delivery Contracts (`F11` → `Delivery Missions >`):**
  - Motorized `1.2m–8.5m` steel cable winch (`src/DroneDeliveryWorld.cs`), taut 3D cable line + pendulum-damped cargo crate prop, physical lifted cargo mass, fragile landing grading, and 5 contracts: (1) Downtown Skyscraper Express, (2) Port Container Crane Transfer, (3) Mount Chiliad Medical Airlift, (4) Offshore Yacht Supply Drop, (5) City Multi-Drop Rush (3 crates).

---

## Future Ideas / Open Backlog

- Optional real RC radio (USB HID / OpenTX / EdgeTX joystick) calibration wizard.
- Additional Delivery Contracts (e.g., Hospital Helipad Organ Relay, Moving Cargo Train Drop, Night Searchlight Supply).
- Custom in-game Track / Mission Waypoint Editor.
