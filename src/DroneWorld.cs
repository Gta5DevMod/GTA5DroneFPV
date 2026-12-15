// GTA5DroneFPV - GTA V world controller:
// Gimbal-lock-free quaternion prop + HARD_ATTACH_CAM_TO_ENTITY FPV camera, curated track pad streaming,
// 3D racing gate hoops, translucent glowing 20 Hz Nemesis Ghost drone, swept collisions, and audio cues.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using Control = GTA.Control;

namespace GTA5DroneFPV
{
    public partial class DroneScript
    {
        // Native hashes for 360-degree quaternion entity transform, rigid FPV cam attach, water & mission checks
        private const ulong HashSetEntityQuaternion = 0x77B21BE7AC540F07UL;
        private const ulong HashHardAttachCamToEntity = 0x202A5ED9CE01D6E7UL;
        private const ulong HashDetachCam = 0xA2FABBE87F4BAD82UL;
        private const ulong HashTestWaterProbe = 0x2B3451FA1E3142E2UL;
        private const ulong HashGetMissionFlag = 0xA33CDCCDA663159EUL;
        private const ulong HashIsCutscenePlaying = 0xD33DAA36272177C4UL;
        private const ulong HashSetEntityAlpha = 0x44A0870B7E92D7C0UL;
        private const ulong HashRequestCollisionAtCoord = 0x07503F7948F491A7UL;
        private const ulong HashHasCollisionLoadedAroundEntity = 0xE9676F61BC0B3321UL;
        private const ulong HashLoadScene = 0x4448EB75B4904BDBUL;

        private static readonly string[] DronePropModels =
        {
            "ch_prop_casino_drone_02a",
            "ba_prop_battle_drone_quad_static",
            "xs_prop_arena_drone_02a",
            "xs_prop_arena_drone_01a",
            "prop_cs_walkie_talkie"
        };

        private readonly DronePhysics droneSim = new DronePhysics();
        private readonly DroneSessionController session = new DroneSessionController();

        private bool droneActive;
        private Prop droneProp;
        private Prop ghostProp;
        private Camera droneCamera, dronePreviousCamera;
        private Ped dronePlayer;
        private bool droneFrozePlayer, dronePlayerWasFrozen;
        private bool droneTeleportedPlayer;
        private Vector3 droneReturnPos;
        private float droneReturnHeading;
        private Vec3 startPadPos;
        private float startPadHeading;
        private int droneStartHealth;
        private int droneLastTickMs;
        private int droneLastLosCheckMs;
        private bool droneLosBlocked;
        private bool droneCamAttached;
        private bool droneModeBtnHeld, droneCamBtnHeld, droneActionBtnHeld, droneStickBtnHeld, droneMenuBtnHeld;
        private int droneStaticSeed;
        private int droneLowBattBeepMs;
        private float droneVisLeftX, droneVisLeftY, droneVisRightX, droneVisRightY;

        private bool IsBusyInStory(Ped player)
        {
            if (player == null || !player.Exists() || player.IsDead) return true;
            if (Function.Call<bool>((Hash)HashGetMissionFlag)) return true;
            if (Function.Call<bool>((Hash)HashIsCutscenePlaying)) return true;
            return false;
        }

        private bool TryProbeHighestSurface(float x, float y, float startZ, out float surfaceZ)
        {
            RaycastResult hit = World.Raycast(
                new Vector3(x, y, startZ),
                new Vector3(x, y, startZ - 320f),
                IntersectFlags.Map | IntersectFlags.Objects,
                droneProp);
            if (hit.DidHit)
            {
                surfaceZ = hit.HitPosition.Z;
                return true;
            }
            OutputArgument zOut = new OutputArgument();
            if (Function.Call<bool>(Hash.GET_GROUND_Z_FOR_3D_COORD, x, y, startZ, zOut, false))
            {
                surfaceZ = zOut.GetResult<float>();
                return true;
            }
            surfaceZ = startZ;
            return false;
        }

