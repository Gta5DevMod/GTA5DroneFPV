// GTA5DroneFPV - airframes, 3 exact FPV rate systems (Actual / Betaflight / KISS), throttle mid/expo,
// physics lab tuning parameters, INI config, and persistent save/reset. Pure C# 5, no game types.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Globalization;
using System.IO;

namespace GTA5DroneFPV
{
    public enum DroneFlightMode
    {
        Acro = 0,
        Horizon = 1,
        Angle = 2
    }

    public enum DroneCameraMode
    {
        Fpv = 0,
        Chase = 1
    }

    public enum DroneControllerLayout
    {
        Mode2 = 0,
        Triggers = 1
    }

    public enum DroneAirframeClass
    {
        ProRace5 = 0,
        Freestyle5 = 1,
        Sub250_35 = 2,
        TinyWhoop65 = 3,
        CargoWinch8S = 4
    }

    public enum DroneRateSystem
    {
        Actual = 0,
        Betaflight = 1,
        Kiss = 2
    }

    public enum DroneHudStyle
    {
        SimLab = 0,
        BetaflightOsd = 1
    }

    public enum DroneSessionMode
    {
        Freestyle = 0,
        MultiGpRace = 1,
        TimeTrialGhost = 2,
        TrainingLab = 3,
        FreeRoam = 4,
        TacticalOps = 5,
        DeliveryOps = 6
    }

    public enum DroneTrackId
    {
        LsiaRunway = 0,
        LsRiverCanal = 1,
        BandoIndustrial = 2,
        DynamicHere = 3,
        SandyShores = 4,
        McKenzieGrapeseed = 5,
        RedwoodLights = 6,
        RonWindFarm = 7,
        MountChiliad = 8,
        GalileoObservatory = 9,
        DelPerroCoast = 10
    }

    public enum DronePayloadMode
    {
        None = 0,
        BombDrop = 1,
        ImpactWarhead = 2,
        TracerCannon = 3,
        LaserDesignator = 4,
        EmpPulse = 5
    }

    public enum DroneVisionMode
    {
        Normal = 0,
        NightVision = 1,
        Thermal = 2
    }

    /// <summary>Real SI physical specification for each selectable pro-tuned FPV airframe class.</summary>
    public sealed class DroneAirframeSpec
    {
        public string Name;
        public string ShortTag;
        public float MassKg;
        public float ArmLengthM;
        public Vec3 Inertia;            // Diagonal inertia tensor [Ixx, Iyy, Izz] in kg*m^2
        public float MaxThrustPerMotor; // Newtons per motor at 100% throttle & nominal voltage
        public float YawTorqueCoeff;    // Reactive drag torque ratio
        public float MotorTauSec;       // Base first-order BLDC motor/prop spin-up lag time constant
        public float MinIdle;           // DShot idle (e.g. 0.055 = 5.5%)
        public float DefaultPropPitch;  // Reference prop pitch in inches (e.g. 4.3")
        public Vec3 LinearDrag;         // Body-frame linear drag
        public Vec3 QuadDrag;           // Body-frame quadratic drag (0.5 * rho * Cd * A)
        public float CornerGripCoeff;   // Rotor-disk H-force & cornering bite coefficient
        public float FrameLiftCoeff;    // Cambered frame/canopy lift & downforce coefficient
        public Vec3 PidKp;              // Rate PID proportional gains [pitch, roll, yaw]
        public Vec3 PidKi;              // Rate PID integral gains
        public Vec3 PidKd;              // Rate PID derivative gains
        public Vec3 PidKff;             // Feedforward gains
        public int Cells;               // LiPo cell count (1S, 4S, or 6S)
        public float CapacityMah;       // Battery pack capacity in mAh
        public float MaxAmpsPerMotor;   // Peak current draw per motor at 100%
        public float IdleAmps;          // FC + VTX + RX electronics draw
        public float InternalResistance;// Pack internal resistance (Ohms) for load sag

