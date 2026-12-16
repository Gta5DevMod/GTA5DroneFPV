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
                case TacticalMissionId.BlackoutAirfieldBlitz:
                    SpawnBlackoutAirfieldBlitz(padPos, fwd, right, headingDeg);
                    break;
                case TacticalMissionId.MazeBankSkylineSiege:
                    SpawnMazeBankSkylineSiege(padPos, fwd, right, headingDeg);
                    break;
                case TacticalMissionId.FreewaySupercarPack:
                    SpawnFreewaySupercarPack(padPos, fwd, right, headingDeg);
                    break;
                case TacticalMissionId.CartelBossConvoy:
                    SpawnCartelBossConvoy(padPos, fwd, right, headingDeg);
                    break;
                default:
                    SpawnIndustrialRefinerySiege(padPos, fwd, right, headingDeg);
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

        /// <summary>
        /// Guarantees any ground ped/hiker/hostage/hostile spawns on verified DRY open-sky land (NEVER in a river, harbor, or canal!).
        /// If the candidate coordinate has water over the ground, pulls inward toward fallbackPad until dry.
        /// </summary>
        private Vector3 ResolveDryLandPedSpot(Vector3 candidate, Vector3 fallbackPad)
        {
            Vector3 cur = candidate;
            for (int step = 0; step < 6; step++)
            {
                float skyZ;
                if (TryProbeHighestSurface(cur.X, cur.Y, Math.Max(cur.Z + 120f, 320f), out skyZ))
                    cur.Z = skyZ;
                OutputArgument wz = new OutputArgument();
                bool hasWater = Function.Call<bool>((Hash)HashTestWaterProbe, cur.X, cur.Y, cur.Z + 4.0f, 0, wz);
                bool wet = hasWater && wz.GetResult<float>() >= cur.Z - 0.35f;
                if (!wet)
                    return new Vector3(cur.X, cur.Y, cur.Z + 0.28f);

                // Pull 24% closer to the dry launch pad and nudge laterally to clear riverbeds/docks
                cur = new Vector3(
                    cur.X + (fallbackPad.X - cur.X) * 0.24f,
                    cur.Y + (fallbackPad.Y - cur.Y) * 0.24f,
                    fallbackPad.Z);
            }
            float fbZ;
            if (TryProbeHighestSurface(fallbackPad.X, fallbackPad.Y, fallbackPad.Z + 80f, out fbZ))
                return new Vector3(fallbackPad.X, fallbackPad.Y, fbZ + 0.28f);
            return fallbackPad + new Vector3(0f, 0f, 0.28f);
        }

        private void SpawnThermalSar(Vector3 pad, Vector3 fwd, Vector3 right)
        {
            mission.Begin(TacticalMissionId.ThermalSar, 1);
            Vector3 guess = ResolveDryLandPedSpot(pad + fwd * 95f + right * 28f, pad);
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
            mission.Begin(TacticalMissionId.SwatBarricade, 8);

            // Friendly SWAT containment line ahead of the pilot so hostiles stay occupied downrange
            Vector3 swatVanPos = ResolveDryLandPedSpot(pad + fwd * 22f + right * 5f, pad);
            Vehicle riot = SpawnMissionVehicle("riot", swatVanPos + new Vector3(0f, 0f, 0.3f), hdg + 25f, false);
            if (riot != null) missionSupportVehicles.Add(riot);
            for (int s = 0; s < 2; s++)
            {
                Vector3 sp = ResolveDryLandPedSpot(swatVanPos + right * (s == 0 ? -3.5f : 3.5f) - fwd * 1.5f, pad);
                Ped swat = SpawnMissionPed("s_m_y_swat_01", sp, hdg, WeaponHash.CarbineRifle, false);
                if (swat != null)
                {
                    swat.IsPositionFrozen = true;
                    missionFriendlies.Add(swat);
                }
            }

            string[] badModels =
            {
                "g_m_m_cartelgoons_01", "g_m_m_goons_01", "a_m_y_mexthug_01", "g_m_y_armgoon_02",
                "g_m_m_chicold_01", "g_m_m_cartelgoons_01", "g_m_y_armgoon_02", "g_m_m_mexboss_02"
            };
            float[,] badOffsets =
            {
                { -16f, 52f }, { 14f, 58f }, { -4f, 68f }, { 20f, 74f },
                { -20f, 80f }, { 8f, 86f }, { -12f, 94f }, { 16f, 98f }
            };
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = ResolveDryLandPedSpot(pad + right * badOffsets[i, 0] + fwd * badOffsets[i, 1], pad);
                Ped g = SpawnMissionPed(badModels[i], p, hdg + 180f, i % 2 == 0 ? WeaponHash.CarbineRifle : WeaponHash.SMG, true);
                if (g != null)
                {
                    g.IsPositionFrozen = true;
                    missionHostiles.Add(g);
                    missionHostileScanned.Add(false);
                    AddMissionBlip(g, BlipColor.Red);
                }
            }
            // Spawn 4 unarmed civilians nearby on verified dry ground so pilot must discriminate RED vs GREEN!
            float[,] civOffsets = { { -8f, 62f }, { 14f, 68f }, { -18f, 74f }, { 4f, 80f } };
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = ResolveDryLandPedSpot(pad + right * civOffsets[i, 0] + fwd * civOffsets[i, 1], pad);
                Ped civ = SpawnMissionPed("a_m_y_hipster_01", c, hdg, WeaponHash.Unarmed, false);
                if (civ != null)
                {
                    civ.IsPositionFrozen = true;
                    missionCivilians.Add(civ);
                }
            }
            mission.TargetsTotal = Math.Max(1, missionHostiles.Count);
            mission.ObjectiveText = "STEP 1/2: SCAN ARMED HOSTILES (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Fly within 55m in AI Cam to tag all 8 RED gunmen — protect GREEN civilians!";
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
                    // Calm cruising speed (~11 m/s = 25 MPH) so pure-physics non-snapping roof landings feel great!
                    Function.Call((Hash)HashTaskVehicleDriveWander, boss.Handle, suv.Handle, 11f, 786603);
                    missionHostiles.Add(boss);
                    missionHostileScanned.Add(false);
                }
            }
            mission.ObjectiveText = "STEP 1/3: LAND ON CARTEL SUV ROOF";
            mission.SubHint = "Match the SUV's speed and land cleanly on its roof (no magnetic snap!), then Hold LB to kill motors.";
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
            mission.Begin(TacticalMissionId.RooftopSuppression, 8);
            // Friendly SWAT officers taking cover near start pad
            Vehicle swatCar = SpawnMissionVehicle("police3", ResolveDryLandPedSpot(pad + right * -8f + fwd * 8f, pad) + new Vector3(0f, 0f, 0.3f), hdg, false);
            if (swatCar != null) { swatCar.IsSirenActive = true; missionSupportVehicles.Add(swatCar); }
            for (int f = 0; f < 3; f++)
            {
                Vector3 fp = ResolveDryLandPedSpot(pad + right * (-6f + f * 3f) + fwd * 10f, pad);
                Ped officer = SpawnMissionPed("s_m_y_swat_01", fp, hdg, WeaponHash.CarbineRifle, false);
                if (officer != null) { officer.IsPositionFrozen = true; missionFriendlies.Add(officer); }
            }

            // 8 Armed enemy gunmen along elevated dry banks / roofs ahead (never in the wet canal bed!)
            float[,] spots =
            {
                { -30f, 48f }, { 30f, 54f }, { -34f, 78f }, { 34f, 84f },
                { -28f, 108f }, { 28f, 114f }, { -32f, 138f }, { 32f, 144f }
            };
            string[] models =
            {
                "g_m_m_cartelgoons_01", "g_m_y_armgoon_02", "g_m_m_goons_01", "g_m_y_armgoon_02",
                "g_m_m_cartelgoons_01", "g_m_m_chicold_01", "g_m_y_armgoon_02", "g_m_m_mexboss_02"
            };
            for (int i = 0; i < 8; i++)
            {
                Vector3 ep = ResolveDryLandPedSpot(pad + right * spots[i, 0] + fwd * spots[i, 1], pad);
                Ped sniper = SpawnMissionPed(models[i], ep, hdg + 180f, i >= 6 ? WeaponHash.SniperRifle : WeaponHash.CarbineRifle, true);
                if (sniper != null)
                {
                    sniper.IsPositionFrozen = true;
                    missionHostiles.Add(sniper);
                    missionHostileScanned.Add(false);
                    AddMissionBlip(sniper, BlipColor.Red);
                }
            }
            mission.TargetsTotal = Math.Max(1, missionHostiles.Count);
            mission.ObjectiveText = "ROOFTOP SUPPRESSION: ELIMINATE GUNMEN (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Spot 8 RED threats in AI Cam and neutralize all elevated gunmen with your Tracer Cannon (RT).";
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
            mission.Begin(TacticalMissionId.MileHighTowerSiege, 12);

            // Friendly SWAT staging van near launch pad at street level
            Vector3 vanPos = ResolveDryLandPedSpot(pad + right * 7f + fwd * 14f, pad);
            Vehicle riot = SpawnMissionVehicle("riot", vanPos + new Vector3(0f, 0f, 0.3f), hdg + 20f, false);
            if (riot != null) missionSupportVehicles.Add(riot);
            for (int s = 0; s < 3; s++)
            {
                Vector3 sp = ResolveDryLandPedSpot(vanPos + right * ((s - 1) * 3f), pad);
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
                "g_m_y_armgoon_02", "g_m_m_cartelgoons_01", "g_m_m_mexboss_02", "g_m_y_armgoon_02",
                "g_m_m_chicold_01", "g_m_m_cartelgoons_01", "g_m_y_armgoon_02", "g_m_m_mexboss_02"
            };

            if (!settings.MissionSpawnNearby)
            {
                // 12 open-sky multi-elevation targets across Downtown Mile High Club construction site -> Top Crane (304m)!
                Vector3[] towerSpots =
                {
                    new Vector3(-134.0f, -1016.0f, 29.0f),   // South yard east
                    new Vector3(-156.0f, -1018.0f, 29.0f),   // South yard center
                    new Vector3(-176.0f, -1012.0f, 29.0f),   // Southwest yard
                    new Vector3(-186.0f, -982.0f,  45.0f),   // West construction terrace
                    new Vector3(-182.0f, -956.0f,  45.0f),   // Northwest construction terrace
                    new Vector3(-136.0f, -948.0f,  45.0f),   // North deck
                    new Vector3(-150.0f, -968.0f, 150.0f),   // High open roof NE
                    new Vector3(-168.0f, -974.0f, 150.0f),   // High open roof NW
                    new Vector3(-152.0f, -994.0f, 150.0f),   // High open roof SE
                    new Vector3(-170.0f, -994.0f, 150.0f),   // High open roof SW
                    new Vector3(-144.27f, -946.81f, 269.14f),// Verified open crane deck (269m)
                    new Vector3(-119.70f, -977.41f, 304.25f) // Verified open top crane catwalk sniper boss (304m)!
                };
                for (int i = 0; i < towerSpots.Length; i++)
                {
                    Vector3 pt = towerSpots[i];
                    if (i < 10)
                        pt.Z = ProbeOpenSkySurface(pt.X, pt.Y, pt.Z);
                    WeaponHash w = i >= 9 ? WeaponHash.SniperRifle : (i % 2 == 0 ? WeaponHash.CarbineRifle : WeaponHash.SMG);
                    Ped merc = SpawnMissionPed(mercModels[i], pt, hdg + 180f, w, true);
                    if (merc != null)
                    {
                        merc.IsPositionFrozen = true;
                        missionHostiles.Add(merc);
                        missionHostileScanned.Add(false);
                        AddMissionBlip(merc, BlipColor.Red);
                    }
                }
                // 4 unarmed construction worker hostages on open-sky yard & roof decks (spare them for S-Rank!)
                Vector3[] hostageSpots =
                {
                    new Vector3(-145.0f, -1020.0f, 29.0f),
                    new Vector3(-184.0f, -996.0f,  45.0f),
                    new Vector3(-160.0f, -982.0f, 150.0f),
                    new Vector3(-142.0f, -960.0f,  45.0f)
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
                float[,] nearbyOff =
                {
                    { -24f, 44f }, { 22f, 48f }, { -30f, 64f }, { 28f, 68f },
                    { -14f, 80f }, { 18f, 86f }, { -26f, 98f }, { 24f, 102f },
                    { 0f, 112f }, { -18f, 120f }, { 16f, 124f }, { 0f, 134f }
                };
                for (int i = 0; i < 12; i++)
                {
                    Vector3 pt = ResolveDryLandPedSpot(pad + right * nearbyOff[i, 0] + fwd * nearbyOff[i, 1], pad);
                    Ped merc = SpawnMissionPed(mercModels[i], pt, hdg + 180f, WeaponHash.CarbineRifle, true);
                    if (merc != null)
                    {
                        merc.IsPositionFrozen = true;
                        missionHostiles.Add(merc);
                        missionHostileScanned.Add(false);
                        AddMissionBlip(merc, BlipColor.Red);
                    }
                }
                for (int i = 0; i < 4; i++)
                {
                    Vector3 hp = ResolveDryLandPedSpot(pad + right * ((i - 1.5f) * 14f) + fwd * (60f + i * 12f), pad);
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
            float[,] guardOff =
            {
                { -18f, 72f }, { 18f, 80f }, { -28f, 98f }, { 28f, 106f }, { -12f, 124f },
                { 16f, 130f }, { -24f, 144f }, { 24f, 150f }, { -6f, 162f }, { 12f, 168f }
            };
            for (int i = 0; i < 10; i++)
            {
                Vector3 gp = ResolveDryLandPedSpot(pad + right * guardOff[i, 0] + fwd * guardOff[i, 1], pad);
                Ped g = SpawnMissionPed(i % 2 == 0 ? "g_m_y_armgoon_02" : "g_m_m_cartelgoons_01", gp, hdg + 180f, WeaponHash.CarbineRifle, true);
                if (g != null)
                {
                    g.IsPositionFrozen = true;
                    missionHostiles.Add(g);
                    missionHostileScanned.Add(false);
                    AddMissionBlip(g, BlipColor.Red);
                }
            }
            mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
            mission.ObjectiveText = "STAGE 1/2: DESTROY AIRCRAFT & ARMOR (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Night FLIR Raid: Bomb both planes & 2 armored trucks with C4 (RT) before takeoff!";
        }

        private void SpawnMazeBankSkylineSiege(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.MazeBankSkylineSiege, 12);
            Vehicle riot = SpawnMissionVehicle("riot", ResolveDryLandPedSpot(pad + right * 8f + fwd * 10f, pad) + new Vector3(0f, 0f, 0.3f), hdg, false);
            if (riot != null) missionSupportVehicles.Add(riot);
            for (int s = 0; s < 2; s++)
            {
                Ped swat = SpawnMissionPed("s_m_y_swat_01", ResolveDryLandPedSpot(pad + right * (5f + s * 4f) + fwd * 8f, pad), hdg, WeaponHash.CarbineRifle, false);
                if (swat != null) { swat.IsPositionFrozen = true; missionFriendlies.Add(swat); }
            }

            string[] mercModels =
            {
                "g_m_y_armgoon_02", "g_m_m_cartelgoons_01", "g_m_m_chicold_01", "g_m_m_goons_01",
                "g_m_y_armgoon_02", "g_m_m_cartelgoons_01", "g_m_m_mexboss_02", "g_m_y_armgoon_02",
                "g_m_m_chicold_01", "g_m_m_cartelgoons_01", "g_m_y_armgoon_02", "g_m_m_mexboss_02"
            };
            if (!settings.MissionSpawnNearby)
            {
                // Multi-rooftop Downtown Pillbox -> Maze Bank Tower Helipad (326m+) open-sky siege!
                Vector3[] spots =
                {
                    new Vector3(-150.0f, -765.0f, 34.0f),  // Plaza terrace
                    new Vector3(-135.0f, -792.0f, 45.0f),  // Mid plaza balcony
                    new Vector3(-112.0f, -768.0f, 45.0f),  // East courtyard roof
                    new Vector3(-148.0f, -826.0f, 45.0f),  // South atrium roof
                    new Vector3(-92.0f,  -812.0f, 95.0f),  // Lower tower ledge
                    new Vector3(-62.0f,  -802.0f, 95.0f),  // East skyscraper terrace
                    new Vector3(-78.0f,  -840.0f, 95.0f),  // South skyscraper ledge
                    new Vector3(-54.0f,  -824.0f, 150.0f), // Upper tower deck
                    new Vector3(-86.0f,  -818.0f, 326.0f), // Maze Bank helipad west
                    new Vector3(-66.0f,  -818.0f, 326.0f), // Maze Bank helipad east
                    new Vector3(-75.0f,  -808.0f, 326.0f), // Maze Bank helipad north
                    new Vector3(-75.0f,  -828.0f, 326.0f)  // Maze Bank helipad south boss!
                };
                for (int i = 0; i < spots.Length; i++)
                {
                    Vector3 pt = spots[i];
                    pt.Z = ProbeOpenSkySurface(pt.X, pt.Y, pt.Z);
                    WeaponHash w = i >= 8 ? WeaponHash.SniperRifle : (i % 2 == 0 ? WeaponHash.CarbineRifle : WeaponHash.SMG);
                    Ped m = SpawnMissionPed(mercModels[i], pt, hdg + 180f, w, true);
                    if (m != null) { m.IsPositionFrozen = true; missionHostiles.Add(m); missionHostileScanned.Add(false); AddMissionBlip(m, BlipColor.Red); }
                }
                Vector3[] hostages =
                {
                    new Vector3(-142.0f, -780.0f, 34.0f),
                    new Vector3(-124.0f, -812.0f, 45.0f),
                    new Vector3(-75.0f,  -818.0f, 326.0f),
                    new Vector3(-98.0f,  -792.0f, 45.0f)
                };
                for (int i = 0; i < hostages.Length; i++)
                {
                    Vector3 hp = hostages[i];
                    hp.Z = ProbeOpenSkySurface(hp.X, hp.Y, hp.Z);
                    Ped civ = SpawnMissionPed("a_m_y_business_01", hp, hdg, WeaponHash.Unarmed, false);
                    if (civ != null) { civ.IsPositionFrozen = true; missionCivilians.Add(civ); }
                }
            }
            else
            {
                for (int i = 0; i < 12; i++)
                {
                    float rx = ((i % 4) - 1.5f) * 22f;
                    float fy = 50f + (i / 4) * 28f;
                    Vector3 pt = ResolveDryLandPedSpot(pad + right * rx + fwd * fy, pad);
                    Ped m = SpawnMissionPed(mercModels[i], pt, hdg + 180f, WeaponHash.CarbineRifle, true);
                    if (m != null) { m.IsPositionFrozen = true; missionHostiles.Add(m); missionHostileScanned.Add(false); AddMissionBlip(m, BlipColor.Red); }
                }
                for (int i = 0; i < 4; i++)
                {
                    Vector3 hp = ResolveDryLandPedSpot(pad + right * ((i - 1.5f) * 16f) + fwd * (64f + i * 10f), pad);
                    Ped civ = SpawnMissionPed("a_m_y_business_01", hp, hdg, WeaponHash.Unarmed, false);
                    if (civ != null) { civ.IsPositionFrozen = true; missionCivilians.Add(civ); }
                }
            }
            mission.TargetsTotal = Math.Max(1, missionHostiles.Count);
            mission.ObjectiveText = "MAZE BANK SIEGE: MERCS CLEARED (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Clear all 12 mercs from Pillbox rooftops up to the 326m Maze Bank helipad! Spare GREEN civilians!";
        }

        private void SpawnFreewaySupercarPack(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.FreewaySupercarPack, 4);
            string[] superCars = { "zentorno", "t20", "osiris", "entityxf" };
            string[] fallbackCars = { "adder", "cheetah", "turismor", "infernus" };
            for (int i = 0; i < 4; i++)
            {
                float roadHdg;
                Vector3 cPos = FindMissionRoadOrGround(pad + fwd * (54f + i * 28f) + right * ((i % 2 == 0 ? -4.5f : 4.5f)), hdg, out roadHdg);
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
                        Function.Call((Hash)HashTaskVehicleDriveWander, drv.Handle, car.Handle, 52f, 786468);
                        missionHostiles.Add(drv);
                        missionHostileScanned.Add(false);
                    }
                }
            }
            mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
            mission.ObjectiveText = "SUPERCAR PACK: DISABLE ALL 4 (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Full-throttle LT Overdrive Boost + LB AI Lock — disable all 4 fleeing supercars with RT Cannon!";
        }

        private void SpawnCartelBossConvoy(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.CartelBossConvoy, 3);
            string[] vehs = { "zentorno", "insurgent2", "t20" };
            string[] fallbacks = { "adder", "baller", "entityxf" };
            for (int i = 0; i < 3; i++)
            {
                float roadHdg;
                Vector3 vPos = FindMissionRoadOrGround(pad + fwd * (56f + i * 26f), hdg, out roadHdg);
                Vehicle v = SpawnMissionVehicle(vehs[i], vPos, roadHdg, true)
                    ?? SpawnMissionVehicle(fallbacks[i], vPos, roadHdg, true);
                if (v != null)
                {
                    missionTargetVehicles.Add(v);
                    AddMissionBlip(v, i == 1 ? BlipColor.Yellow : BlipColor.Red);
                    Ped drv = SpawnMissionPed(i == 1 ? "g_m_m_mexboss_02" : "g_m_y_armgoon_02", vPos + new Vector3(0f, 0f, 1f), roadHdg, WeaponHash.CarbineRifle, false);
                    if (drv != null)
                    {
                        drv.SetIntoVehicle(v, VehicleSeat.Driver);
                        Function.Call((Hash)HashTaskVehicleDriveWander, drv.Handle, v.Handle, 40f, 786468);
                        missionHostiles.Add(drv);
                        missionHostileScanned.Add(false);
                    }
                }
            }
            mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
            mission.ObjectiveText = "BOSS CONVOY: NEUTRALIZE TARGETS (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Chase down the armored Boss SUV & both supercar escorts with LT Boost + RT Cannon (or swap to C4)!";
        }

        private void SpawnIndustrialRefinerySiege(Vector3 pad, Vector3 fwd, Vector3 right, float hdg)
        {
            mission.Begin(TacticalMissionId.IndustrialRefinerySiege, 12);
            // 3 high-value fuel tankers parked in the oilfield yard
            float[,] tankOff = { { -22f, 74f }, { 24f, 92f }, { -6f, 122f } };
            for (int i = 0; i < 3; i++)
            {
                Vector3 tp = ResolveDryLandPedSpot(pad + right * tankOff[i, 0] + fwd * tankOff[i, 1], pad) + new Vector3(0f, 0f, 0.4f);
                Vehicle t = SpawnMissionVehicle("phantom", tp, hdg + i * 30f, false)
                    ?? SpawnMissionVehicle("barracks", tp, hdg, false);
                if (t != null)
                {
                    missionTargetVehicles.Add(t);
                    AddMissionBlip(t, BlipColor.Yellow);
                }
            }
            // 12 heavily armed mercs across open derricks, catwalks & refinery decks
            string[] mercModels =
            {
                "g_m_y_armgoon_02", "g_m_m_cartelgoons_01", "g_m_m_chicold_01", "g_m_m_goons_01",
                "g_m_y_armgoon_02", "g_m_m_cartelgoons_01", "g_m_m_mexboss_02", "g_m_y_armgoon_02",
                "g_m_m_chicold_01", "g_m_m_cartelgoons_01", "g_m_y_armgoon_02", "g_m_m_mexboss_02"
            };
            float[,] spots =
            {
                { -30f, 56f }, { 28f, 60f }, { -14f, 70f }, { 16f, 76f },
                { -36f, 88f }, { 34f, 94f }, { -8f, 102f }, { 20f, 108f },
                { -28f, 118f }, { 26f, 124f }, { -12f, 134f }, { 14f, 140f }
            };
            for (int i = 0; i < 12; i++)
            {
                Vector3 pt = ResolveDryLandPedSpot(pad + right * spots[i, 0] + fwd * spots[i, 1], pad);
                Ped m = SpawnMissionPed(mercModels[i], pt, hdg + 180f, i >= 8 ? WeaponHash.SniperRifle : WeaponHash.CarbineRifle, true);
                if (m != null)
                {
                    m.IsPositionFrozen = true;
                    missionHostiles.Add(m);
                    missionHostileScanned.Add(false);
                    AddMissionBlip(m, BlipColor.Red);
                }
            }
            mission.TargetsTotal = Math.Max(1, missionHostiles.Count);
            mission.ObjectiveText = "STAGE 1/2: CLEAR REFINERY MERCS (0/" + mission.TargetsTotal + ")";
            mission.SubHint = "Neutralize all 12 mercs across the refinery towers, then destroy all 3 fuel trucks!";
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
                case TacticalMissionId.MazeBankSkylineSiege:
                    UpdateMazeBankSkylineSiege();
                    break;
                case TacticalMissionId.FreewaySupercarPack:
                case TacticalMissionId.CartelBossConvoy:
                    UpdateHighwayInterceptor();
                    break;
                case TacticalMissionId.IndustrialRefinerySiege:
                    UpdateIndustrialRefinerySiege();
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

            // Pure-physics roof contact check (zero magnetic snap required!): resting on or closely touching the SUV roof!
            Vector3 roofRef = suv.Position + new Vector3(0f, 0f, 1.15f);
            float roofDist = dPos.DistanceTo(roofRef);
            bool onTargetRoof = roofDist <= 3.2f && dPos.Z >= suv.Position.Z + 0.45f;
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
                    mission.ObjectiveText = "ON ROOF! HOLD LB TO KILL MOTORS";
                    mission.SubHint = "Hold LB (0.5s) or LS Down+Left to cut motors silently on the roof!";
                }
                else
                {
                    float dist = dPos.DistanceTo(suv.Position);
                    mission.StepProgress = DroneMath.Clamp(0.20f * (1f - dist / 100f), 0f, 0.20f);
                    mission.ObjectiveText = "STEP 1/3: LAND ON CARTEL SUV ROOF";
                    mission.SubHint = "Match the SUV's speed and land gently on its roof (pure physics, no snap!), then Hold LB.";
                }
            }
            else if (mission.StepIndex == 1)
            {
                if (onTargetRoof && !droneSim.Armed)
                {
                    mission.HoldAccumSec += dt;
                    mission.StepProgress = 0.25f + 0.55f * DroneMath.Clamp(mission.HoldAccumSec / 6.0f, 0f, 1f);
                    mission.ObjectiveText = "STEP 2/3: UPLOADING GPS TRACKER (" + ((int)(DroneMath.Clamp(mission.HoldAccumSec / 6.0f, 0f, 1f) * 100f)) + "%)";
                    mission.SubHint = "Stay silent with motors off on the SUV roof...";
                    if (mission.HoldAccumSec >= 6.0f)
                    {
                        mission.StepIndex = 2;
                        Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CHECKPOINT_PERFECT", "HUD_MINI_GAME_SOUNDSET", true);
                    }
                }
                else
                {
                    mission.ObjectiveText = "RETURN TO ROOF & KILL MOTORS (HOLD LB)";
                    mission.SubHint = "Upload paused (" + mission.HoldAccumSec.ToString("0.0", CultureInfo.InvariantCulture) + "/6.0s). Land on roof & cut motors to resume.";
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

        private void UpdateMazeBankSkylineSiege()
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
            mission.ObjectiveText = "MAZE BANK SIEGE: MERCS CLEARED (" + dead + "/" + mission.TargetsTotal + ")";
            mission.SubHint = mission.CiviliansHarmed > 0
                ? ("WARNING: " + mission.CiviliansHarmed + " civilian harmed! Watch your fire!")
                : "Clear all 12 mercs up to the 326m Maze Bank helipad — spare GREEN civilians!";
            if (dead >= missionHostiles.Count)
                CompleteCurrentMission();
        }

        private void UpdateIndustrialRefinerySiege()
        {
            int dead = 0;
            for (int i = 0; i < missionHostiles.Count; i++)
            {
                Ped h = missionHostiles[i];
                if (h == null || !h.Exists() || h.IsDead) dead++;
            }
            int tankersDone = 0;
            for (int i = 0; i < missionTargetVehicles.Count; i++)
            {
                Vehicle v = missionTargetVehicles[i];
                if (v == null || !v.Exists() || v.IsDead || v.EngineHealth <= 0f) tankersDone++;
            }

            if (mission.StepIndex == 0 && dead >= missionHostiles.Count)
            {
                mission.StepIndex = 1;
                if (settings.Payload == DronePayloadMode.TracerCannon)
                {
                    settings.Payload = DronePayloadMode.BombDrop;
                    droneSim.SyncLiveSettings(settings);
                }
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CHECKPOINT_PERFECT", "HUD_MINI_GAME_SOUNDSET", true);
            }

            if (mission.StepIndex == 0)
            {
                mission.TargetsDone = dead;
                mission.TargetsTotal = Math.Max(1, missionHostiles.Count);
                mission.StepProgress = 0.55f * ((float)dead / mission.TargetsTotal);
                mission.ObjectiveText = "STAGE 1/2: CLEAR REFINERY MERCS (" + dead + "/" + mission.TargetsTotal + ")";
                mission.SubHint = "Clear all 12 armed mercs across the oilfield towers with RT Cannon!";
            }
            else
            {
                mission.TargetsDone = tankersDone;
                mission.TargetsTotal = Math.Max(1, missionTargetVehicles.Count);
                mission.StepProgress = 0.55f + 0.45f * ((float)tankersDone / mission.TargetsTotal);
                mission.ObjectiveText = "STAGE 2/2: DESTROY FUEL TANKERS (" + tankersDone + "/" + mission.TargetsTotal + ")";
                mission.SubHint = "C4 Bomb Drop + Nadir Radar auto-equipped — blow all 3 fuel tankers!";
                if (tankersDone >= missionTargetVehicles.Count)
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
                mission.Spec.Id == TacticalMissionId.MazeBankSkylineSiege ||
                (mission.Spec.Id == TacticalMissionId.IndustrialRefinerySiege && mission.StepIndex == 0) ||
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
                bool isPursuitVeh = mission.Spec.Id == TacticalMissionId.HighwayInterceptor ||
                                    mission.Spec.Id == TacticalMissionId.FreewaySupercarPack ||
                                    mission.Spec.Id == TacticalMissionId.CartelBossConvoy;
                if (isPursuitVeh && v.EngineHealth < 350f) continue;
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
                mission.Spec.Id == TacticalMissionId.MazeBankSkylineSiege ||
                (mission.Spec.Id == TacticalMissionId.IndustrialRefinerySiege && mission.StepIndex == 0) ||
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
