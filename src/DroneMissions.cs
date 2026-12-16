// GTA5DroneFPV - 7 Police / SWAT & Military Special Ops FPV Drone Missions (pure C# 5, no game types).
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Globalization;

namespace GTA5DroneFPV
{
    public enum TacticalMissionId
    {
        Code3Pursuit = 0,
        ThermalSar = 1,
        SwatBarricade = 2,
        CovertPerch = 3,
        ConvoyAmbush = 4,
        NightRadarStrike = 5,
        RooftopSuppression = 6,
        MileHighTowerSiege = 7,
        HighwayInterceptor = 8,
        SmugglerBoatRaid = 9,
        AirspaceChopperHunt = 10,
        BlackoutAirfieldBlitz = 11,
        MazeBankSkylineSiege = 12,
        FreewaySupercarPack = 13,
        CartelBossConvoy = 14,
        IndustrialRefinerySiege = 15
    }

    public enum DeliveryMissionId
    {
        DowntownSkyscraperExpress = 0,
        PortContainerTransfer = 1,
        ChiliadMedicalAirlift = 2,
        OffshoreYachtSupply = 3,
        CityMultiDropRush = 4,
        FreightTrainSnatch = 5,
        HighwayConvoyDrop = 6
    }

    public enum TacticalMissionPhase
    {
        Idle = 0,
        Active = 1,
        Complete = 2,
        Failed = 3
    }

    public sealed class TacticalMissionSpec
    {
        public TacticalMissionId Id;
        public string Branch;            // "LSPD / SWAT" or "MILITARY OPS"
        public string Title;
        public string Briefing;
        public DronePayloadMode RecommendedPayload;
        public DroneVisionMode RecommendedVision;
        public bool ForceNight;
        public bool AutoEnableAiCam;
        public Vec3 IconicPad;
        public float IconicHeadingDeg;
        public float SRankSeconds;
        public float ARankSeconds;
        public float TimeLimitSeconds;   // 0 = untimed; > 0 = countdown fails mission at 00:00

        public static readonly TacticalMissionId[] AllMissions =
        {
            TacticalMissionId.Code3Pursuit,
            TacticalMissionId.ThermalSar,
            TacticalMissionId.SwatBarricade,
            TacticalMissionId.CovertPerch,
            TacticalMissionId.MileHighTowerSiege,
            TacticalMissionId.HighwayInterceptor,
            TacticalMissionId.MazeBankSkylineSiege,
            TacticalMissionId.FreewaySupercarPack,
            TacticalMissionId.ConvoyAmbush,
            TacticalMissionId.NightRadarStrike,
            TacticalMissionId.RooftopSuppression,
            TacticalMissionId.SmugglerBoatRaid,
            TacticalMissionId.AirspaceChopperHunt,
            TacticalMissionId.BlackoutAirfieldBlitz,
            TacticalMissionId.CartelBossConvoy,
            TacticalMissionId.IndustrialRefinerySiege
        };

        public static readonly TacticalMissionId[] LspdMissions =
        {
            TacticalMissionId.Code3Pursuit,
            TacticalMissionId.ThermalSar,
            TacticalMissionId.SwatBarricade,
            TacticalMissionId.CovertPerch,
            TacticalMissionId.MileHighTowerSiege,
            TacticalMissionId.HighwayInterceptor,
            TacticalMissionId.MazeBankSkylineSiege,
            TacticalMissionId.FreewaySupercarPack
        };

        public static readonly TacticalMissionId[] MilitaryMissions =
        {
            TacticalMissionId.ConvoyAmbush,
            TacticalMissionId.NightRadarStrike,
            TacticalMissionId.RooftopSuppression,
            TacticalMissionId.SmugglerBoatRaid,
            TacticalMissionId.AirspaceChopperHunt,
            TacticalMissionId.BlackoutAirfieldBlitz,
            TacticalMissionId.CartelBossConvoy,
            TacticalMissionId.IndustrialRefinerySiege
        };