        public float TotalMaxThrust { get { return MaxThrustPerMotor * 4f; } }
        public float ThrustToWeight { get { return TotalMaxThrust / (MassKg * 9.81f); } }

        public static DroneAirframeSpec For(DroneAirframeClass airframe)
        {
            if (airframe == DroneAirframeClass.ProRace5)
            {
                return new DroneAirframeSpec
                {
                    Name = "5\" Pro Race (6S)",
                    ShortTag = "5\" RACE 6S",
                    MassKg = 0.52f,
                    ArmLengthM = 0.115f,
                    Inertia = new Vec3(0.0021f, 0.0023f, 0.0040f),
                    MaxThrustPerMotor = 12.1f,   // 48.4N total => ~9.5:1 TWR
                    YawTorqueCoeff = 0.023f,
                    MotorTauSec = 0.015f,
                    MinIdle = 0.055f,
                    DefaultPropPitch = 4.8f,
                    LinearDrag = new Vec3(0.14f, 0.11f, 0.25f),
                    QuadDrag = new Vec3(0.0115f, 0.0082f, 0.024f),
                    CornerGripCoeff = 0.34f,
                    FrameLiftCoeff = 0.011f,
                    PidKp = new Vec3(0.145f, 0.145f, 0.29f),
                    PidKi = new Vec3(0.19f, 0.19f, 0.31f),
                    PidKd = new Vec3(0.0108f, 0.0108f, 0.0020f),
                    PidKff = new Vec3(0.0044f, 0.0044f, 0.0022f),
                    Cells = 6,
                    CapacityMah = 1300f,
                    MaxAmpsPerMotor = 34f,
                    IdleAmps = 1.4f,
                    InternalResistance = 0.022f
                };
            }
            if (airframe == DroneAirframeClass.Sub250_35)
            {
                return new DroneAirframeSpec
                {
                    Name = "3.5\" Sub-250 Freestyle (4S)",
                    ShortTag = "3.5\" SUB250 4S",
                    MassKg = 0.245f,
                    ArmLengthM = 0.082f,
                    Inertia = new Vec3(0.00068f, 0.00074f, 0.00128f),
                    MaxThrustPerMotor = 3.55f,   // 14.2N total => ~5.9:1 TWR
                    YawTorqueCoeff = 0.018f,
                    MotorTauSec = 0.017f,
                    MinIdle = 0.058f,
                    DefaultPropPitch = 3.5f,
                    LinearDrag = new Vec3(0.085f, 0.072f, 0.155f),
                    QuadDrag = new Vec3(0.0085f, 0.0068f, 0.0165f),
                    CornerGripCoeff = 0.21f,
                    FrameLiftCoeff = 0.007f,
                    PidKp = new Vec3(0.142f, 0.142f, 0.285f),
                    PidKi = new Vec3(0.185f, 0.185f, 0.295f),
                    PidKd = new Vec3(0.0102f, 0.0102f, 0.0019f),
                    PidKff = new Vec3(0.0040f, 0.0040f, 0.0020f),
                    Cells = 4,
                    CapacityMah = 850f,
                    MaxAmpsPerMotor = 14.5f,
                    IdleAmps = 0.95f,
                    InternalResistance = 0.036f
                };
            }
            if (airframe == DroneAirframeClass.CargoWinch8S)
            {
                return new DroneAirframeSpec
                {
                    Name = "Heavy-Lift Cargo (8S Winch)",
                    ShortTag = "CARGO WINCH 8S",
                    MassKg = 2.85f,
                    ArmLengthM = 0.280f,
                    Inertia = new Vec3(0.042f, 0.044f, 0.072f),
                    MaxThrustPerMotor = 22.5f,   // 90.0N total (~3.2:1 unloaded, ~2.1:1 w/ 1.4kg crate)
                    YawTorqueCoeff = 0.030f,
                    MotorTauSec = 0.032f,
                    MinIdle = 0.055f,
                    DefaultPropPitch = 4.0f,
                    LinearDrag = new Vec3(0.55f, 0.50f, 0.92f),
                    QuadDrag = new Vec3(0.042f, 0.038f, 0.088f),
                    CornerGripCoeff = 0.95f,
                    FrameLiftCoeff = 0.018f,
                    PidKp = new Vec3(0.55f, 0.55f, 0.95f),
                    PidKi = new Vec3(0.45f, 0.45f, 0.65f),
                    PidKd = new Vec3(0.042f, 0.042f, 0.009f),
                    PidKff = new Vec3(0.012f, 0.012f, 0.006f),
                    Cells = 8,
                    CapacityMah = 6000f,
                    MaxAmpsPerMotor = 48.0f,
                    IdleAmps = 2.6f,
                    InternalResistance = 0.014f
                };
            }
            if (airframe == DroneAirframeClass.TinyWhoop65)
            {
                return new DroneAirframeSpec
                {
                    Name = "65mm Tiny Whoop (1S)",
                    ShortTag = "65MM WHOOP 1S",
                    MassKg = 0.028f,
                    ArmLengthM = 0.032f,
                    Inertia = new Vec3(0.000018f, 0.000019f, 0.000032f),
                    MaxThrustPerMotor = 0.23f,   // 0.92N total => ~3.35:1 TWR
                    YawTorqueCoeff = 0.014f,
                    MotorTauSec = 0.023f,
                    MinIdle = 0.065f,
                    DefaultPropPitch = 3.1f,
                    LinearDrag = new Vec3(0.030f, 0.030f, 0.056f),
                    QuadDrag = new Vec3(0.0048f, 0.0048f, 0.0115f),
                    CornerGripCoeff = 0.042f,
                    FrameLiftCoeff = 0.0018f,
                    PidKp = new Vec3(0.15f, 0.15f, 0.30f),
                    PidKi = new Vec3(0.18f, 0.18f, 0.28f),
                    PidKd = new Vec3(0.0100f, 0.0100f, 0.0018f),
                    PidKff = new Vec3(0.0035f, 0.0035f, 0.0018f),
                    Cells = 1,
                    CapacityMah = 300f,
                    MaxAmpsPerMotor = 3.2f,
                    IdleAmps = 0.35f,
                    InternalResistance = 0.085f
                };
            }
            // Default: 5" Freestyle (6S)
            return new DroneAirframeSpec
            {
                Name = "5\" Freestyle (6S)",
                ShortTag = "5\" FREESTYLE 6S",
                MassKg = 0.68f,
                ArmLengthM = 0.120f,
                Inertia = new Vec3(0.0031f, 0.0034f, 0.0059f),
                MaxThrustPerMotor = 10.6f,       // 42.4N total => ~6.35:1 TWR
                YawTorqueCoeff = 0.021f,
                MotorTauSec = 0.018f,
                MinIdle = 0.055f,
                DefaultPropPitch = 4.3f,
                LinearDrag = new Vec3(0.17f, 0.145f, 0.29f),
                QuadDrag = new Vec3(0.0145f, 0.0115f, 0.029f),
                CornerGripCoeff = 0.36f,
                FrameLiftCoeff = 0.012f,
                PidKp = new Vec3(0.14f, 0.14f, 0.28f),
                PidKi = new Vec3(0.18f, 0.18f, 0.30f),
                PidKd = new Vec3(0.0105f, 0.0105f, 0.0020f),
                PidKff = new Vec3(0.0040f, 0.0040f, 0.0020f),
                Cells = 6,
                CapacityMah = 1300f,
                MaxAmpsPerMotor = 28f,
                IdleAmps = 1.4f,
                InternalResistance = 0.027f
            };
        }
    }

