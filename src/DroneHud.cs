// GTA5DroneFPV - 1-to-1 VelociDrone / Betaflight Sim Lab HUD:
// Edge-of-screen 3D Gate Navigation Arrow, top-left Race/Lap/Holeshot stack, true 360-degree quaternion
// Artificial Horizon, toggleable Twin-Gimbal Stick Visualizer + 4-Motor Quad-X Mixer bars, per-cell LiPo
// voltage/Amps/mAh, ELRS 250Hz LQ/RSSI, Training Lab card, and MultiGP Race Summary.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Drawing;
using System.Globalization;
using GTA;
using GTA.Math;

namespace GTA5DroneFPV
{
    public partial class DroneScript
    {
        private void DrawDroneHud(Vector3 pilotPos, float distMeters, bool pad)
        {
            Color hud = Color.FromArgb(235, 235, 255, 240);
            Color hudGreen = Theme.Neon;

            // Clean / Minimalist HUD Mode (Hold D-pad Down / Hold M):
            // Strips all outer panels, keeping ONLY Crosshair + Artificial Horizon + AI Cam (Tap B/T) + active hold bars!
            if (cleanHudMode)
            {
                if (aiVisionEnabled)
                    DrawAiVisionOverlay(pad);

                Screen.Box(631f, 359f, 7f, 2f, hudGreen);
                Screen.Box(642f, 359f, 7f, 2f, hudGreen);
                Screen.Box(639f, 351f, 2f, 7f, hudGreen);
                Screen.Box(639f, 362f, 2f, 7f, hudGreen);

                DrawQuaternionHorizon();
                DrawHoldProgressBars(pad);
                return;
            }

            // Subtle FPV goggle vignette borders
            Color vig = Color.FromArgb(135, 4, 8, 6);
            Screen.Box(0f, 0f, 1280f, 18f, vig);
            Screen.Box(0f, 702f, 1280f, 18f, vig);
            Screen.Box(0f, 18f, 16f, 684f, vig);
            Screen.Box(1264f, 18f, 16f, 684f, vig);

            // Corner goggle brackets
            Color bracket = Color.FromArgb(170, 0, 255, 65);
            DrawCornerBracket(30f, 30f, 1f, 1f, bracket);
            DrawCornerBracket(1250f, 30f, -1f, 1f, bracket);
            DrawCornerBracket(30f, 690f, 1f, -1f, bracket);
            DrawCornerBracket(1250f, 690f, -1f, -1f, bracket);

            // VTX static interference on impact or low signal
            if (droneSim.StaticIntensity > 0.06f)
            {
                droneStaticSeed = unchecked(droneStaticSeed * 1664525 + 1013904223);
                int bars = 3 + (int)(droneSim.StaticIntensity * 12f);
                int alpha = Math.Min(190, (int)(droneSim.StaticIntensity * 200f));
                for (int i = 0; i < bars; i++)
                {
                    droneStaticSeed = unchecked(droneStaticSeed * 1664525 + 1013904223);
                    float yBar = Math.Abs(droneStaticSeed % 680) + 18f;
                    float hBar = 2f + Math.Abs((droneStaticSeed >> 8) % 9);
                    Screen.Box(16f, yBar, 1248f, hBar, Color.FromArgb(alpha, 200, 255, 220));
                }
            }

            // AI Cam Target Detection Overlay (drawn behind main HUD readouts)
            if (aiVisionEnabled)
                DrawAiVisionOverlay(pad);

            // Center FPV crosshair
            Screen.Box(631f, 359f, 7f, 2f, hudGreen);
            Screen.Box(642f, 359f, 7f, 2f, hudGreen);
            Screen.Box(639f, 351f, 2f, 7f, hudGreen);
            Screen.Box(639f, 362f, 2f, 7f, hudGreen);

            // True 360-degree quaternion Artificial Horizon
            DrawQuaternionHorizon();

            // Edge-of-screen 3D Navigation Arrow (VelociDrone gate arrow OR Tactical Ops target arrow!)
            if (session.HasActiveTargetGate)
            {
                DrawTargetNavArrow(session.ActiveTargetGatePos, "G" + (session.GateIndex + 1), Theme.Neon);
            }
            else if (IsTacticalOpsActive)
            {
                Vec3 mTarget;
                string mTag;
                if (TryGetMissionNavTarget(out mTarget, out mTag))
                {
                    Color navCol = mission.Spec != null && mission.Spec.Id == TacticalMissionId.ThermalSar ? Theme.Cyan : Theme.Amber;
                    DrawTargetNavArrow(mTarget, mTag, navCol);
                }
            }
            else if (IsDeliveryOpsActive)
            {
                Vec3 dTarget;
                string dTag;
                if (TryGetDeliveryNavTarget(out dTarget, out dTag))
                {
                    Color navCol = delivery.HoldingPackage ? Theme.Neon : Theme.Amber;
                    DrawTargetNavArrow(dTarget, dTag, navCol);
                }
            }

            // Top-Left Stack: Airframe, Mode, Uptilt/FOV, and Race / Lap / Holeshot telemetry
            DrawTopLeftStack(hud, hudGreen);

            // Top-Center: Home arrow in Freestyle OR Training Lab Step Card OR Split Delta Banner
            DrawTopCenterBar(pilotPos, distMeters, hud, hudGreen);

            // Top-Right: ELRS 250Hz LQ / RSSI + Nemesis Ghost / PB info
            DrawTopRightStack(hud, hudGreen);

            // Center Banners: Countdown, Race Summary, Disarmed / Pre-Arm, Turtle Mode, Alerts
            DrawCenterBanners(pad, hudGreen);

            // Bottom-Left: Per-Cell LiPo Voltage, Pack V, Live Amps, mAh, Battery Sim status, Timer, Throttle %
            DrawBottomLeftBattery(hud, hudGreen);

            // Bottom-Right: AGL Altitude, MPH, Gyro Rates, Prop Health
            DrawBottomRightTelemetry(hud, hudGreen);

            // Live Heads-Up Top-Down C4 Bomb Sight Mini-Map whenever C4 Bomb Drop is equipped!
            if (settings.Payload == DronePayloadMode.BombDrop && bombSightValid)
                DrawBombSightMiniMap(pad);

            // Toggleable Twin-Gimbal Stick Visualizer + 4-Motor Quad-X Mixer Bars
            if (settings.HudStyle == DroneHudStyle.SimLab && settings.ShowStickVisualizer)
            {
                DrawStickVisualizer(332f, 558f, droneVisLeftX, droneVisLeftY,
                    settings.ControllerLayout == DroneControllerLayout.Mode2 ? "THR/YAW" : "PIT/ROL");
                DrawStickVisualizer(864f, 558f, droneVisRightX, droneVisRightY,
                    settings.ControllerLayout == DroneControllerLayout.Mode2 ? "PIT/ROL" : "THR/YAW");
                DrawMotorMixerBars(556f, 566f);
            }

            // Bottom-Center compact key/button strip
            DrawBottomControlStrip(pad);
        }