        public static TacticalMissionSpec For(TacticalMissionId id)
        {
            switch (id)
            {
                case TacticalMissionId.Code3Pursuit:
                    return new TacticalMissionSpec
                    {
                        Id = id,
                        Branch = "LSPD / SWAT",
                        Title = "1. Code 3 Pursuit Overwatch",
                        Briefing = "Track the fleeing suspect in AI Cam (LB lock / <55m) for 10s, then disable the getaway car.",
                        RecommendedPayload = DronePayloadMode.TracerCannon,
                        RecommendedVision = DroneVisionMode.Normal,
                        ForceNight = false,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(-1240.0f, -2960.0f, 14.0f),
                        IconicHeadingDeg = 330f,
                        SRankSeconds = 55f,
                        ARankSeconds = 95f
                    };
                case TacticalMissionId.ThermalSar:
                    return new TacticalMissionSpec
                    {
                        Id = id,
                        Branch = "LSPD / SWAT",
                        Title = "2. Nighttime Thermal SAR",
                        Briefing = "Use Thermal FLIR (D-pad Right) & Gimbal Belly Cam (Hold RB) to locate the lost hiker and hover 3s to lock rescue GPS.",
                        RecommendedPayload = DronePayloadMode.None,
                        RecommendedVision = DroneVisionMode.Thermal,
                        ForceNight = true,
                        AutoEnableAiCam = false,
                        IconicPad = new Vec3(-520.0f, 4420.0f, 89.0f),
                        IconicHeadingDeg = 280f,
                        SRankSeconds = 45f,
                        ARankSeconds = 85f
                    };
                case TacticalMissionId.SwatBarricade:
                    return new TacticalMissionSpec
                    {
                        Id = id,
                        Branch = "LSPD / SWAT",
                        Title = "3. SWAT Barricaded Suspects",
                        Briefing = "Scan 8 armed RED gunmen in AI Cam while sparing GREEN civilians, then neutralize all 8 armed threats.",
                        RecommendedPayload = DronePayloadMode.TracerCannon,
                        RecommendedVision = DroneVisionMode.Normal,
                        ForceNight = false,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(1120.4f, -2965.1f, 5.8f),
                        IconicHeadingDeg = 0f,
                        SRankSeconds = 75f,
                        ARankSeconds = 120f
                    };
                case TacticalMissionId.CovertPerch:
                    return new TacticalMissionSpec
                    {
                        Id = id,
                        Branch = "LSPD / SWAT",
                        Title = "4. Undercover Tracker Drop",
                        Briefing = "Catch the cartel SUV, set down cleanly on its roof (no magnetic snap — pure flying!), Hold LB to kill motors for 6s to plant the tracker, then peel away!",
                        RecommendedPayload = DronePayloadMode.None,
                        RecommendedVision = DroneVisionMode.Normal,
                        ForceNight = false,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(1690.0f, 3260.0f, 40.6f),
                        IconicHeadingDeg = 285f,
                        SRankSeconds = 60f,
                        ARankSeconds = 100f
                    };
                case TacticalMissionId.ConvoyAmbush:
                    return new TacticalMissionSpec
                    {
                        Id = id,
                        Branch = "MILITARY OPS",
                        Title = "5. Armored Convoy Ambush (C4)",
                        Briefing = "Intercept the hostile armored convoy across Grand Senora Desert using Gimbal Belly Cam (Hold RB) & C4 Drops (RT).",
                        RecommendedPayload = DronePayloadMode.BombDrop,
                        RecommendedVision = DroneVisionMode.Normal,
                        ForceNight = false,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(1682.2f, 3280.0f, 40.6f),
                        IconicHeadingDeg = 285f,
                        SRankSeconds = 70f,
                        ARankSeconds = 120f
                    };
                case TacticalMissionId.NightRadarStrike:
                    return new TacticalMissionSpec
                    {
                        Id = id,
                        Branch = "MILITARY OPS",
                        Title = "6. Night Radar Strike (Warhead)",
                        Briefing = "Fly low in NVG/Thermal and destroy all 3 mobile radar trucks using FPV Impact Warheads (fresh strike quad auto-launches!).",
                        RecommendedPayload = DronePayloadMode.ImpactWarhead,
                        RecommendedVision = DroneVisionMode.NightVision,
                        ForceNight = true,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(1088.0f, 2156.0f, 54.0f),
                        IconicHeadingDeg = 350f,
                        SRankSeconds = 80f,
                        ARankSeconds = 135f
                    };
                case TacticalMissionId.RooftopSuppression:
                    return new TacticalMissionSpec
                    {
                        Id = TacticalMissionId.RooftopSuppression,
                        Branch = "MILITARY OPS",
                        Title = "7. Rooftop Sniper Suppression",
                        Briefing = "Provide Close Air Support with AI Cam & Tracer Cannon: eliminate all 8 elevated gunmen pinning down friendly SWAT officers.",
                        RecommendedPayload = DronePayloadMode.TracerCannon,
                        RecommendedVision = DroneVisionMode.Normal,
                        ForceNight = false,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(709.3f, -1082.0f, 22.0f),
                        IconicHeadingDeg = 180f,
                        SRankSeconds = 75f,
                        ARankSeconds = 125f
                    };
                case TacticalMissionId.MileHighTowerSiege:
                    return new TacticalMissionSpec
                    {
                        Id = TacticalMissionId.MileHighTowerSiege,
                        Branch = "LSPD / SWAT",
                        Title = "8. Mile High Tower Siege",
                        Briefing = "HARDCORE VERTICAL ASSAULT: Climb the Downtown construction skyscraper up to the 304m crane! Clear 12 armed mercs while sparing 4 hostages (2:45 limit)!",
                        RecommendedPayload = DronePayloadMode.TracerCannon,
                        RecommendedVision = DroneVisionMode.Normal,
                        ForceNight = false,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(-95.0f, -985.0f, 29.3f),
                        IconicHeadingDeg = 90f,
                        SRankSeconds = 100f,
                        ARankSeconds = 140f,
                        TimeLimitSeconds = 165f
                    };
                case TacticalMissionId.HighwayInterceptor:
                    return new TacticalMissionSpec
                    {
                        Id = TacticalMissionId.HighwayInterceptor,
                        Branch = "LSPD / SWAT",
                        Title = "9. Highway 100 MPH Interceptor",
                        Briefing = "Use LT Overdrive Boost & LB AI Follow to chase down and disable BOTH high-speed getaway supercars before the 2:15 escape clock expires!",
                        RecommendedPayload = DronePayloadMode.TracerCannon,
                        RecommendedVision = DroneVisionMode.Normal,
                        ForceNight = false,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(-1770.0f, -535.0f, 12.0f),
                        IconicHeadingDeg = 48f,
                        SRankSeconds = 75f,
                        ARankSeconds = 110f,
                        TimeLimitSeconds = 135f
                    };
                case TacticalMissionId.SmugglerBoatRaid:
                    return new TacticalMissionSpec
                    {
                        Id = TacticalMissionId.SmugglerBoatRaid,
                        Branch = "MILITARY OPS",
                        Title = "10. Pacific Smuggler Boat Raid",
                        Briefing = "Night over-water bombing run! Launch from Del Perro Beachfront, use Thermal FLIR, Belly Cam (Hold RB), and C4 Drops (RT) to sink 4 racing cartel boats before 2:45!",
                        RecommendedPayload = DronePayloadMode.BombDrop,
                        RecommendedVision = DroneVisionMode.Thermal,
                        ForceNight = true,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(-1650.0f, -1033.0f, 13.0f),
                        IconicHeadingDeg = 130f,
                        SRankSeconds = 85f,
                        ARankSeconds = 130f,
                        TimeLimitSeconds = 165f
                    };
                case TacticalMissionId.AirspaceChopperHunt:
                    return new TacticalMissionSpec
                    {
                        Id = TacticalMissionId.AirspaceChopperHunt,
                        Branch = "MILITARY OPS",
                        Title = "11. Airspace Intercept (Choppers)",
                        Briefing = "3D air-to-air intercept! Climb with LT Overdrive and take down 3 patrolling rogue helicopters using FPV Impact Warheads before 3:00!",
                        RecommendedPayload = DronePayloadMode.ImpactWarhead,
                        RecommendedVision = DroneVisionMode.Normal,
                        ForceNight = false,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(1725.0f, 3260.0f, 41.2f),
                        IconicHeadingDeg = 300f,
                        SRankSeconds = 90f,
                        ARankSeconds = 140f,
                        TimeLimitSeconds = 180f
                    };
                case TacticalMissionId.BlackoutAirfieldBlitz:
                    return new TacticalMissionSpec
                    {
                        Id = TacticalMissionId.BlackoutAirfieldBlitz,
                        Branch = "MILITARY OPS",
                        Title = "12. Blackout Airfield Blitz",
                        Briefing = "2-Stage Night Raid (23:30): Destroy 2 getaway planes & 2 armored trucks with C4 before takeoff, then clear all 10 runway guards (3:00 limit)!",
                        RecommendedPayload = DronePayloadMode.BombDrop,
                        RecommendedVision = DroneVisionMode.Thermal,
                        ForceNight = true,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(1715.0f, 3248.0f, 41.2f),
                        IconicHeadingDeg = 105f,
                        SRankSeconds = 100f,
                        ARankSeconds = 150f,
                        TimeLimitSeconds = 180f
                    };
                case TacticalMissionId.MazeBankSkylineSiege:
                    return new TacticalMissionSpec
                    {
                        Id = TacticalMissionId.MazeBankSkylineSiege,
                        Branch = "LSPD / SWAT",
                        Title = "13. Maze Bank Skyline Siege",
                        Briefing = "Multi-rooftop Downtown skyscraper siege! Clear 12 heavily armed mercs from Pillbox plazas up to the Maze Bank helipad (330m) while sparing 4 hostages (2:45 limit)!",
                        RecommendedPayload = DronePayloadMode.TracerCannon,
                        RecommendedVision = DroneVisionMode.Normal,
                        ForceNight = false,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(-185.0f, -755.0f, 33.0f),
                        IconicHeadingDeg = 250f,
                        SRankSeconds = 105f,
                        ARankSeconds = 145f,
                        TimeLimitSeconds = 165f
                    };
                case TacticalMissionId.FreewaySupercarPack:
                    return new TacticalMissionSpec
                    {
                        Id = TacticalMissionId.FreewaySupercarPack,
                        Branch = "LSPD / SWAT",
                        Title = "14. Freeway Supercar Pack (4 Cars)",
                        Briefing = "EXTREME PURSUIT: 4 coordinated 115 MPH heist supercars tearing down the freeway! Chain LT Overdrive Boost & LB AI Lock to disable all 4 before 2:30!",
                        RecommendedPayload = DronePayloadMode.TracerCannon,
                        RecommendedVision = DroneVisionMode.Normal,
                        ForceNight = false,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(-1770.0f, -535.0f, 12.0f),
                        IconicHeadingDeg = 48f,
                        SRankSeconds = 95f,
                        ARankSeconds = 130f,
                        TimeLimitSeconds = 150f
                    };
                case TacticalMissionId.CartelBossConvoy:
                    return new TacticalMissionSpec
                    {
                        Id = TacticalMissionId.CartelBossConvoy,
                        Branch = "MILITARY OPS",
                        Title = "15. High-Speed Boss Convoy",
                        Briefing = "Fast armored cartel VIP SUV flanked by 2 supercar escorts racing down Senora Freeway! Intercept with LT Boost & neutralize all 3 vehicles before 2:30!",
                        RecommendedPayload = DronePayloadMode.TracerCannon,
                        RecommendedVision = DroneVisionMode.Normal,
                        ForceNight = false,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(2460.0f, 2860.0f, 40.5f),
                        IconicHeadingDeg = 310f,
                        SRankSeconds = 85f,
                        ARankSeconds = 125f,
                        TimeLimitSeconds = 150f
                    };
                default:
                    return new TacticalMissionSpec
                    {
                        Id = TacticalMissionId.IndustrialRefinerySiege,
                        Branch = "MILITARY OPS",
                        Title = "16. Oilfield & Refinery Siege",
                        Briefing = "2-Stage Vertical Industrial Raid: Neutralize 12 armed mercs across oil derricks & catwalks, plus destroy 3 fuel tankers before 2:45!",
                        RecommendedPayload = DronePayloadMode.TracerCannon,
                        RecommendedVision = DroneVisionMode.Normal,
                        ForceNight = false,
                        AutoEnableAiCam = true,
                        IconicPad = new Vec3(1470.0f, -2140.0f, 68.0f),
                        IconicHeadingDeg = 180f,
                        SRankSeconds = 100f,
                        ARankSeconds = 145f,
                        TimeLimitSeconds = 165f
                    };
            }
        }
    }