        private Vec3 ResolveOpenAirGatePosition(GateWaypoint g, float refZ)
        {
            float probeTop = Math.Max(refZ, g.Position.Z) + 120f;
            float baseZ = g.Position.Z - g.DesiredAgl;
            float hitZ;
            if (TryProbeHighestSurface(g.Position.X, g.Position.Y, probeTop, out hitZ))
                baseZ = hitZ;

            float z = baseZ + g.DesiredAgl;
            // Verify 4-direction horizontal clearance so no gate ring ever spawns embedded inside a building
            for (int lift = 0; lift < 4; lift++)
            {
                Vector3 center = new Vector3(g.Position.X, g.Position.Y, z);
                bool blocked =
                    World.Raycast(center, center + new Vector3(2.4f, 0f, 0f), IntersectFlags.Map | IntersectFlags.Objects, droneProp).DidHit ||
                    World.Raycast(center, center + new Vector3(-2.4f, 0f, 0f), IntersectFlags.Map | IntersectFlags.Objects, droneProp).DidHit ||
                    World.Raycast(center, center + new Vector3(0f, 2.4f, 0f), IntersectFlags.Map | IntersectFlags.Objects, droneProp).DidHit ||
                    World.Raycast(center, center + new Vector3(0f, -2.4f, 0f), IntersectFlags.Map | IntersectFlags.Objects, droneProp).DidHit;
                if (!blocked) break;
                z += 3.5f;
            }
            return new Vec3(g.Position.X, g.Position.Y, z);
        }