    /// <summary>Exact implementations of Actual Rates, Betaflight Rates, KISS Rates, and Throttle Mid/Expo.</summary>
    public static class DroneRatesMath
    {
        private const float Deadband = 0.025f;

        public static float ApplyDeadband(float stick)
        {
            float abs = Math.Abs(stick);
            if (abs < Deadband) return 0f;
            float sign = stick < 0f ? -1f : 1f;
            float scaled = (abs - Deadband) / (1f - Deadband);
            return sign * (scaled > 1f ? 1f : scaled);
        }

        /// <summary>Computes angular rate command in deg/s using the selected rate system.</summary>
        public static float ComputeRateDegPerSec(
            DroneRateSystem system, float stick, float centerSensDeg, float maxRateDeg, float expo)
        {
            float rc = ApplyDeadband(stick);
            if (Math.Abs(rc) < 1e-6f) return 0f;
            float sign = rc < 0f ? -1f : 1f;
            float absRc = Math.Abs(rc);
            float e = DroneMath.Clamp(expo, 0f, 0.90f);
            float cSens = DroneMath.Clamp(centerSensDeg, 40f, 500f);
            float mRate = DroneMath.Clamp(maxRateDeg, Math.Max(cSens, 150f), 1400f);

            if (system == DroneRateSystem.Actual)
            {
                // Exact Betaflight 4.x Actual Rates
                float rc5 = absRc * absRc * absRc * absRc * absRc;
                float expof = absRc * (rc5 * e + absRc * (1f - e));
                float movement = Math.Max(0f, mRate - cSens);
                return sign * (absRc * cSens + movement * expof);
            }

            if (system == DroneRateSystem.Betaflight)
            {
                // Exact Betaflight classic rates: rcRate + superRate + cubic expo
                float rcRate = cSens / 200f;
                float rcRateBoosted = rcRate > 2.0f ? rcRate + 14.54f * (rcRate - 2.0f) : rcRate;
                float rcf = absRc * (absRc * absRc * absRc * e + (1f - e));
                float superRate = DroneMath.Clamp(1f - (200f * rcRateBoosted) / mRate, 0f, 0.92f);
                float angleRate = (200f * rcRateBoosted * rcf) / (1f - rcf * superRate);
                return sign * angleRate;
            }

            // Exact KISS Rates: rcRate + kissRate + cubic rcCurve
            {
                float rcRate = cSens / 200f;
                float kissRate = DroneMath.Clamp(1f - (200f * rcRate) / mRate, 0f, 0.92f);
                float kissRx = (absRc * absRc * absRc * e) + absRc * (1f - e);
                float kissUseRates = 1f / (1f - absRc * kissRate);
                float angleRate = 200f * rcRate * kissRx * kissUseRates;
                return sign * angleRate;
            }
        }