        private void DrawTopLeftStack(Color hud, Color hudGreen)
        {
            bool showRaceStack = session.Mode == DroneSessionMode.MultiGpRace || session.Mode == DroneSessionMode.TimeTrialGhost;
            float boxH = showRaceStack ? 104f : 56f;
            Screen.Box(38f, 36f, 316f, boxH, Color.FromArgb(95, 8, 14, 11));
            Screen.Box(38f, 36f, 3f, boxH, hudGreen);

            Color modeCol = droneSim.FlightMode == DroneFlightMode.Acro ? Color.Orange
                : droneSim.FlightMode == DroneFlightMode.Horizon ? Color.DeepSkyBlue
                : hudGreen;

            Screen.Text(droneSim.Spec.ShortTag + "   " + settings.PropPitchInch.ToString("0.0", CultureInfo.InvariantCulture) + "\"",
                48f, 40f, 0.24f, Color.Silver, false);
            Screen.Text(droneSim.FlightModeShort, 48f, 60f, 0.30f, modeCol, true);
            string camTxt = droneSim.CameraMode == DroneCameraMode.Fpv
                ? (zoomIndex > 0
                    ? ("FPV " + ((int)droneSim.CameraUptiltDeg).ToString(CultureInfo.InvariantCulture) + "°  " + ((int)ZoomLevels[zoomIndex]).ToString(CultureInfo.InvariantCulture) + "x ZOOM")
                    : ("FPV " + ((int)droneSim.CameraUptiltDeg).ToString(CultureInfo.InvariantCulture) + "° / " + ((int)droneSim.CameraFovDeg).ToString(CultureInfo.InvariantCulture) + "°"))
                : "CHASE 3P";
            Screen.Text(camTxt, 148f, 62f, 0.24f, zoomIndex > 0 ? Theme.Cyan : hud, zoomIndex > 0);
            if (droneSim.PropwashLevel > 0.10f)
                Screen.Text("WASH", 295f, 62f, 0.23f, Color.Orange, true);
            else if (visionMode == DroneVisionMode.NightVision)
                Screen.Text("NVG", 295f, 62f, 0.23f, hudGreen, true);
            else if (visionMode == DroneVisionMode.Thermal)
                Screen.Text("FLIR", 295f, 62f, 0.23f, Theme.Amber, true);

            if (showRaceStack)
            {
                Screen.Box(46f, 86f, 298f, 1f, Color.FromArgb(80, 0, 255, 65));
                string lapLabel = session.Mode == DroneSessionMode.MultiGpRace
                    ? ("LAP " + Math.Min(session.CurrentLap, DroneSessionController.RaceTotalLaps) + "/" + DroneSessionController.RaceTotalLaps)
                    : ("LAP " + session.CurrentLap);
                int totalGates = session.Layout != null && session.Layout.Gates != null ? session.Layout.Gates.Length : 0;
                Screen.Text(lapLabel + "   G" + (session.GateIndex + 1) + "/" + totalGates + "   " + DronePhysics.FormatLapTime(session.CurrentLapTime),
                    48f, 92f, 0.27f, hudGreen, true);

                string holeStr = session.HoleshotTime > 0f ? DronePhysics.FormatLapTime(session.HoleshotTime) : "--:--.--";
                string bestStr = session.SavedBestLap > 0f ? DronePhysics.FormatLapTime(session.SavedBestLap) : "--:--.--";
                string subLine = session.Mode == DroneSessionMode.MultiGpRace
                    ? ("HOLE " + holeStr + "   BEST " + bestStr)
                    : ("LAST " + (session.LastLapTime > 0f ? DronePhysics.FormatLapTime(session.LastLapTime) : "--:--.--") + "   PB " + bestStr);
                Screen.Text(subLine, 48f, 116f, 0.22f, Color.Silver, false);
            }
        }

        private void DrawTopCenterBar(Vector3 pilotPos, float distMeters, Color hud, Color hudGreen)
        {
            if (IsDeliveryOpsActive && delivery.IsActive && delivery.Spec != null)
            {
                bool lowTime = delivery.HasTimeLimit && delivery.RemainingSeconds <= 30f;
                Color delCol = lowTime ? Theme.Red : (delivery.HoldingPackage ? hudGreen : Theme.Amber);
                string timeTxt = delivery.HasTimeLimit
                    ? ("TIME LEFT " + DronePhysics.FormatTimer(delivery.RemainingSeconds))
                    : DronePhysics.FormatTimer(delivery.ElapsedSec);
                Screen.Box(380f, 36f, 520f, 70f, Color.FromArgb(110, lowTime ? 28 : 8, 14, 11));
                Screen.Box(380f, 36f, 520f, 2.5f, delCol);
                Screen.Text("CARGO DELIVERY   |   " + timeTxt + (delivery.Spec.IsFragile ? "   [FRAGILE]" : ""),
                    640f, 40f, 0.22f, delCol, true, GTA.UI.Alignment.Center);
                Screen.Text(delivery.ObjectiveText ?? "",
                    640f, 58f, 0.26f, Color.White, true, GTA.UI.Alignment.Center);
                Screen.Text(delivery.SubHint ?? "",
                    640f, 79f, 0.19f, Color.Silver, false, GTA.UI.Alignment.Center);
                Screen.Box(400f, 97f, 480f, 5f, Color.FromArgb(145, 26, 36, 30));
                float fill = DroneMath.Clamp(delivery.StepProgress, 0f, 1f) * 480f;
                if (fill > 1f) Screen.Box(400f, 97f, fill, 5f, delCol);
                return;
            }

            if (IsTacticalOpsActive && mission.IsActive && mission.Spec != null)
            {
                bool isMil = mission.Spec.Branch == "MILITARY OPS";
                bool lowTime = mission.HasTimeLimit && mission.RemainingSeconds <= 30f;
                Color branchCol = lowTime ? Theme.Red : (isMil ? Theme.Amber : Theme.Cyan);
                string timeTxt = mission.HasTimeLimit
                    ? ("TIME LEFT " + DronePhysics.FormatTimer(mission.RemainingSeconds))
                    : DronePhysics.FormatTimer(mission.ElapsedSec);
                Screen.Box(380f, 36f, 520f, 70f, Color.FromArgb(110, lowTime ? 28 : 8, 14, 11));
                Screen.Box(380f, 36f, 520f, 2.5f, branchCol);
                Screen.Text(mission.Spec.Branch + "   |   " + timeTxt,
                    640f, 40f, 0.22f, branchCol, true, GTA.UI.Alignment.Center);
                Screen.Text(mission.ObjectiveText ?? "",
                    640f, 58f, 0.26f, Color.White, true, GTA.UI.Alignment.Center);
                Screen.Text(mission.SubHint ?? "",
                    640f, 79f, 0.19f, Color.Silver, false, GTA.UI.Alignment.Center);
                Screen.Box(400f, 97f, 480f, 5f, Color.FromArgb(145, 26, 36, 30));
                float fill = DroneMath.Clamp(mission.StepProgress, 0f, 1f) * 480f;
                if (fill > 1f) Screen.Box(400f, 97f, fill, 5f, branchCol);
                return;
            }

            if (session.Mode == DroneSessionMode.TrainingLab)
            {
                Screen.Box(400f, 36f, 480f, 68f, Color.FromArgb(105, 8, 14, 11));
                Screen.Box(400f, 36f, 480f, 2f, Theme.Cyan);
                Screen.Text(DroneTracks.TrainingModuleName(session.TrainingModule).ToUpperInvariant(),
                    640f, 40f, 0.24f, Theme.Cyan, true, GTA.UI.Alignment.Center);
                Screen.Text(session.TrainingPrompt ?? "", 640f, 58f, 0.27f, session.TrainingComplete ? hudGreen : Color.White, true, GTA.UI.Alignment.Center);
                Screen.Text(session.TrainingHint ?? "", 640f, 78f, 0.20f, Color.Silver, false, GTA.UI.Alignment.Center);
                // Progress bar
                Screen.Box(420f, 96f, 440f, 5f, Color.FromArgb(140, 26, 36, 30));
                float fill = DroneMath.Clamp(session.TrainingProgress, 0f, 1f) * 440f;
                if (fill > 1f) Screen.Box(420f, 96f, fill, 5f, session.TrainingComplete ? hudGreen : Theme.Cyan);
                return;
            }

            if (session.SplitDeltaBannerTimer > 0f)
            {
                bool ahead = session.LastSplitDelta <= 0f;
                string sign = ahead ? "-" : "+";
                string txt = "GHOST SPLIT  " + sign + Math.Abs(session.LastSplitDelta).ToString("0.00", CultureInfo.InvariantCulture) + "s";
                Screen.Box(510f, 36f, 260f, 34f, Color.FromArgb(190, ahead ? 10 : 60, ahead ? 45 : 14, 16));
                Screen.Text(txt, 640f, 42f, 0.30f, ahead ? hudGreen : Theme.Red, true, GTA.UI.Alignment.Center);
                return;
            }

            if (session.Mode == DroneSessionMode.FreeRoam)
            {
                float homeAng = droneSim.HomeRelativeAngleDeg(new Vec3(pilotPos.X, pilotPos.Y, pilotPos.Z));
                string arrow = Math.Abs(homeAng) < 30f ? "^" : Math.Abs(homeAng) > 150f ? "v" : homeAng > 0f ? "<" : ">";
                string distTxt = distMeters >= 1000f
                    ? (distMeters / 1000f).ToString("0.00", CultureInfo.InvariantCulture) + " km"
                    : ((int)distMeters).ToString(CultureInfo.InvariantCulture) + "m";
                Screen.Box(495f, 36f, 290f, 34f, Color.FromArgb(165, 8, 14, 11));
                Screen.Text("FREE ROAM   " + arrow + " " + distTxt,
                    640f, 42f, 0.28f, Theme.Cyan, true, GTA.UI.Alignment.Center);
            }
            else if (session.Mode == DroneSessionMode.Freestyle)
            {
                float homeAng = droneSim.HomeRelativeAngleDeg(new Vec3(pilotPos.X, pilotPos.Y, pilotPos.Z));
                string arrow = Math.Abs(homeAng) < 30f ? "^" : Math.Abs(homeAng) > 150f ? "v" : homeAng > 0f ? "<" : ">";
                Screen.Box(530f, 36f, 220f, 34f, Color.FromArgb(165, 8, 14, 11));
                Screen.Text(arrow + " HOME  " + ((int)distMeters).ToString(CultureInfo.InvariantCulture) + "m",
                    640f, 42f, 0.30f, distMeters > 520f ? Color.Orange : hud, true, GTA.UI.Alignment.Center);
            }
            else if (session.Layout != null)
            {
                Screen.Box(490f, 36f, 300f, 32f, Color.FromArgb(165, 8, 14, 11));
                Screen.Text(session.Layout.Name.ToUpperInvariant(),
                    640f, 42f, 0.25f, hud, true, GTA.UI.Alignment.Center);
            }
        }