        private void LaunchDroneSession()
        {
            Ped player = Game.Player.Character;
            if (IsBusyInStory(player) || player.IsRagdoll || player.IsSwimming || player.IsInAir)
            {
                prompts.Notify("Cannot launch FPV Drone during a mission, cutscene, or while airborne.");
                return;
            }
            if (player.IsInVehicle() && player.CurrentVehicle != null && player.CurrentVehicle.Speed > 1.5f)
            {
                prompts.Notify("Stop the vehicle before launching the FPV Drone.");
                return;
            }

            if (droneActive) StopDrone(null);
            menu.Close();

            bool useFixedTrack = settings.SessionMode != DroneSessionMode.TrainingLab &&
                                 settings.SessionMode != DroneSessionMode.FreeRoam &&
                                 settings.Track != DroneTrackId.DynamicHere;

            droneReturnPos = player.Position;
            droneReturnHeading = player.Heading;
            droneTeleportedPlayer = false;

            TrackLayout layout;
            if (settings.SessionMode == DroneSessionMode.TrainingLab)
            {
                layout = DroneTracks.BuildTrainingLayout(settings.TrainingModuleIndex,
                    new Vec3(player.Position.X, player.Position.Y, player.Position.Z), player.Heading);
            }
            else if (settings.SessionMode == DroneSessionMode.FreeRoam)
            {
                layout = new TrackLayout
                {
                    Id = DroneTrackId.DynamicHere,
                    Name = "Free Roam (Unlimited)",
                    StartPad = new Vec3(player.Position.X, player.Position.Y, player.Position.Z),
                    StartHeadingDeg = player.Heading,
                    IsFixedWorldTrack = false,
                    Gates = new GateWaypoint[0]
                };
            }
            else
            {
                layout = DroneTracks.BuildTrack(settings.Track,
                    new Vec3(player.Position.X, player.Position.Y, player.Position.Z), player.Heading);
            }

            Vector3 launchPos;
            float launchHeading;
            if (useFixedTrack && layout.IsFixedWorldTrack)
            {
                if (player.IsInVehicle())
                {
                    prompts.Notify("Step out of your vehicle to travel to curated tracks, or use Free Roam / Dynamic Track.");
                    return;
                }
                Vector3 pad = new Vector3(layout.StartPad.X, layout.StartPad.Y, layout.StartPad.Z);
                double rad = layout.StartHeadingDeg * Math.PI / 180.0;
                Vector3 fwd = new Vector3(-(float)Math.Sin(rad), (float)Math.Cos(rad), 0f);
                Vector3 pilotSpot = pad - fwd * 2.5f;

                // Hold player safely elevated while streaming terrain collision so they NEVER fall under the map!
                bool wasFrozenBefore = player.IsPositionFrozen;
                player.IsPositionFrozen = true;
                player.Position = new Vector3(pilotSpot.X, pilotSpot.Y, pad.Z + 12f);
                player.Heading = layout.StartHeadingDeg;
                Function.Call((Hash)HashRequestCollisionAtCoord, pad.X, pad.Y, pad.Z);
                Function.Call((Hash)HashLoadScene, pad.X, pad.Y, pad.Z);

                float pilotGnd = pad.Z;
                float padGnd = pad.Z;
                bool gotPilotGnd = false;
                bool gotPadGnd = false;
                for (int w = 0; w < 24; w++)
                {
                    Function.Call((Hash)HashRequestCollisionAtCoord, pad.X, pad.Y, pad.Z);
                    bool colReady = Function.Call<bool>((Hash)HashHasCollisionLoadedAroundEntity, player.Handle);
                    gotPilotGnd = TryProbeHighestSurface(pilotSpot.X, pilotSpot.Y, pad.Z + 80f, out pilotGnd);
                    gotPadGnd = TryProbeHighestSurface(pad.X, pad.Y, pad.Z + 80f, out padGnd);
                    if (colReady && gotPilotGnd && gotPadGnd && w >= 2) break;
                    Script.Wait(50);
                }

                pilotSpot.Z = (gotPilotGnd ? pilotGnd : pad.Z) + 0.15f;
                player.Position = pilotSpot;
                player.Heading = layout.StartHeadingDeg;
                player.IsPositionFrozen = wasFrozenBefore;
                droneTeleportedPlayer = true;

                pad.Z = (gotPadGnd ? padGnd : pad.Z) + 0.16f;
                launchPos = pad;
                launchHeading = layout.StartHeadingDeg;
                layout.StartPad = new Vec3(launchPos.X, launchPos.Y, launchPos.Z);
            }
            else
            {
                Vector3 fwd = player.ForwardVector;
                launchPos = player.Position + fwd * 1.6f + new Vector3(0f, 0f, player.IsInVehicle() ? 1.85f : 0.6f);
                RaycastResult clear = World.Raycast(player.Position + new Vector3(0f, 0f, 0.8f), launchPos, IntersectFlags.Everything, player);
                if (clear.DidHit) launchPos = player.Position + new Vector3(0f, 0f, player.IsInVehicle() ? 1.85f : 0.4f);
                if (!player.IsInVehicle())
                {
                    RaycastResult ground = World.Raycast(launchPos + new Vector3(0f, 0f, 1.2f), launchPos - new Vector3(0f, 0f, 4.0f), IntersectFlags.Everything, player);
                    if (ground.DidHit) launchPos = ground.HitPosition + new Vector3(0f, 0f, 0.16f);
                }
                launchHeading = player.Heading;
                layout.StartPad = new Vec3(launchPos.X, launchPos.Y, launchPos.Z);
                layout.StartHeadingDeg = launchHeading;
            }

            // Ground-probe + open-air clearance check for every gate so no gate ever sits inside a building
            if (layout.Gates != null && layout.Gates.Length > 0)
            {
                for (int i = 0; i < layout.Gates.Length; i++)
                {
                    GateWaypoint g = layout.Gates[i];
                    g.Position = ResolveOpenAirGatePosition(g, launchPos.Z);
                    layout.Gates[i] = g;
                }
                DroneTracks.ComputeGateHeadings(layout.Gates);
            }

            Prop spawned = SpawnDroneProp(launchPos, launchHeading, false);
            if (spawned == null || !spawned.Exists())
            {
                if (droneTeleportedPlayer) { player.Position = droneReturnPos; player.Heading = droneReturnHeading; droneTeleportedPlayer = false; }
                prompts.Notify("FPV Drone model still loading - try launching again.");
                return;
            }

            dronePreviousCamera = World.RenderingCamera;
            float startFov = settings.DefaultCameraMode == DroneCameraMode.Fpv ? (float)settings.CameraFovDeg : 72f;
            droneCamera = World.CreateCamera(launchPos, Vector3.Zero, startFov);
            if (droneCamera == null || !droneCamera.Exists())
            {
                spawned.Delete();
                if (droneTeleportedPlayer) { player.Position = droneReturnPos; player.Heading = droneReturnHeading; droneTeleportedPlayer = false; }
                prompts.Notify("FPV camera unavailable.");
                return;
            }

            droneProp = spawned;
            dronePlayer = player;
            droneStartHealth = player.Health;
            startPadPos = new Vec3(launchPos.X, launchPos.Y, launchPos.Z);
            startPadHeading = launchHeading;

            droneFrozePlayer = !player.IsInVehicle();
            if (droneFrozePlayer)
            {
                dronePlayerWasFrozen = player.IsPositionFrozen;
                player.IsPositionFrozen = true;
            }

            // Load saved PB & 20 Hz Nemesis Ghost for this track
            GhostLapData savedGhost = GhostLapData.Deserialize(saveFile.Get(DroneSessionController.GhostSaveKey(layout.Id)));
            float savedBest = saveFile.GetFloat(DroneSessionController.BestLapSaveKey(layout.Id), 0f);
            session.StartSession(settings.SessionMode, layout, settings.TrainingModuleIndex, savedGhost, savedBest);

            // Spawn translucent Nemesis Ghost prop if this session can race a ghost
            if (settings.SessionMode == DroneSessionMode.TimeTrialGhost || settings.SessionMode == DroneSessionMode.MultiGpRace)
            {
                ghostProp = SpawnDroneProp(launchPos, launchHeading, true);
                if (ghostProp != null && ghostProp.Exists()) ghostProp.IsVisible = false;
            }

            droneSim.Reset(startPadPos, startPadHeading, settings, false);
            droneCamAttached = false;
            ApplyDroneCameraMode();
            Function.Call(Hash.SET_FOCUS_ENTITY, droneProp);
            World.RenderingCamera = droneCamera;

            droneLastTickMs = Game.GameTime;
            droneLastLosCheckMs = 0;
            droneLowBattBeepMs = 0;
            droneLosBlocked = false;
            droneModeBtnHeld = true;
            droneCamBtnHeld = true;
            droneActionBtnHeld = true;
            droneStickBtnHeld = true;
            droneMenuBtnHeld = true;
            droneActive = true;
            SyncDroneTransform();
        }