    /// <summary>Pure C# 5 mission runtime state, objective tracker, and S/A/B/C rank evaluator.</summary>
    public sealed class TacticalMissionState
    {
        public TacticalMissionSpec Spec;
        public TacticalMissionPhase Phase;
        public float ElapsedSec;
        public int StepIndex;
        public float StepProgress;       // 0..1
        public float HoldAccumSec;
        public int TargetsDone;
        public int TargetsTotal;
        public int CiviliansHarmed;
        public string ObjectiveText;
        public string SubHint;
        public string Grade;             // "S", "A", "B", "C"
        public string FailReason;
        public bool NewBestRecord;

        public bool IsActive { get { return Phase == TacticalMissionPhase.Active; } }
        public bool IsFinished { get { return Phase == TacticalMissionPhase.Complete || Phase == TacticalMissionPhase.Failed; } }
        public bool HasTimeLimit { get { return Spec != null && Spec.TimeLimitSeconds > 0f; } }
        public float RemainingSeconds
        {
            get { return HasTimeLimit ? Math.Max(0f, Spec.TimeLimitSeconds - ElapsedSec) : 0f; }
        }

        public void Begin(TacticalMissionId id, int totalTargets)
        {
            Spec = TacticalMissionSpec.For(id);
            Phase = TacticalMissionPhase.Active;
            ElapsedSec = 0f;
            StepIndex = 0;
            StepProgress = 0f;
            HoldAccumSec = 0f;
            TargetsDone = 0;
            TargetsTotal = Math.Max(1, totalTargets);
            CiviliansHarmed = 0;
            ObjectiveText = Spec.Title.ToUpperInvariant();
            SubHint = Spec.Briefing;
            Grade = "";
            FailReason = null;
            NewBestRecord = false;
        }