        private void DrawTopRightStack(Color hud, Color hudGreen)
        {
            if (session.Mode == DroneSessionMode.DeliveryOps)
            {
                Screen.Box(958f, 36f, 284f, 52f, Color.FromArgb(95, 8, 14, 11));
                Screen.Box(1239f, 36f, 3f, 52f, hudGreen);
                Screen.Text("CARGO COURIER  UNLIMITED", 1230f, 40f, 0.22f, Color.Silver, false, GTA.UI.Alignment.Right);
                Screen.Text("WINCH DATALINK  99%", 1230f, 59f, 0.28f, hudGreen, true, GTA.UI.Alignment.Right);
                return;
            }

            if (session.Mode == DroneSessionMode.TacticalOps)
            {
                bool isMil = mission.Spec != null && mission.Spec.Branch == "MILITARY OPS";
                Color linkCol = isMil ? Theme.Amber : Theme.Cyan;
                Screen.Box(958f, 36f, 284f, 52f, Color.FromArgb(95, 8, 14, 11));
                Screen.Box(1239f, 36f, 3f, 52f, linkCol);
                Screen.Text(isMil ? "MILITARY SATLINK  UNLIMITED" : "LSPD TAC-LINK  UNLIMITED", 1230f, 40f, 0.22f, Color.Silver, false, GTA.UI.Alignment.Right);
                Screen.Text("OPS DATALINK  99%", 1230f, 59f, 0.28f, linkCol, true, GTA.UI.Alignment.Right);
                return;
            }

            if (session.Mode == DroneSessionMode.FreeRoam)
            {
                Screen.Box(958f, 36f, 284f, 52f, Color.FromArgb(95, 8, 14, 11));
                Screen.Box(1239f, 36f, 3f, 52f, Theme.Cyan);
                Screen.Text("FREE ROAM  NO RANGE LIMIT", 1230f, 40f, 0.23f, Color.Silver, false, GTA.UI.Alignment.Right);
                Screen.Text("ELRS UNLIMITED  99%", 1230f, 59f, 0.28f, Theme.Cyan, true, GTA.UI.Alignment.Right);
                return;
            }

            Color lqCol = droneSim.LinkQuality < 25f ? Theme.Red : droneSim.LinkQuality < 55f ? Color.Orange : hudGreen;
            bool showGhostBadge = session.Mode == DroneSessionMode.TimeTrialGhost || session.Mode == DroneSessionMode.MultiGpRace;
            float boxH = showGhostBadge ? 74f : 52f;
            Screen.Box(958f, 36f, 284f, boxH, Color.FromArgb(95, 8, 14, 11));
            Screen.Box(1239f, 36f, 3f, boxH, lqCol);

            Screen.Text("ELRS 250Hz  100mW", 1230f, 40f, 0.23f, Color.Silver, false, GTA.UI.Alignment.Right);
            Screen.Text("LQ " + ((int)droneSim.LinkQuality).ToString(CultureInfo.InvariantCulture) + "%   " +
                droneSim.RssiDbm.ToString(CultureInfo.InvariantCulture) + " dBm",
                1230f, 59f, 0.28f, lqCol, true, GTA.UI.Alignment.Right);

            if (showGhostBadge)
            {
                string ghostTxt = session.GhostActive
                    ? ("NEMESIS GHOST  PB " + DronePhysics.FormatLapTime(session.BestGhost.LapTime))
                    : (session.BestGhost != null && session.BestGhost.HasGhost
                        ? ("GHOST READY  PB " + DronePhysics.FormatLapTime(session.BestGhost.LapTime))
                        : "NO GHOST YET - FINISH 1 LAP");
                Screen.Text(ghostTxt, 1230f, 86f, 0.21f, session.GhostActive ? Theme.Cyan : Color.Silver, false, GTA.UI.Alignment.Right);
            }
        }

        private void DrawTargetNavArrow(Vec3 target, string tag, Color arrowCol)
        {
            float dist = Vec3.Distance(droneSim.Position, target);
            float sx, sy, dx, dy;
            bool inFront;
            bool onScreen = DroneMath.ProjectTargetToFpvScreen(
                droneSim.Position, droneSim.Orientation, droneSim.CameraUptiltDeg, droneSim.CameraFovDeg,
                target, out sx, out sy, out dx, out dy, out inFront);

            if (onScreen)
            {
                // Subtle on-screen target diamond + distance readout
                Screen.Box(sx - 6f, sy - 1f, 12f, 2f, Color.FromArgb(180, arrowCol));
                Screen.Box(sx - 1f, sy - 6f, 2f, 12f, Color.FromArgb(180, arrowCol));
                Screen.Text(tag + " " + ((int)Math.Round(dist)) + "m",
                    sx, sy + 10f, 0.20f, arrowCol, true, GTA.UI.Alignment.Center);
                return;
            }

            // Off-screen 3D edge-of-screen directional arrow + distance chip!
            float tipX = sx + dx * 16f;
            float tipY = sy + dy * 16f;
            float perpX = -dy;
            float perpY = dx;
            // Draw crisp 3-segment chevron pointing exactly toward the 3D target
            for (int k = 0; k <= 5; k++)
            {
                float t = k / 5f;
                float lx = tipX - dx * (t * 14f) + perpX * (t * 9f);
                float ly = tipY - dy * (t * 14f) + perpY * (t * 9f);
                float rx = tipX - dx * (t * 14f) - perpX * (t * 9f);
                float ry = tipY - dy * (t * 14f) - perpY * (t * 9f);
                Screen.Box(lx - 2f, ly - 2f, 4f, 4f, arrowCol);
                Screen.Box(rx - 2f, ry - 2f, 4f, 4f, arrowCol);
            }
            float labelX = sx - dx * 26f;
            float labelY = sy - dy * 20f - 8f;
            labelX = DroneMath.Clamp(labelX, 85f, 1195f);
            labelY = DroneMath.Clamp(labelY, 95f, 615f);
            Screen.Box(labelX - 38f, labelY - 2f, 76f, 20f, Color.FromArgb(180, 8, 14, 11));
            Screen.Text(tag + " " + ((int)Math.Round(dist)) + "m",
                labelX, labelY, 0.22f, arrowCol, true, GTA.UI.Alignment.Center);
        }