        /// <summary>
        /// Applies authentic Betaflight Throttle Mid &amp; Throttle Expo to a normalized [0..1] throttle value.
        /// Slope around ThrottleMid is flattened by (1 - expo) for fine hover &amp; cornering altitude resolution.
        /// </summary>
        public static float ApplyThrottleMidExpo(float rawZeroToOne, float throttleMid, float throttleExpo)
        {
            float s = DroneMath.Clamp(rawZeroToOne, 0f, 1f);
            float mid = DroneMath.Clamp(throttleMid, 0.15f, 0.85f);
            float expo = DroneMath.Clamp(throttleExpo, 0f, 0.85f);
            if (expo < 1e-4f) return s;

            if (s <= mid)
            {
                float norm = (s - mid) / mid; // -1..0
                float curved = norm * (1f - expo) + norm * norm * norm * expo;
                return DroneMath.Clamp(mid + curved * mid, 0f, 1f);
            }
            else
            {
                float span = 1f - mid;
                float norm = (s - mid) / span; // 0..1
                float curved = norm * (1f - expo) + norm * norm * norm * expo;
                return DroneMath.Clamp(mid + curved * span, 0f, 1f);
            }
        }
    }

    /// <summary>Full persistent settings for GTA5DroneFPV with safe defaults and one-click reset.</summary>
    public sealed class DroneSettings
    {
        // Mode & Tracks
        public DroneSessionMode SessionMode;
        public DroneTrackId Track;
        public int TrainingModuleIndex; // 0..5
        public TacticalMissionId TacticalMission;
        public DeliveryMissionId DeliveryMission;
        public bool MissionSpawnNearby;

