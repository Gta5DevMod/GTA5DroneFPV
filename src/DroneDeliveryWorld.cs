// GTA5DroneFPV - Heavy-Lift Cargo Drone (8S Winch) motorized cable hook & 5 Delivery Contracts.
// Features taut 3D winch cable, pendulum-damped cargo crate prop, fragile-drop evaluation, and full cleanup.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using GTA;
using GTA.Math;
using GTA.Native;

namespace GTA5DroneFPV
{
    public partial class DroneScript
    {
        private const ulong HashDrawLine = 0x6B7256074AE34680UL;

        private readonly DeliveryMissionState delivery = new DeliveryMissionState();
        private readonly List<Vector3> deliveryPickups = new List<Vector3>();
        private readonly List<Vector3> deliveryDrops = new List<Vector3>();
        private readonly List<Blip> deliveryBlips = new List<Blip>();
        private readonly List<Ped> deliveryRecipients = new List<Ped>();
        private Vehicle deliveryTargetBoat;
        private Prop deliveryCrateProp;
        private Prop winchHookProp;

        private bool winchDeployed;
        private float winchLengthM = 1.2f;
        private Vector3 winchHookPos;
        private Vector3 winchHookVel;
        private Vector3 activePickupPos;
        private Vector3 activeDropPos;
        private bool deliverySavedConfig;
        private DroneAirframeClass deliveryOrigAirframe;
        private DronePayloadMode deliveryOrigPayload;

        private static readonly string[] CargoCrateModels =
        {
            "prop_box_wood01a",
            "prop_mil_crate_02",
            "prop_cs_cardbox_01",
            "prop_cs_walkie_talkie"
        };

        private bool IsDeliveryOpsActive
        {
            get { return settings.SessionMode == DroneSessionMode.DeliveryOps && delivery.Phase != TacticalMissionPhase.Idle; }
        }

        private bool HasCargoWinchEquipped
        {
            get { return settings.Airframe == DroneAirframeClass.CargoWinch8S || IsDeliveryOpsActive; }
        }

        private void StartDeliveryMission(Vector3 padPos, float headingDeg)
        {
            CleanupDeliveryMission();

            DeliveryMissionSpec spec = DeliveryMissionSpec.For(settings.DeliveryMission);
            delivery.Begin(spec.Id);

            // Auto-equip Heavy-Lift Cargo 8S Winch airframe & disarm weapons for Delivery Contracts (restored on exit!)
            deliveryOrigAirframe = settings.Airframe;
            deliveryOrigPayload = settings.Payload;
            deliverySavedConfig = true;
            settings.Airframe = DroneAirframeClass.CargoWinch8S;
            settings.Payload = DronePayloadMode.None;
            droneSim.SyncLiveSettings(settings);

            // Suppress wanted stars & protect pilot while on delivery contract
            Function.Call((Hash)HashClearPlayerWantedLevel, Game.Player.Handle);
            Function.Call((Hash)HashSetMaxWantedLevel, 0);
            missionWantedSuppressed = true;
            Function.Call((Hash)HashSetEveryoneIgnorePlayer, Game.Player.Handle, true);
            if (dronePlayer != null && dronePlayer.Exists())
            {
                missionOrigInvincible = dronePlayer.IsInvincible;
                dronePlayer.IsInvincible = true;
                droneStartHealth = dronePlayer.Health;
            }
            missionProtectedPilot = true;

            winchDeployed = false;
            winchLengthM = 1.2f;
            winchHookPos = padPos - new Vector3(0f, 0f, 1.2f);
            winchHookVel = Vector3.Zero;
            droneSim.CarriedCargoMassKg = 0f;

            double rad = headingDeg * Math.PI / 180.0;
            Vector3 fwd = new Vector3(-(float)Math.Sin(rad), (float)Math.Cos(rad), 0f);
            Vector3 right = new Vector3(fwd.Y, -fwd.X, 0f);

            BuildDeliveryRoute(spec, padPos, fwd, right, headingDeg);
            SpawnCurrentDeliveryCrate();
        }