        private void DrawCenterBanners(bool pad, Color hudGreen)
        {
            bool blink = (Game.GameTime / 350) % 2 == 0;

            // Delivery Ops After-Action Report Card
            if (IsDeliveryOpsActive && delivery.IsFinished && delivery.Spec != null)
            {
                bool passed = delivery.Phase == TacticalMissionPhase.Complete;
                Color topCol = passed ? (delivery.Grade == "S" ? Theme.Amber : hudGreen) : Theme.Red;
                Screen.Box(400f, 195f, 480f, 232f, Color.FromArgb(158, 8, 14, 11));
                Screen.Box(400f, 195f, 480f, 3.5f, topCol);
                Screen.Text("HEAVY-LIFT CARGO  -  DELIVERY REPORT",
                    640f, 205f, 0.24f, Color.Silver, false, GTA.UI.Alignment.Center);
                Screen.Text(delivery.Spec.Title.ToUpperInvariant(),
                    640f, 224f, 0.30f, Color.White, true, GTA.UI.Alignment.Center);
                Screen.Text(passed ? ("DELIVERY COMPLETE   [RANK " + delivery.Grade + "]") : "DELIVERY FAILED",
                    640f, 258f, 0.38f, topCol, true, GTA.UI.Alignment.Center);

                if (passed)
                {
                    Screen.Text("TIME: " + DronePhysics.FormatTimer(delivery.ElapsedSec) +
                        "    CRATES: " + delivery.PackagesDelivered + "/" + delivery.PackagesTotal,
                        640f, 298f, 0.26f, Theme.Cyan, false, GTA.UI.Alignment.Center);
                    string condTxt = delivery.RoughDrops == 0
                        ? "CARGO INTEGRITY: 100% INTACT"
                        : ("ROUGH LANDINGS: " + delivery.RoughDrops + " (RANK PENALTY)");
                    Screen.Text(condTxt, 640f, 326f, 0.24f, delivery.RoughDrops == 0 ? hudGreen : Theme.Red, true, GTA.UI.Alignment.Center);
                    if (delivery.NewBestRecord)
                        Screen.Text("NEW PERSONAL BEST DELIVERY RECORD SAVED!", 640f, 354f, 0.24f, Theme.Amber, true, GTA.UI.Alignment.Center);
                }
                else
                {
                    Screen.Text(delivery.FailReason ?? "Delivery failed.",
                        640f, 310f, 0.26f, Color.White, false, GTA.UI.Alignment.Center);
                }

                Screen.Text(pad ? "Hold X: Replay   |   D-pad Up: Pick Contract   |   Hold B: Exit"
                                : "Hold R: Replay   |   F11: Pick Contract   |   Hold Esc: Exit",
                    640f, 396f, 0.22f, Color.White, false, GTA.UI.Alignment.Center);
                return;
            }

            // Tactical Ops After-Action Report Card
            if (IsTacticalOpsActive && mission.IsFinished && mission.Spec != null)
            {
                bool passed = mission.Phase == TacticalMissionPhase.Complete;
                Color topCol = passed ? (mission.Grade == "S" ? Theme.Amber : hudGreen) : Theme.Red;
                Screen.Box(400f, 195f, 480f, 232f, Color.FromArgb(158, 8, 14, 11));
                Screen.Box(400f, 195f, 480f, 3.5f, topCol);
                Screen.Text(mission.Spec.Branch + "  -  AFTER-ACTION REPORT",
                    640f, 205f, 0.24f, Color.Silver, false, GTA.UI.Alignment.Center);
                Screen.Text(mission.Spec.Title.ToUpperInvariant(),
                    640f, 224f, 0.30f, Color.White, true, GTA.UI.Alignment.Center);
                Screen.Text(passed ? ("OPERATION COMPLETE   [RANK " + mission.Grade + "]") : "OPERATION FAILED",
                    640f, 258f, 0.38f, topCol, true, GTA.UI.Alignment.Center);

                if (passed)
                {
                    Screen.Text("TIME: " + DronePhysics.FormatTimer(mission.ElapsedSec) +
                        "    OBJECTIVES: " + mission.TargetsDone + "/" + mission.TargetsTotal,
                        640f, 298f, 0.26f, Theme.Cyan, false, GTA.UI.Alignment.Center);
                    string civTxt = mission.CiviliansHarmed == 0
                        ? "CIVILIAN SAFETY: ZERO CASUALTIES"
                        : ("CIVILIAN CASUALTIES: " + mission.CiviliansHarmed + " (RANK PENALTY)");
                    Screen.Text(civTxt, 640f, 326f, 0.24f, mission.CiviliansHarmed == 0 ? hudGreen : Theme.Red, true, GTA.UI.Alignment.Center);
                    if (mission.NewBestRecord)
                        Screen.Text("NEW PERSONAL BEST OPERATION RECORD SAVED!", 640f, 354f, 0.24f, Theme.Amber, true, GTA.UI.Alignment.Center);
                }
                else
                {
                    Screen.Text(mission.FailReason ?? "Objective failed.",
                        640f, 310f, 0.26f, Color.White, false, GTA.UI.Alignment.Center);
                }

                Screen.Text(pad ? "Hold X: Replay Op   |   D-pad Up: Pick New Op   |   Hold B: Exit"
                                : "Hold R: Replay Op   |   F11: Pick New Op   |   Hold Esc: Exit",
                    640f, 396f, 0.22f, Color.White, false, GTA.UI.Alignment.Center);
                return;
            }

            // MultiGP Race Finish Summary Card
            if (session.Mode == DroneSessionMode.MultiGpRace && session.Phase == RacePhase.Finished)
            {
                Screen.Box(415f, 210f, 450f, 210f, Color.FromArgb(155, 8, 14, 11));
                Screen.Box(415f, 210f, 450f, 3f, hudGreen);
                Screen.Text("MULTIGP 3-LAP RACE COMPLETE!", 640f, 222f, 0.36f, hudGreen, true, GTA.UI.Alignment.Center);
                Screen.Text("TOTAL TIME   " + DronePhysics.FormatLapTime(session.TotalRaceTime), 640f, 256f, 0.32f, Color.White, true, GTA.UI.Alignment.Center);
                Screen.Text("HOLESHOT: " + DronePhysics.FormatLapTime(session.HoleshotTime) +
                    "    BEST LAP: " + DronePhysics.FormatLapTime(session.BestSessionLap),
                    640f, 286f, 0.25f, Theme.Cyan, false, GTA.UI.Alignment.Center);
                for (int i = 0; i < DroneSessionController.RaceTotalLaps; i++)
                {
                    Screen.Text("LAP " + (i + 1) + ":   " + DronePhysics.FormatLapTime(session.LapTimes[i]),
                        640f, 314f + i * 22f, 0.25f, Color.Silver, false, GTA.UI.Alignment.Center);
                }
                if (session.NewPersonalBest)
                    Screen.Text("NEW TRACK PERSONAL BEST + 20Hz GHOST SAVED!", 640f, 382f, 0.23f, hudGreen, true, GTA.UI.Alignment.Center);
                Screen.Text(pad ? "Press X / Square to Race Again   |   B to Exit" : "Press R to Race Again   |   Esc to Exit",
                    640f, 400f, 0.23f, Color.White, false, GTA.UI.Alignment.Center);
                return;
            }

            // MultiGP 3-2-1-GO Countdown
            if (session.ControlsLockedByCountdown)
            {
                int sec = Math.Max(1, (int)Math.Ceiling(session.CountdownSeconds));
                Screen.Box(530f, 265f, 220f, 78f, Color.FromArgb(215, 8, 14, 11));
                Screen.Box(530f, 265f, 220f, 3f, Color.Orange);
                Screen.Text("RACE LAUNCH IN", 640f, 274f, 0.25f, Color.Silver, false, GTA.UI.Alignment.Center);
                Screen.Text(sec.ToString(CultureInfo.InvariantCulture), 640f, 294f, 0.72f, Color.Orange, true, GTA.UI.Alignment.Center);
                return;
            }

            if (droneSim.TurtleActive)
            {
                Screen.Box(505f, 435f, 270f, 36f, Color.FromArgb(205, 15, 55, 75));
                Screen.Text("TURTLE MODE - FLIPPING!", 640f, 441f, 0.31f, Theme.Cyan, true, GTA.UI.Alignment.Center);
            }
            else if (!droneSim.Armed)
            {
                Screen.Box(405f, 424f, 470f, 94f, Color.FromArgb(135, 8, 14, 11));
                bool blocked = droneSim.PreArmBlockReason != null;
                Screen.Box(405f, 424f, 470f, 2.5f, blocked ? Theme.Red : Color.Orange);
                Screen.Text(blocked ? ("DISARMED  [PRE-ARM: " + droneSim.PreArmBlockReason + "]") : "DISARMED",
                    640f, 431f, 0.34f, blocked ? Theme.Red : Color.Orange, true, GTA.UI.Alignment.Center);
                if (droneSim.IsInverted || droneSim.PreArmBlockReason == "ANGLE")
                {
                    string turtlePrompt = pad
                        ? "Tilted / Inverted! Tap X to FLIP UPRIGHT  (Hold X to Reset Pad)"
                        : "Tilted / Inverted! Tap R to FLIP UPRIGHT  (Hold R to Reset Pad)";
                    Screen.Text(turtlePrompt, 640f, 463f, 0.25f, Theme.Cyan, true, GTA.UI.Alignment.Center);
                }
                else
                {
                    string armHint = session.Mode == DroneSessionMode.MultiGpRace
                        ? (pad ? "Hold Left Stick DOWN + RIGHT to arm for 3-2-1 Race Start" : "Hold S + D to arm for 3-2-1 Race Start")
                        : (pad ? "Hold Left Stick DOWN + RIGHT to arm motors" : "Hold S + D to arm motors");
                    Screen.Text(armHint, 640f, 461f, 0.25f, Color.White, false, GTA.UI.Alignment.Center);
                    Screen.Box(465f, 494f, 350f, 11f, Color.FromArgb(180, 26, 36, 30));
                    float armFill = droneSim.ArmProgress * 350f;
                    if (armFill > 1f) Screen.Box(465f, 494f, armFill, 11f, hudGreen);
                }
            }
            else if (droneSim.ArmedBannerSeconds > 0f)
            {
                Screen.Box(495f, 112f, 290f, 34f, Color.FromArgb(200, 10, 48, 22));
                Screen.Text("ARMED - MOTORS LIVE", 640f, 117f, 0.32f, hudGreen, true, GTA.UI.Alignment.Center);
            }
            else if (droneSim.LinkQuality < 25f && blink)
            {
                Screen.Box(515f, 112f, 250f, 34f, Color.FromArgb(195, 110, 15, 15));
                Screen.Text(droneSim.SignalLostSeconds > 0.1f ? "RX LOSS - FAILSAFE" : "LOW SIGNAL",
                    640f, 117f, 0.32f, Color.White, true, GTA.UI.Alignment.Center);
            }
            else if (droneSim.BatteryLow && blink)
            {
                Screen.Box(520f, 112f, 240f, 34f, Color.FromArgb(195, 120, 65, 10));
                Screen.Text("LAND NOW - LOW CELL", 640f, 117f, 0.30f, Color.White, true, GTA.UI.Alignment.Center);
            }

            if (droneSim.FollowActive)
            {
                Screen.Box(38f, 560f, 282f, 26f, Color.FromArgb(190, 42, 24, 6));
                Screen.Box(38f, 560f, 3f, 26f, Theme.Amber);
                Screen.Text("AI FOLLOW LOCKED  ALT +" + ((int)Math.Round(aiFollowHeight)) + "m", 48f, 564f, 0.22f, Theme.Amber, true);
            }
            else if (droneSim.CruiseActive)
            {
                int cruiseMph = (int)Math.Round(droneSim.CruiseTargetSpeed * 2.23694f);
                Screen.Box(38f, 560f, 282f, 26f, Color.FromArgb(185, 8, 28, 36));
                Screen.Box(38f, 560f, 3f, 26f, Theme.Cyan);
                Screen.Text("CRUISE LOCK  " + cruiseMph + " MPH", 48f, 564f, 0.23f, Theme.Cyan, true);
            }

            if (droneSim.GimbalActive)
            {
                int gPan = (int)Math.Round(-droneSim.GimbalYawDeg);
                int gTilt = (int)Math.Round(droneSim.CameraUptiltDeg + droneSim.GimbalPitchDeg);
                string zTag = zoomIndex > 0 ? ("  " + ((int)ZoomLevels[zoomIndex]) + "x") : "";
                string nudgeHint = pad ? "  [D-PAD: NUDGE]" : "  [IJKL: NUDGE]";
                Screen.Box(435f, 184f, 410f, 26f, Color.FromArgb(190, 12, 22, 34));
                Screen.Text("GIMBAL  PAN " + gPan + "°  TILT " + gTilt + "°" + zTag + nudgeHint,
                    640f, 188f, 0.21f, Theme.Cyan, true, GTA.UI.Alignment.Center);
            }

            if (droneSim.OverdriveLevel > 0.05f)
            {
                Screen.Box(505f, 120f, 270f, 28f, Color.FromArgb(200, 12, 34, 48));
                Screen.Box(505f, 120f, 270f * droneSim.OverdriveLevel, 3f, Theme.Cyan);
                Screen.Text("OVERDRIVE BOOST  " + ((int)Math.Round(droneSim.SpeedMph)) + " MPH",
                    640f, 125f, 0.24f, Theme.Cyan, true, GTA.UI.Alignment.Center);
            }

            DrawHoldProgressBars(pad);

            if (perchedVehicle != null && perchedVehicle.Exists())
            {
                Screen.Box(515f, 152f, 250f, 24f, Color.FromArgb(115, 10, 42, 22));
                Screen.Text("LOCKED ON VEHICLE", 640f, 155f, 0.22f, hudGreen, true, GTA.UI.Alignment.Center);
            }

            if (laserPainting)
            {
                int pct = (int)Math.Round(DroneMath.Clamp(laserLockProgress, 0f, 1f) * 100f);
                Screen.Box(490f, 216f, 300f, 30f, Color.FromArgb(125, 8, 30, 14));
                Screen.Box(490f, 243f, 300f * DroneMath.Clamp(laserLockProgress, 0f, 1f), 3f, Theme.Neon);
                Screen.Text("LASER DESIGNATING  " + pct + "%", 640f, 220f, 0.23f, Theme.Neon, true, GTA.UI.Alignment.Center);
            }
            if (empFlashTimer > 0.01f)
            {
                int ea = (int)Math.Round(DroneMath.Clamp(empFlashTimer / 0.65f, 0f, 1f) * 90f);
                Screen.Box(0f, 0f, 1280f, 720f, Color.FromArgb(ea, 40, 175, 255));
            }
            if (settings.DynamicWindEnabled)
            {
                int windMph = (int)Math.Round(droneSim.CurrentWindWorld.Length() * 2.23694f);
                string upTag = droneSim.CurrentWindWorld.Z > 0.8f ? " +UPDRAFT" : "";
                Screen.Box(38f, 530f, 210f, 24f, Color.FromArgb(95, 8, 18, 24));
                Screen.Text("WIND " + windMph + " MPH" + upTag, 48f, 533f, 0.21f, Theme.Cyan, true);
            }

            if (settings.Payload != DronePayloadMode.None)
            {
                string payTxt = settings.Payload == DronePayloadMode.BombDrop
                    ? (payloadCooldown > 0.05f ? ("C4 RELOAD " + payloadCooldown.ToString("0.0", CultureInfo.InvariantCulture) + "s") : "C4 DROP READY")
                    : settings.Payload == DronePayloadMode.ImpactWarhead
                        ? (droneSim.Armed ? "WARHEAD ARMED (IMPACT/TRIG)" : "WARHEAD SAFE (DISARMED)")
                        : settings.Payload == DronePayloadMode.LaserDesignator
                            ? (payloadCooldown > 0.05f ? ("LASER REARM " + payloadCooldown.ToString("0.0", CultureInfo.InvariantCulture) + "s") : "LASER STRIKE READY (HOLD RT)")
                            : settings.Payload == DronePayloadMode.EmpPulse
                                ? (payloadCooldown > 0.05f ? ("EMP RECHARGE " + payloadCooldown.ToString("0.0", CultureInfo.InvariantCulture) + "s") : "EMP STUN PULSE READY (RT)")
                                : "TRACER CANNON READY";
                Color payCol = settings.Payload == DronePayloadMode.ImpactWarhead && droneSim.Armed ? Theme.Red
                    : settings.Payload == DronePayloadMode.LaserDesignator ? Theme.Neon
                    : settings.Payload == DronePayloadMode.EmpPulse ? Theme.Cyan
                    : payloadCooldown > 0.05f ? Color.Orange
                    : Theme.Amber;
                Screen.Box(960f, 560f, 282f, 26f, Color.FromArgb(100, 18, 12, 8));
                Screen.Box(1239f, 560f, 3f, 26f, payCol);
                Screen.Text(payTxt, 1230f, 564f, 0.22f, payCol, true, GTA.UI.Alignment.Right);
            }
            else if (HasCargoWinchEquipped)
            {
                string winBtn = pad ? (settings.ControllerLayout == DroneControllerLayout.Mode2 ? "RT" : "LB") : "LMB";
                string winTxt = delivery.HoldingPackage
                    ? ("CARGO HOOKED " + winchLengthM.ToString("0.1", CultureInfo.InvariantCulture) + "m [" + winBtn + "]")
                    : ("WINCH " + (winchDeployed ? "EXT " : "UP ") + winchLengthM.ToString("0.1", CultureInfo.InvariantCulture) + "m [" + winBtn + "]");
                Color winCol = delivery.HoldingPackage ? hudGreen : Theme.Amber;
                Screen.Box(960f, 560f, 282f, 26f, Color.FromArgb(185, 10, 18, 12));
                Screen.Box(1239f, 560f, 3f, 26f, winCol);
                Screen.Text(winTxt, 1230f, 564f, 0.22f, winCol, true, GTA.UI.Alignment.Right);
            }
        }