        // Quad & Physics
        public DroneAirframeClass Airframe;
        public float PropPitchInch;     // 3.0 .. 5.1
        public float GravityScale;      // 0.50 .. 1.50
        public float AirDragScale;      // 0.50 .. 1.80
        public float AirGripScale;      // 0.50 .. 2.00 (Corner Bite)
        public float PropwashScale;     // 0.00 .. 2.00
        public bool BatterySimEnabled;  // ON/OFF (endless practice when OFF)
        public bool PropDamageEnabled;  // ON/OFF
        public bool DynamicWindEnabled; // ON/OFF (OFF by default; crosswinds, gusts & ridge updrafts)
        public DronePayloadMode Payload;

        // Betaflight PID & Rates
        public DroneRateSystem RateSystem;
        public int MaxRateDeg;          // 300 .. 1200 deg/s (Pitch/Roll; Yaw = 82%)
        public int CenterSensDeg;       // 60 .. 360 deg/s
        public float RateExpo;          // 0.00 .. 0.85
        public float ThrottleMid;       // 0.20 .. 0.80
        public float ThrottleExpo;      // 0.00 .. 0.80
        public float PidStiffness;      // 0.50 .. 1.50
        public bool AirmodeEnabled;     // ON/OFF
        public int CameraUptiltDeg;     // 0 .. 60 deg
        public int CameraFovDeg;        // 90 .. 130 deg

        // Controls & HUD
        public DroneControllerLayout ControllerLayout;
        public DroneFlightMode DefaultFlightMode;
        public DroneCameraMode DefaultCameraMode;
        public bool ShowStickVisualizer;
        public DroneHudStyle HudStyle;
        public bool WingmanEnabled;     // ON/OFF (autonomous AI chase/formation wingman drone)

        public DroneSettings()
        {
            ResetDefaults();
        }

        public void ResetDefaults()
        {
            SessionMode = DroneSessionMode.FreeRoam;
            Track = DroneTrackId.LsiaRunway;
            TrainingModuleIndex = 0;
            TacticalMission = TacticalMissionId.Code3Pursuit;
            DeliveryMission = DeliveryMissionId.DowntownSkyscraperExpress;
            MissionSpawnNearby = false;

            Airframe = DroneAirframeClass.Freestyle5;
            PropPitchInch = DroneAirframeSpec.For(Airframe).DefaultPropPitch;
            GravityScale = 1.00f;
            AirDragScale = 1.00f;
            AirGripScale = 1.15f;
            PropwashScale = 1.00f;
            BatterySimEnabled = false;
            PropDamageEnabled = true;
            DynamicWindEnabled = false;
            Payload = DronePayloadMode.TracerCannon;

            RateSystem = DroneRateSystem.Actual;
            MaxRateDeg = 740;
            CenterSensDeg = 180;
            RateExpo = 0.50f;
            ThrottleMid = 0.45f;
            ThrottleExpo = 0.30f;
            PidStiffness = 1.00f;
            AirmodeEnabled = true;
            CameraUptiltDeg = 25;
            CameraFovDeg = 105;

            ControllerLayout = DroneControllerLayout.Mode2;
            DefaultFlightMode = DroneFlightMode.Acro;
            DefaultCameraMode = DroneCameraMode.Fpv;
            ShowStickVisualizer = true;
            HudStyle = DroneHudStyle.SimLab;
            WingmanEnabled = false;
        }