        private void BuildDeliveryRoute(DeliveryMissionSpec spec, Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            deliveryPickups.Clear();
            deliveryDrops.Clear();

            if (!settings.MissionSpawnNearby)
            {
                switch (spec.Id)
                {
                    case DeliveryMissionId.DowntownSkyscraperExpress:
                        deliveryPickups.Add(ResolveDryLandPedSpot(new Vector3(-156.0f, -762.0f, 33.0f), pad));
                        deliveryDrops.Add(new Vector3(-75.0f, -818.8f, ProbeOpenSkySurface(-75.0f, -818.8f, 326.0f)));
                        break;

                    case DeliveryMissionId.PortContainerTransfer:
                        deliveryPickups.Add(ResolveDryLandPedSpot(new Vector3(1120.0f, -2926.0f, 5.8f), pad));
                        deliveryDrops.Add(ResolveDryLandPedSpot(new Vector3(1176.0f, -2862.0f, 18.0f), pad));
                        break;

                    case DeliveryMissionId.ChiliadMedicalAirlift:
                    {
                        deliveryPickups.Add(ResolveDryLandPedSpot(pad + fwd * 22f + right * 8f, pad));
                        Vector3 dropPt = ResolveDryLandPedSpot(new Vector3(501.0f, 5604.0f, 797.0f), pad);
                        deliveryDrops.Add(dropPt);
                        Ped hiker = SpawnMissionPed("a_f_y_hiker_01", dropPt + new Vector3(3.2f, 0f, 0f), hdg + 180f, WeaponHash.Unarmed, false);
                        if (hiker != null) { hiker.IsPositionFrozen = true; deliveryRecipients.Add(hiker); }
                        break;
                    }

                    case DeliveryMissionId.OffshoreYachtSupply:
                    {
                        deliveryPickups.Add(ResolveDryLandPedSpot(pad + fwd * 24f + right * -6f, pad));
                        Vector3 boatPos = pad + fwd * 215f + right * 14f;
                        for (int push = 0; push < 5; push++)
                        {
                            OutputArgument wz = new OutputArgument();
                            bool hasWater = Function.Call<bool>((Hash)HashTestWaterProbe, boatPos.X, boatPos.Y, 5.0f, 0, wz);
                            if (hasWater) { boatPos.Z = wz.GetResult<float>() + 0.4f; break; }
                            boatPos = boatPos + fwd * 40f;
                            boatPos.Z = 0.4f;
                        }
                        // Tugboat has a huge flat open cargo deck perfect for fragile winch landings!
                        deliveryTargetBoat = SpawnMissionVehicle("tug", boatPos, hdg + 90f, false)
                            ?? SpawnMissionVehicle("marquis", boatPos, hdg + 90f, false);
                        if (deliveryTargetBoat != null)
                        {
                            deliveryTargetBoat.IsPositionFrozen = true;
                            deliveryDrops.Add(deliveryTargetBoat.Position + new Vector3(0f, 0f, 2.2f));
                        }
                        else
                        {
                            deliveryDrops.Add(boatPos + new Vector3(0f, 0f, 1.5f));
                        }
                        break;
                    }

                    case DeliveryMissionId.FreightTrainSnatch:
                    {
                        deliveryPickups.Add(ResolveDryLandPedSpot(pad + fwd * 22f + right * 6f, pad));
                        Vector3 truckPos = World.GetNextPositionOnStreet(pad + fwd * 85f);
                        deliveryTargetBoat = SpawnMissionVehicle("flatbed", truckPos, hdg, false);
                        if (deliveryTargetBoat != null)
                        {
                            Ped drv = SpawnMissionPed("s_m_m_trucker_01", truckPos + new Vector3(0f, 0f, 1.5f), hdg, WeaponHash.Unarmed, false);
                            if (drv != null)
                            {
                                drv.SetIntoVehicle(deliveryTargetBoat, VehicleSeat.Driver);
                                drv.Task.CruiseWithVehicle(deliveryTargetBoat, 18.0f, DrivingStyle.Normal);
                                deliveryRecipients.Add(drv);
                            }
                            deliveryDrops.Add(deliveryTargetBoat.GetOffsetPosition(new Vector3(0f, -1.6f, 1.45f)));
                        }
                        else
                        {
                            deliveryDrops.Add(ResolveDryLandPedSpot(pad + fwd * 140f, pad));
                        }
                        break;
                    }

                    case DeliveryMissionId.HighwayConvoyDrop:
                    {
                        deliveryPickups.Add(ResolveDryLandPedSpot(pad + fwd * 20f + right * -5f, pad));
                        Vector3 truckPos = World.GetNextPositionOnStreet(pad + fwd * 95f);
                        deliveryTargetBoat = SpawnMissionVehicle("flatbed", truckPos, hdg, false);
                        if (deliveryTargetBoat != null)
                        {
                            Ped drv = SpawnMissionPed("s_m_m_trucker_01", truckPos + new Vector3(0f, 0f, 1.5f), hdg, WeaponHash.Unarmed, false);
                            if (drv != null)
                            {
                                drv.SetIntoVehicle(deliveryTargetBoat, VehicleSeat.Driver);
                                drv.Task.CruiseWithVehicle(deliveryTargetBoat, 22.0f, DrivingStyle.Normal);
                                deliveryRecipients.Add(drv);
                            }
                            deliveryDrops.Add(deliveryTargetBoat.GetOffsetPosition(new Vector3(0f, -1.6f, 1.45f)));
                        }
                        else
                        {
                            deliveryDrops.Add(ResolveDryLandPedSpot(pad + fwd * 165f, pad));
                        }
                        break;
                    }

                    default: // CityMultiDropRush (3 Crates across Downtown rooftops!)
                        deliveryPickups.Add(ResolveDryLandPedSpot(new Vector3(-162.0f, -764.0f, 33.0f), pad));
                        deliveryDrops.Add(new Vector3(-118.0f, -784.0f, ProbeOpenSkySurface(-118.0f, -784.0f, 52.0f)));

                        deliveryPickups.Add(ResolveDryLandPedSpot(new Vector3(-140.0f, -812.0f, 35.0f), pad));
                        deliveryDrops.Add(new Vector3(-152.0f, -972.0f, ProbeOpenSkySurface(-152.0f, -972.0f, 155.0f)));

                        deliveryPickups.Add(new Vector3(-136.0f, -1012.0f, ProbeOpenSkySurface(-136.0f, -1012.0f, 29.0f)));
                        deliveryDrops.Add(new Vector3(-75.0f, -818.8f, ProbeOpenSkySurface(-75.0f, -818.8f, 326.0f)));
                        break;
                }
            }
            else
            {
                // Nearby dynamic courier stops right around where the pilot is standing!
                int count = spec.TotalPackages;
                for (int i = 0; i < count; i++)
                {
                    Vector3 pk = ResolveDryLandPedSpot(pad + fwd * (22f + i * 26f) + right * (i % 2 == 0 ? -12f : 14f), pad);
                    Vector3 dr = ResolveDryLandPedSpot(pad + fwd * (78f + i * 38f) + right * (i % 2 == 0 ? 28f : -26f), pad);
                    deliveryPickups.Add(pk);
                    deliveryDrops.Add(dr);
                }
            }
        }