        private void DrawHoldProgressBars(bool pad)
        {
            if (droneExitHoldSec > 0.10f)
            {
                float frac = DroneMath.Clamp(droneExitHoldSec / 0.55f, 0f, 1f);
                Screen.Box(515f, 514f, 250f, 34f, Color.FromArgb(215, 32, 10, 10));
                Screen.Text(pad ? "HOLD B TO RECALL DRONE" : "HOLD ESC TO RECALL DRONE",
                    640f, 517f, 0.22f, Color.White, true, GTA.UI.Alignment.Center);
                Screen.Box(530f, 536f, 220f, 6f, Color.FromArgb(180, 60, 20, 20));
                Screen.Box(530f, 536f, 220f * frac, 6f, Theme.Red);
            }
            else if (droneLbHoldSec > 0.12f && !droneLbKillFired && droneSim.Armed)
            {
                float frac = DroneMath.Clamp(droneLbHoldSec / 0.50f, 0f, 1f);
                Screen.Box(505f, 514f, 270f, 34f, Color.FromArgb(215, 36, 16, 12));
                Screen.Text("HOLD LB TO KILL MOTORS",
                    640f, 517f, 0.22f, Color.White, true, GTA.UI.Alignment.Center);
                Screen.Box(530f, 536f, 220f, 6f, Color.FromArgb(180, 48, 28, 16));
                Screen.Box(530f, 536f, 220f * frac, 6f, Color.Orange);
            }
            else if (droneStickHoldSec > 0.12f && !droneStickCleanFired)
            {
                float frac = DroneMath.Clamp(droneStickHoldSec / 0.45f, 0f, 1f);
                Screen.Box(505f, 514f, 270f, 34f, Color.FromArgb(215, 10, 26, 22));
                string hudLbl = cleanHudMode
                    ? (pad ? "HOLD D-DOWN: FULL HUD" : "HOLD M: FULL HUD")
                    : (pad ? "HOLD D-DOWN: CLEAN HUD" : "HOLD M: CLEAN HUD");
                Screen.Text(hudLbl, 640f, 517f, 0.22f, Color.White, true, GTA.UI.Alignment.Center);
                Screen.Box(530f, 536f, 220f, 6f, Color.FromArgb(180, 22, 42, 34));
                Screen.Box(530f, 536f, 220f * frac, 6f, Theme.Cyan);
            }
            else if (droneActionHoldSec > 0.14f && !droneActionResetFired)
            {
                float frac = DroneMath.Clamp(droneActionHoldSec / 0.60f, 0f, 1f);
                Screen.Box(515f, 514f, 250f, 34f, Color.FromArgb(215, 22, 26, 10));
                Screen.Text(pad ? "HOLD X TO RESET PAD" : "HOLD R TO RESET PAD",
                    640f, 517f, 0.22f, Color.White, true, GTA.UI.Alignment.Center);
                Screen.Box(530f, 536f, 220f, 6f, Color.FromArgb(180, 50, 50, 20));
                Screen.Box(530f, 536f, 220f * frac, 6f, Color.Orange);
            }
        }