        public void SelectAirframe(DroneAirframeClass next)
        {
            Airframe = next;
            PropPitchInch = DroneAirframeSpec.For(next).DefaultPropPitch;
        }

        public string AirframeLabel { get { return DroneAirframeSpec.For(Airframe).Name; } }

        public string RateSystemLabel
        {
            get
            {
                if (RateSystem == DroneRateSystem.Betaflight) return "Betaflight Rates";
                if (RateSystem == DroneRateSystem.Kiss) return "KISS Rates";
                return "Actual Rates";
            }
        }

        public string SessionModeLabel
        {
            get
            {
                if (SessionMode == DroneSessionMode.DeliveryOps) return "Delivery Ops (Cargo Winch)";
                if (SessionMode == DroneSessionMode.TacticalOps) return "Tactical Ops (Police/Mil)";
                if (SessionMode == DroneSessionMode.FreeRoam) return "Free Roam (Unlimited)";
                if (SessionMode == DroneSessionMode.MultiGpRace) return "3-Lap MultiGP Race";
                if (SessionMode == DroneSessionMode.TimeTrialGhost) return "Time Trial + Ghost";
                if (SessionMode == DroneSessionMode.TrainingLab) return "6-Module Training Lab";
                return "Freestyle";
            }
        }

        public string TrackLabel
        {
            get { return TrackNameOf(Track); }
        }

        public static string TrackNameOf(DroneTrackId id)
        {
            switch (id)
            {
                case DroneTrackId.LsRiverCanal: return "LS River Concrete Canal";
                case DroneTrackId.BandoIndustrial: return "Bando / Industrial Port Yard";
                case DroneTrackId.SandyShores: return "Sandy Shores Airfield (Desert)";
                case DroneTrackId.McKenzieGrapeseed: return "McKenzie Field / Grapeseed";
                case DroneTrackId.RedwoodLights: return "Redwood Lights Dirt Track";
                case DroneTrackId.RonWindFarm: return "RON Alternates Wind Farm";
                case DroneTrackId.MountChiliad: return "Mount Chiliad Summit & Ridge";
                case DroneTrackId.GalileoObservatory: return "Galileo Observatory & Hills";
                case DroneTrackId.DelPerroCoast: return "Del Perro Pier & Vespucci Coast";
                case DroneTrackId.DynamicHere: return "Dynamic Track (Spawn Here)";
                default: return "LSIA Runway Pro Circuit";
            }
        }

        public string LayoutLabel
        {
            get { return ControllerLayout == DroneControllerLayout.Mode2 ? "Mode 2 (Real FPV)" : "Triggers (Easy)"; }
        }

        public string FlightModeLabel
        {
            get
            {
                if (DefaultFlightMode == DroneFlightMode.Horizon) return "HORIZON (Level + Flips)";
                if (DefaultFlightMode == DroneFlightMode.Angle) return "ANGLE (Self-Level Trainer)";
                return "ACRO (Full 3D / Flips)";
            }
        }

        public string CameraLabel
        {
            get { return DefaultCameraMode == DroneCameraMode.Chase ? "3rd Person Chase" : "FPV Goggles"; }
        }

        public string HudStyleLabel
        {
            get { return HudStyle == DroneHudStyle.BetaflightOsd ? "Clean Betaflight OSD" : "Sim Lab (Full Telemetry)"; }
        }

        public string PayloadLabel
        {
            get
            {
                if (Payload == DronePayloadMode.BombDrop) return "C4 Bomb Drop";
                if (Payload == DronePayloadMode.ImpactWarhead) return "FPV Impact Warhead";
                if (Payload == DronePayloadMode.TracerCannon) return "FPV Tracer Cannon";
                if (Payload == DronePayloadMode.LaserDesignator) return "Laser Target Designator";
                if (Payload == DronePayloadMode.EmpPulse) return "EMP / Stun Pulse";
                return "None (Clean Quad)";
            }
        }