        private void ResetToStartPad()
        {
            if (!droneActive) return;
            droneSim.Reset(startPadPos, startPadHeading, settings, false);
            session.ResetRunState();
            ApplyDroneCameraMode();
            SyncDroneTransform();
            Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
        }

        private void ApplyDroneCameraMode()
        {
            if (droneCamera == null || !droneCamera.Exists() || droneProp == null || !droneProp.Exists()) return;
            if (droneSim.CameraMode == DroneCameraMode.Fpv)
            {
                droneProp.IsVisible = false;
                droneCamera.FieldOfView = droneSim.CameraFovDeg;
                // Rigidly lock camera to entity quaternion matrix with live FPV uptilt (0..60 deg, ZERO gimbal lock!)
                Function.Call((Hash)HashHardAttachCamToEntity, droneCamera.Handle, droneProp.Handle,
                    droneSim.CameraUptiltDeg, 0f, 0f, 0f, 0.14f, 0.04f, true);
                droneCamAttached = true;
            }
            else
            {
                if (droneCamAttached)
                {
                    Function.Call((Hash)HashDetachCam, droneCamera.Handle);
                    droneCamAttached = false;
                }
                droneProp.IsVisible = true;
                droneCamera.FieldOfView = 72f;
            }
        }

        private Prop SpawnDroneProp(Vector3 pos, float heading, bool isGhost)
        {
            for (int i = 0; i < DronePropModels.Length; i++)
            {
                Model model = new Model(DronePropModels[i]);
                if (!model.IsValid || !model.IsInCdImage) continue;
                if (!model.IsLoaded)
                {
                    model.Request(150);
                    if (!model.IsLoaded) continue;
                }
                Prop prop = World.CreateProp(model, pos, false, false);
                model.MarkAsNoLongerNeeded();
                if (prop != null && prop.Exists())
                {
                    prop.IsPersistent = true;
                    prop.IsPositionFrozen = true;
                    prop.Heading = heading;
                    Function.Call(Hash.SET_ENTITY_COLLISION, prop, false, false);
                    if (isGhost) Function.Call((Hash)HashSetEntityAlpha, prop.Handle, 145, false);
                    return prop;
                }
            }
            return null;
        }

        private void StopDrone(string reason)
        {
            bool wasActive = droneActive;
            droneActive = false;
            if (droneCamera != null && droneCamera.Exists())
            {
                if (droneCamAttached)
                {
                    Function.Call((Hash)HashDetachCam, droneCamera.Handle);
                    droneCamAttached = false;
                }
                if (World.RenderingCamera == droneCamera)
                    World.RenderingCamera = dronePreviousCamera != null && dronePreviousCamera.Exists() ? dronePreviousCamera : null;
                droneCamera.Delete();
            }
            if (wasActive) Function.Call(Hash.CLEAR_FOCUS);
            if (droneProp != null && droneProp.Exists()) droneProp.Delete();
            if (ghostProp != null && ghostProp.Exists()) ghostProp.Delete();
            if (droneFrozePlayer && dronePlayer != null && dronePlayer.Exists())
                dronePlayer.IsPositionFrozen = dronePlayerWasFrozen;
            if (droneTeleportedPlayer && dronePlayer != null && dronePlayer.Exists())
            {
                dronePlayer.Position = droneReturnPos;
                dronePlayer.Heading = droneReturnHeading;
            }
            droneProp = null;
            ghostProp = null;
            droneCamera = dronePreviousCamera = null;
            dronePlayer = null;
            droneFrozePlayer = false;
            droneTeleportedPlayer = false;
            if (wasActive && !string.IsNullOrEmpty(reason))
                prompts.Notify(reason);
        }