        private void SpawnCurrentDeliveryCrate()
        {
            ClearDeliveryBlips();
            if (deliveryCrateProp != null && deliveryCrateProp.Exists()) deliveryCrateProp.Delete();
            deliveryCrateProp = null;

            int idx = delivery.PackagesDelivered;
            if (idx < 0 || idx >= deliveryPickups.Count || idx >= deliveryDrops.Count) return;

            activePickupPos = deliveryPickups[idx];
            activeDropPos = deliveryDrops[idx];
            delivery.HoldingPackage = false;
            droneSim.CarriedCargoMassKg = 0f;

            deliveryCrateProp = SpawnCargoProp(activePickupPos + new Vector3(0f, 0f, 0.35f));
            if (deliveryCrateProp != null && deliveryCrateProp.Exists())
            {
                Blip b = deliveryCrateProp.AddBlip();
                if (b != null && b.Exists()) { b.Color = BlipColor.Yellow; b.Scale = 0.9f; deliveryBlips.Add(b); }
            }

            delivery.ObjectiveText = "PICK UP CRATE " + (idx + 1) + "/" + delivery.PackagesTotal;
            delivery.SubHint = "Hover over the yellow crate, press RT to lower your winch hook & latch on!";
        }

        private Prop SpawnCargoProp(Vector3 pos)
        {
            for (int i = 0; i < CargoCrateModels.Length; i++)
            {
                Model m = new Model(CargoCrateModels[i]);
                if (!m.IsValid || !m.IsInCdImage) continue;
                if (!m.IsLoaded) m.Request(200);
                if (!m.IsLoaded) continue;
                Prop p = World.CreateProp(m, pos, false, false);
                m.MarkAsNoLongerNeeded();
                if (p != null && p.Exists())
                {
                    p.IsPersistent = true;
                    p.IsPositionFrozen = true;
                    Function.Call(Hash.SET_ENTITY_COLLISION, p, false, false);
                    return p;
                }
            }
            return null;
        }