        public void Reset()
        {
            Phase = TacticalMissionPhase.Idle;
            ElapsedSec = 0f;
            StepIndex = 0;
            StepProgress = 0f;
            HoldAccumSec = 0f;
            TargetsDone = 0;
            TargetsTotal = 0;
            CiviliansHarmed = 0;
            ObjectiveText = "";
            SubHint = "";
            Grade = "";
            FailReason = null;
            NewBestRecord = false;
        }

        public void TickElapsed(float dt)
        {
            if (Phase == TacticalMissionPhase.Active && dt > 0f)
            {
                ElapsedSec += dt;
                if (HasTimeLimit && ElapsedSec >= Spec.TimeLimitSeconds)
                {
                    Fail("Time expired — targets escaped!");
                }
            }
        }

        public void Complete(SaveFile save)
        {
            if (Phase != TacticalMissionPhase.Active) return;
            Phase = TacticalMissionPhase.Complete;
            StepProgress = 1f;
            Grade = ComputeGrade(ElapsedSec, Spec.SRankSeconds, Spec.ARankSeconds, CiviliansHarmed);
            ObjectiveText = "OPERATION COMPLETE  -  RANK " + Grade;
            SubHint = "Hold X / R to Replay  |  Hold B / Esc to Exit";

            if (save != null)
            {
                string rankKey = RankSaveKey(Spec.Id);
                string timeKey = TimeSaveKey(Spec.Id);
                string prevRank = save.Get(rankKey);
                float prevTime = save.GetFloat(timeKey, 0f);
                if (RankValue(Grade) > RankValue(prevRank))
                {
                    save.Set(rankKey, Grade);
                    NewBestRecord = true;
                }
                if (prevTime <= 0f || ElapsedSec < prevTime)
                {
                    save.SetFloat(timeKey, ElapsedSec);
                    NewBestRecord = true;
                }
            }
        }