        private void DrawBombSightMiniMap(bool pad)
        {
            const float size = 152f;
            const float x = 1090f;
            const float y = 390f;
            float cx = x + size * 0.5f;
            float cy = y + size * 0.5f;
            float half = size * 0.5f - 8f;
            bool blink = (Game.GameTime / 180) % 2 == 0;

            Color frameCol = bombDropLocked ? Theme.Neon : Theme.Amber;
            // Scope backdrop & crisp outer border
            Screen.Box(x, y - 20f, size, size + 20f, Color.FromArgb(195, 6, 12, 9));
            Screen.Box(x, y - 20f, size, 2.5f, frameCol);
            Screen.Box(x, y + size - 1.5f, size, 1.5f, Color.FromArgb(140, frameCol));
            Screen.Box(x, y - 20f, 1.5f, size + 20f, Color.FromArgb(140, frameCol));
            Screen.Box(x + size - 1.5f, y - 20f, 1.5f, size + 20f, Color.FromArgb(140, frameCol));

            // Header bar: shows flashing DROP LOCK when CCIP impact aligns with a target!
            string dropBtn = pad ? (settings.ControllerLayout == DroneControllerLayout.Mode2 ? "RT" : "LB") : "LMB";
            string hdr = bombDropLocked ? ("DROP LOCK!  [" + dropBtn + "]") : ("C4 NADIR RADAR " + ((int)BombRadarRangeM) + "m");
            Screen.Text(hdr, cx, y - 17f, 0.19f, (bombDropLocked && blink) ? Color.White : frameCol, true, GTA.UI.Alignment.Center);

            // Subtle radar crosshairs & 20m range tick marks + nose-up indicator
            Color gridCol = Color.FromArgb(55, 160, 255, 190);
            Screen.Box(x + 8f, cy - 0.5f, size - 16f, 1f, gridCol);
            Screen.Box(cx - 0.5f, y + 8f, 1f, size - 16f, gridCol);
            float r20 = (20f / BombRadarRangeM) * half;
            Screen.Box(cx - r20, cy - 4f, 1f, 8f, gridCol);
            Screen.Box(cx + r20, cy - 4f, 1f, 8f, gridCol);
            Screen.Box(cx - 4f, cy - r20, 8f, 1f, gridCol);
            Screen.Box(cx - 4f, cy + r20, 8f, 1f, gridCol);
            Screen.Text("^", cx, y + 1f, 0.18f, Color.Silver, false, GTA.UI.Alignment.Center);

            // Plot all live targets directly below & around the drone (Nose-Up!)
            for (int i = 0; i < bombRadarBlips.Count; i++)
            {
                BombRadarBlip b = bombRadarBlips[i];
                float px = cx + DroneMath.Clamp(b.RightM / BombRadarRangeM, -1f, 1f) * half;
                float py = cy - DroneMath.Clamp(b.FwdM / BombRadarRangeM, -1f, 1f) * half;
                if (b.Kind == 3)
                {
                    // Mission target vehicle/boat/plane (bright red square with white pip!)
                    Screen.Box(px - 4.5f, py - 4.5f, 9f, 9f, Theme.Red);
                    Screen.Box(px - 1.5f, py - 1.5f, 3f, 3f, Color.White);
                }
                else if (b.Kind == 4)
                {
                    // Friendly Police / SWAT / Military unit (crisp tactical blue!)
                    Screen.Box(px - 3f, py - 3f, 6f, 6f, Color.FromArgb(245, 55, 145, 255));
                }
                else if (b.Kind == 2)
                {
                    Screen.Box(px - 3.5f, py - 3.5f, 7f, 7f, Theme.Cyan);
                }
                else if (b.Kind == 1)
                {
                    Screen.Box(px - 2.5f, py - 2.5f, 5f, 5f, Theme.Red);
                }
                else
                {
                    Screen.Box(px - 2f, py - 2f, 4f, 4f, Theme.Neon);
                }
            }

            // Center quad icon (+) = directly under your drone (0m, 0m)
            Screen.Box(cx - 5f, cy - 1f, 10f, 2f, Color.White);
            Screen.Box(cx - 1f, cy - 5f, 2f, 10f, Color.White);

            // Ballistic CCIP Impact Reticle (exact predicted C4 landing point!)
            float ix = cx + DroneMath.Clamp(bombImpactRightM / BombRadarRangeM, -1f, 1f) * half;
            float iy = cy - DroneMath.Clamp(bombImpactFwdM / BombRadarRangeM, -1f, 1f) * half;

            // Dotted ballistic lead line from quad center to predicted impact spot
            for (int s = 1; s <= 4; s++)
            {
                float t = s / 5f;
                Screen.Box(cx + (ix - cx) * t - 1f, cy + (iy - cy) * t - 1f, 2f, 2f, Color.FromArgb(165, frameCol));
            }
            // Crisp hollow CCIP target box + center pip
            float rBox = bombDropLocked ? 7f : 6f;
            Screen.Box(ix - rBox, iy - rBox, rBox * 2f, 1.5f, frameCol);
            Screen.Box(ix - rBox, iy + rBox - 1.5f, rBox * 2f, 1.5f, frameCol);
            Screen.Box(ix - rBox, iy - rBox, 1.5f, rBox * 2f, frameCol);
            Screen.Box(ix + rBox - 1.5f, iy - rBox, 1.5f, rBox * 2f, frameCol);
            Screen.Box(ix - 1.5f, iy - 1.5f, 3f, 3f, frameCol);

            // Time-of-Fall (TOF) readout inside bottom corner of scope
            Screen.Text("TOF " + bombImpactTimeSec.ToString("0.1", CultureInfo.InvariantCulture) + "s",
                x + 6f, y + size - 15f, 0.17f, Color.Silver, false);
        }