        private void ClearDeliveryBlips()
        {
            for (int i = 0; i < deliveryBlips.Count; i++)
                if (deliveryBlips[i] != null && deliveryBlips[i].Exists()) deliveryBlips[i].Delete();
            deliveryBlips.Clear();
        }

        private void CleanupDeliveryMission()
        {
            ClearDeliveryBlips();
            if (deliveryCrateProp != null && deliveryCrateProp.Exists()) deliveryCrateProp.Delete();
            deliveryCrateProp = null;
            if (winchHookProp != null && winchHookProp.Exists()) winchHookProp.Delete();
            winchHookProp = null;
            if (deliveryTargetBoat != null && deliveryTargetBoat.Exists()) deliveryTargetBoat.Delete();
            deliveryTargetBoat = null;
            DeletePeds(deliveryRecipients);
            deliveryPickups.Clear();
            deliveryDrops.Clear();

            winchDeployed = false;
            winchLengthM = 1.2f;
            droneSim.CarriedCargoMassKg = 0f;

            if (deliverySavedConfig)
            {
                settings.Airframe = deliveryOrigAirframe;
                settings.Payload = deliveryOrigPayload;
                deliverySavedConfig = false;
            }
            delivery.Reset();
        }

        private void UpdateCargoWinchAndDelivery(float dt, bool winchTogglePressed)
        {
            if (!HasCargoWinchEquipped)
            {
                if (winchHookProp != null && winchHookProp.Exists()) { winchHookProp.Delete(); winchHookProp = null; }
                droneSim.CarriedCargoMassKg = 0f;
                return;
            }

            // Keep wanted level clear & pilot protected on Delivery Ops
            if (IsDeliveryOpsActive)
            {
                if (missionWantedSuppressed && Game.Player.WantedLevel > 0)
                    Function.Call((Hash)HashClearPlayerWantedLevel, Game.Player.Handle);
                if (missionProtectedPilot)
                {
                    Function.Call((Hash)HashSetEveryoneIgnorePlayer, Game.Player.Handle, true);
                    if (dronePlayer != null && dronePlayer.Exists())
                        droneStartHealth = dronePlayer.Health;
                }
                if (delivery.IsActive && droneSim.Armed)
                    delivery.TickElapsed(dt);
                if (deliveryTargetBoat != null && deliveryTargetBoat.Exists() && !deliveryTargetBoat.IsPositionFrozen)
                    activeDropPos = deliveryTargetBoat.GetOffsetPosition(new Vector3(0f, -1.6f, 1.45f));
            }

            // Toggle winch extend/retract on RT (or release carried crate when over Drop Zone!)
            if (winchTogglePressed && droneSim.Armed)
            {
                if (IsDeliveryOpsActive && delivery.IsActive && delivery.HoldingPackage && IsHookInDropZone())
                {
                    ReleaseDeliveredPackage();
                }
                else
                {
                    winchDeployed = !winchDeployed;
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
                }
            }

            // Smoothly reel steel cable up/down
            winchLengthM = DronePhysics.AdvanceWinchLength(winchLengthM, winchDeployed, dt);

            // Compute pendulum-damped hook world position hanging beneath the drone belly
            Vector3 belly = new Vector3(
                droneSim.Position.X - droneSim.Up.X * 0.25f,
                droneSim.Position.Y - droneSim.Up.Y * 0.25f,
                droneSim.Position.Z - droneSim.Up.Z * 0.25f);
            Vector3 targetHook = new Vector3(belly.X, belly.Y, belly.Z - winchLengthM);

            // Clamp hook above terrain/deck so crate never sinks underground!
            float groundZ;
            if (TryProbeHighestSurface(targetHook.X, targetHook.Y, belly.Z + 0.5f, out groundZ))
            {
                if (targetHook.Z < groundZ + 0.35f) targetHook.Z = groundZ + 0.35f;
            }
            if (deliveryTargetBoat != null && deliveryTargetBoat.Exists())
            {
                float bd = new Vector3(targetHook.X - deliveryTargetBoat.Position.X, targetHook.Y - deliveryTargetBoat.Position.Y, 0f).Length();
                if (bd < 7.5f && targetHook.Z < deliveryTargetBoat.Position.Z + 1.95f)
                    targetHook.Z = deliveryTargetBoat.Position.Z + 1.95f;
            }

            // Smooth spring-damper pendulum feel so the suspended crate sways realistically!
            if (winchHookPos.LengthSquared() < 0.01f || winchHookPos.DistanceTo(belly) > 25f)
            {
                winchHookPos = targetHook;
                winchHookVel = Vector3.Zero;
            }
            else
            {
                Vector3 err = targetHook - winchHookPos;
                winchHookVel = winchHookVel + err * (18f * dt);
                winchHookVel = winchHookVel * (float)Math.Exp(-dt * 6.5f);
                winchHookPos = winchHookPos + winchHookVel * dt;
                if (winchHookPos.Z < targetHook.Z) winchHookPos.Z = targetHook.Z;
            }

            // Draw taut 3D metallic steel winch cable from drone belly to hook!
            if (winchLengthM > 0.35f)
            {
                Function.Call((Hash)HashDrawLine,
                    belly.X, belly.Y, belly.Z,
                    winchHookPos.X, winchHookPos.Y, winchHookPos.Z,
                    210, 235, 220, 240);
                World.DrawMarker(MarkerType.DebugSphere, winchHookPos, Vector3.Zero, Vector3.Zero,
                    new Vector3(0.32f, 0.32f, 0.32f),
                    delivery.HoldingPackage ? Color.FromArgb(220, 0, 255, 90) : Color.FromArgb(220, 255, 200, 40));
            }

            // Keep Delivery Mission crate & Drop Zone updated
            if (!IsDeliveryOpsActive || !delivery.IsActive) return;

            if (deliveryTargetBoat != null && deliveryTargetBoat.Exists())
                activeDropPos = deliveryTargetBoat.Position + new Vector3(0f, 0f, 2.15f);

            if (!delivery.HoldingPackage)
            {
                // Draw glowing yellow Pickup Zone ring & arrow around crate
                World.DrawMarker(MarkerType.HorizontalCircleSkinny, activePickupPos + new Vector3(0f, 0f, 0.15f),
                    Vector3.Zero, Vector3.Zero, new Vector3(4.2f, 4.2f, 0.5f), Color.FromArgb(190, 255, 200, 30));
                World.DrawMarker(MarkerType.ChevronUpx1, activePickupPos + new Vector3(0f, 0f, 2.2f),
                    Vector3.Zero, Vector3.Zero, new Vector3(1.1f, 1.1f, 1.1f), Color.FromArgb(220, 255, 200, 30));

                // Auto-latch when hook lowers within 2.5m of the pickup crate!
                if (winchLengthM >= 1.6f && DronePhysics.CanHookCargo(
                    new Vec3(winchHookPos.X, winchHookPos.Y, winchHookPos.Z),
                    new Vec3(activePickupPos.X, activePickupPos.Y, activePickupPos.Z + 0.35f)))
                {
                    delivery.HoldingPackage = true;
                    droneSim.CarriedCargoMassKg = delivery.Spec.CargoMassKg;
                    winchDeployed = false; // Auto-reel crate neatly up to carry clearance!
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CONFIRM_BEEP", "HUD_MINI_GAME_SOUNDSET", true);

                    delivery.ObjectiveText = "DELIVER CRATE " + (delivery.PackagesDelivered + 1) + "/" + delivery.PackagesTotal;
                    delivery.SubHint = delivery.Spec.IsFragile
                        ? "FRAGILE! Fly to green Drop Zone, use Hold RB Belly Cam + RT winch to set down gently!"
                        : "Fly to the green Drop Zone, lower winch (RT) & release inside the ring!";
                }
            }
            else
            {
                // Attach crate cleanly to the dangling winch hook!
                if (deliveryCrateProp != null && deliveryCrateProp.Exists())
                {
                    Function.Call((Hash)HashSetEntityCoordsNoOffset, deliveryCrateProp.Handle,
                        winchHookPos.X, winchHookPos.Y, winchHookPos.Z - 0.35f, false, false, false);
                }

                // Draw bright neon-green Drop Zone ring & vertical beacon!
                bool inZone = IsHookInDropZone();
                Color dropCol = inZone ? Color.FromArgb(230, 0, 255, 90) : Color.FromArgb(180, 0, 225, 255);
                World.DrawMarker(MarkerType.HorizontalCircleSkinny, activeDropPos + new Vector3(0f, 0f, 0.15f),
                    Vector3.Zero, Vector3.Zero, new Vector3(6.8f, 6.8f, 0.8f), dropCol);
                World.DrawMarker(MarkerType.ChevronUpx1, activeDropPos + new Vector3(0f, 0f, 3.0f),
                    Vector3.Zero, Vector3.Zero, new Vector3(1.5f, 1.5f, 1.5f), dropCol);

                if (inZone)
                {
                    delivery.ObjectiveText = "IN DROP ZONE - PRESS RT OR LOWER TO RELEASE!";
                    // Auto-deliver when crate touches down cleanly right onto the drop pad!
                    float dz = Math.Abs((winchHookPos.Z - 0.35f) - activeDropPos.Z);
                    if (dz <= 1.25f)
                        ReleaseDeliveredPackage();
                }
            }
        }