        public void Fail(string reason)
        {
            if (Phase != TacticalMissionPhase.Active) return;
            Phase = TacticalMissionPhase.Failed;
            FailReason = reason ?? "Mission failed.";
            Grade = "F";
            ObjectiveText = "OPERATION FAILED";
            SubHint = FailReason + "   (Hold X / R to Retry)";
        }

        public static string ComputeGrade(float elapsedSec, float sTime, float aTime, int civiliansHarmed)
        {
            if (civiliansHarmed >= 2) return "C";
            if (civiliansHarmed == 1) return elapsedSec <= aTime ? "B" : "C";
            if (elapsedSec <= sTime) return "S";
            if (elapsedSec <= aTime) return "A";
            return "B";
        }

        public static int RankValue(string rank)
        {
            if (rank == "S") return 4;
            if (rank == "A") return 3;
            if (rank == "B") return 2;
            if (rank == "C") return 1;
            return 0;
        }

        public static string RankSaveKey(TacticalMissionId id)
        {
            return "mission.rank." + ((int)id).ToString(CultureInfo.InvariantCulture);
        }

        public static string TimeSaveKey(TacticalMissionId id)
        {
            return "mission.time." + ((int)id).ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Pure C# 5 specification for Heavy-Lift Winch Cargo Drone Delivery Contracts.</summary>
    public sealed class DeliveryMissionSpec
    {
        public DeliveryMissionId Id;
        public string Title;
        public string Briefing;
        public float CargoMassKg;
        public bool IsFragile;
        public int TotalPackages;
        public Vec3 IconicPad;
        public float IconicHeadingDeg;
        public float SRankSeconds;
        public float ARankSeconds;
        public float TimeLimitSeconds;

        public static readonly DeliveryMissionId[] AllDeliveries =
        {
            DeliveryMissionId.DowntownSkyscraperExpress,
            DeliveryMissionId.PortContainerTransfer,
            DeliveryMissionId.ChiliadMedicalAirlift,
            DeliveryMissionId.OffshoreYachtSupply,
            DeliveryMissionId.CityMultiDropRush,
            DeliveryMissionId.FreightTrainSnatch,
            DeliveryMissionId.HighwayConvoyDrop
        };

        public static DeliveryMissionSpec For(DeliveryMissionId id)
        {
            switch (id)
            {
                case DeliveryMissionId.DowntownSkyscraperExpress:
                    return new DeliveryMissionSpec
                    {
                        Id = id,
                        Title = "1. Downtown Skyscraper Express",
                        Briefing = "Lower your winch hook (RT) to pick up the priority crate at Pillbox Plaza, climb to the Downtown skyscraper helipad, and winch-deliver it cleanly!",
                        CargoMassKg = 1.25f,
                        IsFragile = false,
                        TotalPackages = 1,
                        IconicPad = new Vec3(-185.0f, -755.0f, 33.0f),
                        IconicHeadingDeg = 250f,
                        SRankSeconds = 65f,
                        ARankSeconds = 105f,
                        TimeLimitSeconds = 180f
                    };
                case DeliveryMissionId.PortContainerTransfer:
                    return new DeliveryMissionSpec
                    {
                        Id = id,
                        Title = "2. Port Container Crane Transfer",
                        Briefing = "Hook heavy 2.1kg industrial freight on the Port of LS dock and thread it safely onto the elevated shipping platform (use Hold RB Belly Cam + D-pad Nudge!).",
                        CargoMassKg = 2.10f,
                        IsFragile = false,
                        TotalPackages = 1,
                        IconicPad = new Vec3(1120.4f, -2965.1f, 5.8f),
                        IconicHeadingDeg = 0f,
                        SRankSeconds = 60f,
                        ARankSeconds = 95f,
                        TimeLimitSeconds = 165f
                    };
                case DeliveryMissionId.ChiliadMedicalAirlift:
                    return new DeliveryMissionSpec
                    {
                        Id = id,
                        Title = "3. Mount Chiliad Medical Airlift",
                        Briefing = "Hook the emergency med-crate at the Chiliad summit base and winch-lower it gently to stranded hikers on the upper ridge before 3:00!",
                        CargoMassKg = 1.40f,
                        IsFragile = true,
                        TotalPackages = 1,
                        IconicPad = new Vec3(450.5f, 5571.0f, 781.2f),
                        IconicHeadingDeg = 265f,
                        SRankSeconds = 70f,
                        ARankSeconds = 110f,
                        TimeLimitSeconds = 180f
                    };
                case DeliveryMissionId.OffshoreYachtSupply:
                    return new DeliveryMissionSpec
                    {
                        Id = id,
                        Title = "4. Offshore Yacht Supply Drop",
                        Briefing = "FRAGILE CARGO: Hook the luxury crate on Del Perro beachfront, fly offshore, and lower it gently onto the moored yacht deck without slamming or splashing!",
                        CargoMassKg = 1.35f,
                        IsFragile = true,
                        TotalPackages = 1,
                        IconicPad = new Vec3(-1650.0f, -1033.0f, 13.0f),
                        IconicHeadingDeg = 130f,
                        SRankSeconds = 75f,
                        ARankSeconds = 115f,
                        TimeLimitSeconds = 180f
                    };
                case DeliveryMissionId.FreightTrainSnatch:
                    return new DeliveryMissionSpec
                    {
                        Id = id,
                        Title = "6. Blaine County Rail-Corridor Drop",
                        Briefing = "MOVING TARGET: Hook the priority cargo at Sandy Shores, chase the moving flatbed rail-support truck along Route 68, and winch-drop onto its moving bed!",
                        CargoMassKg = 1.65f,
                        IsFragile = false,
                        TotalPackages = 1,
                        IconicPad = new Vec3(1715.0f, 3260.0f, 41.2f),
                        IconicHeadingDeg = 105f,
                        SRankSeconds = 80f,
                        ARankSeconds = 125f,
                        TimeLimitSeconds = 195f
                    };
                case DeliveryMissionId.HighwayConvoyDrop:
                    return new DeliveryMissionSpec
                    {
                        Id = id,
                        Title = "7. Highway Flatbed Convoy Drop",
                        Briefing = "HIGH-SPEED DROP: Hook the fragile equipment crate on Great Ocean Hwy, match 50 MPH with the moving convoy flatbed, and lower it gently onto the bed!",
                        CargoMassKg = 1.45f,
                        IsFragile = true,
                        TotalPackages = 1,
                        IconicPad = new Vec3(-2548.0f, 2318.0f, 33.2f),
                        IconicHeadingDeg = 355f,
                        SRankSeconds = 85f,
                        ARankSeconds = 130f,
                        TimeLimitSeconds = 200f
                    };
                default:
                    return new DeliveryMissionSpec
                    {
                        Id = DeliveryMissionId.CityMultiDropRush,
                        Title = "5. City Multi-Drop Rush (3 Crates)",
                        Briefing = "EXPRESS RELAY: Pick up and deliver 3 consecutive crates across Downtown rooftops before the 3:45 courier timer expires!",
                        CargoMassKg = 1.50f,
                        IsFragile = true,
                        TotalPackages = 3,
                        IconicPad = new Vec3(-185.0f, -755.0f, 33.0f),
                        IconicHeadingDeg = 180f,
                        SRankSeconds = 135f,
                        ARankSeconds = 185f,
                        TimeLimitSeconds = 225f
                    };
            }
        }
    }

    /// <summary>Pure C# 5 runtime state, fragile-drop integrity, and S/A/B/C rank tracker for Delivery Contracts.</summary>
    public sealed class DeliveryMissionState
    {
        public DeliveryMissionSpec Spec;
        public TacticalMissionPhase Phase;
        public float ElapsedSec;
        public int PackagesDelivered;
        public int PackagesTotal;
        public bool HoldingPackage;
        public int RoughDrops;
        public float StepProgress;
        public string ObjectiveText;
        public string SubHint;
        public string Grade;
        public string FailReason;
        public bool NewBestRecord;

        public bool IsActive { get { return Phase == TacticalMissionPhase.Active; } }
        public bool IsFinished { get { return Phase == TacticalMissionPhase.Complete || Phase == TacticalMissionPhase.Failed; } }
        public bool HasTimeLimit { get { return Spec != null && Spec.TimeLimitSeconds > 0f; } }
        public float RemainingSeconds
        {
            get { return HasTimeLimit ? Math.Max(0f, Spec.TimeLimitSeconds - ElapsedSec) : 0f; }
        }

        public void Begin(DeliveryMissionId id)
        {
            Spec = DeliveryMissionSpec.For(id);
            Phase = TacticalMissionPhase.Active;
            ElapsedSec = 0f;
            PackagesDelivered = 0;
            PackagesTotal = Math.Max(1, Spec.TotalPackages);
            HoldingPackage = false;
            RoughDrops = 0;
            StepProgress = 0f;
            ObjectiveText = "PICK UP CARGO CRATE (0/" + PackagesTotal + ")";
            SubHint = "Fly over the yellow pickup crate & press RT to lower your winch hook!";
            Grade = "";
            FailReason = null;
            NewBestRecord = false;
        }

        public void Reset()
        {
            Phase = TacticalMissionPhase.Idle;
            ElapsedSec = 0f;
            PackagesDelivered = 0;
            PackagesTotal = 0;
            HoldingPackage = false;
            RoughDrops = 0;
            StepProgress = 0f;
            ObjectiveText = "";
            SubHint = "";
            Grade = "";
            FailReason = null;
            NewBestRecord = false;
        }

        public void TickElapsed(float dt)
        {
            if (Phase == TacticalMissionPhase.Active && dt > 0f)
            {
                ElapsedSec += dt;
                if (HasTimeLimit && ElapsedSec >= Spec.TimeLimitSeconds)
                    Fail("Delivery deadline missed!");
            }
        }

        public void RecordPackageDelivered(bool gentleDrop, SaveFile save)
        {
            if (Phase != TacticalMissionPhase.Active) return;
            HoldingPackage = false;
            if (Spec.IsFragile && !gentleDrop) RoughDrops++;
            PackagesDelivered++;
            StepProgress = (float)PackagesDelivered / Math.Max(1, PackagesTotal);
            if (PackagesDelivered >= PackagesTotal)
                Complete(save);
        }

        public void Complete(SaveFile save)
        {
            if (Phase != TacticalMissionPhase.Active) return;
            Phase = TacticalMissionPhase.Complete;
            StepProgress = 1f;
            Grade = TacticalMissionState.ComputeGrade(ElapsedSec, Spec.SRankSeconds, Spec.ARankSeconds, RoughDrops);
            ObjectiveText = "DELIVERY COMPLETE  -  RANK " + Grade;
            SubHint = "Hold X / R to Replay  |  Hold B / Esc to Exit";

            if (save != null)
            {
                string rk = RankSaveKey(Spec.Id);
                string tk = TimeSaveKey(Spec.Id);
                string prevR = save.Get(rk);
                float prevT = save.GetFloat(tk, 0f);
                if (TacticalMissionState.RankValue(Grade) > TacticalMissionState.RankValue(prevR))
                {
                    save.Set(rk, Grade);
                    NewBestRecord = true;
                }
                if (prevT <= 0f || ElapsedSec < prevT)
                {
                    save.SetFloat(tk, ElapsedSec);
                    NewBestRecord = true;
                }
            }
        }

        public void Fail(string reason)
        {
            if (Phase != TacticalMissionPhase.Active) return;
            Phase = TacticalMissionPhase.Failed;
            FailReason = reason ?? "Delivery failed.";
            Grade = "F";
            ObjectiveText = "DELIVERY FAILED";
            SubHint = FailReason + "   (Hold X / R to Retry)";
        }

        public static string RankSaveKey(DeliveryMissionId id)
        {
            return "delivery.rank." + ((int)id).ToString(CultureInfo.InvariantCulture);
        }

        public static string TimeSaveKey(DeliveryMissionId id)
        {
            return "delivery.time." + ((int)id).ToString(CultureInfo.InvariantCulture);
        }
    }
}