        private void DrawBottomLeftBattery(Color hud, Color hudGreen)
        {
            Color batCol = !settings.BatterySimEnabled ? Theme.Cyan
                : droneSim.BatteryLow ? Theme.Red
                : droneSim.CellVoltage < 3.68f ? Color.Orange
                : hudGreen;

            Screen.Box(38f, 592f, 282f, 86f, Color.FromArgb(95, 8, 14, 11));
            Screen.Box(38f, 592f, 3f, 86f, batCol);

            string voltHeader = settings.BatterySimEnabled
                ? (droneSim.CellVoltage.ToString("0.00", CultureInfo.InvariantCulture) + "V/c  (" +
                   droneSim.Spec.Cells + "S " + droneSim.PackVoltage.ToString("0.0", CultureInfo.InvariantCulture) + "V)")
                : ("BATT SIM OFF  (" + droneSim.Spec.Cells + "S INF)");
            Screen.Text(voltHeader, 48f, 597f, 0.28f, batCol, true);

            Screen.Text(droneSim.CurrentAmps.ToString("0.0", CultureInfo.InvariantCulture) + "A   " +
                ((int)droneSim.MahUsed).ToString(CultureInfo.InvariantCulture) + " mAh   " +
                (settings.BatterySimEnabled ? (((int)Math.Ceiling(droneSim.BatteryPercent)) + "%") : "100%"),
                48f, 624f, 0.24f, hud, false);

            Screen.Text("TIME " + DronePhysics.FormatTimer(droneSim.FlightSeconds) + "   THR " +
                ((int)(droneSim.ThrottleCommand * 100f)).ToString(CultureInfo.InvariantCulture) + "%   " +
                (settings.AirmodeEnabled ? "AIR" : "NO-AIR"),
                48f, 648f, 0.23f, Color.Silver, false);
        }

        private void DrawBottomRightTelemetry(Color hud, Color hudGreen)
        {
            int alt = (int)Math.Round(droneSim.HeightAgl);
            int mph = (int)Math.Round(droneSim.SpeedMph);
            Screen.Box(960f, 592f, 282f, 86f, Color.FromArgb(95, 8, 14, 11));
            Screen.Box(1239f, 592f, 3f, 86f, droneSim.HasBentProp ? Color.Orange : hudGreen);

            Screen.Text("AGL  " + alt.ToString(CultureInfo.InvariantCulture) + "m", 1230f, 597f, 0.28f, hud, true, GTA.UI.Alignment.Right);
            Screen.Text(mph.ToString(CultureInfo.InvariantCulture) + " MPH", 1230f, 622f, 0.29f, hudGreen, true, GTA.UI.Alignment.Right);

            if (droneSim.HasBentProp)
            {
                Screen.Text("BENT PROP " + ((int)(droneSim.MinPropHealth * 100f)) + "% (R/X RESET)",
                    1230f, 649f, 0.21f, Color.Orange, true, GTA.UI.Alignment.Right);
            }
            else
            {
                int pRate = (int)Math.Round(droneSim.BodyOmega.X * DroneMath.Rad2Deg);
                int rRate = (int)Math.Round(droneSim.BodyOmega.Y * DroneMath.Rad2Deg);
                Screen.Text("GYRO P:" + pRate + " R:" + rRate + " deg/s",
                    1230f, 650f, 0.21f, Color.Silver, false, GTA.UI.Alignment.Right);
            }
        }

        private void DrawBottomControlStrip(bool pad)
        {
            Screen.Box(332f, 652f, 616f, 26f, Color.FromArgb(95, 8, 14, 11));
            string controls;
            bool hasPayload = settings.Payload != DronePayloadMode.None;
            if (!droneSim.Armed)
            {
                controls = droneSim.IsInverted
                    ? (pad ? "Tap X: Flip Over   Hold X: Reset   D-Rt: NVG/FLIR   Tap B: AI Cam   Hold B: Exit" : "Tap R: Flip Over   Hold R: Reset   N: NVG/FLIR   T: AI Cam   Hold Esc: Exit")
                    : (pad ? "LS Down+Right: Arm   D-Rt: NVG/FLIR   Tap B: AI Cam   Hold B: Exit" : "S+D: Arm   N: NVG/FLIR   T: AI Cam   Hold Esc: Exit");
            }
            else if (pad)
            {
                if (settings.ControllerLayout == DroneControllerLayout.Mode2)
                {
                    if (aiVisionEnabled)
                        controls = hasPayload
                            ? "LT: Boost  LB: Lock/Follow  RT: Fire/Drop  D-Rt: NVG/FLIR  RB: Cam/Look  B: AI/Exit"
                            : "LT: Boost  LB: Lock/Follow  L3: Cruise  D-Rt: NVG/FLIR  RB: Cam/Look  B: AI/Exit";
                    else
                        controls = hasPayload
                            ? "LT: Overdrive  RT: Fire/Drop  L3: Cruise  D-Rt: NVG/FLIR  RB: Cam/Look  B: AI/Exit"
                            : "LT: Overdrive  L3: Cruise  D-Rt: NVG/FLIR  RB: Cam/Look  X: Flip/Reset  B: AI/Exit";
                }
                else
                {
                    controls = aiVisionEnabled
                        ? (hasPayload ? "R3: Lock/Follow  L3: Cruise  LB: Fire/Drop  D-Rt: NVG/FLIR  RB: Cam/Look  B: AI/Exit" : "LB: Lock/Follow  L3: Cruise  D-Rt: NVG/FLIR  RB: Cam/Look  X: Flip/Reset  B: AI/Exit")
                        : (hasPayload ? "L3: Cruise  LB: Fire/Drop  D-Rt: NVG/FLIR  RB: Cam/Look  X: Flip/Reset  B: AI/Exit" : "L3: Cruise  D-Rt: NVG/FLIR  RB: Cam/Look  X: Flip/Reset  Y: Mode  B: AI/Exit");
                }
            }
            else
            {
                controls = aiVisionEnabled
                    ? "Shift: Boost  G: Lock/Follow  C: Cruise  N: NVG/FLIR  V: Cam/Look  T: AI  Hold Esc: Exit"
                    : (hasPayload
                        ? "Shift: Overdrive  LMB/Space: Fire/Drop  C: Cruise  N: NVG/FLIR  V: Cam/Look  T: AI"
                        : "Shift: Overdrive  C: Cruise  N: NVG/FLIR  V: Cam/Look  R: Flip/Reset  T: AI  Hold Esc: Exit");
            }
            Screen.Text(controls, 640f, 656f, 0.20f, Color.White, false, GTA.UI.Alignment.Center);
        }