        private bool IsHookInDropZone()
        {
            float dx = winchHookPos.X - activeDropPos.X;
            float dy = winchHookPos.Y - activeDropPos.Y;
            float horiz = (float)Math.Sqrt(dx * dx + dy * dy);
            float dz = Math.Abs(winchHookPos.Z - activeDropPos.Z);
            return horiz <= 6.8f && dz <= 4.5f;
        }

        private void ReleaseDeliveredPackage()
        {
            bool gentle = Math.Abs(droneSim.Velocity.Z) <= 3.8f && droneSim.Velocity.Length() <= 8.5f;
            if (deliveryCrateProp != null && deliveryCrateProp.Exists())
            {
                Function.Call((Hash)HashSetEntityCoordsNoOffset, deliveryCrateProp.Handle,
                    activeDropPos.X, activeDropPos.Y, activeDropPos.Z + 0.35f, false, false, false);
            }
            droneSim.CarriedCargoMassKg = 0f;
            winchDeployed = false;

            delivery.RecordPackageDelivered(gentle, saveFile);
            if (delivery.IsFinished)
            {
                if (deliverySavedConfig)
                {
                    DroneAirframeClass curAf = settings.Airframe;
                    DronePayloadMode curPay = settings.Payload;
                    settings.Airframe = deliveryOrigAirframe;
                    settings.Payload = deliveryOrigPayload;
                    SaveSettings();
                    settings.Airframe = curAf;
                    settings.Payload = curPay;
                }
                else
                {
                    SaveSettings();
                }
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "Mission_Pass_Notify", "DLC_HEISTS_GENERAL_FRONTEND_SOUNDS", true);
            }
            else
            {
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CHECKPOINT_PERFECT", "HUD_MINI_GAME_SOUNDSET", true);
                SpawnCurrentDeliveryCrate();
            }
        }

        private bool TryGetDeliveryNavTarget(out Vec3 targetPos, out string tag)
        {
            targetPos = Vec3.Zero;
            tag = "CARGO";
            if (!IsDeliveryOpsActive || !delivery.IsActive) return false;
            Vector3 pt = delivery.HoldingPackage ? activeDropPos : activePickupPos;
            targetPos = new Vec3(pt.X, pt.Y, pt.Z + 1.5f);
            tag = delivery.HoldingPackage ? "DROP" : "PICKUP";
            return true;
        }
    }
}
