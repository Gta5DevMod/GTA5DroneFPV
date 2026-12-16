// GTA5DroneFPV - GTA V world controller:
// Gimbal-lock-free quaternion prop + HARD_ATTACH_CAM_TO_ENTITY FPV camera, curated track pad streaming,
// 3D racing gate hoops, translucent glowing 20 Hz Nemesis Ghost drone, swept collisions, and audio cues.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Collections.Generic;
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
        private const ulong HashSetEntityCoordsNoOffset = 0x239A3351AC1DA385UL;
        private const ulong HashHardAttachCamToEntity = 0x202A5ED9CE01D6E7UL;
        private const ulong HashDetachCam = 0xA2FABBE87F4BAD82UL;
        private const ulong HashStopCamPointing = 0xF33AB75780BA57DEUL;
        private const ulong HashTestWaterProbe = 0x2B3451FA1E3142E2UL;
        private const ulong HashGetMissionFlag = 0xA33CDCCDA663159EUL;
        private const ulong HashIsCutscenePlaying = 0xD33DAA36272177C4UL;
        private const ulong HashSetEntityAlpha = 0x44A0870B7E92D7C0UL;
        private const ulong HashRequestCollisionAtCoord = 0x07503F7948F491A7UL;
        private const ulong HashHasCollisionLoadedAroundEntity = 0xE9676F61BC0B3321UL;
        private const ulong HashLoadScene = 0x4448EB75B4904BDBUL;
        private const ulong HashAddExplosion = 0xE3AD2BDBAEE269ACUL;
        private const ulong HashShootSingleBullet = 0x867654CBC7606F2CUL;
        private const ulong HashGetScreenCoordFromWorld = 0x34E82F05DF2974F5UL;
        private const ulong HashGetPedType = 0xFF059E1E4C01E63CUL;
        private const ulong HashIsPedInCombat = 0x4859F1FC66A6278EUL;
        private const ulong HashIsPedHuman = 0xB980061DA992779DUL;
        private const ulong HashGetWeaponTypeGroup = 0xC3287EE3050FB74CUL;
        private const ulong HashSetNightVision = 0x18F621F7A5B1F85DUL;
        private const ulong HashSetSeeThrough = 0x7E08924259E08CE0UL;
        private const ulong HashGetModelDimensions = 0x03E8D3D5F549087AUL;
        private const uint HashWeaponMg = 0x9D07F764U;
        private const uint HashWeaponFlashlight = 0x8BB05FD7U;

        private struct AiTargetBox
        {
            public Entity Entity;
            public float ScreenX;
            public float ScreenY;
            public float BoxW;
            public float BoxH;
            public float DistanceM;
            public string Label;
            public int Kind; // 0 = Civilian (Green), 1 = Threat/Armed/Hostile (Red), 2 = Pilot (Cyan), 3 = Vehicle (Cyan), 4 = Friendly Police/SWAT/Military (Blue)
            public bool IsHovered;
            public bool IsLocked;
        }

        // GTA V drone prop meshes face -Y (180 deg opposite RAGE +Y forward), so rotate visible props by 180 deg around Z
        private static readonly Quat VisualYaw180 = Quat.FromAxisAngle(new Vec3(0f, 0f, 1f), (float)Math.PI);

        private sealed class DroppedBomb
        {
            public Prop Prop;
            public Vector3 Pos;
            public Vector3 Vel;
            public float Life;
        }

        private static readonly string[] BombPropModels =
        {
            "w_ex_pe",
            "prop_bomb_01",
            "prop_cs_walkie_talkie"
        };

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
        private const float DroneCollisionRadius = 0.34f;
        private const float DroneGroundClearance = 0.34f;
        private const float CameraMinGroundClearance = 0.28f;

        private struct BombRadarBlip
        {
            public float RightM;
            public float FwdM;
            public int Kind; // 0 = Civilian (Green), 1 = Hostile Ped (Red), 2 = Vehicle (Cyan), 3 = Mission Target Vehicle (Bright Red), 4 = Friendly Police/Military (Blue)
        }

        private bool droneModeBtnHeld, droneCamBtnHeld, droneActionBtnHeld, droneStickBtnHeld, droneMenuBtnHeld;
        private bool droneCruiseBtnHeld, droneFireBtnHeld, droneExitBtnHeld, droneAiKeyHeld, droneLockBtnHeld, droneVisionBtnHeld, droneZoomBtnHeld;
        private float droneCamHoldSec, droneActionHoldSec, droneExitHoldSec, droneLbHoldSec, droneStickHoldSec;
        private bool droneCamUsedGimbal, droneActionResetFired, droneLbKillFired, droneStickCleanFired;
        private bool cleanHudMode;
        private static readonly float[] ZoomLevels = { 1f, 2f, 4f, 8f };
        private int zoomIndex;
        private float currentZoomFov = 105f;
        private int droneStaticSeed;
        private int droneLowBattBeepMs;
        private float droneVisLeftX, droneVisLeftY, droneVisRightX, droneVisRightY;
        private DroneVisionMode visionMode = DroneVisionMode.Normal;

        // AI Cam Target Detection & Autonomous Target Lock/Follow state
        private bool aiVisionEnabled;
        private int aiLastScanMs;
        private Ped[] aiCachedPeds = new Ped[0];
        private Vehicle[] aiCachedVehicles = new Vehicle[0];
        private readonly List<AiTargetBox> aiBoxes = new List<AiTargetBox>();
        private int aiThreatCount;
        private Entity aiHoverTarget;
        private Entity aiLockedTarget;
        private float aiFollowStandoff = 8.0f;
        private float aiFollowHeight = 5.0f;

        // Tactical payload state & live C4 Bomb Sight / Top-Down Nadir Radar state
        private readonly List<DroppedBomb> activeBombs = new List<DroppedBomb>();
        private float payloadCooldown;
        private bool warheadDetonatedFlag;
        private bool laserPainting;
        private float laserLockProgress;
        private Vector3 laserTargetPos;
        private float empFlashTimer;
        private Vehicle perchedVehicle;
        private Vector3 perchedLocalOffset;
        private float perchedHeadingOffset;
        private Prop wingmanProp;
        private Vector3 wingmanPos;
        private Vector3 wingmanVel;
        private float wingmanOrbitAngle;
        private readonly List<BombRadarBlip> bombRadarBlips = new List<BombRadarBlip>();
        private Vec3 bombImpactPos;
        private float bombImpactRightM, bombImpactFwdM, bombImpactTimeSec;
        private bool bombDropLocked, bombSightValid;
        private int bombLastScanMs;
        private Ped[] bombCachedPeds = new Ped[0];
        private Vehicle[] bombCachedVehicles = new Vehicle[0];
        private const float BombRadarRangeM = 45.0f;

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

            bool useFixedTrack = ((settings.SessionMode == DroneSessionMode.TacticalOps || settings.SessionMode == DroneSessionMode.DeliveryOps) && !settings.MissionSpawnNearby) ||
                                 (settings.SessionMode != DroneSessionMode.TrainingLab &&
                                  settings.SessionMode != DroneSessionMode.FreeRoam &&
                                  settings.SessionMode != DroneSessionMode.TacticalOps &&
                                  settings.SessionMode != DroneSessionMode.DeliveryOps &&
                                  settings.Track != DroneTrackId.DynamicHere);

            droneReturnPos = player.Position;
            droneReturnHeading = player.Heading;
            droneTeleportedPlayer = false;

            TrackLayout layout;
            if (settings.SessionMode == DroneSessionMode.DeliveryOps)
            {
                DeliveryMissionSpec dSpec = DeliveryMissionSpec.For(settings.DeliveryMission);
                bool fixedPad = !settings.MissionSpawnNearby;
                layout = new TrackLayout
                {
                    Id = DroneTrackId.DynamicHere,
                    Name = dSpec.Title,
                    StartPad = fixedPad ? dSpec.IconicPad : new Vec3(player.Position.X, player.Position.Y, player.Position.Z),
                    StartHeadingDeg = fixedPad ? dSpec.IconicHeadingDeg : player.Heading,
                    IsFixedWorldTrack = fixedPad,
                    Gates = new GateWaypoint[0]
                };
            }
            else if (settings.SessionMode == DroneSessionMode.TacticalOps)
            {
                TacticalMissionSpec mSpec = TacticalMissionSpec.For(settings.TacticalMission);
                bool fixedPad = !settings.MissionSpawnNearby;
                layout = new TrackLayout
                {
                    Id = DroneTrackId.DynamicHere,
                    Name = mSpec.Title,
                    StartPad = fixedPad ? mSpec.IconicPad : new Vec3(player.Position.X, player.Position.Y, player.Position.Z),
                    StartHeadingDeg = fixedPad ? mSpec.IconicHeadingDeg : player.Heading,
                    IsFixedWorldTrack = fixedPad,
                    Gates = new GateWaypoint[0]
                };
            }
            else if (settings.SessionMode == DroneSessionMode.TrainingLab)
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

                pad.Z = (gotPadGnd ? padGnd : pad.Z) + DroneGroundClearance;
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
                    if (ground.DidHit) launchPos = ground.HitPosition + new Vector3(0f, 0f, DroneGroundClearance);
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
            droneCruiseBtnHeld = true;
            droneFireBtnHeld = true;
            droneExitBtnHeld = true;
            droneLockBtnHeld = true;
            droneVisionBtnHeld = true;
            droneZoomBtnHeld = true;
            droneAiKeyHeld = false;
            droneCamHoldSec = 0f;
            droneActionHoldSec = 0f;
            droneExitHoldSec = 0f;
            droneLbHoldSec = 0f;
            droneStickHoldSec = 0f;
            droneCamUsedGimbal = false;
            droneActionResetFired = false;
            droneLbKillFired = false;
            droneStickCleanFired = false;
            cleanHudMode = false;
            zoomIndex = 0;
            currentZoomFov = settings.CameraFovDeg;
            bombRadarBlips.Clear();
            bombSightValid = false;
            bombDropLocked = false;
            bombLastScanMs = 0;
            ResetVisionMode();
            aiLastScanMs = 0;
            aiBoxes.Clear();
            aiThreatCount = 0;
            aiHoverTarget = null;
            aiLockedTarget = null;
            payloadCooldown = 0f;
            warheadDetonatedFlag = false;
            perchedVehicle = null;
            laserPainting = false;
            laserLockProgress = 0f;
            empFlashTimer = 0f;
            ClearDroppedBombs();
            droneActive = true;
            SyncDroneTransform();
            if (settings.SessionMode == DroneSessionMode.TacticalOps)
            {
                StartTacticalMission(launchPos, launchHeading);
            }
            else if (settings.SessionMode == DroneSessionMode.DeliveryOps)
            {
                StartDeliveryMission(launchPos, launchHeading);
            }
        }

        private void RespawnStrikeQuadOnly()
        {
            if (!droneActive) return;
            aiLockedTarget = null;
            perchedVehicle = null;
            laserPainting = false;
            laserLockProgress = 0f;
            payloadCooldown = 0f;
            warheadDetonatedFlag = false;
            zoomIndex = 0;
            currentZoomFov = settings.CameraFovDeg;
            droneSim.Reset(startPadPos, startPadHeading, settings, false);
            ApplyDroneCameraMode();
            SyncDroneTransform();
            Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
        }

        private void ResetToStartPad()
        {
            if (!droneActive) return;
            aiLockedTarget = null;
            perchedVehicle = null;
            laserPainting = false;
            laserLockProgress = 0f;
            payloadCooldown = 0f;
            warheadDetonatedFlag = false;
            zoomIndex = 0;
            currentZoomFov = settings.CameraFovDeg;
            droneSim.Reset(startPadPos, startPadHeading, settings, false);
            session.ResetRunState();
            ApplyDroneCameraMode();
            SyncDroneTransform();
            if (settings.SessionMode == DroneSessionMode.TacticalOps)
            {
                StartTacticalMission(new Vector3(startPadPos.X, startPadPos.Y, startPadPos.Z), startPadHeading);
            }
            else if (settings.SessionMode == DroneSessionMode.DeliveryOps)
            {
                StartDeliveryMission(new Vector3(startPadPos.X, startPadPos.Y, startPadPos.Z), startPadHeading);
            }
            Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
        }

        private void ApplyDroneCameraMode()
        {
            if (droneCamera == null || !droneCamera.Exists() || droneProp == null || !droneProp.Exists()) return;
            if (droneSim.CameraMode == DroneCameraMode.Fpv)
            {
                // Clear persistent PointAt target from Chase mode before re-attaching front FPV lens!
                Function.Call((Hash)HashStopCamPointing, droneCamera.Handle);
                if (droneCamAttached)
                    Function.Call((Hash)HashDetachCam, droneCamera.Handle);
                droneProp.IsVisible = false;
                droneCamera.FieldOfView = currentZoomFov;
                // Rigidly lock camera to entity quaternion matrix with live FPV uptilt + any active Gimbal Pan/Tilt!
                float pitchAttach = droneSim.CameraUptiltDeg + (droneSim.GimbalActive ? droneSim.GimbalPitchDeg : 0f);
                float yawAttach = droneSim.GimbalActive ? droneSim.GimbalYawDeg : 0f;
                Function.Call((Hash)HashHardAttachCamToEntity, droneCamera.Handle, droneProp.Handle,
                    pitchAttach, 0f, yawAttach, 0f, 0.14f, 0.04f, true);
                droneCamAttached = true;
            }
            else
            {
                if (droneCamAttached)
                {
                    Function.Call((Hash)HashDetachCam, droneCamera.Handle);
                    droneCamAttached = false;
                }
                Function.Call((Hash)HashStopCamPointing, droneCamera.Handle);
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
            ResetVisionMode();
            CleanupDeliveryMission();
            CleanupTacticalMission();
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
            if (wingmanProp != null && wingmanProp.Exists()) wingmanProp.Delete();
            ClearDroppedBombs();
            perchedVehicle = null;
            laserPainting = false;
            laserLockProgress = 0f;
            empFlashTimer = 0f;
            aiLockedTarget = null;
            aiHoverTarget = null;
            if (droneFrozePlayer && dronePlayer != null && dronePlayer.Exists())
                dronePlayer.IsPositionFrozen = dronePlayerWasFrozen;
            if (droneTeleportedPlayer && dronePlayer != null && dronePlayer.Exists())
            {
                dronePlayer.Position = droneReturnPos;
                dronePlayer.Heading = droneReturnHeading;
            }
            droneProp = null;
            ghostProp = null;
            wingmanProp = null;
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
            bool camDown = pad ? (Input.DisabledHeld(Control.Cover) || Input.DisabledHeld(Control.FrontendRb)) : Input.DisabledHeld(Control.NextCamera);
            // While holding RB on controller, D-pad becomes a precision hover micro-thruster (suppresses Menu / Vision / HUD D-pad shortcuts!)
            bool dpadForGimbal = pad && camDown;

            // Open Lab Settings Menu mid-flight (D-pad Up on pad when NOT holding RB; F11 handled in OnKeyDown)
            bool padMenuDown = pad && !dpadForGimbal && Input.DisabledHeld(Control.PhoneUp);
            if (padMenuDown && !droneMenuBtnHeld)
            {
                droneMenuBtnHeld = true;
                OpenMainMenu();
                return;
            }
            droneMenuBtnHeld = padMenuDown;

            int now = Game.GameTime;
            float dt = (now - droneLastTickMs) / 1000f;
            droneLastTickMs = now;
            if (dt <= 0f || dt > 0.05f) dt = 1f / 60f;

            // B (pad) / Esc or Backspace (KB): TAP = Toggle AI Vision (Bodycam), HOLD 0.55s = Recall Drone & Exit!
            bool exitDown = Input.DisabledHeld(Control.FrontendCancel);
            if (exitDown)
            {
                if (!droneExitBtnHeld) droneExitHoldSec = 0f;
                droneExitHoldSec += dt;
                if (droneExitHoldSec >= 0.55f)
                {
                    StopDrone("FPV Drone recalled.");
                    return;
                }
            }
            else
            {
                if (droneExitBtnHeld && droneExitHoldSec > 0.01f && droneExitHoldSec < 0.55f && pad)
                {
                    ToggleAiVision();
                }
                droneExitHoldSec = 0f;
            }
            droneExitBtnHeld = exitDown;

            // Keyboard dedicated AI Vision toggle (T key)
            bool aiKeyDown = !pad && Game.IsKeyPressed(Keys.T);
            if (aiKeyDown && !droneAiKeyHeld) ToggleAiVision();
            droneAiKeyHeld = aiKeyDown;

            DroneControlInput input = new DroneControlInput();
            float armStickY = -Input.DisabledAxis(Control.MoveUpDown);
            float armStickX = Input.DisabledAxis(Control.MoveLeftRight);

            // Cruise / Autopilot Speed Lock toggle: L3 (pad, Mode 2 & Triggers) | C (KB)
            bool mode2Pad = pad && settings.ControllerLayout == DroneControllerLayout.Mode2;
            bool cruiseDown = pad ? Input.DisabledHeld(Control.Duck) : Game.IsKeyPressed(Keys.C);
            if (cruiseDown && !droneCruiseBtnHeld)
            {
                if (droneSim.Armed)
                {
                    aiLockedTarget = null;
                    droneSim.CancelFollow();
                    bool locked = droneSim.ToggleCruiseLock();
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, locked ? "CONFIRM_BEEP" : "NAV_UP_DOWN",
                        locked ? "HUD_MINI_GAME_SOUNDSET" : "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
                }
            }
            droneCruiseBtnHeld = cruiseDown;

            // Night Vision / Thermal FLIR Vision Mode toggle: D-pad Right (pad when NOT holding RB) | N (KB)
            bool visionDown = pad ? (!dpadForGimbal && Input.DisabledHeld(Control.PhoneRight)) : Game.IsKeyPressed(Keys.N);
            if (visionDown && !droneVisionBtnHeld)
            {
                visionMode = (DroneVisionMode)(((int)visionMode + 1) % 3);
                ApplyVisionMode();
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CONFIRM_BEEP", "HUD_MINI_GAME_SOUNDSET", true);
            }
            droneVisionBtnHeld = visionDown;

            // Tactical Optical Camera Zoom (1x -> 2x -> 4x -> 8x): A button (pad) | Z key (KB)
            bool zoomDown = pad ? (Input.DisabledHeld(Control.FrontendAccept) || Input.DisabledHeld(Control.Sprint)) : Game.IsKeyPressed(Keys.Z);
            if (zoomDown && !droneZoomBtnHeld)
            {
                zoomIndex = (zoomIndex + 1) % ZoomLevels.Length;
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
            }
            droneZoomBtnHeld = zoomDown;

            float targetFov = DronePhysics.ComputeZoomedFov(droneSim.CameraFovDeg, ZoomLevels[zoomIndex], droneSim.OverdriveLevel);
            currentZoomFov += (targetFov - currentZoomFov) * (1f - (float)Math.Exp(-dt * 12f));

            // Realistic Overdrive / Pursuit Hyper-Speed Boost: Hold LT (Mode 2 pad, analog!) | Hold Left Shift (KB)
            float overdriveCmd = 0f;
            if (droneSim.Armed)
            {
                if (mode2Pad)
                {
                    float ltVal = Input.DisabledAxis(Control.VehicleBrake);
                    if (ltVal > 0.08f) overdriveCmd = DroneMath.Clamp((ltVal - 0.08f) / 0.92f, 0f, 1f);
                }
                else if (!pad && Game.IsKeyPressed(Keys.LShiftKey))
                {
                    overdriveCmd = 1f;
                }
            }
            input.Overdrive = overdriveCmd;

            // X (pad) / R (KB): TAP = Unstick / Turtle Flip (works inverted, tilted, or wedged!), HOLD 0.60s = Reset to Start Pad!
            bool hasPayload = settings.Payload != DronePayloadMode.None;
            bool rtDown = mode2Pad && Input.DisabledAxis(Control.VehicleAccelerate) > 0.55f;
            bool actionDown = (pad ? Input.DisabledHeld(Control.Jump) : Input.DisabledHeld(Control.Reload)) || (!hasPayload && !HasCargoWinchEquipped && rtDown);
            if (actionDown)
            {
                if (!droneActionBtnHeld)
                {
                    droneActionHoldSec = 0f;
                    droneActionResetFired = false;
                }
                droneActionHoldSec += dt;
                if (!droneActionResetFired && droneActionHoldSec >= 0.60f)
                {
                    droneActionResetFired = true;
                    ResetToStartPad();
                }
            }
            else
            {
                if (droneActionBtnHeld && !droneActionResetFired && droneActionHoldSec > 0.01f)
                {
                    if (droneSim.TriggerTurtleMode())
                        Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
                    else
                        Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
                }
                droneActionHoldSec = 0f;
                droneActionResetFired = false;
            }
            droneActionBtnHeld = actionDown;

            // Tactical Payload / Cannon trigger (Mode 2 pad: RT | Triggers Easy pad: LB | KB/M: Left Click or Space)
            if (payloadCooldown > 0f)
            {
                payloadCooldown -= dt;
                if (payloadCooldown < 0f) payloadCooldown = 0f;
            }
            bool fireHeld = false;
            if (hasPayload || HasCargoWinchEquipped)
            {
                if (pad)
                    fireHeld = mode2Pad ? rtDown : Input.DisabledHeld(Control.SelectWeapon);
                else
                    fireHeld = Input.DisabledHeld(Control.Attack) || Input.DisabledHeld(Control.Jump);
            }
            bool fireJustPressed = fireHeld && !droneFireBtnHeld;
            droneFireBtnHeld = fireHeld;
            bool winchTogglePressed = !hasPayload && HasCargoWinchEquipped && fireJustPressed;

            // LB (Mode 2 pad): TAP (<0.50s) = AI Target Lock/Follow (when AI Cam ON) | HOLD (>=0.50s) = Kill Motors (Disarm)!
            // (In Triggers Easy with Payload on LB: R3 = AI Lock/Follow, LS Down+Left = Kill Motors; KB: G = AI Lock, Hold K or S+A = Kill Motors)
            if (pad && (mode2Pad || !hasPayload))
            {
                bool lbDown = Input.DisabledHeld(Control.SelectWeapon);
                if (lbDown)
                {
                    if (!droneLockBtnHeld)
                    {
                        droneLbHoldSec = 0f;
                        droneLbKillFired = false;
                    }
                    droneLbHoldSec += dt;
                    if (!droneLbKillFired && droneLbHoldSec >= 0.50f && droneSim.Armed)
                    {
                        droneLbKillFired = true;
                        droneSim.Disarm();
                        aiLockedTarget = null;
                        Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
                    }
                }
                else
                {
                    if (droneLockBtnHeld && !droneLbKillFired && droneLbHoldSec > 0.01f && aiVisionEnabled)
                    {
                        ToggleAiTargetLock();
                    }
                    droneLbHoldSec = 0f;
                    droneLbKillFired = false;
                }
                droneLockBtnHeld = lbDown;
            }
            else
            {
                droneLbHoldSec = 0f;
                droneLbKillFired = false;
                bool lockDown = false;
                if (aiVisionEnabled)
                    lockDown = pad ? Input.DisabledHeld(Control.LookBehind) : Game.IsKeyPressed(Keys.G);
                if (lockDown && !droneLockBtnHeld)
                    ToggleAiTargetLock();
                droneLockBtnHeld = lockDown;
            }

            // D-pad Down (pad when NOT holding RB) / M (KB): TAP = Toggle Stick Visualizer & Mixer | HOLD (0.45s) = Toggle Clean HUD
            bool stickDown = pad ? (!dpadForGimbal && Input.DisabledHeld(Control.PhoneDown)) : Game.IsKeyPressed(Keys.M);
            if (stickDown)
            {
                if (!droneStickBtnHeld)
                {
                    droneStickHoldSec = 0f;
                    droneStickCleanFired = false;
                }
                droneStickHoldSec += dt;
                if (!droneStickCleanFired && droneStickHoldSec >= 0.45f)
                {
                    droneStickCleanFired = true;
                    cleanHudMode = !cleanHudMode;
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CONFIRM_BEEP", "HUD_MINI_GAME_SOUNDSET", true);
                }
            }
            else
            {
                if (droneStickBtnHeld && !droneStickCleanFired && droneStickHoldSec > 0.01f)
                {
                    settings.ShowStickVisualizer = !settings.ShowStickVisualizer;
                    SaveSettings();
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
                }
                droneStickHoldSec = 0f;
                droneStickCleanFired = false;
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

            // RB (pad) / V (KB): TAP = Toggle FPV / Chase, HOLD = Gimbal Pan/Tilt Camera + D-pad Precision Hover Nudge!
            if (camDown)
            {
                if (!droneCamBtnHeld)
                {
                    droneCamHoldSec = 0f;
                    droneCamUsedGimbal = false;
                }
                droneCamHoldSec += dt;

                // Read D-pad micro-nudge while holding RB (or IJKL on KB while holding V)
                float nudgeFwd = 0f;
                float nudgeRight = 0f;
                if (pad)
                {
                    if (Input.DisabledHeld(Control.PhoneUp)) nudgeFwd += 1f;
                    if (Input.DisabledHeld(Control.PhoneDown)) nudgeFwd -= 1f;
                    if (Input.DisabledHeld(Control.PhoneRight)) nudgeRight += 1f;
                    if (Input.DisabledHeld(Control.PhoneLeft)) nudgeRight -= 1f;
                }
                else
                {
                    if (Game.IsKeyPressed(Keys.I)) nudgeFwd += 1f;
                    if (Game.IsKeyPressed(Keys.K)) nudgeFwd -= 1f;
                    if (Game.IsKeyPressed(Keys.L)) nudgeRight += 1f;
                    if (Game.IsKeyPressed(Keys.J)) nudgeRight -= 1f;
                }
                bool anyNudge = Math.Abs(nudgeFwd) > 0.01f || Math.Abs(nudgeRight) > 0.01f;

                if (droneCamHoldSec >= 0.22f || anyNudge)
                {
                    droneCamUsedGimbal = true;
                    input.GimbalNudgeFwd = nudgeFwd;
                    input.GimbalNudgeRight = nudgeRight;
                    float gPan, gTilt;
                    if (pad)
                    {
                        gPan = Input.DisabledAxis(Control.LookLeftRight);
                        gTilt = -Input.DisabledAxis(Control.LookUpDown);
                    }
                    else
                    {
                        float pKey = (Input.DisabledHeld(Control.FrontendRight) ? 1f : 0f) - (Input.DisabledHeld(Control.FrontendLeft) ? 1f : 0f);
                        float tKey = (Input.DisabledHeld(Control.FrontendUp) ? 1f : 0f) - (Input.DisabledHeld(Control.FrontendDown) ? 1f : 0f);
                        gPan = Math.Abs(pKey) > 0.01f ? pKey : DroneMath.Clamp(Input.DisabledAxis(Control.LookLeftRight) * 2.5f, -1f, 1f);
                        gTilt = Math.Abs(tKey) > 0.01f ? tKey : DroneMath.Clamp(-Input.DisabledAxis(Control.LookUpDown) * 2.5f, -1f, 1f);
                    }
                    droneSim.UpdateGimbalLook(gPan, gTilt, dt, ZoomLevels[zoomIndex]);
                    if (droneSim.CameraMode == DroneCameraMode.Fpv)
                        ApplyDroneCameraMode();
                }
            }
            else
            {
                if (droneCamBtnHeld)
                {
                    if (droneCamUsedGimbal)
                    {
                        droneSim.ResetGimbalLook();
                        ApplyDroneCameraMode();
                    }
                    else if (droneCamHoldSec > 0.005f)
                    {
                        droneSim.ToggleCameraMode();
                        ApplyDroneCameraMode();
                    }
                }
                droneCamHoldSec = 0f;
                droneCamUsedGimbal = false;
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
                    input.Pitch = droneSim.GimbalActive ? 0f : -Input.DisabledAxis(Control.LookUpDown);
                    input.Roll = droneSim.GimbalActive ? 0f : Input.DisabledAxis(Control.LookLeftRight);
                    droneVisLeftX = input.Yaw;
                    droneVisLeftY = input.Throttle;
                    droneVisRightX = input.Roll;
                    droneVisRightY = input.Pitch;

                    // Authentic Betaflight stick disarm: Hold LS Down + Left for 0.60s (works on ground & perched on cars!)
                    if (droneSim.UpdateStickDisarm(armStickY, armStickX, dt))
                    {
                        aiLockedTarget = null;
                        Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
                    }
                }
                else
                {
                    float rt = Input.DisabledAxis(Control.VehicleAccelerate);
                    float lt = Input.DisabledAxis(Control.VehicleBrake);
                    input.Throttle = DroneMath.Clamp(rt - lt, -1f, 1f);
                    input.Pitch = droneSim.GimbalActive ? 0f : -Input.DisabledAxis(Control.MoveUpDown);
                    input.Roll = droneSim.GimbalActive ? 0f : Input.DisabledAxis(Control.MoveLeftRight);
                    input.Yaw = droneSim.GimbalActive ? 0f : Input.DisabledAxis(Control.LookLeftRight);
                    droneVisLeftX = input.Roll;
                    droneVisLeftY = input.Pitch;
                    droneVisRightX = input.Yaw;
                    droneVisRightY = input.Throttle;

                    if (droneSim.UpdateStickDisarm(armStickY, armStickX, dt))
                    {
                        aiLockedTarget = null;
                        Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
                    }
                }
            }
            else
            {
                input.Throttle = -Input.DisabledAxis(Control.MoveUpDown);
                input.Yaw = Input.DisabledAxis(Control.MoveLeftRight);
                if (droneSim.GimbalActive)
                {
                    input.Pitch = 0f;
                    input.Roll = 0f;
                }
                else
                {
                    float pitchKey = (Input.DisabledHeld(Control.FrontendUp) ? 1f : 0f) - (Input.DisabledHeld(Control.FrontendDown) ? 1f : 0f);
                    float rollKey = (Input.DisabledHeld(Control.FrontendRight) ? 1f : 0f) - (Input.DisabledHeld(Control.FrontendLeft) ? 1f : 0f);
                    float pitchMouse = -Input.DisabledAxis(Control.LookUpDown) * 2.5f;
                    float rollMouse = Input.DisabledAxis(Control.LookLeftRight) * 2.5f;
                    input.Pitch = Math.Abs(pitchKey) > 0.01f ? pitchKey : DroneMath.Clamp(pitchMouse, -1f, 1f);
                    input.Roll = Math.Abs(rollKey) > 0.01f ? rollKey : DroneMath.Clamp(rollMouse, -1f, 1f);
                }
                droneVisLeftX = input.Yaw;
                droneVisLeftY = input.Throttle;
                droneVisRightX = input.Roll;
                droneVisRightY = input.Pitch;

                if (droneSim.UpdateStickDisarm(armStickY, armStickX, dt))
                {
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
                }
            }

            // Hard pitch pullback cleanly disengages Cruise Lock when not panning gimbal
            if (droneSim.CruiseActive && !droneSim.GimbalActive && input.Pitch < -0.75f)
            {
                droneSim.CancelCruiseLock();
            }

            // Update Autonomous AI Target Follow when locked onto a person or vehicle
            if (aiLockedTarget != null)
            {
                bool manualBreak = !droneSim.GimbalActive && (Math.Abs(input.Pitch) > 0.78f || Math.Abs(input.Roll) > 0.78f);
                if (!aiVisionEnabled || !droneSim.Armed || !aiLockedTarget.Exists() || aiLockedTarget.IsDead || manualBreak)
                {
                    aiLockedTarget = null;
                    droneSim.CancelFollow();
                }
                else
                {
                    if (Math.Abs(input.Throttle) > 0.14f)
                        aiFollowHeight = DroneMath.Clamp(aiFollowHeight + input.Throttle * 8.0f * dt, 2.5f, 26.0f);
                    Vector3 tp = aiLockedTarget.Position;
                    Vector3 tv = aiLockedTarget.Velocity;
                    droneSim.SetFollowTarget(new Vec3(tp.X, tp.Y, tp.Z), new Vec3(tv.X, tv.Y, tv.Z), aiFollowStandoff, aiFollowHeight);
                }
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

            if (empFlashTimer > 0f)
            {
                empFlashTimer -= dt;
                if (empFlashTimer < 0f) empFlashTimer = 0f;
            }

            // Smooth vehicle roof lock: ride cleanly on parked or moving vehicles until pilot applies liftoff throttle
            bool ridingVehicle = false;
            if (perchedVehicle != null)
            {
                if (!perchedVehicle.Exists() || perchedVehicle.IsDead || session.ControlsLockedByCountdown)
                {
                    perchedVehicle = null;
                }
                else if (droneSim.Armed && input.Throttle > -0.64f)
                {
                    Vector3 vv = perchedVehicle.Velocity;
                    droneSim.Velocity = new Vec3(vv.X, vv.Y, Math.Max(0.8f, vv.Z + 0.8f));
                    droneSim.HeightAgl = 0.4f;
                    perchedVehicle = null;
                }
                else
                {
                    Vector3 worldSpot = perchedVehicle.GetOffsetPosition(perchedLocalOffset);
                    Vector3 vv = perchedVehicle.Velocity;
                    droneSim.Position = new Vec3(worldSpot.X, worldSpot.Y, worldSpot.Z);
                    droneSim.Velocity = new Vec3(vv.X, vv.Y, vv.Z);
                    droneSim.Orientation = Quat.FromGtaEuler(0f, 0f, perchedVehicle.Heading + perchedHeadingOffset);
                    droneSim.LevelFlatOnSurface();
                    droneSim.HeightAgl = 0f;
                    ridingVehicle = true;
                }
            }

            // Probe exact height AGL above ground/vehicle rest level for Ground Effect
            if (!ridingVehicle)
            {
                Vector3 probeFrom = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z + 0.10f);
                RaycastResult aglHit = World.Raycast(probeFrom, probeFrom - new Vector3(0f, 0f, 40f), IntersectFlags.Everything, droneProp);
                droneSim.HeightAgl = aglHit.DidHit ? Math.Max(0f, (droneSim.Position.Z - aglHit.HitPosition.Z) - DroneGroundClearance) : 40f;
            }

            Vec3 prevPos = droneSim.Position;
            if (!session.ControlsLockedByCountdown && !ridingVehicle)
                droneSim.Step(input, dt);

            float frameImpactSpeed = 0f;

            // Swept collision check against map, vehicles, objects, peds (0.34m clearance protects camera near-clip!)
            if (!ridingVehicle)
            {
                Vector3 from = new Vector3(prevPos.X, prevPos.Y, prevPos.Z);
                Vector3 to = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
                Vector3 move = to - from;
                float moveLen = move.Length();
                if (moveLen > 0.002f)
                {
                    Vector3 dir = move / moveLen;
                    RaycastResult hit = World.Raycast(from, to + dir * DroneCollisionRadius, IntersectFlags.Everything, droneProp);
                    if (hit.DidHit)
                    {
                        bool isGround = hit.SurfaceNormal.Z > 0.65f;
                        Vector3 safe = hit.HitPosition + hit.SurfaceNormal * DroneCollisionRadius;
                        droneSim.ApplyCollision(
                            new Vec3(hit.SurfaceNormal.X, hit.SurfaceNormal.Y, hit.SurfaceNormal.Z),
                            new Vec3(safe.X, safe.Y, safe.Z),
                            isGround);
                        if (droneSim.LastImpactSpeed > frameImpactSpeed) frameImpactSpeed = droneSim.LastImpactSpeed;
                    }
                }

                // Unconditional ground & FPV lens near-clip floor guard!
                Vector3 curPos = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
                RaycastResult floor = World.Raycast(curPos + new Vector3(0f, 0f, 0.55f), curPos - new Vector3(0f, 0f, 0.65f), IntersectFlags.Everything, droneProp);
                if (floor.DidHit)
                {
                    float minCenterZ = floor.HitPosition.Z + DroneGroundClearance;
                    Vec3 lensOffsetWorld = droneSim.Orientation.Rotate(new Vec3(0f, 0.14f, 0.04f));
                    float lensGroundZ = floor.HitPosition.Z;
                    RaycastResult lensFloor = World.Raycast(
                        new Vector3(curPos.X + lensOffsetWorld.X, curPos.Y + lensOffsetWorld.Y, curPos.Z + 0.55f),
                        new Vector3(curPos.X + lensOffsetWorld.X, curPos.Y + lensOffsetWorld.Y, curPos.Z - 0.65f),
                        IntersectFlags.Everything, droneProp);
                    if (lensFloor.DidHit && lensFloor.HitPosition.Z > lensGroundZ) lensGroundZ = lensFloor.HitPosition.Z;
                    float lensRequiredCenterZ = lensGroundZ + CameraMinGroundClearance - lensOffsetWorld.Z;
                    if (lensRequiredCenterZ > minCenterZ) minCenterZ = lensRequiredCenterZ;

                    if (droneSim.Position.Z < minCenterZ)
                    {
                        if (droneSim.Velocity.Z < -0.5f)
                        {
                            droneSim.ApplyCollision(new Vec3(0f, 0f, 1f), new Vec3(droneSim.Position.X, droneSim.Position.Y, minCenterZ), true);
                            if (droneSim.LastImpactSpeed > frameImpactSpeed) frameImpactSpeed = droneSim.LastImpactSpeed;
                        }
                        else
                        {
                            droneSim.Position = new Vec3(droneSim.Position.X, droneSim.Position.Y, minCenterZ);
                            if (droneSim.Velocity.Z < 0f)
                                droneSim.Velocity = new Vec3(droneSim.Velocity.X, droneSim.Velocity.Y, 0f);
                        }
                    }
                }

                // Vehicle roof solid surface guard + smooth roof locking when landing at low throttle / disarmed
                CheckMovingVehicleRoofGuard(input.Throttle);
            }

            // Update Autonomous Wingman / Chase Drone (when enabled)
            UpdateWingmanDrone(dt);

            // Update Tactical Payloads (C4 Drop, Impact Warhead, Tracer Cannon, Laser Designator, EMP Pulse)
            UpdateDroppedBombs(dt);
            if (UpdatePayloadWeapons(player, fireHeld, fireJustPressed, frameImpactSpeed, dt))
                return;

            // Water short-out check
            OutputArgument waterZArg = new OutputArgument();
            bool overWater = Function.Call<bool>((Hash)HashTestWaterProbe, droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z + 0.5f, 0, waterZArg);
            if (overWater && droneSim.Position.Z <= waterZArg.GetResult<float>() + 0.05f)
            {
                if (IsTacticalOpsActive || IsDeliveryOpsActive) RespawnStrikeQuadOnly();
                else ResetToStartPad();
                prompts.Notify("~r~Water splash! Quad reset to start pad.");
                return;
            }

            // ELRS 250Hz link quality & LOS check (bypassed completely in Free Roam, Tactical Ops & Delivery Ops!)
            Vector3 pilotPos = player.Position;
            float dist = pilotPos.DistanceTo(new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z));
            if (session.Mode == DroneSessionMode.FreeRoam || session.Mode == DroneSessionMode.TacticalOps || session.Mode == DroneSessionMode.DeliveryOps)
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
                if (IsTacticalOpsActive || IsDeliveryOpsActive) RespawnStrikeQuadOnly();
                else ResetToStartPad();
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
            if (IsTacticalOpsActive)
                UpdateTacticalMission(dt);
            UpdateCargoWinchAndDelivery(dt, winchTogglePressed);
            UpdateAiVisionTargets(now);
            UpdateBombSight(now);
            DrawDroneHud(pilotPos, dist, pad);
        }

        private void UpdateBombSight(int now)
        {
            bombRadarBlips.Clear();
            bombDropLocked = false;
            bombSightValid = false;
            if (settings.Payload != DronePayloadMode.BombDrop || !droneActive) return;

            Vec3 dropPos = droneSim.Position - droneSim.Up * 0.30f;
            float baseSurfZ = ProbeBombSurfaceZ(dropPos.X, dropPos.Y, dropPos.Z);
            float tImp;
            Vec3 approxImp = DronePhysics.PredictBombImpact(dropPos, droneSim.Velocity, baseSurfZ, out tImp);
            float exactSurfZ = ProbeBombSurfaceZ(approxImp.X, approxImp.Y, Math.Max(dropPos.Z, approxImp.Z + 10f));
            bombImpactPos = DronePhysics.PredictBombImpact(dropPos, droneSim.Velocity, exactSurfZ, out bombImpactTimeSec);
            bombSightValid = true;

            // Compute nose-up heading from live horizontal forward vector
            Vec3 fwd = droneSim.Forward;
            float hdgDeg;
            if (fwd.X * fwd.X + fwd.Y * fwd.Y > 0.04f)
            {
                hdgDeg = (float)(Math.Atan2(-fwd.X, fwd.Y) * DroneMath.Rad2Deg);
            }
            else
            {
                float ep, er, ey;
                droneSim.Orientation.ToGtaEuler(out ep, out er, out ey);
                hdgDeg = ey;
            }

            DronePhysics.WorldDeltaToRadarLocal(bombImpactPos - droneSim.Position, hdgDeg, out bombImpactRightM, out bombImpactFwdM);

            // Refresh nearby ground entities for top-down radar scope (reusing AI Cam cache when fresh!)
            Vector3 dPos = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
            if (now - bombLastScanMs >= 140)
            {
                bombLastScanMs = now;
                bombCachedVehicles = (aiVisionEnabled && aiCachedVehicles != null && aiCachedVehicles.Length > 0)
                    ? aiCachedVehicles : World.GetNearbyVehicles(dPos, BombRadarRangeM + 10f);
                bombCachedPeds = (aiVisionEnabled && aiCachedPeds != null && aiCachedPeds.Length > 0)
                    ? aiCachedPeds : World.GetNearbyPeds(dPos, BombRadarRangeM + 10f);
            }

            // Plot mission target vehicles first (highest priority, bright red squares!)
            for (int i = 0; i < missionTargetVehicles.Count; i++)
            {
                Vehicle v = missionTargetVehicles[i];
                if (v == null || !v.Exists() || v.IsDead || v.EngineHealth <= 0f) continue;
                AddBombRadarBlip(v.Position, hdgDeg, 3, true);
            }

            // Plot nearby world vehicles (blue for friendly Police/Military, cyan for civilian)
            if (bombCachedVehicles != null)
            {
                int added = 0;
                for (int i = 0; i < bombCachedVehicles.Length && added < 14; i++)
                {
                    Vehicle v = bombCachedVehicles[i];
                    if (v == null || !v.Exists() || v.IsDead) continue;
                    if (IsMissionTargetVehicle(v)) continue;
                    bool friendlyVeh = IsFriendlyPoliceOrMilitaryVehicle(v);
                    if (AddBombRadarBlip(v.Position, hdgDeg, friendlyVeh ? 4 : 2, !friendlyVeh && !IsTacticalOpsActive)) added++;
                }
            }

            // Plot nearby peds (blue = friendly Police/Military, red = hostile, green = civilian)
            if (bombCachedPeds != null)
            {
                int added = 0;
                for (int i = 0; i < bombCachedPeds.Length && added < 16; i++)
                {
                    Ped p = bombCachedPeds[i];
                    if (p == null || !p.Exists() || p.IsDead) continue;
                    if (dronePlayer != null && p.Handle == dronePlayer.Handle) continue;
                    bool friendly = IsFriendlyPoliceOrMilitaryPed(p);
                    if (friendly)
                    {
                        if (AddBombRadarBlip(p.Position, hdgDeg, 4, false)) added++;
                        continue;
                    }
                    bool hostile = IsMissionHostilePed(p);
                    if (!hostile)
                    {
                        int pt = Function.Call<int>((Hash)HashGetPedType, p.Handle);
                        bool human = Function.Call<bool>((Hash)HashIsPedHuman, p.Handle) && pt != 28;
                        if (!human) continue;
                        if (Function.Call<bool>((Hash)HashIsPedInCombat, p.Handle, 0)) hostile = true;
                    }
                    if (AddBombRadarBlip(p.Position, hdgDeg, hostile ? 1 : 0, hostile)) added++;
                }
            }

            // Draw 3D World Ground Impact Ring right at the ballistic C4 landing point!
            Color ringCol = bombDropLocked ? Color.FromArgb(225, 0, 255, 75) : Color.FromArgb(200, 255, 195, 40);
            Vector3 impW = new Vector3(bombImpactPos.X, bombImpactPos.Y, bombImpactPos.Z + 0.18f);
            float pulse = bombDropLocked ? (2.6f + 0.35f * (float)Math.Sin(Game.GameTime * 0.014)) : 2.2f;
            World.DrawMarker(MarkerType.HorizontalCircleSkinny, impW, Vector3.Zero, Vector3.Zero,
                new Vector3(pulse, pulse, 0.35f), ringCol);
            World.DrawMarker(MarkerType.HorizontalCircleSkinny, impW, Vector3.Zero, Vector3.Zero,
                new Vector3(0.55f, 0.55f, 0.35f), ringCol);
        }

        private float ProbeBombSurfaceZ(float x, float y, float fromZ)
        {
            float surfZ = fromZ - Math.Max(1.0f, droneSim.HeightAgl);
            RaycastResult hit = World.Raycast(
                new Vector3(x, y, fromZ + 0.25f),
                new Vector3(x, y, fromZ - 260f),
                IntersectFlags.Map | IntersectFlags.Objects | IntersectFlags.Vehicles,
                droneProp);
            if (hit.DidHit) surfZ = hit.HitPosition.Z;

            OutputArgument wz = new OutputArgument();
            if (Function.Call<bool>((Hash)HashTestWaterProbe, x, y, fromZ + 1.0f, 0, wz))
            {
                float waterZ = wz.GetResult<float>();
                if (!hit.DidHit || waterZ > surfZ) surfZ = waterZ;
            }
            return surfZ;
        }

        private bool IsMissionTargetVehicle(Vehicle v)
        {
            for (int i = 0; i < missionTargetVehicles.Count; i++)
                if (missionTargetVehicles[i] != null && missionTargetVehicles[i].Exists() && missionTargetVehicles[i].Handle == v.Handle)
                    return true;
            return false;
        }

        private bool IsMissionHostilePed(Ped p)
        {
            for (int i = 0; i < missionHostiles.Count; i++)
                if (missionHostiles[i] != null && missionHostiles[i].Exists() && missionHostiles[i].Handle == p.Handle)
                    return true;
            return false;
        }

        private bool IsFriendlyPoliceOrMilitaryPed(Ped p)
        {
            if (p == null || !p.Exists()) return false;
            if (IsMissionHostilePed(p)) return false;
            for (int i = 0; i < missionFriendlies.Count; i++)
                if (missionFriendlies[i] != null && missionFriendlies[i].Exists() && missionFriendlies[i].Handle == p.Handle)
                    return true;
            int pedType = Function.Call<int>((Hash)HashGetPedType, p.Handle);
            if (pedType == 6 || pedType == 27 || pedType == 29) return true;
            uint relHash = (uint)p.RelationshipGroup.Hash;
            return relHash == 0xA49E591CU || relHash == 0xE3D976F3U; // COP or ARMY
        }

        private bool IsFriendlyPoliceOrMilitaryVehicle(Vehicle v)
        {
            if (v == null || !v.Exists()) return false;
            if (IsMissionTargetVehicle(v)) return false;
            for (int i = 0; i < missionSupportVehicles.Count; i++)
                if (missionSupportVehicles[i] != null && missionSupportVehicles[i].Exists() && missionSupportVehicles[i].Handle == v.Handle)
                    return true;
            return v.ClassType == VehicleClass.Emergency || v.ClassType == VehicleClass.Military;
        }

        private bool AddBombRadarBlip(Vector3 targetPos, float hdgDeg, int kind, bool canTriggerLock)
        {
            Vec3 delta = new Vec3(targetPos.X - droneSim.Position.X, targetPos.Y - droneSim.Position.Y, 0f);
            if (delta.X * delta.X + delta.Y * delta.Y > BombRadarRangeM * BombRadarRangeM) return false;

            float rx, fy;
            DronePhysics.WorldDeltaToRadarLocal(delta, hdgDeg, out rx, out fy);
            bombRadarBlips.Add(new BombRadarBlip { RightM = rx, FwdM = fy, Kind = kind });

            if (canTriggerLock)
            {
                float ix = targetPos.X - bombImpactPos.X;
                float iy = targetPos.Y - bombImpactPos.Y;
                if (ix * ix + iy * iy <= 25.0f) // within 5.0m blast radius of ballistic impact point!
                    bombDropLocked = true;
            }
            return true;
        }

        private void CheckMovingVehicleRoofGuard(float throttle)
        {
            Vector3 curPos = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);

            for (int i = 0; i < missionTargetVehicles.Count; i++)
            {
                if (TryGuardVehicleRoof(missionTargetVehicles[i], curPos, throttle))
                    return;
            }

            Vehicle[] nearby = World.GetNearbyVehicles(curPos, 11f);
            if (nearby == null) return;
            for (int i = 0; i < nearby.Length && i < 6; i++)
            {
                if (TryGuardVehicleRoof(nearby[i], curPos, throttle))
                    return;
            }
        }

        private bool TryGuardVehicleRoof(Vehicle v, Vector3 curPos, float throttle)
        {
            if (v == null || !v.Exists() || v.IsDead) return false;
            if (v.Position.DistanceTo(curPos) > 12f) return false;

            OutputArgument minArg = new OutputArgument();
            OutputArgument maxArg = new OutputArgument();
            Function.Call((Hash)HashGetModelDimensions, v.Model.Hash, minArg, maxArg);
            Vector3 minDim = minArg.GetResult<Vector3>();
            Vector3 maxDim = maxArg.GetResult<Vector3>();

            Vector3 loc = v.GetPositionOffset(curPos);
            if (loc.X < minDim.X - 0.18f || loc.X > maxDim.X + 0.18f ||
                loc.Y < minDim.Y - 0.18f || loc.Y > maxDim.Y + 0.18f)
                return false;

            if (loc.Z < minDim.Z + 0.12f || loc.Z > maxDim.Z + DroneGroundClearance + 0.34f)
                return false;

            // Probe exact roof surface straight down from safely ABOVE the vehicle roof so you land solidly with ZERO clipping
            Vector3 probeTop = v.GetOffsetPosition(new Vector3(loc.X, loc.Y, maxDim.Z + 1.6f));
            Vector3 probeBot = v.GetOffsetPosition(new Vector3(loc.X, loc.Y, minDim.Z));
            RaycastResult roofHit = World.Raycast(probeTop, probeBot, IntersectFlags.Vehicles, droneProp);
            Vector3 roofWorld = (roofHit.DidHit && roofHit.HitEntity != null && roofHit.HitEntity.Handle == v.Handle)
                ? roofHit.HitPosition
                : v.GetOffsetPosition(new Vector3(loc.X, loc.Y, maxDim.Z));

            float minVehCenterZ = roofWorld.Z + DroneGroundClearance;
            if (droneSim.Position.Z < minVehCenterZ)
            {
                droneSim.Position = new Vec3(droneSim.Position.X, droneSim.Position.Y, minVehCenterZ);
                if (droneSim.Velocity.Z < v.Velocity.Z)
                    droneSim.Velocity = new Vec3(droneSim.Velocity.X, droneSim.Velocity.Y, v.Velocity.Z);
                droneSim.HeightAgl = 0f;

                // Lock smoothly onto the vehicle roof when landing at low throttle or disarmed so you ride with it!
                if (!droneSim.Armed || throttle <= -0.68f)
                {
                    perchedVehicle = v;
                    perchedLocalOffset = v.GetPositionOffset(new Vector3(droneSim.Position.X, droneSim.Position.Y, minVehCenterZ));
                    float curHdg = (float)(Math.Atan2(-droneSim.Forward.X, droneSim.Forward.Y) * 180.0 / Math.PI);
                    perchedHeadingOffset = curHdg - v.Heading;
                    droneSim.LevelFlatOnSurface();
                }
                return true;
            }
            return false;
        }

        private void UpdateWingmanDrone(float dt)
        {
            if (!settings.WingmanEnabled)
            {
                if (wingmanProp != null && wingmanProp.Exists()) wingmanProp.Delete();
                wingmanProp = null;
                return;
            }

            if (wingmanProp == null || !wingmanProp.Exists())
            {
                Vec3 spawnP = droneSim.Position + droneSim.Right * 3.2f - droneSim.Forward * 2.6f + new Vec3(0f, 0f, 1.0f);
                wingmanPos = new Vector3(spawnP.X, spawnP.Y, spawnP.Z);
                wingmanVel = Vector3.Zero;
                for (int i = 0; i < DronePropModels.Length; i++)
                {
                    Model m = new Model(DronePropModels[i]);
                    if (!m.IsValid || !m.IsInCdImage) continue;
                    if (!m.IsLoaded) m.Request(120);
                    if (!m.IsLoaded) continue;
                    wingmanProp = World.CreateProp(m, wingmanPos, false, false);
                    m.MarkAsNoLongerNeeded();
                    if (wingmanProp != null && wingmanProp.Exists())
                    {
                        wingmanProp.IsPersistent = true;
                        wingmanProp.IsPositionFrozen = true;
                        Function.Call(Hash.SET_ENTITY_COLLISION, wingmanProp, false, false);
                        break;
                    }
                }
                if (wingmanProp == null || !wingmanProp.Exists()) return;
            }

            Vector3 desired;
            float lookHeading;
            if (aiLockedTarget != null && aiLockedTarget.Exists() && !aiLockedTarget.IsDead)
            {
                wingmanOrbitAngle += dt * 0.85f;
                Vector3 tp = aiLockedTarget.Position;
                desired = new Vector3(
                    tp.X + (float)Math.Cos(wingmanOrbitAngle) * 8.5f,
                    tp.Y + (float)Math.Sin(wingmanOrbitAngle) * 8.5f,
                    tp.Z + 4.8f);
                Vector3 toTgt = tp - wingmanPos;
                lookHeading = (float)(Math.Atan2(-toTgt.X, toTgt.Y) * 180.0 / Math.PI);
            }
            else
            {
                Vec3 formP = droneSim.Position + droneSim.Right * 3.2f - droneSim.Forward * 2.6f + new Vec3(0f, 0f, 0.9f);
                desired = new Vector3(formP.X, formP.Y, formP.Z);
                lookHeading = (float)(Math.Atan2(-droneSim.Forward.X, droneSim.Forward.Y) * 180.0 / Math.PI);
            }

            Vector3 diff = desired - wingmanPos;
            Vector3 accel = diff * 5.2f - wingmanVel * 2.8f;
            wingmanVel = wingmanVel + accel * dt;
            if (wingmanVel.Length() > 55f) wingmanVel = wingmanVel.Normalized * 55f;
            wingmanPos = wingmanPos + wingmanVel * dt;

            float pitchTilt = DroneMath.Clamp(-wingmanVel.Length() * 0.65f, -24f, 10f);
            Quat wq = Quat.Multiply(Quat.FromGtaEuler(pitchTilt, 0f, lookHeading), Quat.FromAxisAngle(new Vec3(0f, 0f, 1f), (float)Math.PI));
            Function.Call((Hash)HashSetEntityCoordsNoOffset, wingmanProp.Handle, wingmanPos.X, wingmanPos.Y, wingmanPos.Z, false, false, false);
            Function.Call((Hash)HashSetEntityQuaternion, wingmanProp.Handle, wq.X, wq.Y, wq.Z, wq.W);
            World.DrawMarker(MarkerType.DebugSphere, wingmanPos + new Vector3(0f, 0f, 0.22f), Vector3.Zero, Vector3.Zero,
                new Vector3(0.16f, 0.16f, 0.16f), Color.FromArgb(180, 0, 225, 255));
        }

        private void ApplyVisionMode()
        {
            Function.Call((Hash)HashSetNightVision, visionMode == DroneVisionMode.NightVision);
            Function.Call((Hash)HashSetSeeThrough, visionMode == DroneVisionMode.Thermal);
        }

        private void ResetVisionMode()
        {
            visionMode = DroneVisionMode.Normal;
            Function.Call((Hash)HashSetNightVision, false);
            Function.Call((Hash)HashSetSeeThrough, false);
        }

        private void ToggleAiTargetLock()
        {
            if (aiLockedTarget != null)
            {
                aiLockedTarget = null;
                droneSim.CancelFollow();
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
            }
            else if (aiHoverTarget != null && aiHoverTarget.Exists() && !aiHoverTarget.IsDead && droneSim.Armed)
            {
                aiLockedTarget = aiHoverTarget;
                bool isVeh = aiLockedTarget is Vehicle;
                aiFollowStandoff = isVeh ? 11.5f : 7.0f;
                aiFollowHeight = isVeh ? 5.5f : 4.5f;
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CONFIRM_BEEP", "HUD_MINI_GAME_SOUNDSET", true);
            }
        }

        private void ToggleAiVision()
        {
            aiVisionEnabled = !aiVisionEnabled;
            aiLastScanMs = 0;
            if (!aiVisionEnabled)
            {
                aiBoxes.Clear();
                aiThreatCount = 0;
                aiHoverTarget = null;
                aiLockedTarget = null;
                droneSim.CancelFollow();
            }
            Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, aiVisionEnabled ? "CONFIRM_BEEP" : "NAV_UP_DOWN",
                aiVisionEnabled ? "HUD_MINI_GAME_SOUNDSET" : "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
        }

        private void UpdateAiVisionTargets(int now)
        {
            aiBoxes.Clear();
            aiThreatCount = 0;
            aiHoverTarget = null;
            if (!aiVisionEnabled) return;

            Vector3 dronePos = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
            if (now - aiLastScanMs >= 120)
            {
                aiLastScanMs = now;
                aiCachedPeds = World.GetNearbyPeds(dronePos, 130f);
                aiCachedVehicles = World.GetNearbyVehicles(dronePos, 130f);
            }

            float bestHoverDist = 135f; // pixels from center crosshair (640, 360)
            int bestHoverIdx = -1;

            // Always track nearby peds + pilot with green (civilian) / red (armed/police/hostile) / cyan (pilot) boxes
            int pedBoxes = 0;
            if (aiCachedPeds != null)
            {
                for (int i = 0; i < aiCachedPeds.Length && pedBoxes < 18; i++)
                {
                    Ped p = aiCachedPeds[i];
                    if (p == null || !p.Exists() || p.IsDead) continue;
                    Vector3 pPos = p.Position + new Vector3(0f, 0f, 0.15f);
                    float dist = dronePos.DistanceTo(pPos);
                    if (dist < 1.0f || dist > 130f) continue;

                    float sx, sy;
                    if (!TryWorldToScreen1280(pPos, out sx, out sy)) continue;

                    int kind = 0;
                    string label = "CIV 96%";
                    if (dronePlayer != null && p.Handle == dronePlayer.Handle)
                    {
                        kind = 2;
                        label = "PILOT";
                    }
                    else
                    {
                        int pedType = Function.Call<int>((Hash)HashGetPedType, p.Handle);
                        bool isHuman = Function.Call<bool>((Hash)HashIsPedHuman, p.Handle) && pedType != 28;
                        if (!isHuman)
                        {
                            // Birds & animals use internal animal weapon hashes — never flag wildlife as armed threats!
                            kind = 0;
                            label = "WILDLIFE";
                        }
                        else
                        {
                            if (IsFriendlyPoliceOrMilitaryPed(p))
                            {
                                kind = 4;
                                uint relHash = (uint)p.RelationshipGroup.Hash;
                                label = (pedType == 29 || relHash == 0xE3D976F3U) ? "MILITARY 99%"
                                    : pedType == 27 ? "SWAT 99%"
                                    : "POLICE 99%";
                            }
                            else
                            {
                                bool inCombat = Function.Call<bool>((Hash)HashIsPedInCombat, p.Handle, 0);
                                bool armed = false;
                                if (p.Weapons != null && p.Weapons.Current != null)
                                {
                                    uint wHash = (uint)p.Weapons.Current.Hash;
                                    if (wHash != 0U && wHash != (uint)WeaponHash.Unarmed && wHash != HashWeaponFlashlight)
                                    {
                                        uint wGroup = Function.Call<uint>((Hash)HashGetWeaponTypeGroup, wHash);
                                        armed = DronePhysics.IsThreatWeaponGroup(wGroup);
                                    }
                                }
                                if (inCombat || armed)
                                {
                                    kind = 1;
                                    aiThreatCount++;
                                    label = inCombat ? "HOSTILE 99%" : "ARMED 98%";
                                }
                            }
                        }
                    }

                    bool isLocked = aiLockedTarget != null && aiLockedTarget.Exists() && p.Handle == aiLockedTarget.Handle;
                    float h = DroneMath.Clamp(1650f / dist, 24f, 220f);
                    float w = h * 0.48f;
                    int idx = aiBoxes.Count;
                    aiBoxes.Add(new AiTargetBox
                    {
                        Entity = p,
                        ScreenX = sx,
                        ScreenY = sy,
                        BoxW = w,
                        BoxH = h,
                        DistanceM = dist,
                        Label = label,
                        Kind = kind,
                        IsLocked = isLocked
                    });
                    if (aiLockedTarget == null)
                    {
                        float cd = (float)Math.Sqrt((sx - 640f) * (sx - 640f) + (sy - 360f) * (sy - 360f));
                        if (cd < bestHoverDist)
                        {
                            bestHoverDist = cd;
                            bestHoverIdx = idx;
                            aiHoverTarget = p;
                        }
                    }
                    pedBoxes++;
                }
            }

            // Track nearby vehicles (up to 8 closest)
            int vehBoxes = 0;
            if (aiCachedVehicles != null)
            {
                for (int i = 0; i < aiCachedVehicles.Length && vehBoxes < 8; i++)
                {
                    Vehicle v = aiCachedVehicles[i];
                    if (v == null || !v.Exists() || v.IsDead) continue;
                    Vector3 vPos = v.Position + new Vector3(0f, 0f, 0.5f);
                    float dist = dronePos.DistanceTo(vPos);
                    if (dist < 2.0f || dist > 130f) continue;

                    float sx, sy;
                    if (!TryWorldToScreen1280(vPos, out sx, out sy)) continue;

                    bool isLocked = aiLockedTarget != null && aiLockedTarget.Exists() && v.Handle == aiLockedTarget.Handle;
                    bool isFriendlyVeh = IsFriendlyPoliceOrMilitaryVehicle(v);
                    float h = DroneMath.Clamp(1850f / dist, 28f, 180f);
                    float w = h * 1.45f;
                    int idx = aiBoxes.Count;
                    aiBoxes.Add(new AiTargetBox
                    {
                        Entity = v,
                        ScreenX = sx,
                        ScreenY = sy,
                        BoxW = w,
                        BoxH = h,
                        DistanceM = dist,
                        Label = isFriendlyVeh ? (v.ClassType == VehicleClass.Military ? "MIL VEH 99%" : "POLICE VEH 99%") : "VEH 95%",
                        Kind = isFriendlyVeh ? 4 : 3,
                        IsLocked = isLocked
                    });
                    if (aiLockedTarget == null)
                    {
                        float cd = (float)Math.Sqrt((sx - 640f) * (sx - 640f) + (sy - 360f) * (sy - 360f));
                        if (cd < bestHoverDist)
                        {
                            bestHoverDist = cd;
                            bestHoverIdx = idx;
                            aiHoverTarget = v;
                        }
                    }
                    vehBoxes++;
                }
            }

            if (bestHoverIdx >= 0 && bestHoverIdx < aiBoxes.Count)
            {
                AiTargetBox hb = aiBoxes[bestHoverIdx];
                hb.IsHovered = true;
                aiBoxes[bestHoverIdx] = hb;
            }
        }

        private static bool TryWorldToScreen1280(Vector3 worldPos, out float screenX, out float screenY)
        {
            OutputArgument xOut = new OutputArgument();
            OutputArgument yOut = new OutputArgument();
            bool ok = Function.Call<bool>((Hash)HashGetScreenCoordFromWorld, worldPos.X, worldPos.Y, worldPos.Z, xOut, yOut);
            if (!ok) { screenX = 0f; screenY = 0f; return false; }
            float nx = xOut.GetResult<float>();
            float ny = yOut.GetResult<float>();
            if (nx < 0.02f || nx > 0.98f || ny < 0.04f || ny > 0.94f) { screenX = 0f; screenY = 0f; return false; }
            screenX = nx * 1280f;
            screenY = ny * 720f;
            return true;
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

        private bool UpdatePayloadWeapons(Ped player, bool fireHeld, bool fireJustPressed, float impactSpeed, float dt)
        {
            if (settings.Payload == DronePayloadMode.None || !droneSim.Armed || session.ControlsLockedByCountdown)
            {
                laserPainting = false;
                laserLockProgress = 0f;
                return false;
            }

            if (settings.Payload == DronePayloadMode.LaserDesignator)
            {
                if (fireHeld && payloadCooldown <= 0f)
                {
                    Quat aimRot = droneSim.GetCameraOrientation();
                    Vec3 aimDir = aimRot.Rotate(new Vec3(0f, 1f, 0f)).Normalized();
                    Vector3 beamStart = new Vector3(
                        droneSim.Position.X + aimDir.X * 0.45f,
                        droneSim.Position.Y + aimDir.Y * 0.45f,
                        droneSim.Position.Z + aimDir.Z * 0.45f);
                    Vector3 beamEnd = new Vector3(
                        droneSim.Position.X + aimDir.X * 240f,
                        droneSim.Position.Y + aimDir.Y * 240f,
                        droneSim.Position.Z + aimDir.Z * 240f);
                    RaycastResult hit = World.Raycast(beamStart, beamEnd, IntersectFlags.Everything, droneProp);
                    laserTargetPos = hit.DidHit ? hit.HitPosition : beamEnd;
                    laserPainting = true;

                    // Draw crisp neon-green target designator laser beam + impact ring
                    Function.Call((Hash)HashDrawLine, beamStart.X, beamStart.Y, beamStart.Z,
                        laserTargetPos.X, laserTargetPos.Y, laserTargetPos.Z, 0, 255, 90, 210);
                    float ringSize = 1.6f + 2.4f * (1f - laserLockProgress);
                    World.DrawMarker(MarkerType.HorizontalCircleSkinny, laserTargetPos + new Vector3(0f, 0f, 0.15f),
                        Vector3.Zero, Vector3.Zero, new Vector3(ringSize, ringSize, 0.5f), Color.FromArgb(200, 0, 255, 80));

                    laserLockProgress += dt / 2.2f;
                    if (laserLockProgress >= 1.0f)
                    {
                        // Precision Guided Airstrike on the laser dot!
                        Function.Call((Hash)HashAddExplosion, laserTargetPos.X, laserTargetPos.Y, laserTargetPos.Z + 0.5f, 4, 1.35f, true, false, 0.9f);
                        Function.Call((Hash)HashAddExplosion, laserTargetPos.X + 2.2f, laserTargetPos.Y - 1.8f, laserTargetPos.Z + 0.5f, 4, 0.95f, true, false, 0.5f);
                        Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "Mission_Pass_Notify", "DLC_HEISTS_GENERAL_FRONTEND_SOUNDS", true);
                        payloadCooldown = 5.0f;
                        laserLockProgress = 0f;
                        laserPainting = false;
                        prompts.Notify("~g~LASER STRIKE IMPACT! Precision ordnance on target.");
                    }
                }
                else
                {
                    laserPainting = false;
                    laserLockProgress = Math.Max(0f, laserLockProgress - dt * 1.4f);
                }
                return false;
            }
            laserPainting = false;
            laserLockProgress = 0f;

            if (settings.Payload == DronePayloadMode.EmpPulse)
            {
                if (fireJustPressed && payloadCooldown <= 0f)
                {
                    Vector3 center = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
                    int vehHit = 0;
                    int pedHit = 0;
                    Vehicle[] vehs = World.GetNearbyVehicles(center, 22f);
                    if (vehs != null)
                    {
                        for (int i = 0; i < vehs.Length; i++)
                        {
                            Vehicle v = vehs[i];
                            if (v == null || !v.Exists() || v.IsDead) continue;
                            v.Velocity = v.Velocity * 0.28f;
                            v.EngineHealth = Math.Min(v.EngineHealth, 160f);
                            v.IsEngineRunning = false;
                            vehHit++;
                        }
                    }
                    Ped[] peds = World.GetNearbyPeds(center, 22f);
                    if (peds != null)
                    {
                        for (int i = 0; i < peds.Length; i++)
                        {
                            Ped p = peds[i];
                            if (p == null || !p.Exists() || p.IsDead || p.Handle == player.Handle) continue;
                            uint wGrp = (uint)Function.Call<int>(Hash.GET_WEAPONTYPE_GROUP, (int)p.Weapons.Current.Hash);
                            if (!DronePhysics.IsThreatWeaponGroup(wGrp)) continue;
                            Function.Call(Hash.SET_PED_TO_RAGDOLL, p.Handle, 3200, 3200, 0, false, false, false);
                            pedHit++;
                        }
                    }
                    payloadCooldown = 4.5f;
                    empFlashTimer = 0.65f;
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "RACE_PLACED", "HUD_AWARDS", true);
                    prompts.Notify("~b~EMP PULSE! Disabled " + vehHit + " vehicle(s), stunned " + pedHit + " hostile(s).");
                }
                return false;
            }

            if (settings.Payload == DronePayloadMode.BombDrop)
            {
                if (fireJustPressed && payloadCooldown <= 0f)
                {
                    SpawnDroppedBomb();
                    payloadCooldown = 1.8f;
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
                }
                return false;
            }

            if (settings.Payload == DronePayloadMode.ImpactWarhead)
            {
                bool triggerDetonate = fireJustPressed && !warheadDetonatedFlag;
                bool impactDetonate = impactSpeed >= 5.0f && !warheadDetonatedFlag;
                if (triggerDetonate || impactDetonate)
                {
                    warheadDetonatedFlag = true;
                    Vector3 blastPos = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
                    Function.Call((Hash)HashAddExplosion, blastPos.X, blastPos.Y, blastPos.Z, 2, 1.25f, true, false, 0.85f);
                    if (IsTacticalOpsActive)
                    {
                        RespawnStrikeQuadOnly();
                        droneSim.StaticIntensity = 0.90f;
                        prompts.Notify("~r~WARHEAD IMPACT! Fresh strike quad ready on launch pad.");
                    }
                    else
                    {
                        ResetToStartPad();
                        droneSim.StaticIntensity = 0.90f;
                        prompts.Notify("~r~FPV WARHEAD DETONATED - Quad reset to start pad.");
                    }
                    return true;
                }
                return false;
            }

            if (settings.Payload == DronePayloadMode.TracerCannon)
            {
                if (fireHeld && payloadCooldown <= 0f)
                {
                    // Aim straight down the live FPV/Gimbal lens crosshair!
                    Quat aimRot = droneSim.GetCameraOrientation();
                    Vec3 aimDir = aimRot.Rotate(new Vec3(0f, 1f, 0f)).Normalized();
                    Vec3 start = droneSim.Position + aimDir * 0.55f;
                    Vec3 end = droneSim.Position + aimDir * 170f;
                    Function.Call((Hash)HashShootSingleBullet,
                        start.X, start.Y, start.Z,
                        end.X, end.Y, end.Z,
                        35, true, HashWeaponMg, player.Handle, true, false, 320f);
                    droneSim.ApplyRecoilImpulse(aimDir);
                    payloadCooldown = 0.115f;
                }
            }
            return false;
        }

        private void SpawnDroppedBomb()
        {
            Vec3 dropStart = droneSim.Position - droneSim.Up * 0.30f;
            Vector3 pos = new Vector3(dropStart.X, dropStart.Y, dropStart.Z);
            Prop prop = null;
            for (int i = 0; i < BombPropModels.Length; i++)
            {
                Model m = new Model(BombPropModels[i]);
                if (!m.IsValid || !m.IsInCdImage) continue;
                if (!m.IsLoaded) m.Request(120);
                if (!m.IsLoaded) continue;
                prop = World.CreateProp(m, pos, false, false);
                m.MarkAsNoLongerNeeded();
                if (prop != null && prop.Exists())
                {
                    prop.IsPersistent = true;
                    prop.IsPositionFrozen = true;
                    Function.Call(Hash.SET_ENTITY_COLLISION, prop, false, false);
                    break;
                }
            }
            activeBombs.Add(new DroppedBomb
            {
                Prop = prop,
                Pos = pos,
                Vel = new Vector3(droneSim.Velocity.X, droneSim.Velocity.Y, droneSim.Velocity.Z - 1.5f),
                Life = 8.0f
            });
            while (activeBombs.Count > 5)
            {
                if (activeBombs[0].Prop != null && activeBombs[0].Prop.Exists()) activeBombs[0].Prop.Delete();
                activeBombs.RemoveAt(0);
            }
        }

        private void UpdateDroppedBombs(float dt)
        {
            for (int i = activeBombs.Count - 1; i >= 0; i--)
            {
                DroppedBomb b = activeBombs[i];
                b.Life -= dt;
                Vector3 prev = b.Pos;
                b.Vel = new Vector3(b.Vel.X, b.Vel.Y, b.Vel.Z - 9.81f * dt);
                b.Pos = prev + b.Vel * dt;

                RaycastResult hit = World.Raycast(prev, b.Pos, IntersectFlags.Everything, droneProp);
                if (hit.DidHit || b.Life <= 0f)
                {
                    Vector3 boom = hit.DidHit ? hit.HitPosition : b.Pos;
                    Function.Call((Hash)HashAddExplosion, boom.X, boom.Y, boom.Z, 2, 1.0f, true, false, 0.55f);
                    if (b.Prop != null && b.Prop.Exists()) b.Prop.Delete();
                    activeBombs.RemoveAt(i);
                    continue;
                }
                if (b.Prop != null && b.Prop.Exists())
                {
                    Function.Call((Hash)HashSetEntityCoordsNoOffset, b.Prop.Handle, b.Pos.X, b.Pos.Y, b.Pos.Z, false, false, false);
                }
            }
        }

        private void ClearDroppedBombs()
        {
            for (int i = 0; i < activeBombs.Count; i++)
            {
                if (activeBombs[i].Prop != null && activeBombs[i].Prop.Exists())
                    activeBombs[i].Prop.Delete();
            }
            activeBombs.Clear();
        }

        private void SyncDroneTransform()
        {
            Vector3 pos = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
            // SET_ENTITY_COORDS_NO_OFFSET never clears area (prevents deleting cars/peds when landing on them!)
            Function.Call((Hash)HashSetEntityCoordsNoOffset, droneProp.Handle, pos.X, pos.Y, pos.Z, false, false, false);

            // In 3rd Person Chase, apply exact 180-deg local-Z visual offset so the prop's nose faces forward;
            // in FPV (prop invisible), write physics quaternion directly for proven zero-gimbal-lock cam attach!
            Quat qOut = droneSim.CameraMode == DroneCameraMode.Chase
                ? Quat.Multiply(droneSim.Orientation, VisualYaw180).Normalized()
                : droneSim.Orientation;
            Function.Call((Hash)HashSetEntityQuaternion, droneProp.Handle, qOut.X, qOut.Y, qOut.Z, qOut.W);

            if (droneSim.CameraMode == DroneCameraMode.Fpv && droneCamera != null && droneCamera.Exists())
            {
                // Smooth optical zoom (1x/2x/4x/8x) + dynamic Overdrive FOV kick at 1x!
                droneCamera.FieldOfView = currentZoomFov;
            }
            else if (droneSim.CameraMode == DroneCameraMode.Chase)
            {
                Vec3 fwd = droneSim.Forward;
                Vector3 horizFwd = new Vector3(fwd.X, fwd.Y, 0f);
                if (horizFwd.Length() < 0.15f) horizFwd = new Vector3(0f, 1f, 0f);
                else horizFwd.Normalize();

                if (droneSim.GimbalActive)
                {
                    // Orbit chase camera smoothly with Gimbal Pan/Tilt so you can inspect beneath/around quad in 3P too!
                    Quat orbitQ = Quat.FromAxisAngle(new Vec3(0f, 0f, 1f), droneSim.GimbalYawDeg * DroneMath.Deg2Rad);
                    Vec3 orbFwd = orbitQ.Rotate(new Vec3(horizFwd.X, horizFwd.Y, 0f)).Normalized();
                    float zOff = 0.78f - (droneSim.GimbalPitchDeg / 90f) * 1.4f;
                    Vector3 chasePos = pos - new Vector3(orbFwd.X, orbFwd.Y, 0f) * 2.5f + new Vector3(0f, 0f, zOff);
                    RaycastResult camHit = World.Raycast(pos, chasePos, IntersectFlags.Map | IntersectFlags.Objects, droneProp);
                    droneCamera.Position = camHit.DidHit ? camHit.HitPosition + camHit.SurfaceNormal * 0.25f : chasePos;
                    droneCamera.PointAt(pos);
                }
                else
                {
                    Vector3 chasePos = pos - horizFwd * 2.4f + new Vector3(0f, 0f, 0.78f);
                    RaycastResult camHit = World.Raycast(pos, chasePos, IntersectFlags.Map | IntersectFlags.Objects, droneProp);
                    droneCamera.Position = camHit.DidHit ? camHit.HitPosition + camHit.SurfaceNormal * 0.25f : chasePos;
                    droneCamera.PointAt(pos);
                }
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
            Function.Call((Hash)HashSetEntityCoordsNoOffset, ghostProp.Handle, gPos.X, gPos.Y, gPos.Z, false, false, false);
            Quat gOut = Quat.Multiply(session.GhostRot, VisualYaw180).Normalized();
            Function.Call((Hash)HashSetEntityQuaternion, ghostProp.Handle, gOut.X, gOut.Y, gOut.Z, gOut.W);

            // Translucent neon-cyan Nemesis Ghost halo so you can read its line at racing speed
            World.DrawMarker(MarkerType.DebugSphere, gPos, Vector3.Zero, Vector3.Zero,
                new Vector3(0.45f, 0.45f, 0.45f), Color.FromArgb(110, 0, 225, 255));
            World.DrawMarker(MarkerType.ChevronUpx1, gPos + new Vector3(0f, 0f, 0.65f), Vector3.Zero,
                Vector3.Zero, new Vector3(0.55f, 0.55f, 0.55f), Color.FromArgb(190, 0, 225, 255));
        }

        private void DrawTrackGates()
        {
            if (session.Layout == null || session.Layout.Gates == null || session.Layout.Gates.Length == 0) return;
            if (session.Mode == DroneSessionMode.Freestyle || session.Mode == DroneSessionMode.FreeRoam || session.Mode == DroneSessionMode.TacticalOps || session.Mode == DroneSessionMode.DeliveryOps) return;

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