        private void DrawAiVisionOverlay(bool pad)
        {
            string lockKey = pad ? (settings.ControllerLayout == DroneControllerLayout.Triggers && settings.Payload != DronePayloadMode.None ? "R3" : "LB") : "G";
            bool hasLock = aiLockedTarget != null && aiLockedTarget.Exists();
            if (!cleanHudMode)
            {
                float aiPillY = (IsTacticalOpsActive && mission.IsActive) ? 110f : 76f;
                Screen.Box(445f, aiPillY, 390f, 24f, Color.FromArgb(110, hasLock ? 34 : 6, hasLock ? 18 : 14, 10));
                Color bannerCol = hasLock ? Theme.Amber : (aiThreatCount > 0 ? Theme.Red : Theme.Neon);
                Screen.Box(445f, aiPillY, 390f, 2f, bannerCol);
                string bannerTxt = hasLock
                    ? ("AI CAM LOCKED  -  FOLLOWING  (" + lockKey + ": UNLOCK)")
                    : ("AI CAM ACTIVE   TGT: " + aiBoxes.Count + "   THREATS: " + aiThreatCount);
                Screen.Text(bannerTxt, 640f, aiPillY + 4f, 0.21f, bannerCol, true, GTA.UI.Alignment.Center);
            }

            Color friendlyBlue = Color.FromArgb(245, 55, 145, 255);
            for (int i = 0; i < aiBoxes.Count; i++)
            {
                AiTargetBox b = aiBoxes[i];
                Color col = b.IsLocked ? Theme.Amber
                    : b.Kind == 4 ? friendlyBlue
                    : b.Kind == 1 ? Theme.Red
                    : (b.Kind == 2 || b.Kind == 3) ? Theme.Cyan
                    : Theme.Neon;
                Color dimEdge = Color.FromArgb(b.IsLocked ? 175 : 85, col.R, col.G, col.B);

                float left = b.ScreenX - b.BoxW * 0.5f;
                float top = b.ScreenY - b.BoxH * 0.5f;
                float w = b.BoxW;
                float h = b.BoxH;
                float cLen = Math.Max(6f, Math.Min(18f, Math.Min(w, h) * 0.30f));
                float thick = (b.IsLocked || b.IsHovered) ? 3f : 2f;

                // Subtle full frame outline
                Screen.Box(left, top, w, 1f, dimEdge);
                Screen.Box(left, top + h - 1f, w, 1f, dimEdge);
                Screen.Box(left, top, 1f, h, dimEdge);
                Screen.Box(left + w - 1f, top, 1f, h, dimEdge);

                // Crisp AI Cam corner brackets
                Screen.Box(left, top, cLen, thick, col);
                Screen.Box(left, top, thick, cLen, col);
                Screen.Box(left + w - cLen, top, cLen, thick, col);
                Screen.Box(left + w - thick, top, thick, cLen, col);
                Screen.Box(left, top + h - thick, cLen, thick, col);
                Screen.Box(left, top + h - cLen, thick, cLen, col);
                Screen.Box(left + w - cLen, top + h - thick, cLen, thick, col);
                Screen.Box(left + w - thick, top + h - cLen, thick, cLen, col);

                // Extra center target pip when locked
                if (b.IsLocked)
                {
                    Screen.Box(b.ScreenX - 8f, b.ScreenY - 1f, 16f, 2f, Theme.Amber);
                    Screen.Box(b.ScreenX - 1f, b.ScreenY - 8f, 2f, 16f, Theme.Amber);
                }

                // Tag header above box (with [LB LOCK] prompt on hovered target or [LOCKED] when following!)
                string tag = b.IsLocked
                    ? ("[LOCKED] " + b.Label + " " + ((int)Math.Round(b.DistanceM)) + "m")
                    : b.IsHovered
                        ? ("[" + lockKey + " LOCK] " + b.Label + " " + ((int)Math.Round(b.DistanceM)) + "m")
                        : (b.Label + " " + ((int)Math.Round(b.DistanceM)) + "m");
                Screen.Box(left, top - 16f, Math.Max(w, b.IsHovered || b.IsLocked ? 124f : 72f), 15f, Color.FromArgb(175, 6, 10, 8));
                Screen.Text(tag, left + 3f, top - 15f, 0.17f, b.IsHovered ? Color.White : col, false);
            }
        }

        private void DrawQuaternionHorizon()
        {
            Quat camRot = droneSim.GetCameraOrientation();
            Vec3 upCam = camRot.InverseRotate(new Vec3(0f, 0f, 1f));
            float lenXZ = (float)Math.Sqrt(upCam.X * upCam.X + upCam.Z * upCam.Z);
            if (lenXZ < 0.05f) return;

            float ux = upCam.X / lenXZ;
            float uy = -upCam.Z / lenXZ;
            float hx = -uy;
            float hy = ux;

            float pitchOffset = upCam.Y * 220f;
            float cx = 640f + ux * pitchOffset;
            float cy = 360f + uy * pitchOffset;

            Color horCol = droneSim.IsInverted ? Color.FromArgb(190, 255, 140, 40) : Color.FromArgb(165, 0, 255, 65);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 2; k <= 6; k++)
                {
                    float px = cx + hx * (side * k * 15f);
                    float py = cy + hy * (side * k * 15f);
                    if (px > 100f && px < 1180f && py > 95f && py < 560f)
                        Screen.Box(px - 2.5f, py - 1.5f, 5f, 3f, horCol);
                }
            }
        }

        private static void DrawStickVisualizer(float x, float y, float stickX, float stickY, string label)
        {
            const float size = 84f;
            Screen.Box(x, y, size, size, Color.FromArgb(95, 8, 14, 11));
            Screen.Box(x, y, size, 1.5f, Color.FromArgb(120, 0, 255, 65));
            Screen.Box(x, y + size - 1.5f, size, 1.5f, Color.FromArgb(120, 0, 255, 65));
            Screen.Box(x + size * 0.5f - 0.5f, y + 6f, 1f, size - 12f, Color.FromArgb(65, 255, 255, 255));
            Screen.Box(x + 6f, y + size * 0.5f - 0.5f, size - 12f, 1f, Color.FromArgb(65, 255, 255, 255));

            float dx = DroneMath.Clamp(stickX, -1f, 1f) * (size * 0.40f);
            float dy = -DroneMath.Clamp(stickY, -1f, 1f) * (size * 0.40f);
            Screen.Box(x + size * 0.5f + dx - 4f, y + size * 0.5f + dy - 4f, 8f, 8f, Theme.Neon);
            Screen.Text(label, x + size * 0.5f, y - 15f, 0.19f, Color.Silver, false, GTA.UI.Alignment.Center);
        }

        private void DrawMotorMixerBars(float x, float y)
        {
            const float w = 168f;
            const float h = 76f;
            Screen.Box(x, y, w, h, Color.FromArgb(95, 8, 14, 11));
            Screen.Text("QUAD-X MIXER", x + w * 0.5f, y + 3f, 0.19f, Color.Silver, false, GTA.UI.Alignment.Center);
            string[] names = { "M1", "M2", "M3", "M4" };
            for (int i = 0; i < 4; i++)
            {
                float bx = x + 16f + i * 38f;
                float barH = 40f;
                float fill = DroneMath.Clamp(droneSim.MotorOutput[i], 0f, 1f) * barH;
                Screen.Box(bx, y + 20f, 20f, barH, Color.FromArgb(150, 24, 34, 28));
                bool bent = droneSim.PropHealth[i] < 0.98f;
                Color col = bent ? Theme.Red : droneSim.MotorOutput[i] > 0.85f ? Color.Orange : Theme.Neon;
                if (fill > 1f) Screen.Box(bx, y + 20f + (barH - fill), 20f, fill, col);
                Screen.Text(names[i], bx + 10f, y + 61f, 0.18f, bent ? Theme.Red : Color.White, false, GTA.UI.Alignment.Center);
            }
        }

        private static void DrawCornerBracket(float x, float y, float sx, float sy, Color color)
        {
            const float len = 24f;
            const float thick = 2.5f;
            Screen.Box(sx > 0f ? x : x - len, y, len, thick, color);
            Screen.Box(x, sy > 0f ? y : y - len, thick, len, color);
        }
    }
}
