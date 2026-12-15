// GTA5DroneFPV - Live GTA V world spawner & objective runner for all 7 Police/SWAT & Military Ops.
// Manages on-duty wanted immunity, night-time switching/restore, named peds, and full entity cleanup.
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
        private const ulong HashSetMaxWantedLevel = 0xAA5F02DB48D704B9UL;
        private const ulong HashClearPlayerWantedLevel = 0xB302540597885499UL;
        private const ulong HashSetEveryoneIgnorePlayer = 0x8EEDA153AD141BA4UL;
        private const ulong HashGetClockHours = 0x25223CA6B4D20B7FUL;
        private const ulong HashGetClockMinutes = 0x13D2B8ADD79640F2UL;
        private const ulong HashSetClockTime = 0x47C3B5848C3E45D8UL;
        private const ulong HashTaskVehicleDriveWander = 0x480142959D337D00UL;
        private const ulong HashTaskVehicleChase = 0x3C08A8E30363B353UL;
        private const ulong HashGetClosestVehicleNodeWithHeading = 0xFF071FB798B803B0UL;
        private const ulong HashSetHeliBladesFullSpeed = 0xA178472EBB8AE60DUL;
        private const ulong HashTaskHeliMission = 0xDAD029E187A2BEB4UL;

        private readonly TacticalMissionState mission = new TacticalMissionState();
        private readonly List<Ped> missionHostiles = new List<Ped>();
        private readonly List<bool> missionHostileScanned = new List<bool>();
        private readonly List<Ped> missionCivilians = new List<Ped>();
        private readonly List<Ped> missionFriendlies = new List<Ped>();
        private readonly List<Vehicle> missionTargetVehicles = new List<Vehicle>();
        private readonly List<Vehicle> missionSupportVehicles = new List<Vehicle>();
        private readonly List<Blip> missionBlips = new List<Blip>();

        private Ped missionSarVictim;
        private Vector3 missionSearchCenter;
        private bool missionSavedTime;
        private int missionOrigHour, missionOrigMinute;
        private bool missionWantedSuppressed;
        private bool missionProtectedPilot;
        private bool missionOrigInvincible;
        private DronePayloadMode missionSavedPayload;
        private bool missionRestoredPayload;
        private float missionVehicleStopSec;

        private bool IsTacticalOpsActive
        {
            get { return settings.SessionMode == DroneSessionMode.TacticalOps && mission.Phase != TacticalMissionPhase.Idle; }
        }

        private void StartTacticalMission(Vector3 padPos, float headingDeg)
        {
            CleanupTacticalMission();

            TacticalMissionSpec spec = TacticalMissionSpec.For(settings.TacticalMission);

            // Suppress wanted stars & protect remote drone pilot from NPC aggro/gunfire during Tactical Ops!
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

            // Night lighting for NVG / Thermal ops (restored automatically on exit!)
            if (spec.ForceNight)
            {
                missionOrigHour = Function.Call<int>((Hash)HashGetClockHours);
                missionOrigMinute = Function.Call<int>((Hash)HashGetClockMinutes);
                missionSavedTime = true;
                Function.Call((Hash)HashSetClockTime, 23, 30, 0);
            }

            // Auto-equip recommended payload & optical vision mode for this op
            missionSavedPayload = settings.Payload;
            missionRestoredPayload = true;
            settings.Payload = spec.RecommendedPayload;
            droneSim.SyncLiveSettings(settings);

            if (spec.AutoEnableAiCam)
            {
                aiVisionEnabled = true;
                aiLastScanMs = 0;
            }
            visionMode = spec.RecommendedVision;
            ApplyVisionMode();

            missionVehicleStopSec = 0f;

            double rad = headingDeg * Math.PI / 180.0;
            Vector3 fwd = new Vector3(-(float)Math.Sin(rad), (float)Math.Cos(rad), 0f);
            Vector3 right = new Vector3(fwd.Y, -fwd.X, 0f);

            switch (spec.Id)
            {
                case TacticalMissionId.Code3Pursuit:
                    SpawnCode3Pursuit(padPos, fwd, right, headingDeg);
                    break;
                case TacticalMissionId.ThermalSar:
                    SpawnThermalSar(padPos, fwd, right);
                    break;
                case TacticalMissionId.SwatBarricade:
                    SpawnSwatBarricade(padPos, fwd, right, headingDeg);
                    break;
                case TacticalMissionId.CovertPerch:
                    SpawnCovertPerch(padPos, fwd, right, headingDeg);
                    break;
                case TacticalMissionId.ConvoyAmbush:
                    SpawnConvoyAmbush(padPos, fwd, right, headingDeg);
                    break;
                case TacticalMissionId.NightRadarStrike:
                    SpawnNightRadarStrike(padPos, fwd, right, headingDeg);
                    break;
                case TacticalMissionId.RooftopSuppression:
                    SpawnRooftopSuppression(padPos, fwd, right, headingDeg);
                    break;
                case TacticalMissionId.MileHighTowerSiege:
                    SpawnMileHighTowerSiege(padPos, fwd, right, headingDeg);
                    break;
                case TacticalMissionId.HighwayInterceptor:
                    SpawnHighwayInterceptor(padPos, fwd, right, headingDeg);
                    break;
                case TacticalMissionId.SmugglerBoatRaid:
                    SpawnSmugglerBoatRaid(padPos, fwd, right, headingDeg);
                    break;
                case TacticalMissionId.AirspaceChopperHunt:
                    SpawnAirspaceChopperHunt(padPos, fwd, right, headingDeg);
                    break;
                default:
                    SpawnBlackoutAirfieldBlitz(padPos, fwd, right, headingDeg);
                    break;
            }
        }

        private void CleanupTacticalMission()
        {
            for (int i = 0; i < missionBlips.Count; i++)
                if (missionBlips[i] != null && missionBlips[i].Exists()) missionBlips[i].Delete();
            missionBlips.Clear();

            DeletePeds(missionHostiles);
            missionHostileScanned.Clear();
            DeletePeds(missionCivilians);
            DeletePeds(missionFriendlies);
            if (missionSarVictim != null && missionSarVictim.Exists()) missionSarVictim.Delete();
            missionSarVictim = null;

            DeleteVehicles(missionTargetVehicles);
            DeleteVehicles(missionSupportVehicles);

            if (missionWantedSuppressed)
            {
                Function.Call((Hash)HashSetMaxWantedLevel, 5);
                missionWantedSuppressed = false;
            }
            if (missionProtectedPilot)
            {
                Function.Call((Hash)HashSetEveryoneIgnorePlayer, Game.Player.Handle, false);
                Ped p = (dronePlayer != null && dronePlayer.Exists()) ? dronePlayer : Game.Player.Character;
                if (p != null && p.Exists())
                    p.IsInvincible = missionOrigInvincible;
                missionProtectedPilot = false;
            }
            if (missionSavedTime)
            {
                Function.Call((Hash)HashSetClockTime, missionOrigHour, missionOrigMinute, 0);
                missionSavedTime = false;
            }
            if (missionRestoredPayload)
            {
                settings.Payload = missionSavedPayload;
                missionRestoredPayload = false;
            }
            mission.Reset();
        }

        private static void DeletePeds(List<Ped> list)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].Exists()) list[i].Delete();
            list.Clear();
        }

        private static void DeleteVehicles(List<Vehicle> list)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].Exists()) list[i].Delete();
            list.Clear();
        }

        private Vector3 FindMissionRoadOrGround(Vector3 guess, float fallbackHeading, out float roadHeading)
        {
            OutputArgument posArg = new OutputArgument();
            OutputArgument hdgArg = new OutputArgument();
            bool found = Function.Call<bool>((Hash)HashGetClosestVehicleNodeWithHeading,
                guess.X, guess.Y, guess.Z, posArg, hdgArg, 1, 3.0f, 0);
            if (found)
            {
                Vector3 rp = posArg.GetResult<Vector3>();
                if (rp.DistanceTo(guess) < 110f)
                {
                    roadHeading = hdgArg.GetResult<float>();
                    return rp + new Vector3(0f, 0f, 0.5f);
                }
            }
            roadHeading = fallbackHeading;
            float gnd;
            if (TryProbeHighestSurface(guess.X, guess.Y, guess.Z + 80f, out gnd))
                return new Vector3(guess.X, guess.Y, gnd + 0.5f);
            return guess;
        }

        private Vehicle SpawnMissionVehicle(string modelName, Vector3 pos, float heading, bool blackedOut)
        {
            Model m = new Model(modelName);
            if (!m.IsValid || !m.IsInCdImage) return null;
            if (!m.IsLoaded) m.Request(400);
            if (!m.IsLoaded) return null;
            Vehicle v = World.CreateVehicle(m, pos, heading);
            m.MarkAsNoLongerNeeded();
            if (v != null && v.Exists())
            {
                v.IsPersistent = true;
                v.IsEngineRunning = true;
                if (blackedOut)
                {
                    v.Mods.PrimaryColor = VehicleColor.MatteBlack;
                    v.Mods.SecondaryColor = VehicleColor.MatteBlack;
                    v.Mods.WindowTint = VehicleWindowTint.PureBlack;
                }
            }
            return v;
        }

        private Ped SpawnMissionPed(string modelName, Vector3 pos, float heading, WeaponHash weapon, bool hostile)
        {
            Model m = new Model(modelName);
            if (!m.IsValid || !m.IsInCdImage) return null;
            if (!m.IsLoaded) m.Request(400);
            if (!m.IsLoaded) return null;
            Ped p = World.CreatePed(m, pos, heading);
            m.MarkAsNoLongerNeeded();
            if (p != null && p.Exists())
            {
                p.IsPersistent = true;
                p.BlockPermanentEvents = !hostile;
                if (weapon != WeaponHash.Unarmed)
                {
                    p.Weapons.Give(weapon, 999, true, true);
                    p.Accuracy = 25;
                }
            }
            return p;
        }

        private void AddMissionBlip(Entity ent, BlipColor color)
        {
            if (ent == null || !ent.Exists()) return;
            Blip b = ent.AddBlip();
            if (b != null && b.Exists())
            {
                b.Color = color;
                b.Scale = 0.85f;
                missionBlips.Add(b);
            }
        }

        // ---------------------------------------------------------------- Mission Spawners

        private void SpawnCode3Pursuit(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.Code3Pursuit, 1);
            float roadHdg;
            Vector3 suspectPos = FindMissionRoadOrGround(pad + fwd * 55f, hdg, out roadHdg);
            Vehicle getaway = SpawnMissionVehicle("sultanrs", suspectPos, roadHdg, true)
                ?? SpawnMissionVehicle("elegy", suspectPos, roadHdg, true);
            if (getaway != null)
            {
                missionTargetVehicles.Add(getaway);
                AddMissionBlip(getaway, BlipColor.Red);
                Ped driver = SpawnMissionPed("g_m_m_chicold_01", suspectPos + new Vector3(0f, 0f, 1f), roadHdg, WeaponHash.Pistol, false);
                if (driver != null)
                {
                    driver.SetIntoVehicle(getaway, VehicleSeat.Driver);
                    Function.Call((Hash)HashTaskVehicleDriveWander, driver.Handle, getaway.Handle, 34f, 786468);
                    missionHostiles.Add(driver);
                    missionHostileScanned.Add(false);
                }

                // Chasing LSPD cruiser behind suspect
                Vector3 copPos = suspectPos - getaway.ForwardVector * 20f;
                Vehicle cruiser = SpawnMissionVehicle("police3", copPos, roadHdg, false);
                if (cruiser != null)
                {
                    cruiser.IsSirenActive = true;
                    missionSupportVehicles.Add(cruiser);
                    Ped cop = SpawnMissionPed("s_m_y_cop_01", copPos + new Vector3(0f, 0f, 1f), roadHdg, WeaponHash.Pistol, false);
                    if (cop != null)
                    {
                        cop.SetIntoVehicle(cruiser, VehicleSeat.Driver);
                        if (driver != null) Function.Call((Hash)HashTaskVehicleChase, cop.Handle, driver.Handle);
                        missionFriendlies.Add(cop);
                    }
                }
            }
            mission.ObjectiveText = "STEP 1/2: TRACK FLEEING SUSPECT (0/10s)";
            mission.SubHint = "Catch the getaway car (LT Overdrive), lock with LB in AI Cam, and track for 10s.";
        }

        private void SpawnThermalSar(Vector3 pad, Vector3 fwd, Vector3 right)
        {
            mission.Begin(TacticalMissionId.ThermalSar, 1);
            Vector3 guess = pad + fwd * 95f + right * 28f;
            float gnd;
            if (TryProbeHighestSurface(guess.X, guess.Y, guess.Z + 120f, out gnd))
                guess.Z = gnd + 0.3f;
            missionSearchCenter = guess + right * -18f + fwd * 12f; // Offset slightly so pilot scans with Thermal!

            missionSarVictim = SpawnMissionPed("a_f_y_hiker_01", guess, 0f, WeaponHash.Unarmed, false)
                ?? SpawnMissionPed("a_m_y_hipster_01", guess, 0f, WeaponHash.Unarmed, false);
            if (missionSarVictim != null)
            {
                missionSarVictim.IsPositionFrozen = true;
                AddMissionBlip(missionSarVictim, BlipColor.Blue);
            }
            mission.ObjectiveText = "THERMAL SAR: LOCATE LOST HIKER";
            mission.SubHint = "Sweep the search zone in Thermal FLIR (D-pad Right) + Belly Cam (Hold RB), then hover within 16m for 3s.";
        }

        private void SpawnSwatBarricade(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.SwatBarricade, 5);

            // Friendly SWAT containment line ahead of the pilot so hostiles stay occupied downrange
            Vector3 swatVanPos = pad + fwd * 22f + right * 5f;
            float vanGnd;
            if (TryProbeHighestSurface(swatVanPos.X, swatVanPos.Y, pad.Z + 90f, out vanGnd)) swatVanPos.Z = vanGnd + 0.5f;
            Vehicle riot = SpawnMissionVehicle("riot", swatVanPos, hdg + 25f, false);
            if (riot != null) missionSupportVehicles.Add(riot);
            for (int s = 0; s < 2; s++)
            {
                Vector3 sp = swatVanPos + right * (s == 0 ? -3.5f : 3.5f) - fwd * 1.5f;
                float sg;
                if (TryProbeHighestSurface(sp.X, sp.Y, pad.Z + 90f, out sg)) sp.Z = sg + 0.25f;
                Ped swat = SpawnMissionPed("s_m_y_swat_01", sp, hdg, WeaponHash.CarbineRifle, false);
                if (swat != null)
                {
                    swat.IsPositionFrozen = true;
                    missionFriendlies.Add(swat);
                }
            }

            string[] badModels = { "g_m_m_cartelgoons_01", "g_m_m_goons_01", "a_m_y_mexthug_01", "g_m_m_cartelgoons_01", "g_m_y_armgoon_02" };
            float[,] badOffsets = { { -14f, 64f }, { 12f, 72f }, { 0f, 84f }, { 22f, 94f }, { -18f, 102f } };
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = pad + right * badOffsets[i, 0] + fwd * badOffsets[i, 1];
                float gnd;
                if (TryProbeHighestSurface(p.X, p.Y, pad.Z + 90f, out gnd)) p.Z = gnd + 0.25f;
                Ped g = SpawnMissionPed(badModels[i], p, hdg + 180f, i % 2 == 0 ? WeaponHash.CarbineRifle : WeaponHash.SMG, true);
                if (g != null)
                {
                    missionHostiles.Add(g);
                    missionHostileScanned.Add(false);
                    AddMissionBlip(g, BlipColor.Red);
                }
            }
            // Spawn 3 unarmed civilians nearby so pilot must discriminate RED armed vs GREEN civilians!
            float[,] civOffsets = { { -6f, 76f }, { 16f, 82f }, { -22f, 88f } };
            for (int i = 0; i < 3; i++)
            {
                Vector3 c = pad + right * civOffsets[i, 0] + fwd * civOffsets[i, 1];
                float gnd;
                if (TryProbeHighestSurface(c.X, c.Y, pad.Z + 90f, out gnd)) c.Z = gnd + 0.25f;
                Ped civ = SpawnMissionPed("a_m_y_hipster_01", c, hdg, WeaponHash.Unarmed, false);
                if (civ != null)
                {
                    civ.IsPositionFrozen = true;
                    missionCivilians.Add(civ);
                }
            }
            mission.TargetsTotal = Math.Max(1, missionHostiles.Count);
            mission.ObjectiveText = "STEP 1/2: SCAN ARMED HOSTILES (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Fly within 50m in AI Cam to tag all RED gunmen — protect GREEN civilians!";
        }

        private void SpawnCovertPerch(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.CovertPerch, 1);
            float roadHdg;
            Vector3 suvPos = FindMissionRoadOrGround(pad + fwd * 42f, hdg, out roadHdg);
            Vehicle suv = SpawnMissionVehicle("baller", suvPos, roadHdg, true)
                ?? SpawnMissionVehicle("granger", suvPos, roadHdg, true);
            if (suv != null)
            {
                missionTargetVehicles.Add(suv);
                AddMissionBlip(suv, BlipColor.Yellow);
                Ped boss = SpawnMissionPed("g_m_m_mexboss_02", suvPos + new Vector3(0f, 0f, 1f), roadHdg, WeaponHash.Unarmed, false);
                if (boss != null)
                {
                    boss.SetIntoVehicle(suv, VehicleSeat.Driver);
                    // Smooth steady cruising speed (~18 m/s = 40 MPH) so landing & perching on the roof is fun and doable!
                    Function.Call((Hash)HashTaskVehicleDriveWander, boss.Handle, suv.Handle, 18f, 786603);
                    missionHostiles.Add(boss);
                    missionHostileScanned.Add(false);
                }
            }
            mission.ObjectiveText = "STEP 1/3: LAND ON CARTEL SUV ROOF";
            mission.SubHint = "Match the SUV's speed, touch down on the roof to perch, then Hold LB to kill motors silently.";
        }

        private void SpawnConvoyAmbush(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.ConvoyAmbush, 3);
            string[] truckModels = { "insurgent2", "mesa3", "granger" };
            for (int i = 0; i < 3; i++)
            {
                float roadHdg;
                Vector3 vPos = FindMissionRoadOrGround(pad + fwd * (58f + i * 24f), hdg, out roadHdg);
                Vehicle v = SpawnMissionVehicle(truckModels[i], vPos, roadHdg, false);
                if (v != null)
                {
                    missionTargetVehicles.Add(v);
                    AddMissionBlip(v, BlipColor.Red);
                    Ped drv = SpawnMissionPed("g_m_y_armgoon_02", vPos + new Vector3(0f, 0f, 1f), roadHdg, WeaponHash.CarbineRifle, false);
                    if (drv != null)
                    {
                        drv.SetIntoVehicle(v, VehicleSeat.Driver);
                        Function.Call((Hash)HashTaskVehicleDriveWander, drv.Handle, v.Handle, 22f, 786603);
                        missionHostiles.Add(drv);
                        missionHostileScanned.Add(false);
                    }
                }
            }
            mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
            mission.ObjectiveText = "CONVOY AMBUSH: DESTROY ARMORED TRUCKS (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Lock Cruise (L3) or Follow (LB), tilt Belly Cam down (Hold RB), and drop C4 (RT)!";
        }

        private void SpawnNightRadarStrike(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.NightRadarStrike, 3);
            float[,] spots = { { -22f, 76f }, { 26f, 110f }, { -8f, 148f } };
            string[] trucks = { "brickade", "barracks", "boxville" };
            for (int i = 0; i < 3; i++)
            {
                Vector3 pos = pad + right * spots[i, 0] + fwd * spots[i, 1];
                float gnd;
                if (TryProbeHighestSurface(pos.X, pos.Y, pad.Z + 110f, out gnd)) pos.Z = gnd + 0.5f;
                Vehicle truck = SpawnMissionVehicle(trucks[i], pos, hdg + i * 45f, false);
                if (truck != null)
                {
                    missionTargetVehicles.Add(truck);
                    AddMissionBlip(truck, BlipColor.Red);
                    Ped guard = SpawnMissionPed("g_m_y_armgoon_02", pos + new Vector3(4f, 0f, 0.2f), hdg + 180f, WeaponHash.CarbineRifle, true);
                    if (guard != null)
                    {
                        missionHostiles.Add(guard);
                        missionHostileScanned.Add(false);
                    }
                }
            }
            mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
            mission.ObjectiveText = "NIGHT RADAR STRIKE: DESTROY TRUCKS (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Fly in NVG/Thermal (D-pad Right) and dive FPV Impact Warheads into all 3 radar trucks!";
        }

        private void SpawnRooftopSuppression(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.RooftopSuppression, 5);
            // Friendly SWAT officers taking cover near start pad
            Vehicle swatCar = SpawnMissionVehicle("police3", pad + right * -8f + fwd * 8f, hdg, false);
            if (swatCar != null) { swatCar.IsSirenActive = true; missionSupportVehicles.Add(swatCar); }
            for (int f = 0; f < 2; f++)
            {
                Vector3 fp = pad + right * (-6f + f * 3f) + fwd * 10f;
                float gnd;
                if (TryProbeHighestSurface(fp.X, fp.Y, pad.Z + 60f, out gnd)) fp.Z = gnd + 0.25f;
                Ped officer = SpawnMissionPed("s_m_y_swat_01", fp, hdg, WeaponHash.CarbineRifle, false);
                if (officer != null) missionFriendlies.Add(officer);
            }

            // 5 Armed enemy gunmen along elevated banks / roofs ahead
            float[,] spots = { { -28f, 52f }, { 28f, 64f }, { -30f, 92f }, { 30f, 108f }, { 0f, 128f } };
            string[] models = { "g_m_m_cartelgoons_01", "g_m_y_armgoon_02", "g_m_m_goons_01", "g_m_y_armgoon_02", "g_m_m_cartelgoons_01" };
            for (int i = 0; i < 5; i++)
            {
                Vector3 ep = pad + right * spots[i, 0] + fwd * spots[i, 1];
                float gnd;
                if (TryProbeHighestSurface(ep.X, ep.Y, pad.Z + 120f, out gnd)) ep.Z = gnd + 0.3f;
                Ped sniper = SpawnMissionPed(models[i], ep, hdg + 180f, WeaponHash.CarbineRifle, true);
                if (sniper != null)
                {
                    missionHostiles.Add(sniper);
                    missionHostileScanned.Add(false);
                    AddMissionBlip(sniper, BlipColor.Red);
                }
            }
            mission.TargetsTotal = Math.Max(1, missionHostiles.Count);
            mission.ObjectiveText = "ROOFTOP SUPPRESSION: ELIMINATE GUNMEN (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Spot RED threats in AI Cam and neutralize all 5 elevated gunmen with your Tracer Cannon (RT).";
        }

        private float ProbeOpenSkySurface(float x, float y, float fallbackZ)
        {
            // Always raycast from open sky (340m) straight down so no enemy can EVER spawn inside a sealed/inaccessible floor!
            float skyZ;
            if (TryProbeHighestSurface(x, y, 340f, out skyZ))
                return skyZ + 0.25f;
            return fallbackZ + 0.25f;
        }

        private void SpawnMileHighTowerSiege(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.MileHighTowerSiege, 8);

            // Friendly SWAT staging van near launch pad at street level
            Vector3 vanPos = pad + right * 7f + fwd * 14f;
            float vanGnd;
            if (TryProbeHighestSurface(vanPos.X, vanPos.Y, pad.Z + 40f, out vanGnd)) vanPos.Z = vanGnd + 0.5f;
            Vehicle riot = SpawnMissionVehicle("riot", vanPos, hdg + 20f, false);
            if (riot != null) missionSupportVehicles.Add(riot);
            for (int s = 0; s < 2; s++)
            {
                Vector3 sp = vanPos + right * (s == 0 ? -3f : 3f);
                float sg;
                if (TryProbeHighestSurface(sp.X, sp.Y, pad.Z + 40f, out sg)) sp.Z = sg + 0.25f;
                Ped swat = SpawnMissionPed("s_m_y_swat_01", sp, hdg, WeaponHash.CarbineRifle, false);
                if (swat != null)
                {
                    swat.IsPositionFrozen = true;
                    missionFriendlies.Add(swat);
                }
            }

            string[] mercModels =
            {
                "g_m_y_armgoon_02", "g_m_m_cartelgoons_01", "g_m_m_chicold_01", "g_m_m_goons_01",
                "g_m_y_armgoon_02", "g_m_m_cartelgoons_01", "g_m_m_mexboss_02", "g_m_y_armgoon_02"
            };

            if (!settings.MissionSpawnNearby)
            {
                // 100% open-sky multi-elevation vertical climb across Downtown Mile High Club construction site -> Top Crane (304m)!
                // Every coordinate probes straight down from open sky (Z=340m) so ZERO enemies ever spawn inside sealed interior walls.
                Vector3[] towerSpots =
                {
                    new Vector3(-136.0f, -1014.0f, 29.0f),   // Open south construction yard
                    new Vector3(-172.0f, -1012.0f, 29.0f),   // Open southwest staging yard
                    new Vector3(-184.0f, -974.0f,  45.0f),   // Open west construction terrace
                    new Vector3(-136.0f, -948.0f,  45.0f),   // Open north construction deck
                    new Vector3(-152.0f, -972.0f, 150.0f),   // High open skyscraper roof (north-east)
                    new Vector3(-168.0f, -990.0f, 150.0f),   // High open skyscraper roof (south-west)
                    new Vector3(-144.27f, -946.81f, 269.14f),// Verified open crane deck (269m)
                    new Vector3(-119.70f, -977.41f, 304.25f) // Verified open top crane catwalk sniper boss (304m)!
                };
                for (int i = 0; i < towerSpots.Length; i++)
                {
                    Vector3 pt = towerSpots[i];
                    if (i < 6)
                        pt.Z = ProbeOpenSkySurface(pt.X, pt.Y, pt.Z);
                    WeaponHash w = i >= 6 ? WeaponHash.SniperRifle : (i % 2 == 0 ? WeaponHash.CarbineRifle : WeaponHash.SMG);
                    Ped merc = SpawnMissionPed(mercModels[i], pt, hdg + 180f, w, true);
                    if (merc != null)
                    {
                        merc.IsPositionFrozen = true;
                        missionHostiles.Add(merc);
                        missionHostileScanned.Add(false);
                        AddMissionBlip(merc, BlipColor.Red);
                    }
                }
                // 3 unarmed construction worker hostages on open-sky yard & roof decks (spare them for S-Rank!)
                Vector3[] hostageSpots =
                {
                    new Vector3(-148.0f, -1018.0f, 29.0f),
                    new Vector3(-180.0f, -994.0f,  45.0f),
                    new Vector3(-158.0f, -982.0f, 150.0f)
                };
                for (int i = 0; i < hostageSpots.Length; i++)
                {
                    Vector3 hp = hostageSpots[i];
                    hp.Z = ProbeOpenSkySurface(hp.X, hp.Y, hp.Z);
                    Ped worker = SpawnMissionPed("s_m_y_construct_01", hp, hdg, WeaponHash.Unarmed, false);
                    if (worker != null)
                    {
                        worker.IsPositionFrozen = true;
                        missionCivilians.Add(worker);
                    }
                }
            }
            else
            {
                // Nearby fallback: staggered high-elevation perimeter around current area
                float[,] nearbyOff =
                {
                    { -24f, 48f, 10f }, { 22f, 56f, 14f }, { -18f, 76f, 22f }, { 26f, 84f, 26f },
                    { 0f, 96f, 32f }, { -28f, 104f, 38f }, { 18f, 112f, 44f }, { 0f, 120f, 56f }
                };
                for (int i = 0; i < 8; i++)
                {
                    Vector3 pt = pad + right * nearbyOff[i, 0] + fwd * nearbyOff[i, 1];
                    float gnd;
                    if (TryProbeHighestSurface(pt.X, pt.Y, pad.Z + 120f, out gnd)) pt.Z = gnd + 0.25f;
                    Ped merc = SpawnMissionPed(mercModels[i], pt, hdg + 180f, WeaponHash.CarbineRifle, true);
                    if (merc != null)
                    {
                        merc.IsPositionFrozen = true;
                        missionHostiles.Add(merc);
                        missionHostileScanned.Add(false);
                        AddMissionBlip(merc, BlipColor.Red);
                    }
                }
                for (int i = 0; i < 3; i++)
                {
                    Vector3 hp = pad + right * ((i - 1) * 18f) + fwd * (64f + i * 14f);
                    float gnd;
                    if (TryProbeHighestSurface(hp.X, hp.Y, pad.Z + 100f, out gnd)) hp.Z = gnd + 0.25f;
                    Ped worker = SpawnMissionPed("s_m_y_construct_01", hp, hdg, WeaponHash.Unarmed, false);
                    if (worker != null) { worker.IsPositionFrozen = true; missionCivilians.Add(worker); }
                }
            }

            mission.TargetsTotal = Math.Max(1, missionHostiles.Count);
            mission.ObjectiveText = "MILE HIGH SIEGE: CLEAR MERCS (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Climb the construction floors up to the crane (304m)! Spare GREEN construction workers!";
        }

        private void SpawnHighwayInterceptor(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.HighwayInterceptor, 2);
            string[] superCars = { "zentorno", "t20" };
            string[] fallbackCars = { "adder", "entityxf" };
            for (int i = 0; i < 2; i++)
            {
                float roadHdg;
                Vector3 cPos = FindMissionRoadOrGround(pad + fwd * (58f + i * 32f) + right * (i == 0 ? -4f : 4f), hdg, out roadHdg);
                Vehicle car = SpawnMissionVehicle(superCars[i], cPos, roadHdg, true)
                    ?? SpawnMissionVehicle(fallbackCars[i], cPos, roadHdg, true);
                if (car != null)
                {
                    missionTargetVehicles.Add(car);
                    AddMissionBlip(car, BlipColor.Red);
                    Ped drv = SpawnMissionPed("g_m_m_chicold_01", cPos + new Vector3(0f, 0f, 1f), roadHdg, WeaponHash.Pistol, false);
                    if (drv != null)
                    {
                        drv.SetIntoVehicle(car, VehicleSeat.Driver);
                        Function.Call((Hash)HashTaskVehicleDriveWander, drv.Handle, car.Handle, 48f, 786468);
                        missionHostiles.Add(drv);
                        missionHostileScanned.Add(false);
                    }
                }
            }
            mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
            mission.ObjectiveText = "HIGHWAY INTERCEPTOR: DISABLE SUPERCARS (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Hit LT Overdrive Boost + LB AI Lock and disable BOTH fleeing supercars with RT Cannon!";
        }

        private void SpawnSmugglerBoatRaid(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.SmugglerBoatRaid, 4);
            string[] boatModels = { "dinghy", "speeder", "jetmax", "tropic" };
            // Launch pad is high & dry on Del Perro beachfront (Z=13m); place boats safely offshore past the surf line!
            float[,] offsets = { { -42f, 225f }, { 32f, 255f }, { -16f, 295f }, { 48f, 330f } };
            for (int i = 0; i < 4; i++)
            {
                Vector3 bPos = pad + right * offsets[i, 0] + fwd * offsets[i, 1];
                // Ensure each boat spawns in verified open ocean water (push further offshore if still over beach sand)
                for (int push = 0; push < 5; push++)
                {
                    OutputArgument wz = new OutputArgument();
                    bool hasWater = Function.Call<bool>((Hash)HashTestWaterProbe, bPos.X, bPos.Y, 5.0f, 0, wz);
                    if (hasWater)
                    {
                        bPos.Z = wz.GetResult<float>() + 0.35f;
                        break;
                    }
                    bPos = bPos + fwd * 45f;
                    bPos.Z = 0.4f;
                }
                Vehicle boat = SpawnMissionVehicle(boatModels[i], bPos, hdg + (i % 2 == 0 ? 15f : -15f), true)
                    ?? SpawnMissionVehicle("dinghy", bPos, hdg, true);
                if (boat != null)
                {
                    missionTargetVehicles.Add(boat);
                    AddMissionBlip(boat, BlipColor.Red);
                    Ped pilot = SpawnMissionPed("g_m_m_cartelgoons_01", bPos + new Vector3(0f, 0f, 1.2f), hdg, WeaponHash.SMG, false);
                    if (pilot != null)
                    {
                        pilot.SetIntoVehicle(boat, VehicleSeat.Driver);
                        Function.Call((Hash)HashTaskVehicleDriveWander, pilot.Handle, boat.Handle, 18f, 786468);
                        missionHostiles.Add(pilot);
                        missionHostileScanned.Add(false);
                    }
                }
            }
            mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
            mission.ObjectiveText = "PACIFIC BOAT RAID: SINK SMUGGLERS (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Fly low over water in Thermal FLIR, tilt Belly Cam (Hold RB), & drop C4 (RT) — don't splash!";
        }

        private void SpawnAirspaceChopperHunt(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.AirspaceChopperHunt, 3);
            string[] heliModels = { "buzzard2", "frogger", "maverick" };
            float[,] spots = { { -55f, 120f, 58f }, { 60f, 155f, 88f }, { 0f, 195f, 116f } };
            Vector3 orbitCenter = pad + fwd * 145f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 hPos = pad + right * spots[i, 0] + fwd * spots[i, 1] + new Vector3(0f, 0f, spots[i, 2]);
                Vehicle heli = SpawnMissionVehicle(heliModels[i], hPos, hdg + i * 120f, true)
                    ?? SpawnMissionVehicle("maverick", hPos, hdg, true);
                if (heli != null)
                {
                    Function.Call((Hash)HashSetHeliBladesFullSpeed, heli.Handle);
                    missionTargetVehicles.Add(heli);
                    AddMissionBlip(heli, BlipColor.Red);
                    Ped pilot = SpawnMissionPed("g_m_y_armgoon_02", hPos + new Vector3(0f, 0f, 1f), hdg, WeaponHash.SMG, false);
                    if (pilot != null)
                    {
                        pilot.SetIntoVehicle(heli, VehicleSeat.Driver);
                        int altInt = (int)spots[i, 2];
                        Function.Call((Hash)HashTaskHeliMission,
                            pilot.Handle, heli.Handle, 0, 0,
                            orbitCenter.X, orbitCenter.Y, hPos.Z,
                            9, 22f, 45f, -1f, altInt, Math.Max(35, altInt - 15), 10f, 0);
                        missionHostiles.Add(pilot);
                        missionHostileScanned.Add(false);
                    }
                }
            }
            mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
            mission.ObjectiveText = "AIRSPACE INTERCEPT: DOWN CHOPPERS (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Climb with LT Overdrive & dive FPV Impact Warheads into all 3 rogue choppers!";
        }

        private void SpawnBlackoutAirfieldBlitz(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.BlackoutAirfieldBlitz, 4);
            string[] vehModels = { "velum2", "luxor", "insurgent2", "barracks" };
            float[,] vehOff = { { -10f, 82f }, { 14f, 138f }, { -22f, 112f }, { 24f, 96f } };
            for (int i = 0; i < 4; i++)
            {
                Vector3 vPos = pad + right * vehOff[i, 0] + fwd * vehOff[i, 1];
                float gnd;
                if (TryProbeHighestSurface(vPos.X, vPos.Y, pad.Z + 80f, out gnd)) vPos.Z = gnd + 0.7f;
                Vehicle v = SpawnMissionVehicle(vehModels[i], vPos, hdg + (i < 2 ? 0f : 35f), i >= 2);
                if (v != null)
                {
                    missionTargetVehicles.Add(v);
                    AddMissionBlip(v, BlipColor.Red);
                }
            }
            float[,] guardOff = { { -18f, 76f }, { 18f, 88f }, { -26f, 118f }, { 28f, 126f }, { -8f, 148f }, { 16f, 152f } };
            for (int i = 0; i < 6; i++)
            {
                Vector3 gp = pad + right * guardOff[i, 0] + fwd * guardOff[i, 1];
                float gnd;
                if (TryProbeHighestSurface(gp.X, gp.Y, pad.Z + 80f, out gnd)) gp.Z = gnd + 0.25f;
                Ped g = SpawnMissionPed(i % 2 == 0 ? "g_m_y_armgoon_02" : "g_m_m_cartelgoons_01", gp, hdg + 180f, WeaponHash.CarbineRifle, true);
                if (g != null)
                {
                    missionHostiles.Add(g);
                    missionHostileScanned.Add(false);
                    AddMissionBlip(g, BlipColor.Red);
                }
            }
            mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
            mission.ObjectiveText = "STAGE 1/2: DESTROY AIRCRAFT & ARMOR (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Night FLIR Raid: Bomb both planes & 2 armored trucks with C4 (RT) before takeoff!";
        }

        // ---------------------------------------------------------------- Live Mission Update

        private void UpdateTacticalMission(float dt)
        {
            if (settings.SessionMode != DroneSessionMode.TacticalOps) return;

            // Keep wanted level strictly zero and remote drone pilot safe from NPC gunfire during Tactical Ops
            if (missionWantedSuppressed && Game.Player.WantedLevel > 0)
                Function.Call((Hash)HashClearPlayerWantedLevel, Game.Player.Handle);
            if (missionProtectedPilot)
            {
                Function.Call((Hash)HashSetEveryoneIgnorePlayer, Game.Player.Handle, true);
                if (dronePlayer != null && dronePlayer.Exists())
                    droneStartHealth = dronePlayer.Health;
            }

            if (!mission.IsActive) return;

            if (droneSim.Armed || mission.Spec.Id == TacticalMissionId.CovertPerch)
                mission.TickElapsed(dt);

            // Count any harmed civilians (affects S/A/B rank!)
            int civHarmed = 0;
            for (int i = 0; i < missionCivilians.Count; i++)
            {
                Ped c = missionCivilians[i];
                if (c == null || !c.Exists() || c.IsDead || c.Health < 90) civHarmed++;
            }
            mission.CiviliansHarmed = civHarmed;

            Vector3 dPos = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
            DrawMissionTargetMarkers();

            switch (mission.Spec.Id)
            {
                case TacticalMissionId.Code3Pursuit:
                    UpdateCode3Pursuit(dPos, dt);
                    break;
                case TacticalMissionId.ThermalSar:
                    UpdateThermalSar(dPos, dt);
                    break;
                case TacticalMissionId.SwatBarricade:
                    UpdateSwatBarricade(dPos);
                    break;
                case TacticalMissionId.CovertPerch:
                    UpdateCovertPerch(dPos, dt);
                    break;
                case TacticalMissionId.ConvoyAmbush:
                    UpdateConvoyAmbush();
                    break;
                case TacticalMissionId.NightRadarStrike:
                    UpdateNightRadarStrike();
                    break;
                case TacticalMissionId.RooftopSuppression:
                    UpdateRooftopSuppression();
                    break;
                case TacticalMissionId.MileHighTowerSiege:
                    UpdateMileHighTowerSiege();
                    break;
                case TacticalMissionId.HighwayInterceptor:
                    UpdateHighwayInterceptor();
                    break;
                case TacticalMissionId.SmugglerBoatRaid:
                    UpdateSmugglerBoatRaid();
                    break;
                case TacticalMissionId.AirspaceChopperHunt:
                    UpdateAirspaceChopperHunt();
                    break;
                case TacticalMissionId.BlackoutAirfieldBlitz:
                    UpdateBlackoutAirfieldBlitz();
                    break;
            }
        }

        private void CompleteCurrentMission()
        {
            mission.Complete(saveFile);
            if (missionRestoredPayload)
            {
                DronePayloadMode activeMissionPayload = settings.Payload;
                settings.Payload = missionSavedPayload;
                SaveSettings();
                settings.Payload = activeMissionPayload;
            }
            else
            {
                SaveSettings();
            }
            Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "Mission_Pass_Notify", "DLC_HEISTS_GENERAL_FRONTEND_SOUNDS", true);
        }

        private void UpdateCode3Pursuit(Vector3 dPos, float dt)
        {
            Vehicle getaway = missionTargetVehicles.Count > 0 ? missionTargetVehicles[0] : null;
            if (getaway == null || !getaway.Exists()) { CompleteCurrentMission(); return; }

            float dist = dPos.DistanceTo(getaway.Position);
            if (mission.StepIndex == 0)
            {
                bool lockedOnCar = aiLockedTarget != null && aiLockedTarget.Exists() && aiLockedTarget.Handle == getaway.Handle;
                bool tracking = droneSim.Armed && (lockedOnCar || (aiVisionEnabled && dist <= 65f));
                if (tracking) mission.HoldAccumSec += dt;
                else mission.HoldAccumSec = Math.Max(0f, mission.HoldAccumSec - dt * 0.35f);
                mission.StepProgress = DroneMath.Clamp(mission.HoldAccumSec / 10.0f, 0f, 1f);
                mission.ObjectiveText = "STEP 1/2: OVERWATCH TRACKING (" + mission.HoldAccumSec.ToString("0.0", CultureInfo.InvariantCulture) + "/10.0s)";
                mission.SubHint = lockedOnCar ? "Target locked! Holding dispatch telemetry..." : "Catch suspect (LT Boost) & lock with LB in AI Cam!";
                if (mission.HoldAccumSec >= 10.0f)
                {
                    mission.StepIndex = 1;
                    mission.StepProgress = 0.5f;
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CHECKPOINT_PERFECT", "HUD_MINI_GAME_SOUNDSET", true);
                }
            }
            else
            {
                Ped driver = missionHostiles.Count > 0 ? missionHostiles[0] : null;
                bool stopped = getaway.Speed < 2.2f;
                if (stopped) missionVehicleStopSec += dt;
                else missionVehicleStopSec = 0f;

                bool disabled = getaway.IsDead || getaway.EngineHealth < 350f || missionVehicleStopSec >= 3.0f ||
                                (driver != null && (!driver.Exists() || driver.IsDead));
                float dmgProg = DroneMath.Clamp(1f - (getaway.EngineHealth - 350f) / 650f, 0f, 1f);
                mission.StepProgress = Math.Max(dmgProg, DroneMath.Clamp(missionVehicleStopSec / 3.0f, 0f, 1f));
                mission.ObjectiveText = "STEP 2/2: DISABLE GETAWAY VEHICLE";
                mission.SubHint = "Use FPV Tracer Cannon (RT) to shoot out engine/tires or force a stop!";
                if (disabled)
                {
                    mission.TargetsDone = 1;
                    CompleteCurrentMission();
                }
            }
        }

        private void UpdateThermalSar(Vector3 dPos, float dt)
        {
            if (missionSarVictim == null || !missionSarVictim.Exists()) { mission.Fail("Missing person lost."); return; }
            if (missionSarVictim.IsDead) { mission.Fail("Missing person was injured."); return; }

            float dist = dPos.DistanceTo(missionSarVictim.Position);
            if (dist <= 18f && droneSim.Armed)
            {
                mission.HoldAccumSec += dt;
                mission.StepProgress = DroneMath.Clamp(mission.HoldAccumSec / 3.0f, 0f, 1f);
                mission.ObjectiveText = "LOCKING RESCUE GPS (" + mission.HoldAccumSec.ToString("0.0", CultureInfo.InvariantCulture) + "/3.0s)";
                mission.SubHint = "Hold steady above the hiker to transmit coordinates to Air Rescue!";
                if (mission.HoldAccumSec >= 3.0f)
                {
                    mission.TargetsDone = 1;
                    CompleteCurrentMission();
                }
            }
            else
            {
                mission.HoldAccumSec = Math.Max(0f, mission.HoldAccumSec - dt * 0.5f);
                mission.StepProgress = DroneMath.Clamp(1f - dist / 140f, 0f, 0.75f);
                mission.ObjectiveText = visionMode == DroneVisionMode.Thermal ? "FLIR SWEEP: FIND HEAT SIGNATURE" : "SWITCH TO THERMAL FLIR (D-PAD RIGHT)";
                mission.SubHint = "Tilt Gimbal Belly Cam (Hold RB) and hover within 18m of the lost hiker.";
            }
        }

        private void UpdateSwatBarricade(Vector3 dPos)
        {
            int scanned = 0;
            int dead = 0;
            for (int i = 0; i < missionHostiles.Count; i++)
            {
                Ped h = missionHostiles[i];
                if (h == null || !h.Exists() || h.IsDead)
                {
                    dead++;
                    missionHostileScanned[i] = true;
                    scanned++;
                    continue;
                }
                if (!missionHostileScanned[i] && aiVisionEnabled && dPos.DistanceTo(h.Position) <= 55f)
                {
                    missionHostileScanned[i] = true;
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CHECKPOINT_PERFECT", "HUD_MINI_GAME_SOUNDSET", true);
                }
                if (missionHostileScanned[i]) scanned++;
            }

            if (mission.StepIndex == 0 && scanned >= missionHostiles.Count)
            {
                mission.StepIndex = 1;
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CONFIRM_BEEP", "HUD_MINI_GAME_SOUNDSET", true);
            }

            if (mission.StepIndex == 0)
            {
                mission.TargetsDone = scanned;
                mission.StepProgress = (float)scanned / Math.Max(1, missionHostiles.Count);
                mission.ObjectiveText = "STEP 1/2: TAG ARMED SUSPECTS (" + scanned + "/" + missionHostiles.Count + ")";
                mission.SubHint = "Fly within 55m in AI Cam to tag all RED gunmen — protect GREEN civilians!";
            }
            else
            {
                mission.TargetsDone = dead;
                mission.StepProgress = (float)dead / Math.Max(1, missionHostiles.Count);
                mission.ObjectiveText = "STEP 2/2: NEUTRALIZE ARMED THREATS (" + dead + "/" + missionHostiles.Count + ")";
                mission.SubHint = mission.CiviliansHarmed > 0
                    ? ("WARNING: " + mission.CiviliansHarmed + " civilian harmed! Watch your fire!")
                    : "Clear all RED gunmen with Tracer Cannon (RT) — zero civilian casualties for S-Rank!";
                if (dead >= missionHostiles.Count)
                    CompleteCurrentMission();
            }
        }

        private void UpdateCovertPerch(Vector3 dPos, float dt)
        {
            Vehicle suv = missionTargetVehicles.Count > 0 ? missionTargetVehicles[0] : null;
            if (suv == null || !suv.Exists() || suv.IsDead) { mission.Fail("Cartel SUV was destroyed."); return; }

            bool onTargetRoof = perchedVehicle != null && perchedVehicle.Exists() && perchedVehicle.Handle == suv.Handle;
            if (mission.StepIndex == 0)
            {
                if (onTargetRoof && !droneSim.Armed)
                {
                    mission.StepIndex = 1;
                    mission.HoldAccumSec = 0f;
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CONFIRM_BEEP", "HUD_MINI_GAME_SOUNDSET", true);
                }
                else if (onTargetRoof)
                {
                    mission.StepProgress = 0.25f;
                    mission.ObjectiveText = "PERCHED! HOLD LB TO KILL MOTORS";
                    mission.SubHint = "Hold LB (0.5s) or LS Down+Left to cut motors silently on the roof!";
                }
                else
                {
                    float dist = dPos.DistanceTo(suv.Position);
                    mission.StepProgress = DroneMath.Clamp(0.20f * (1f - dist / 100f), 0f, 0.20f);
                    mission.ObjectiveText = "STEP 1/3: LAND ON CARTEL SUV ROOF";
                    mission.SubHint = "Match the SUV's speed (LT Boost if behind) and settle gently on its roof.";
                }
            }
            else if (mission.StepIndex == 1)
            {
                if (onTargetRoof && !droneSim.Armed)
                {
                    mission.HoldAccumSec += dt;
                    mission.StepProgress = 0.25f + 0.55f * DroneMath.Clamp(mission.HoldAccumSec / 8.0f, 0f, 1f);
                    mission.ObjectiveText = "STEP 2/3: UPLOADING GPS TRACKER (" + ((int)(DroneMath.Clamp(mission.HoldAccumSec / 8.0f, 0f, 1f) * 100f)) + "%)";
                    mission.SubHint = "Stay silent with motors off on the moving roof...";
                    if (mission.HoldAccumSec >= 8.0f)
                    {
                        mission.StepIndex = 2;
                        Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CHECKPOINT_PERFECT", "HUD_MINI_GAME_SOUNDSET", true);
                    }
                }
                else
                {
                    mission.ObjectiveText = "RETURN TO ROOF & KILL MOTORS (HOLD LB)";
                    mission.SubHint = "Upload paused (" + mission.HoldAccumSec.ToString("0.0", CultureInfo.InvariantCulture) + "/8.0s). Perch & cut motors to resume.";
                }
            }
            else
            {
                float dist = dPos.DistanceTo(suv.Position);
                mission.StepProgress = 0.80f + 0.20f * DroneMath.Clamp(dist / 18f, 0f, 1f);
                mission.ObjectiveText = "STEP 3/3: TRACKER PLANTED - EXFIL (" + ((int)dist) + "/18m)";
                mission.SubHint = "Re-arm (LS Down+Right), push Throttle UP to peel off, and clear 18m+!";
                if (droneSim.Armed && dist >= 18f)
                {
                    mission.TargetsDone = 1;
                    CompleteCurrentMission();
                }
            }
        }

        private void UpdateConvoyAmbush()
        {
            int destroyed = 0;
            bool escaped = false;
            Vector3 padV = new Vector3(startPadPos.X, startPadPos.Y, startPadPos.Z);
            for (int i = 0; i < missionTargetVehicles.Count; i++)
            {
                Vehicle v = missionTargetVehicles[i];
                if (v == null || !v.Exists() || v.IsDead || v.EngineHealth <= 0f)
                {
                    destroyed++;
                    continue;
                }
                if (v.Position.DistanceTo(padV) > 950f) escaped = true;
            }
            mission.TargetsDone = destroyed;
            mission.StepProgress = (float)destroyed / Math.Max(1, missionTargetVehicles.Count);
            mission.ObjectiveText = "CONVOY AMBUSH: ARMORED TRUCKS (" + destroyed + "/" + missionTargetVehicles.Count + ")";
            mission.SubHint = "Tilt Belly Cam down (Hold RB) & drop C4 (RT) onto each moving armored truck!";

            if (destroyed >= missionTargetVehicles.Count)
                CompleteCurrentMission();
            else if (escaped)
                mission.Fail("Armored convoy reached extraction zone.");
        }

        private void UpdateNightRadarStrike()
        {
            int destroyed = 0;
            for (int i = 0; i < missionTargetVehicles.Count; i++)
            {
                Vehicle v = missionTargetVehicles[i];
                if (v == null || !v.Exists() || v.IsDead || v.EngineHealth <= 0f)
                    destroyed++;
            }
            mission.TargetsDone = destroyed;
            mission.StepProgress = (float)destroyed / Math.Max(1, missionTargetVehicles.Count);
            mission.ObjectiveText = "NIGHT RADAR STRIKE: TRUCKS (" + destroyed + "/" + missionTargetVehicles.Count + ")";
            mission.SubHint = "Fly in NVG/FLIR (D-pad Right) and dive FPV Impact Warheads into each radar truck!";
            if (destroyed >= missionTargetVehicles.Count)
                CompleteCurrentMission();
        }

        private void UpdateRooftopSuppression()
        {
            int dead = 0;
            for (int i = 0; i < missionHostiles.Count; i++)
            {
                Ped h = missionHostiles[i];
                if (h == null || !h.Exists() || h.IsDead) dead++;
            }
            mission.TargetsDone = dead;
            mission.StepProgress = (float)dead / Math.Max(1, missionHostiles.Count);
            mission.ObjectiveText = "ROOFTOP SUPPRESSION: GUNMEN (" + dead + "/" + missionHostiles.Count + ")";
            mission.SubHint = "Use AI Cam + FPV Tracer Cannon (RT) to clear all elevated gunmen!";
            if (dead >= missionHostiles.Count)
                CompleteCurrentMission();
        }

        private void UpdateMileHighTowerSiege()
        {
            int dead = 0;
            for (int i = 0; i < missionHostiles.Count; i++)
            {
                Ped h = missionHostiles[i];
                if (h == null || !h.Exists() || h.IsDead) dead++;
            }
            mission.TargetsDone = dead;
            mission.TargetsTotal = Math.Max(1, missionHostiles.Count);
            mission.StepProgress = (float)dead / mission.TargetsTotal;
            mission.ObjectiveText = "MILE HIGH SIEGE: MERCS CLEARED (" + dead + "/" + mission.TargetsTotal + ")";
            mission.SubHint = mission.CiviliansHarmed > 0
                ? ("WARNING: " + mission.CiviliansHarmed + " construction worker harmed! Watch your fire!")
                : "Ascend the tower floors up to the 304m crane — spare GREEN workers!";
            if (dead >= missionHostiles.Count)
                CompleteCurrentMission();
        }

        private void UpdateHighwayInterceptor()
        {
            int disabled = 0;
            for (int i = 0; i < missionTargetVehicles.Count; i++)
            {
                Vehicle v = missionTargetVehicles[i];
                Ped drv = i < missionHostiles.Count ? missionHostiles[i] : null;
                bool outOfAction = v == null || !v.Exists() || v.IsDead || v.EngineHealth < 350f ||
                                   (drv != null && (!drv.Exists() || drv.IsDead));
                if (outOfAction) disabled++;
            }
            mission.TargetsDone = disabled;
            mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
            mission.StepProgress = (float)disabled / mission.TargetsTotal;
            mission.ObjectiveText = "HIGHWAY INTERCEPTOR: SUPERCARS (" + disabled + "/" + mission.TargetsTotal + ")";
            mission.SubHint = "Use LT Overdrive Boost + LB AI Lock & disable BOTH supercars with RT Cannon!";
            if (disabled >= missionTargetVehicles.Count)
                CompleteCurrentMission();
        }

        private void UpdateSmugglerBoatRaid()
        {
            int sunk = 0;
            for (int i = 0; i < missionTargetVehicles.Count; i++)
            {
                Vehicle b = missionTargetVehicles[i];
                if (b == null || !b.Exists() || b.IsDead || b.EngineHealth <= 0f)
                    sunk++;
            }
            mission.TargetsDone = sunk;
            mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
            mission.StepProgress = (float)sunk / mission.TargetsTotal;
            mission.ObjectiveText = "PACIFIC BOAT RAID: BOATS SUNK (" + sunk + "/" + mission.TargetsTotal + ")";
            mission.SubHint = "Sweep in Thermal FLIR, tilt Belly Cam (Hold RB), & drop C4 (RT) onto each boat!";
            if (sunk >= missionTargetVehicles.Count)
                CompleteCurrentMission();
        }

        private void UpdateAirspaceChopperHunt()
        {
            int downed = 0;
            for (int i = 0; i < missionTargetVehicles.Count; i++)
            {
                Vehicle h = missionTargetVehicles[i];
                Ped pilot = i < missionHostiles.Count ? missionHostiles[i] : null;
                bool down = h == null || !h.Exists() || h.IsDead || h.EngineHealth <= 0f || h.BodyHealth < 150f ||
                            (pilot != null && (!pilot.Exists() || pilot.IsDead));
                if (down) downed++;
            }
            mission.TargetsDone = downed;
            mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
            mission.StepProgress = (float)downed / mission.TargetsTotal;
            mission.ObjectiveText = "AIRSPACE INTERCEPT: CHOPPERS (" + downed + "/" + mission.TargetsTotal + ")";
            mission.SubHint = "Boost up with LT Overdrive & slam FPV Impact Warheads into all 3 choppers!";
            if (downed >= missionTargetVehicles.Count)
                CompleteCurrentMission();
        }

        private void UpdateBlackoutAirfieldBlitz()
        {
            int vehDone = 0;
            for (int i = 0; i < missionTargetVehicles.Count; i++)
            {
                Vehicle v = missionTargetVehicles[i];
                if (v == null || !v.Exists() || v.IsDead || v.EngineHealth <= 0f)
                    vehDone++;
            }
            int guardsDone = 0;
            for (int i = 0; i < missionHostiles.Count; i++)
            {
                Ped g = missionHostiles[i];
                if (g == null || !g.Exists() || g.IsDead) guardsDone++;
            }

            if (mission.StepIndex == 0 && vehDone >= missionTargetVehicles.Count)
            {
                mission.StepIndex = 1;
                // Auto-swap to FPV Tracer Cannon for Stage 2 infantry sweep (unless user already swapped)
                if (settings.Payload == DronePayloadMode.BombDrop)
                {
                    settings.Payload = DronePayloadMode.TracerCannon;
                    droneSim.SyncLiveSettings(settings);
                }
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CHECKPOINT_PERFECT", "HUD_MINI_GAME_SOUNDSET", true);
            }

            if (mission.StepIndex == 0)
            {
                mission.TargetsDone = vehDone;
                mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
                mission.StepProgress = 0.5f * ((float)vehDone / mission.TargetsTotal);
                mission.ObjectiveText = "STAGE 1/2: DESTROY PLANES & ARMOR (" + vehDone + "/" + mission.TargetsTotal + ")";
                mission.SubHint = "Night FLIR: Drop C4 (RT) on both planes & armored trucks before takeoff!";
            }
            else
            {
                mission.TargetsDone = guardsDone;
                mission.TargetsTotal = Math.Max(1, missionHostiles.Count);
                mission.StepProgress = 0.5f + 0.5f * ((float)guardsDone / mission.TargetsTotal);
                mission.ObjectiveText = "STAGE 2/2: CLEAR RUNWAY GUARDS (" + guardsDone + "/" + mission.TargetsTotal + ")";
                mission.SubHint = "Tracer Cannon auto-equipped — eliminate all remaining guards on the tarmac!";
                if (guardsDone >= missionHostiles.Count)
                    CompleteCurrentMission();
            }
        }

        private void DrawMissionTargetMarkers()
        {
            if (mission.Spec == null) return;
            if (mission.Spec.Id == TacticalMissionId.ThermalSar)
            {
                if (missionSarVictim != null && missionSarVictim.Exists() && !missionSarVictim.IsDead)
                {
                    Vector3 dPos = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);
                    if (dPos.DistanceTo(missionSarVictim.Position) < 30f)
                    {
                        World.DrawMarker(MarkerType.ChevronUpx1, missionSarVictim.Position + new Vector3(0f, 0f, 2.2f),
                            Vector3.Zero, Vector3.Zero, new Vector3(0.9f, 0.9f, 0.9f), Color.FromArgb(200, 0, 225, 255));
                    }
                    else
                    {
                        World.DrawMarker(MarkerType.HorizontalCircleSkinny, missionSearchCenter,
                            Vector3.Zero, Vector3.Zero, new Vector3(45f, 45f, 1.5f), Color.FromArgb(70, 0, 225, 255));
                    }
                }
                return;
            }

            for (int i = 0; i < missionTargetVehicles.Count; i++)
            {
                Vehicle v = missionTargetVehicles[i];
                if (v == null || !v.Exists() || v.IsDead || v.EngineHealth <= 0f) continue;
                Color c = mission.Spec.Id == TacticalMissionId.CovertPerch ? Color.FromArgb(215, 255, 200, 0) : Color.FromArgb(215, 255, 70, 60);
                World.DrawMarker(MarkerType.ChevronUpx1, v.Position + new Vector3(0f, 0f, 3.2f),
                    Vector3.Zero, Vector3.Zero, new Vector3(1.2f, 1.2f, 1.2f), c);
            }

            bool showHostileMarkers =
                mission.Spec.Id == TacticalMissionId.SwatBarricade ||
                mission.Spec.Id == TacticalMissionId.RooftopSuppression ||
                mission.Spec.Id == TacticalMissionId.MileHighTowerSiege ||
                (mission.Spec.Id == TacticalMissionId.BlackoutAirfieldBlitz && mission.StepIndex >= 1);

            if (showHostileMarkers)
            {
                for (int i = 0; i < missionHostiles.Count; i++)
                {
                    Ped h = missionHostiles[i];
                    if (h == null || !h.Exists() || h.IsDead) continue;
                    World.DrawMarker(MarkerType.ChevronUpx1, h.Position + new Vector3(0f, 0f, 2.2f),
                        Vector3.Zero, Vector3.Zero, new Vector3(0.75f, 0.75f, 0.75f), Color.FromArgb(215, 255, 70, 60));
                }
            }
        }

        private bool TryGetMissionNavTarget(out Vec3 targetPos, out string tag)
        {
            targetPos = Vec3.Zero;
            tag = "OBJ";
            if (!IsTacticalOpsActive || !mission.IsActive || mission.Spec == null) return false;

            Vector3 dPos = new Vector3(droneSim.Position.X, droneSim.Position.Y, droneSim.Position.Z);

            if (mission.Spec.Id == TacticalMissionId.ThermalSar)
            {
                if (missionSarVictim != null && missionSarVictim.Exists() && !missionSarVictim.IsDead)
                {
                    Vector3 pt = dPos.DistanceTo(missionSarVictim.Position) < 35f ? missionSarVictim.Position : missionSearchCenter;
                    targetPos = new Vec3(pt.X, pt.Y, pt.Z + 1.5f);
                    tag = dPos.DistanceTo(missionSarVictim.Position) < 35f ? "SAR" : "ZONE";
                    return true;
                }
                return false;
            }

            float bestDist = float.MaxValue;
            Vector3 bestPt = Vector3.Zero;
            bool found = false;

            for (int i = 0; i < missionTargetVehicles.Count; i++)
            {
                Vehicle v = missionTargetVehicles[i];
                if (v == null || !v.Exists() || v.IsDead || v.EngineHealth <= 0f) continue;
                if (mission.Spec.Id == TacticalMissionId.HighwayInterceptor && v.EngineHealth < 350f) continue;
                if (mission.Spec.Id == TacticalMissionId.AirspaceChopperHunt && v.BodyHealth < 150f) continue;
                float d = dPos.DistanceTo(v.Position);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestPt = v.Position + new Vector3(0f, 0f, mission.Spec.Id == TacticalMissionId.AirspaceChopperHunt ? 0.5f : 1.8f);
                    found = true;
                    tag = mission.Spec.Id == TacticalMissionId.AirspaceChopperHunt ? "HELI"
                        : mission.Spec.Id == TacticalMissionId.SmugglerBoatRaid ? "BOAT" : "TGT";
                }
            }

            bool prioritizeHostiles =
                !found ||
                mission.Spec.Id == TacticalMissionId.SwatBarricade ||
                mission.Spec.Id == TacticalMissionId.RooftopSuppression ||
                mission.Spec.Id == TacticalMissionId.MileHighTowerSiege ||
                (mission.Spec.Id == TacticalMissionId.BlackoutAirfieldBlitz && mission.StepIndex >= 1);

            if (prioritizeHostiles)
            {
                for (int i = 0; i < missionHostiles.Count; i++)
                {
                    Ped h = missionHostiles[i];
                    if (h == null || !h.Exists() || h.IsDead) continue;
                    float d = dPos.DistanceTo(h.Position);
                    if (d < bestDist) { bestDist = d; bestPt = h.Position + new Vector3(0f, 0f, 1.4f); found = true; tag = "HOSTILE"; }
                }
            }

            if (found)
            {
                targetPos = new Vec3(bestPt.X, bestPt.Y, bestPt.Z);
                return true;
            }
            return false;
        }
    }
}