        private void UpdateDrone(Ped player)
        {
            if (!droneActive) return;

            if (droneProp == null || !droneProp.Exists() || droneCamera == null || !droneCamera.Exists() ||
                dronePlayer == null || !dronePlayer.Exists() || dronePlayer.Handle != player.Handle ||
                IsBusyInStory(player) || player.IsRagdoll || World.RenderingCamera != droneCamera)
            {
                StopDrone("FPV link disconnected.");
                return;
            }
            if (player.Health < droneStartHealth)
            {
                StopDrone("~r~Pilot took damage - FPV link dropped.");
                return;
            }

            // While Lab Menu is open mid-flight, freeze physics cleanly and let user tune live!
            if (menu.IsOpen)
            {
                Function.Call(Hash.HIDE_HUD_AND_RADAR_THIS_FRAME);
                droneLastTickMs = Game.GameTime;
                droneSim.SyncLiveSettings(settings);
                ApplyDroneCameraMode();
                DrawTrackGates();
                return;
            }

            Function.Call(Hash.DISABLE_ALL_CONTROL_ACTIONS, 0);
            Function.Call(Hash.HIDE_HUD_AND_RADAR_THIS_FRAME);

            bool pad = Game.LastInputMethod == InputMethod.GamePad;

            // Open Lab Settings Menu mid-flight (D-pad Up on pad; F11 handled in OnKeyDown)
            bool padMenuDown = pad && Input.DisabledHeld(Control.PhoneUp);
            if (padMenuDown && !droneMenuBtnHeld)
            {
                droneMenuBtnHeld = true;
                OpenMainMenu();
                return;
            }
            droneMenuBtnHeld = padMenuDown;

            // Exit flight (B / Circle or Esc / Backspace)
            if (Input.DisabledPressed(Control.FrontendCancel))
            {
                StopDrone("FPV Drone recalled.");
                return;
            }

            int now = Game.GameTime;
            float dt = (now - droneLastTickMs) / 1000f;
            droneLastTickMs = now;
            if (dt <= 0f || dt > 0.05f) dt = 1f / 60f;

            DroneControlInput input = new DroneControlInput();
            float armStickY = -Input.DisabledAxis(Control.MoveUpDown);
            float armStickX = Input.DisabledAxis(Control.MoveLeftRight);

            // Turtle Mode (when disarmed & inverted) OR Instant Reset to Start Pad (X / Square or R)
            bool actionDown = pad ? Input.DisabledHeld(Control.Jump) : Input.DisabledHeld(Control.Reload);
            if (actionDown && !droneActionBtnHeld)
            {
                if (!droneSim.Armed && droneSim.IsInverted)
                {
                    if (droneSim.TriggerTurtleMode())
                        Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
                }
                else
                {
                    ResetToStartPad();
                }
            }
            droneActionBtnHeld = actionDown;

            // Toggle Stick Visualizer & Mixer HUD (D-pad Down on pad, M on keyboard via key state)
            bool stickDown = pad ? Input.DisabledHeld(Control.PhoneDown) : Game.IsKeyPressed(Keys.M);
            if (stickDown && !droneStickBtnHeld)
            {
                settings.ShowStickVisualizer = !settings.ShowStickVisualizer;
                SaveSettings();
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
            }
            droneStickBtnHeld = stickDown;

            // Cycle flight mode: ACRO -> HORIZON -> ANGLE (Y / Triangle on pad, Tab on keyboard)
            bool modeDown = pad ? Input.DisabledHeld(Control.Enter) : Input.DisabledHeld(Control.SelectWeapon);
            if (modeDown && !droneModeBtnHeld)
            {
                droneSim.CycleFlightMode();
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
            }
            droneModeBtnHeld = modeDown;

            // Toggle FPV / Chase view (RB on pad, V on keyboard)
            bool camDown = pad ? (Input.DisabledHeld(Control.Cover) || Input.DisabledHeld(Control.FrontendRb)) : Input.DisabledHeld(Control.NextCamera);
            if (camDown && !droneCamBtnHeld)
            {
                droneSim.ToggleCameraMode();
                ApplyDroneCameraMode();
            }
            droneCamBtnHeld = camDown;

            // Read pilot flight sticks
            if (!droneSim.Armed)
            {
                droneVisLeftX = armStickX;
                droneVisLeftY = armStickY;
                droneVisRightX = Input.DisabledAxis(Control.LookLeftRight);
                droneVisRightY = -Input.DisabledAxis(Control.LookUpDown);

                if (droneSim.UpdateArming(armStickY, armStickX, dt))
                {
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CONFIRM_BEEP", "HUD_MINI_GAME_SOUNDSET", true);
                }
            }
            else if (pad)
            {
                if (settings.ControllerLayout == DroneControllerLayout.Mode2)
                {
                    input.Throttle = -Input.DisabledAxis(Control.MoveUpDown);
                    input.Yaw = Input.DisabledAxis(Control.MoveLeftRight);
                    input.Pitch = -Input.DisabledAxis(Control.LookUpDown);
                    input.Roll = Input.DisabledAxis(Control.LookLeftRight);
                    droneVisLeftX = input.Yaw;
                    droneVisLeftY = input.Throttle;
                    droneVisRightX = input.Roll;
                    droneVisRightY = input.Pitch;
                }
                else
                {
                    float rt = Input.DisabledAxis(Control.VehicleAccelerate);
                    float lt = Input.DisabledAxis(Control.VehicleBrake);
                    input.Throttle = DroneMath.Clamp(rt - lt, -1f, 1f);
                    input.Pitch = -Input.DisabledAxis(Control.MoveUpDown);
                    input.Roll = Input.DisabledAxis(Control.MoveLeftRight);
                    input.Yaw = Input.DisabledAxis(Control.LookLeftRight);
                    droneVisLeftX = input.Roll;
                    droneVisLeftY = input.Pitch;
                    droneVisRightX = input.Yaw;
                    droneVisRightY = input.Throttle;
                }
            }
            else
            {
                input.Throttle = -Input.DisabledAxis(Control.MoveUpDown);
                input.Yaw = Input.DisabledAxis(Control.MoveLeftRight);
                float pitchKey = (Input.DisabledHeld(Control.FrontendUp) ? 1f : 0f) - (Input.DisabledHeld(Control.FrontendDown) ? 1f : 0f);
                float rollKey = (Input.DisabledHeld(Control.FrontendRight) ? 1f : 0f) - (Input.DisabledHeld(Control.FrontendLeft) ? 1f : 0f);
                float pitchMouse = -Input.DisabledAxis(Control.LookUpDown) * 2.5f;
                float rollMouse = Input.DisabledAxis(Control.LookLeftRight) * 2.5f;
                input.Pitch = Math.Abs(pitchKey) > 0.01f ? pitchKey : DroneMath.Clamp(pitchMouse, -1f, 1f);
                input.Roll = Math.Abs(rollKey) > 0.01f ? rollKey : DroneMath.Clamp(rollMouse, -1f, 1f);
                droneVisLeftX = input.Yaw;
                droneVisLeftY = input.Throttle;
                droneVisRightX = input.Roll;
                droneVisRightY = input.Pitch;
            }

            // During MultiGP 3-2-1 countdown, hold motors at idle on the launch pad until GO!
            if (session.ControlsLockedByCountdown)
            {
                input.Throttle = -1f;
                input.Pitch = 0f;
                input.Roll = 0f;
                input.Yaw = 0f;
                droneSim.Position = startPadPos;
                droneSim.Velocity = Vec3.Zero;
                droneSim.Orientation = Quat.FromGtaEuler(0f, 0f, startPadHeading);
                droneSim.BodyOmega = Vec3.Zero;
            }

            // Probe exact height AGL for Ground Effect
            Vector3 probeFrom = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
            RaycastResult aglHit = World.Raycast(probeFrom, probeFrom - new Vector3(0f, 0f, 40f), IntersectFlags.Everything, droneProp);
            droneSim.HeightAgl = aglHit.DidHit ? (probeFrom.Z - aglHit.HitPosition.Z) : 40f;

            Vec3 prevPos = droneSim.Position;
            if (!session.ControlsLockedByCountdown)
                droneSim.Step(input, dt);

            // Swept collision check against map, vehicles, objects, peds
            Vector3 from = new Vector3(prevPos.X, prevPos.Y, prevPos.Z);
            Vector3 to = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
            Vector3 move = to - from;
            float moveLen = move.Length();
            if (moveLen > 0.002f)
            {
                Vector3 dir = move / moveLen;
                RaycastResult hit = World.Raycast(from, to + dir * 0.22f, IntersectFlags.Everything, droneProp);
                if (hit.DidHit)
                {
                    bool isGround = hit.SurfaceNormal.Z > 0.65f;
                    Vector3 safe = hit.HitPosition + hit.SurfaceNormal * 0.22f;
                    droneSim.ApplyCollision(
                        new Vec3(hit.SurfaceNormal.X, hit.SurfaceNormal.Y, hit.SurfaceNormal.Z),
                        new Vec3(safe.X, safe.Y, safe.Z),
                        isGround);
                }
            }

            // Ground rest check
            Vector3 curPos = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
            RaycastResult floor = World.Raycast(curPos, curPos - new Vector3(0f, 0f, 0.20f), IntersectFlags.Everything, droneProp);
            if (floor.DidHit && droneSim.Velocity.Z < 0f)
            {
                Vector3 safeFloor = floor.HitPosition + new Vector3(0f, 0f, 0.16f);
                droneSim.ApplyCollision(new Vec3(0f, 0f, 1f), new Vec3(safeFloor.X, safeFloor.Y, safeFloor.Z), true);
            }

            // Water short-out check
            OutputArgument waterZArg = new OutputArgument();
            bool overWater = Function.Call<bool>((Hash)HashTestWaterProbe, droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z + 0.5f, 0, waterZArg);
            if (overWater && droneSim.Position.Z <= waterZArg.GetResult<float>() + 0.05f)
            {
                ResetToStartPad();
                prompts.Notify("~r~Water splash! Quad reset to start pad.");
                return;
            }

            // ELRS 250Hz link quality & LOS check (bypassed completely in Free Roam for unlimited range!)
            Vector3 pilotPos = player.Position;
            float dist = pilotPos.DistanceTo(new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z));
            if (session.Mode == DroneSessionMode.FreeRoam)
            {
                droneLosBlocked = false;
                droneSim.SetUnlimitedSignal();
            }
            else
            {
                if (now - droneLastLosCheckMs >= 200)
                {
                    droneLastLosCheckMs = now;
                    RaycastResult los = World.Raycast(pilotPos + new Vector3(0f, 0f, 1.4f),
                        new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z),
                        IntersectFlags.Map | IntersectFlags.Objects, player);
                    droneLosBlocked = los.DidHit;
                }
                droneSim.UpdateSignal(dist, droneLosBlocked, dt);
            }