        public void Read(SaveFile save)
        {
            ResetDefaults();
            if (save == null) return;
            int sm = save.GetInt("cfg.mode", (int)SessionMode);
            SessionMode = sm >= 0 && sm <= 6 ? (DroneSessionMode)sm : DroneSessionMode.FreeRoam;
            int tr = save.GetInt("cfg.track", (int)Track);
            Track = tr >= 0 && tr <= 10 ? (DroneTrackId)tr : DroneTrackId.LsiaRunway;
            TrainingModuleIndex = Math.Max(0, Math.Min(5, save.GetInt("cfg.trainMod", 0)));
            int tm = save.GetInt("cfg.tacMission", 0);
            TacticalMission = tm >= 0 && tm <= 15 ? (TacticalMissionId)tm : TacticalMissionId.Code3Pursuit;
            int dm = save.GetInt("cfg.delMission", 0);
            DeliveryMission = dm >= 0 && dm <= 6 ? (DeliveryMissionId)dm : DeliveryMissionId.DowntownSkyscraperExpress;
            MissionSpawnNearby = save.GetBool("cfg.tacNearby", false);

            int af = save.GetInt("cfg.airframe", (int)Airframe);
            Airframe = af >= 0 && af <= 4 ? (DroneAirframeClass)af : DroneAirframeClass.Freestyle5;
            PropPitchInch = DroneMath.Clamp(save.GetFloat("cfg.propPitch", DroneAirframeSpec.For(Airframe).DefaultPropPitch), 3.0f, 5.1f);
            GravityScale = DroneMath.Clamp(save.GetFloat("cfg.gravity", 1.00f), 0.50f, 1.50f);
            AirDragScale = DroneMath.Clamp(save.GetFloat("cfg.drag", 1.00f), 0.50f, 1.80f);
            AirGripScale = DroneMath.Clamp(save.GetFloat("cfg.grip", 1.15f), 0.50f, 2.00f);
            PropwashScale = DroneMath.Clamp(save.GetFloat("cfg.propwash", 1.00f), 0.00f, 2.00f);
            BatterySimEnabled = save.GetBool("cfg.battSim", false);
            PropDamageEnabled = save.GetBool("cfg.propDmg", true);
            DynamicWindEnabled = save.GetBool("cfg.wind", false);
            int pay = save.GetInt("cfg.payload", (int)DronePayloadMode.TracerCannon);
            Payload = pay >= 0 && pay <= 5 ? (DronePayloadMode)pay : DronePayloadMode.TracerCannon;

            int rs = save.GetInt("cfg.rateSys", (int)RateSystem);
            RateSystem = rs >= 0 && rs <= 2 ? (DroneRateSystem)rs : DroneRateSystem.Actual;
            MaxRateDeg = Math.Max(300, Math.Min(1200, save.GetInt("cfg.maxRate", 740)));
            CenterSensDeg = Math.Max(60, Math.Min(360, save.GetInt("cfg.centerSens", 180)));
            RateExpo = DroneMath.Clamp(save.GetFloat("cfg.rateExpo", 0.50f), 0.00f, 0.85f);
            ThrottleMid = DroneMath.Clamp(save.GetFloat("cfg.thrMid", 0.45f), 0.20f, 0.80f);
            ThrottleExpo = DroneMath.Clamp(save.GetFloat("cfg.thrExpo", 0.30f), 0.00f, 0.80f);
            PidStiffness = DroneMath.Clamp(save.GetFloat("cfg.pidStiff", 1.00f), 0.50f, 1.50f);
            AirmodeEnabled = save.GetBool("cfg.airmode", true);
            CameraUptiltDeg = Math.Max(0, Math.Min(60, save.GetInt("cfg.uptilt", 25)));
            CameraFovDeg = Math.Max(90, Math.Min(130, save.GetInt("cfg.fov", 105)));

            int lay = save.GetInt("cfg.layout", (int)ControllerLayout);
            ControllerLayout = lay == (int)DroneControllerLayout.Triggers ? DroneControllerLayout.Triggers : DroneControllerLayout.Mode2;
            int fm = save.GetInt("cfg.flightMode", (int)DefaultFlightMode);
            DefaultFlightMode = fm >= 0 && fm <= 2 ? (DroneFlightMode)fm : DroneFlightMode.Acro;
            int cm = save.GetInt("cfg.camera", (int)DefaultCameraMode);
            DefaultCameraMode = cm == (int)DroneCameraMode.Chase ? DroneCameraMode.Chase : DroneCameraMode.Fpv;
            ShowStickVisualizer = save.GetBool("cfg.sticks", true);
            int hud = save.GetInt("cfg.hud", (int)HudStyle);
            HudStyle = hud == (int)DroneHudStyle.BetaflightOsd ? DroneHudStyle.BetaflightOsd : DroneHudStyle.SimLab;
            WingmanEnabled = save.GetBool("cfg.wingman", false);
        }