            if (droneSim.BatteryLow && droneSim.Armed && now - droneLowBattBeepMs >= 2200)
            {
                droneLowBattBeepMs = now;
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "BEEP_RED", "DLC_HEIST_HACKING_SNAKE_SOUNDS", true);
            }
            if (droneSim.SignalLost)
            {
                ResetToStartPad();
                prompts.Notify("~r~ELRS Failsafe - Quad returned to start pad.");
                return;
            }
            if (droneSim.BatteryDepleted)
            {
                ResetToStartPad();
                prompts.Notify("~y~LiPo depleted - Fresh pack installed at start pad.");
                return;
            }

            // Update MultiGP Race / Time Trial + 20 Hz Nemesis Ghost / 6-Module Training
            bool saveGhost;
            session.Update(droneSim, dt, out saveGhost);
            PlaySessionAudioCues();
            if (saveGhost && session.BestGhost != null && session.Layout != null)
            {
                saveFile.SetFloat(DroneSessionController.BestLapSaveKey(session.Layout.Id), session.BestGhost.LapTime);
                saveFile.Set(DroneSessionController.GhostSaveKey(session.Layout.Id), session.BestGhost.Serialize());
                SaveSettings();
                prompts.Notify("~g~New Track PB: " + DronePhysics.FormatLapTime(session.BestGhost.LapTime) + " (20Hz Nemesis Ghost saved!)");
            }

            SyncDroneTransform();
            SyncGhostVisual();
            DrawTrackGates();
            DrawDroneHud(pilotPos, dist, pad);
        }

        private void PlaySessionAudioCues()
        {
            if (session.EventCountdownTick)
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "3_2_1", "HUD_MINI_GAME_SOUNDSET", true);
            if (session.EventGoSignal)
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "GO", "HUD_MINI_GAME_SOUNDSET", true);
            if (session.EventGatePassed)
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CHECKPOINT_PERFECT", "HUD_MINI_GAME_SOUNDSET", true);
            if (session.EventLapComplete)
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "RACE_PLACED", "HUD_AWARDS", true);
            if (session.EventRaceFinished || session.EventTrainingStepComplete)
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "Mission_Pass_Notify", "DLC_HEISTS_GENERAL_FRONTEND_SOUNDS", true);
        }

        private void SyncDroneTransform()
        {
            Vector3 pos = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
            droneProp.Position = pos;
            Function.Call((Hash)HashSetEntityQuaternion, droneProp.Handle,
                droneSim.Orientation.X, droneSim.Orientation.Y, droneSim.Orientation.Z, droneSim.Orientation.W);

            if (droneSim.CameraMode == DroneCameraMode.Chase)
            {
                Vec3 fwd = droneSim.Forward;
                Vector3 horizFwd = new Vector3(fwd.X, fwd.Y, 0f);
                if (horizFwd.Length() < 0.15f) horizFwd = new Vector3(0f, 1f, 0f);
                else horizFwd.Normalize();

                Vector3 chasePos = pos - horizFwd * 2.4f + new Vector3(0f, 0f, 0.78f);
                RaycastResult camHit = World.Raycast(pos, chasePos, IntersectFlags.Map | IntersectFlags.Objects, droneProp);
                droneCamera.Position = camHit.DidHit ? camHit.HitPosition + camHit.SurfaceNormal * 0.25f : chasePos;
                droneCamera.PointAt(pos);
            }
        }

        private void SyncGhostVisual()
        {
            if (ghostProp == null || !ghostProp.Exists()) return;
            if (!session.GhostActive)
            {
                ghostProp.IsVisible = false;
                return;
            }
            ghostProp.IsVisible = true;
            Vector3 gPos = new Vector3(session.GhostPos.X, session.GhostPos.Y, session.GhostPos.Z);
            ghostProp.Position = gPos;
            Function.Call((Hash)HashSetEntityQuaternion, ghostProp.Handle,
                session.GhostRot.X, session.GhostRot.Y, session.GhostRot.Z, session.GhostRot.W);

            // Translucent neon-cyan Nemesis Ghost halo so you can read its line at racing speed
            World.DrawMarker(MarkerType.DebugSphere, gPos, Vector3.Zero, Vector3.Zero,
                new Vector3(0.45f, 0.45f, 0.45f), Color.FromArgb(110, 0, 225, 255));
            World.DrawMarker(MarkerType.ChevronUpx1, gPos + new Vector3(0f, 0f, 0.65f), Vector3.Zero,
                Vector3.Zero, new Vector3(0.55f, 0.55f, 0.55f), Color.FromArgb(190, 0, 225, 255));
        }

        private void DrawTrackGates()
        {
            if (session.Layout == null || session.Layout.Gates == null || session.Layout.Gates.Length == 0) return;
            if (session.Mode == DroneSessionMode.Freestyle || session.Mode == DroneSessionMode.FreeRoam) return;

            Vector3 dPos = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
            GateWaypoint[] gates = session.Layout.Gates;
            int total = gates.Length;

            // Start pad neon outline
            World.DrawMarker(MarkerType.HorizontalCircleSkinny,
                new Vector3(startPadPos.X, startPadPos.Y, startPadPos.Z - 0.12f),
                Vector3.Zero, Vector3.Zero, new Vector3(2.2f, 2.2f, 0.2f), Color.FromArgb(150, 0, 255, 65));

            for (int i = 0; i < total; i++)
            {
                bool active = i == session.GateIndex;
                bool next = i == (session.GateIndex + 1) % total && total > 1;
                Vector3 gPos = new Vector3(gates[i].Position.X, gates[i].Position.Y, gates[i].Position.Z);
                if (!active && !next && dPos.DistanceTo(gPos) > 190f) continue;

                Color ringCol = active ? Color.FromArgb(230, 0, 255, 75)
                    : next ? Color.FromArgb(145, 0, 225, 255)
                    : Color.FromArgb(65, 255, 255, 255);
                float diameter = gates[i].Radius * 1.45f;

                World.DrawMarker((MarkerType)6, gPos, Vector3.Zero, new Vector3(0f, 0f, gates[i].HeadingDeg),
                    new Vector3(diameter, diameter, diameter), ringCol);

                if (active)
                {
                    World.DrawMarker(MarkerType.ChevronUpx1, gPos + new Vector3(0f, 0f, diameter * 0.62f), Vector3.Zero,
                        new Vector3(0f, 0f, gates[i].HeadingDeg), new Vector3(1.6f, 1.6f, 1.6f), Color.FromArgb(230, 0, 255, 75));
                }
            }
        }
    }
}