        public void Write(SaveFile save)
        {
            if (save == null) return;
            save.SetInt("cfg.mode", (int)SessionMode);
            save.SetInt("cfg.track", (int)Track);
            save.SetInt("cfg.trainMod", TrainingModuleIndex);
            save.SetInt("cfg.tacMission", (int)TacticalMission);
            save.SetInt("cfg.delMission", (int)DeliveryMission);
            save.SetBool("cfg.tacNearby", MissionSpawnNearby);

            save.SetInt("cfg.airframe", (int)Airframe);
            save.SetFloat("cfg.propPitch", PropPitchInch);
            save.SetFloat("cfg.gravity", GravityScale);
            save.SetFloat("cfg.drag", AirDragScale);
            save.SetFloat("cfg.grip", AirGripScale);
            save.SetFloat("cfg.propwash", PropwashScale);
            save.SetBool("cfg.battSim", BatterySimEnabled);
            save.SetBool("cfg.propDmg", PropDamageEnabled);
            save.SetBool("cfg.wind", DynamicWindEnabled);
            save.SetInt("cfg.payload", (int)Payload);

            save.SetInt("cfg.rateSys", (int)RateSystem);
            save.SetInt("cfg.maxRate", MaxRateDeg);
            save.SetInt("cfg.centerSens", CenterSensDeg);
            save.SetFloat("cfg.rateExpo", RateExpo);
            save.SetFloat("cfg.thrMid", ThrottleMid);
            save.SetFloat("cfg.thrExpo", ThrottleExpo);
            save.SetFloat("cfg.pidStiff", PidStiffness);
            save.SetBool("cfg.airmode", AirmodeEnabled);
            save.SetInt("cfg.uptilt", CameraUptiltDeg);
            save.SetInt("cfg.fov", CameraFovDeg);

            save.SetInt("cfg.layout", (int)ControllerLayout);
            save.SetInt("cfg.flightMode", (int)DefaultFlightMode);
            save.SetInt("cfg.camera", (int)DefaultCameraMode);
            save.SetBool("cfg.sticks", ShowStickVisualizer);
            save.SetInt("cfg.hud", (int)HudStyle);
            save.SetBool("cfg.wingman", WingmanEnabled);
        }

        /// <summary>Reads MenuKey from GTA5DroneFPV.ini (defaults to F11).</summary>
        public static string ReadIniMenuKey(string iniPath)
        {
            if (string.IsNullOrEmpty(iniPath) || !File.Exists(iniPath)) return "F11";
            try
            {
                foreach (string raw in File.ReadAllLines(iniPath))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    if (k.Equals("MenuKey", StringComparison.OrdinalIgnoreCase) && v.Length > 0)
                        return v;
                }
            }
            catch { }
            return "F11";
        }
    }
}
