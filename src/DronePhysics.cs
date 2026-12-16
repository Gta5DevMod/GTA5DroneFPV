// GTA5DroneFPV - 240+ Hz 6-DoF rigid-body Euler FPV aerodynamic flight engine (pure C# 5).
// Synthesizes VelociDrone, The Zone, and Uncrashed aerodynamics:
// - Quaternion kinematics (zero gimbal lock on 360 backflips, frontflips, barrel rolls, split-S, powerloops, Matty flips)
// - Quad-X 4-motor mixer (M1-M4) with toggleable Betaflight Airmode
// - BLDC motor/prop spin-up lag + explicit Propeller Pitch & Blade Inertia model
// - Body-frame anisotropic Air Drag + Air Grip / Corner Bite + Frame Lift/Downforce
// - Ground Effect (<1.2m cushion) + Vortex-Ring Propwash turbulence
// - Real 1S/4S/6S LiPo electrical sim (toggleable ON/OFF) + optional Prop Damage
// - Betaflight PID rate loop (I-term Relax, filtered D-on-measurement, Feedforward)
// - Pre-Arm safety flags (ANGLE, BATT) + Turtle Mode (Flip Over After Crash)
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Globalization;

namespace GTA5DroneFPV
{
    public struct DroneControlInput
    {
        public float Throttle;         // -1..+1 (bottom..top)
        public float Yaw;              // -1..+1 (left..right, CW = +1)
        public float Pitch;            // -1..+1 (back/nose-up = -1, forward/nose-down = +1)
        public float Roll;             // -1..+1 (left = -1, right = +1)
        public float Overdrive;        // 0..1 realistic high-KV overdrive pursuit boost (LT / Shift)
        public float GimbalNudgeFwd;   // -1..+1 (Hold RB + D-pad Up/Down precision hover drift)
        public float GimbalNudgeRight; // -1..+1 (Hold RB + D-pad Right/Left precision hover drift)
    }

    public sealed class DronePhysics
    {
        public const float BaseGravity = 9.81f;
        public const float FixedSubDt = 1f / 240f;
        public const float MaxSignalRange = 650.0f;
        public const float SignalDropRange = 720.0f;
        public const float ArmHoldDuration = 0.65f;

        public DroneAirframeSpec Spec;
        public DroneSettings Config;

        public Vec3 Position;
        public Vec3 Velocity;
        public Quat Orientation;
        public Vec3 BodyOmega;              // rad/s in body frame [pitch, roll, yaw]

        public readonly float[] MotorOutput = new float[4]; // Live M1..M4 [0..1] after BLDC lag
        public readonly float[] PropHealth = new float[4];  // 1.0 = pristine, <1.0 = bent prop

        public DroneFlightMode FlightMode;
        public DroneCameraMode CameraMode;
        public float CameraUptiltDeg;
        public float CameraFovDeg;

        public bool Armed;
        public float ArmHoldSeconds;
        public float DisarmHoldSeconds;
        public float ArmedBannerSeconds;
        public string PreArmBlockReason;
        public bool TurtleActive;
        public float TurtleTimer;

        // Cruise / Speed Lock, Autonomous AI Target Follow, Overdrive Boost & Gimbal Look state
        public bool CruiseActive;
        public float CruiseTargetSpeed;     // m/s horizontal forward speed
        public float CruiseTargetAltZ;      // world Z altitude to hold
        public bool FollowActive;
        public Vec3 FollowTargetPos;
        public Vec3 FollowTargetVel;
        public float FollowStandoffDist;    // horizontal standoff behind target (m)
        public float FollowHeightOffset;    // altitude above target (m)
        public float OverdriveLevel;        // 0..1 smoothed pursuit overdrive boost
        public bool GimbalActive;
        public float GimbalYawDeg;          // -180..+180 pan
        public float GimbalPitchDeg;        // -90..+45 tilt relative to level/uptilt

        // Electrical telemetry (real 1S / 4S / 6S LiPo model)
        public float BatteryPercent;        // 0..100%
        public float CellVoltage;           // V per cell (4.20V -> 3.30V with load sag)
        public float PackVoltage;           // Cells * CellVoltage
        public float CurrentAmps;           // Live draw in Amps
        public float MahUsed;               // Cumulative mAh consumed
        public float ThrottleCommand;       // 0..1 mapped pilot throttle

        // Telemetry & RF link
        public float FlightSeconds;
        public float HeightAgl;
        public float PropwashLevel;         // 0..1 current turbulent wake intensity
        public float LinkQuality;           // 0..99%
        public int RssiDbm;                 // -35..-115 dBm
        public float SignalLostSeconds;
        public float StaticIntensity;       // 0..1 video glitch intensity
        public float LastImpactSpeed;
        public float CarriedCargoMassKg;    // Extra physical mass suspended on the Cargo Winch hook!
        public Vec3 CurrentWindWorld;       // Live 3D ambient wind + gust + thermal updraft vector (m/s) when DynamicWindEnabled

        // PID & wake internal state
        private Vec3 pidIntegral;
        private Vec3 prevBodyOmega;
        private Vec3 prevTargetOmega;
        private Vec3 dFiltered;
        private float propwashPhase;
        private float propDamageVibPhase;

        public DronePhysics()
        {
            Reset(Vec3.Zero, 0f, new DroneSettings(), true);
        }

        public void Reset(Vec3 startPos, float startHeadingDeg, DroneSettings settings, bool startArmed)
        {
            Config = settings ?? new DroneSettings();
            Spec = DroneAirframeSpec.For(Config.Airframe);
            FlightMode = Config.DefaultFlightMode;
            CameraMode = Config.DefaultCameraMode;
            CameraUptiltDeg = Config.CameraUptiltDeg;
            CameraFovDeg = Config.CameraFovDeg;

            Position = startPos;
            Velocity = Vec3.Zero;
            Orientation = Quat.FromGtaEuler(0f, 0f, DroneMath.NormalizeAngle(startHeadingDeg));
            BodyOmega = Vec3.Zero;
            pidIntegral = Vec3.Zero;
            prevBodyOmega = Vec3.Zero;
            prevTargetOmega = Vec3.Zero;
            dFiltered = Vec3.Zero;

            for (int i = 0; i < 4; i++)
            {
                MotorOutput[i] = startArmed ? Spec.MinIdle : 0f;
                PropHealth[i] = 1f;
            }

            Armed = startArmed;
            ArmHoldSeconds = 0f;
            DisarmHoldSeconds = 0f;
            ArmedBannerSeconds = 0f;
            PreArmBlockReason = null;
            TurtleActive = false;
            TurtleTimer = 0f;
            CruiseActive = false;
            CruiseTargetSpeed = 0f;
            CruiseTargetAltZ = startPos.Z;
            FollowActive = false;
            FollowTargetPos = Vec3.Zero;
            FollowTargetVel = Vec3.Zero;
            FollowStandoffDist = 8.0f;
            FollowHeightOffset = 5.0f;
            OverdriveLevel = 0f;
            GimbalActive = false;
            GimbalYawDeg = 0f;
            GimbalPitchDeg = 0f;

            BatteryPercent = 100f;
            CellVoltage = 4.20f;
            PackVoltage = Spec.Cells * CellVoltage;
            CurrentAmps = Spec.IdleAmps;
            MahUsed = 0f;
            ThrottleCommand = 0f;

            FlightSeconds = 0f;
            HeightAgl = 0.14f;
            PropwashLevel = 0f;
            LinkQuality = 99f;
            RssiDbm = -38;
            SignalLostSeconds = 0f;
            StaticIntensity = 0f;
            LastImpactSpeed = 0f;
            CarriedCargoMassKg = 0f;
        }

        /// <summary>Applies live menu tuning changes without resetting position or flight.</summary>
        public void SyncLiveSettings(DroneSettings settings)
        {
            if (settings == null) return;
            bool airframeChanged = Config == null || Config.Airframe != settings.Airframe;
            Config = settings;
            CameraUptiltDeg = settings.CameraUptiltDeg;
            CameraFovDeg = settings.CameraFovDeg;
            if (airframeChanged)
            {
                Spec = DroneAirframeSpec.For(settings.Airframe);
                PackVoltage = Spec.Cells * CellVoltage;
                pidIntegral = Vec3.Zero;
            }
            if (!settings.PropDamageEnabled)
            {
                for (int i = 0; i < 4; i++) PropHealth[i] = 1f;
            }
            if (!settings.BatterySimEnabled)
            {
                BatteryPercent = 100f;
                CellVoltage = 4.20f;
                PackVoltage = Spec.Cells * CellVoltage;
            }
        }

        public void RepairProps()
        {
            for (int i = 0; i < 4; i++) PropHealth[i] = 1f;
        }

        public void CycleFlightMode()
        {
            FlightMode = (DroneFlightMode)(((int)FlightMode + 1) % 3);
            pidIntegral = Vec3.Zero;
        }

        public void ToggleCameraMode()
        {
            CameraMode = CameraMode == DroneCameraMode.Fpv ? DroneCameraMode.Chase : DroneCameraMode.Fpv;
        }

        public Vec3 Right { get { return Orientation.Rotate(new Vec3(1f, 0f, 0f)); } }
        public Vec3 Forward { get { return Orientation.Rotate(new Vec3(0f, 1f, 0f)); } }
        public Vec3 Up { get { return Orientation.Rotate(new Vec3(0f, 0f, 1f)); } }

        public float EffectiveGravity { get { return BaseGravity * (Config != null ? Config.GravityScale : 1f); } }
        public float EffectiveMassKg
        {
            get
            {
                float extra = CarriedCargoMassKg > 0f ? CarriedCargoMassKg : 0f;
                if (Config != null && Config.Payload != DronePayloadMode.None)
                {
                    // Scale payload weight sensibly by airframe size so Whoops can still fly it!
                    extra += Spec.MassKg >= 0.45f ? 0.11f : Spec.MassKg >= 0.20f ? 0.04f : 0.004f;
                }
                return Spec.MassKg + extra;
            }
        }

        /// <summary>Applies subtle linear + pitch recoil kick when firing the FPV tracer cannon.</summary>
        public void ApplyRecoilImpulse(Vec3 aimWorldDir)
        {
            Vec3 d = aimWorldDir.Normalized();
            Velocity = Velocity - d * 0.35f;
            BodyOmega = BodyOmega + new Vec3(0.32f, 0f, 0f);
        }
        public float SpeedMph { get { return Velocity.Length() * 2.23694f; } }
        public bool IsInverted { get { return Up.Z < -0.25f; } }
        public bool HasBentProp
        {
            get { return PropHealth[0] < 0.98f || PropHealth[1] < 0.98f || PropHealth[2] < 0.98f || PropHealth[3] < 0.98f; }
        }
        public float MinPropHealth
        {
            get { return Math.Min(Math.Min(PropHealth[0], PropHealth[1]), Math.Min(PropHealth[2], PropHealth[3])); }
        }
        public bool BatteryLow { get { return Config.BatterySimEnabled && (CellVoltage <= 3.52f || BatteryPercent <= 15f); } }
        public bool BatteryDepleted { get { return Config.BatterySimEnabled && (BatteryPercent <= 0f || CellVoltage <= 3.22f); } }
        public bool SignalLost { get { return SignalLostSeconds >= 2.5f; } }

        public string FlightModeShort
        {
            get
            {
                if (FlightMode == DroneFlightMode.Acro) return "ACRO";
                if (FlightMode == DroneFlightMode.Horizon) return "HORIZON";
                return "ANGLE";
            }
        }

        public float ArmProgress
        {
            get { return DroneMath.Clamp(ArmHoldSeconds / ArmHoldDuration, 0f, 1f); }
        }

        /// <summary>Checks real Betaflight pre-arm safety conditions (only blocks if flipped sideways/inverted >56 deg or dead pack).</summary>
        public string CheckPreArmBlock()
        {
            if (BatteryDepleted) return "BATT";
            if (Up.Z < 0.55f) return "ANGLE";
            return null;
        }

        /// <summary>Betaflight stick-arming gesture: hold Left Stick DOWN + RIGHT for ArmHoldDuration.</summary>
        public bool UpdateArming(float stickUpDown, float stickLeftRight, float dt)
        {
            if (Armed) return false;
            if (dt <= 0f) return false;
            if (dt > 0.05f) dt = 0.05f;
            PreArmBlockReason = CheckPreArmBlock();
            if (PreArmBlockReason != null)
            {
                ArmHoldSeconds = 0f;
                return false;
            }
            if (stickUpDown <= -0.55f && stickLeftRight >= 0.55f)
            {
                ArmHoldSeconds += dt;
                if (ArmHoldSeconds >= ArmHoldDuration)
                {
                    Armed = true;
                    ArmHoldSeconds = 0f;
                    ArmedBannerSeconds = 1.4f;
                    pidIntegral = Vec3.Zero;
                    for (int i = 0; i < 4; i++) MotorOutput[i] = Spec.MinIdle;
                    return true;
                }
            }
            else
            {
                ArmHoldSeconds -= dt * 2.5f;
                if (ArmHoldSeconds < 0f) ArmHoldSeconds = 0f;
            }
            return false;
        }

        public void ForceArm()
        {
            Armed = true;
            ArmHoldSeconds = 0f;
            ArmedBannerSeconds = 1.2f;
            PreArmBlockReason = null;
            pidIntegral = Vec3.Zero;
            for (int i = 0; i < 4; i++) MotorOutput[i] = Spec.MinIdle;
        }

        public void Disarm()
        {
            Armed = false;
            ArmHoldSeconds = 0f;
            DisarmHoldSeconds = 0f;
            CruiseActive = false;
            FollowActive = false;
            OverdriveLevel = 0f;
            pidIntegral = Vec3.Zero;
        }

        /// <summary>Settles the quad flat on a supporting surface (e.g. a vehicle roof) while preserving heading, clearing PRE-ARM: ANGLE.</summary>
        public void LevelFlatOnSurface()
        {
            float p, r, y;
            Orientation.ToGtaEuler(out p, out r, out y);
            Orientation = Quat.FromGtaEuler(0f, 0f, y);
            BodyOmega = Vec3.Zero;
            PreArmBlockReason = CheckPreArmBlock();
        }

        /// <summary>True when a cargo winch hook is close enough to latch onto a pickup crate.</summary>
        public static bool CanHookCargo(Vec3 hookPos, Vec3 cratePos)
        {
            return Vec3.Distance(hookPos, cratePos) <= 2.5f;
        }

        /// <summary>Smoothly advances motorized cargo winch cable length between retracted (1.2m) and deployed (8.5m).</summary>
        public static float AdvanceWinchLength(float currentLenM, bool deployed, float dt)
        {
            float target = deployed ? 8.5f : 1.2f;
            float speed = 4.2f;
            float delta = target - currentLenM;
            float maxStep = speed * Math.Max(0f, dt);
            if (Math.Abs(delta) <= maxStep) return target;
            return currentLenM + (delta > 0f ? maxStep : -maxStep);
        }

        /// <summary>
        /// Computes exact ballistic CCIP impact coordinates for a dropped C4 charge falling under 9.81 m/s^2 gravity.
        /// Matches SpawnDroppedBomb() initial release velocity (vel.Z - 1.5 m/s).
        /// </summary>
        public static Vec3 PredictBombImpact(Vec3 dropPos, Vec3 droneVel, float surfaceZ, out float timeToImpactSec)
        {
            const float g = 9.81f;
            float h = dropPos.Z - surfaceZ;
            if (h <= 0.05f)
            {
                timeToImpactSec = 0f;
                return new Vec3(dropPos.X, dropPos.Y, surfaceZ);
            }
            float vz0 = droneVel.Z - 1.5f;
            float disc = vz0 * vz0 + 2f * g * h;
            float t = (vz0 + (float)Math.Sqrt(Math.Max(0f, disc))) / g;
            if (t < 0f) t = 0f;
            if (t > 8.0f) t = 8.0f;
            timeToImpactSec = t;
            return new Vec3(dropPos.X + droneVel.X * t, dropPos.Y + droneVel.Y * t, surfaceZ);
        }

        /// <summary>Projects a world XY delta into the quad's heading-up (nose-up) top-down radar frame.</summary>
        public static void WorldDeltaToRadarLocal(Vec3 delta, float headingDeg, out float rightM, out float fwdM)
        {
            double rad = headingDeg * Math.PI / 180.0;
            float fx = -(float)Math.Sin(rad);
            float fy = (float)Math.Cos(rad);
            float rx = fy;
            float ry = -fx;
            rightM = delta.X * rx + delta.Y * ry;
            fwdM = delta.X * fx + delta.Y * fy;
        }

        /// <summary>Betaflight stick-disarm gesture: hold Left Stick DOWN + LEFT for 0.60s.</summary>
        public bool UpdateStickDisarm(float stickUpDown, float stickLeftRight, float dt)
        {
            if (!Armed || dt <= 0f) return false;
            if (dt > 0.05f) dt = 0.05f;
            if (stickUpDown <= -0.60f && stickLeftRight <= -0.60f)
            {
                DisarmHoldSeconds += dt;
                if (DisarmHoldSeconds >= 0.60f)
                {
                    Disarm();
                    return true;
                }
            }
            else
            {
                DisarmHoldSeconds -= dt * 3.0f;
                if (DisarmHoldSeconds < 0f) DisarmHoldSeconds = 0f;
            }
            return false;
        }

        /// <summary>Toggles Cruise / Speed Lock, capturing current horizontal speed and altitude.</summary>
        public bool ToggleCruiseLock()
        {
            if (!Armed) { CruiseActive = false; return false; }
            if (CruiseActive)
            {
                CruiseActive = false;
                return false;
            }
            Vec3 horiz = new Vec3(Velocity.X, Velocity.Y, 0f);
            CruiseTargetSpeed = DroneMath.Clamp(horiz.Length(), 0f, 42f);
            CruiseTargetAltZ = Position.Z;
            CruiseActive = true;
            return true;
        }

        public void CancelCruiseLock()
        {
            CruiseActive = false;
        }

        /// <summary>Updates autonomous AI Target Follow coordinates &amp; velocity (called each frame while locked).</summary>
        public void SetFollowTarget(Vec3 targetPos, Vec3 targetVel, float standoffDist, float heightOffset)
        {
            if (!Armed) { FollowActive = false; return; }
            CruiseActive = false;
            FollowActive = true;
            FollowTargetPos = targetPos;
            FollowTargetVel = targetVel;
            FollowStandoffDist = DroneMath.Clamp(standoffDist, 4.0f, 22.0f);
            FollowHeightOffset = DroneMath.Clamp(heightOffset, 2.5f, 28.0f);
        }

        public void CancelFollow()
        {
            FollowActive = false;
        }

        /// <summary>Updates camera gimbal pan/tilt angles while holding RB / V (scales smoothly when optically zoomed).</summary>
        public void UpdateGimbalLook(float panInput, float tiltInput, float dt, float zoomFactor)
        {
            GimbalActive = true;
            float sensScale = zoomFactor > 1.05f ? (1f / (float)Math.Sqrt(zoomFactor)) : 1f;
            GimbalYawDeg = DroneMath.Clamp(GimbalYawDeg - panInput * 135f * sensScale * dt, -180f, 180f);
            GimbalPitchDeg = DroneMath.Clamp(GimbalPitchDeg + tiltInput * 115f * sensScale * dt, -90f - CameraUptiltDeg, 45f - CameraUptiltDeg);
        }

        public void UpdateGimbalLook(float panInput, float tiltInput, float dt)
        {
            UpdateGimbalLook(panInput, tiltInput, dt, 1f);
        }

        /// <summary>Computes optical telephoto FOV (deg) for a given base FPV FOV and zoom multiplier (1x/2x/4x/8x).</summary>
        public static float ComputeZoomedFov(float baseFovDeg, float zoomMultiplier, float overdriveLevel)
        {
            float z = zoomMultiplier < 1f ? 1f : zoomMultiplier;
            float baseTarget = z > 1.05f ? (baseFovDeg / z) : (baseFovDeg + overdriveLevel * 15f);
            return DroneMath.Clamp(baseTarget, 12f, 145f);
        }

        public void ResetGimbalLook()
        {
            GimbalActive = false;
            GimbalYawDeg = 0f;
            GimbalPitchDeg = 0f;
        }

        /// <summary>Returns the live FPV camera orientation including CameraUptilt and any active Gimbal Pan/Tilt.</summary>
        public Quat GetCameraOrientation()
        {
            Quat q = Orientation;
            if (GimbalActive && (Math.Abs(GimbalYawDeg) > 0.01f || Math.Abs(GimbalPitchDeg) > 0.01f))
            {
                Quat yawQ = Quat.FromAxisAngle(new Vec3(0f, 0f, 1f), GimbalYawDeg * DroneMath.Deg2Rad);
                Quat pitchQ = Quat.FromAxisAngle(new Vec3(1f, 0f, 0f), (CameraUptiltDeg + GimbalPitchDeg) * DroneMath.Deg2Rad);
                return Quat.Multiply(Quat.Multiply(q, yawQ), pitchQ).Normalized();
            }
            return Quat.Multiply(q, Quat.FromAxisAngle(new Vec3(1f, 0f, 0f), CameraUptiltDeg * DroneMath.Deg2Rad)).Normalized();
        }

        /// <summary>
        /// Triggers Unstick / Turtle Flip when upside down, tilted on its side, or wedged (works armed or disarmed!).
        /// </summary>
        public bool TriggerTurtleMode()
        {
            if (TurtleActive) return false;
            // Allow flipping whenever inverted, tilted > ~15 deg, or nearly stopped/stuck near ground
            bool needsFlip = IsInverted || Up.Z < 0.96f || (HeightAgl < 0.6f && Velocity.Length() < 2.5f);
            if (!needsFlip) return false;
            CruiseActive = false;
            TurtleActive = true;
            TurtleTimer = 0.42f;
            Velocity = new Vec3(Velocity.X * 0.15f, Velocity.Y * 0.15f, 3.0f);
            BodyOmega = new Vec3(0f, IsInverted ? 13.5f : 7.5f, 0f);
            return true;
        }

        /// <summary>Advances the full 6-DoF quadcopter simulation using fixed 240+ Hz sub-steps.</summary>
        public void Step(DroneControlInput input, float dt)
        {
            if (dt <= 0f) return;
            if (dt > 0.05f) dt = 0.05f;

            if (ArmedBannerSeconds > 0f)
            {
                ArmedBannerSeconds -= dt;
                if (ArmedBannerSeconds < 0f) ArmedBannerSeconds = 0f;
            }
            StaticIntensity -= dt * 1.8f;
            if (StaticIntensity < 0f) StaticIntensity = 0f;

            int steps = (int)Math.Ceiling(dt / FixedSubDt);
            if (steps < 1) steps = 1;
            if (steps > 16) steps = 16;
            float subDt = dt / steps;

            for (int s = 0; s < steps; s++)
            {
                StepSub(input, subDt);
            }
        }

        private void StepSub(DroneControlInput input, float dt)
        {
            float gravity = EffectiveGravity;

            // Turtle Mode physical flip-over while disarmed
            if (TurtleActive)
            {
                TurtleTimer -= dt;
                IntegrateOrientation(BodyOmega, dt);
                Velocity = Velocity + new Vec3(0f, 0f, -gravity) * dt;
                Position = Position + Velocity * dt;
                if (Up.Z > 0.85f || TurtleTimer <= 0f)
                {
                    TurtleActive = false;
                    BodyOmega = Vec3.Zero;
                    Velocity = Vec3.Zero;
                    float p, r, y;
                    Orientation.ToGtaEuler(out p, out r, out y);
                    Orientation = Quat.FromGtaEuler(0f, 0f, y);
                }
                return;
            }

            if (!Armed || BatteryDepleted)
            {
                if (BatteryDepleted) Armed = false;
                float spinDown = 1f - (float)Math.Exp(-dt / 0.09f);
                for (int i = 0; i < 4; i++) MotorOutput[i] += (0f - MotorOutput[i]) * spinDown;
                ThrottleCommand = 0f;
                CurrentAmps = Spec.IdleAmps;
                UpdateBattery(dt);

                bool onGround = HeightAgl <= 0.18f;
                if (onGround)
                {
                    // Realistic ground skidding friction so a disarmed quad stops crisply instead of sliding on ice!
                    float hSpeed = (float)Math.Sqrt(Velocity.X * Velocity.X + Velocity.Y * Velocity.Y);
                    if (hSpeed > 0.10f)
                    {
                        float damp = (float)Math.Exp(-dt * 9.5f);
                        float newSpeed = Math.Max(0f, hSpeed * damp - 14.0f * dt);
                        float scale = newSpeed / hSpeed;
                        Velocity = new Vec3(Velocity.X * scale, Velocity.Y * scale, Math.Max(0f, Velocity.Z));
                    }
                    else
                    {
                        Velocity = new Vec3(0f, 0f, Math.Max(0f, Velocity.Z));
                    }
                    if (Velocity.Z > 0f)
                        Velocity = new Vec3(Velocity.X, Velocity.Y, Velocity.Z - gravity * dt);
                    Position = Position + Velocity * dt;
                    BodyOmega = BodyOmega * (float)Math.Exp(-dt * 12.0f);
                    if (BodyOmega.LengthSq() < 0.002f) BodyOmega = Vec3.Zero;
                    else IntegrateOrientation(BodyOmega, dt);
                    // Naturally settle an upright disarmed quad flat onto its 4 feet so hills/tilts never trap re-arming!
                    if (Up.Z > 0.35f && Up.Z < 0.998f)
                    {
                        float ep, er, ey;
                        Orientation.ToGtaEuler(out ep, out er, out ey);
                        Quat flatQ = Quat.FromGtaEuler(0f, 0f, ey);
                        float settleAlpha = DroneMath.Clamp(dt * 9.0f, 0f, 1f);
                        Orientation = Quat.Slerp(Orientation, flatQ, settleAlpha).Normalized();
                    }
                }
                else
                {
                    float airDamp = (float)Math.Exp(-dt * 0.65f);
                    Velocity = new Vec3(Velocity.X * airDamp, Velocity.Y * airDamp, Velocity.Z * airDamp - gravity * dt);
                    Position = Position + Velocity * dt;
                    BodyOmega = BodyOmega * (1f - 1.8f * dt);
                    IntegrateOrientation(BodyOmega, dt);
                }
                return;
            }

            FlightSeconds += dt;

            // Smooth realistic Overdrive / Pursuit Boost ramp (0..1) when holding LT / Shift
            float targetOd = DroneMath.Clamp(input.Overdrive, 0f, 1f);
            float odAlpha = 1f - (float)Math.Exp(-dt / 0.14f);
            OverdriveLevel += (targetOd - OverdriveLevel) * odAlpha;
            if (OverdriveLevel < 0.005f) OverdriveLevel = 0f;

            // Propeller pitch ratio relative to this airframe's baseline prop
            float pitchRatio = DroneMath.Clamp(Config.PropPitchInch / Spec.DefaultPropPitch, 0.72f, 1.32f);

            // 1. Pilot throttle mapping with Betaflight Throttle Mid & Expo (plus Follow / Cruise / Gimbal auto-stabilize!)
            float hoverU = (float)Math.Sqrt(DroneMath.Clamp((EffectiveMassKg * gravity) / Spec.TotalMaxThrust, 0.05f, 0.85f));
            bool autoStabilize = FollowActive || CruiseActive || GimbalActive;
            float rawThr = DroneMath.Clamp(input.Throttle, -1f, 1f);
            float thrCmd;
            if (autoStabilize)
            {
                float desVz;
                if (FollowActive)
                {
                    float desiredZ = FollowTargetPos.Z + FollowHeightOffset;
                    desVz = DroneMath.Clamp((desiredZ - Position.Z) * 2.8f + FollowTargetVel.Z, -10f, 10f);
                }
                else if (CruiseActive)
                {
                    if (Math.Abs(rawThr) > 0.12f)
                        CruiseTargetAltZ += rawThr * 6.5f * dt;
                    desVz = DroneMath.Clamp((CruiseTargetAltZ - Position.Z) * 1.8f, -6f, 6f);
                }
                else
                {
                    desVz = Math.Abs(rawThr) > 0.12f ? rawThr * 6f : 0f;
                }
                float upZ = Up.Z > 0.35f ? Up.Z : 0.35f;
                float dragLiftComp = FollowActive ? DroneMath.Clamp(Velocity.Length() * 0.0075f, 0f, 0.22f) : 0f;
                float tiltHover = DroneMath.Clamp(hoverU / (float)Math.Sqrt(upZ) + dragLiftComp, 0.10f, FollowActive ? 0.96f : 0.88f);
                float vzGain = FollowActive ? 0.18f : 0.09f;
                float vzAssist = DroneMath.Clamp((desVz - Velocity.Z) * vzGain, -0.32f, FollowActive ? 0.55f : 0.34f);
                thrCmd = tiltHover + vzAssist;
            }
            else if (FlightMode == DroneFlightMode.Angle)
            {
                float upZ = Up.Z > 0.45f ? Up.Z : 0.45f;
                float tiltHover = DroneMath.Clamp(hoverU / (float)Math.Sqrt(upZ), 0.10f, 0.82f);
                float vzAssist = DroneMath.Clamp(-Velocity.Z * 0.055f, -0.18f, 0.18f);
                if (rawThr >= 0f) thrCmd = tiltHover + rawThr * (1f - tiltHover) + vzAssist * (1f - rawThr);
                else thrCmd = tiltHover * (1f + rawThr);
            }
            else
            {
                // Map self-centering stick (-1..+1) -> (0..1) where 0.0 aligns cleanly near hover, then apply BF Throttle Mid/Expo
                float zeroToOne = (rawThr + 1f) * 0.5f;
                // Anchor raw stick 0.5 (centered stick) close to hoverU * 0.94 so gamepads don't skyrocket when released
                float shaped = DroneRatesMath.ApplyThrottleMidExpo(zeroToOne, Config.ThrottleMid, Config.ThrottleExpo);
                // Blend lower half around hover point while preserving full 0..1 authority
                float centerBias = hoverU * 0.94f;
                if (zeroToOne <= 0.5f)
                    thrCmd = (shaped / Math.Max(0.05f, DroneRatesMath.ApplyThrottleMidExpo(0.5f, Config.ThrottleMid, Config.ThrottleExpo))) * centerBias;
                else
                {
                    float midOut = DroneRatesMath.ApplyThrottleMidExpo(0.5f, Config.ThrottleMid, Config.ThrottleExpo);
                    float frac = (shaped - midOut) / Math.Max(0.05f, 1f - midOut);
                    thrCmd = centerBias + frac * (1f - centerBias);
                }
            }
            ThrottleCommand = DroneMath.Clamp(thrCmd, 0f, 1f);

            // 2. Target angular velocity (rad/s) from selected Rate System (Actual / Betaflight / KISS) & Flight Mode
            float yawMax = Math.Max(220f, Config.MaxRateDeg * 0.82f);
            float yawCenter = Math.Max(50f, Config.CenterSensDeg * 0.88f);
            float acroPitch = -DroneRatesMath.ComputeRateDegPerSec(Config.RateSystem, input.Pitch, Config.CenterSensDeg, Config.MaxRateDeg, Config.RateExpo) * DroneMath.Deg2Rad;
            float acroRoll  =  DroneRatesMath.ComputeRateDegPerSec(Config.RateSystem, input.Roll,  Config.CenterSensDeg, Config.MaxRateDeg, Config.RateExpo) * DroneMath.Deg2Rad;
            float acroYaw   = -DroneRatesMath.ComputeRateDegPerSec(Config.RateSystem, input.Yaw,   yawCenter,            yawMax,            Config.RateExpo * 0.85f) * DroneMath.Deg2Rad;

            Vec3 targetOmega;
            if (autoStabilize)
            {
                // Hold smooth forward pitch for Follow Target, CruiseTargetSpeed, or level hover while Gimbal Look is active
                Vec3 fwdHoriz = new Vec3(Forward.X, Forward.Y, 0f);
                if (fwdHoriz.LengthSq() < 0.01f) fwdHoriz = new Vec3(0f, 1f, 0f);
                else fwdHoriz = fwdHoriz.Normalized();
                Vec3 rightHoriz = new Vec3(fwdHoriz.Y, -fwdHoriz.X, 0f);

                float curFwdSpeed = Vec3.Dot(Velocity, fwdHoriz);
                float curLatSpeed = Vec3.Dot(Velocity, rightHoriz);

                float desPitchRad = 0f;
                float desRollRad = 0f;
                float yawCmd = acroYaw;

                if (FollowActive)
                {
                    // Compute desired chase point behind moving target (or standoff along current line if stationary)
                    Vec3 toTgtHoriz = new Vec3(FollowTargetPos.X - Position.X, FollowTargetPos.Y - Position.Y, 0f);
                    float distHoriz = toTgtHoriz.Length();
                    Vec3 tgtVelHoriz = new Vec3(FollowTargetVel.X, FollowTargetVel.Y, 0f);
                    float tgtSpeed = tgtVelHoriz.Length();

                    Vec3 behindDir;
                    if (tgtSpeed > 2.2f)
                        behindDir = (-tgtVelHoriz).Normalized();
                    else if (distHoriz > 0.5f)
                        behindDir = (-toTgtHoriz).Normalized();
                    else
                        behindDir = -fwdHoriz;

                    Vec3 desiredPos = new Vec3(
                        FollowTargetPos.X + behindDir.X * FollowStandoffDist,
                        FollowTargetPos.Y + behindDir.Y * FollowStandoffDist,
                        FollowTargetPos.Z + FollowHeightOffset);

                    Vec3 posErrHoriz = new Vec3(desiredPos.X - Position.X, desiredPos.Y - Position.Y, 0f);
                    // Feedforward target velocity + responsive chase velocity (up to 42 m/s normal, 97 m/s ~ 217 MPH in Overdrive!)
                    float followGain = 1.45f + 1.50f * OverdriveLevel;
                    float maxFollowSpeed = 42f + 55f * OverdriveLevel;
                    Vec3 desVelHoriz = new Vec3(
                        FollowTargetVel.X + posErrHoriz.X * followGain,
                        FollowTargetVel.Y + posErrHoriz.Y * followGain,
                        0f);
                    float desSpeed = desVelHoriz.Length();
                    if (desSpeed > maxFollowSpeed) desVelHoriz = desVelHoriz * (maxFollowSpeed / desSpeed);

                    float desFwd = Vec3.Dot(desVelHoriz, fwdHoriz);
                    float desLat = Vec3.Dot(desVelHoriz, rightHoriz);
                    float errFwd = desFwd - curFwdSpeed;
                    float errLat = desLat - curLatSpeed;

                    // Keep altitude authority priority: limit extreme pitch if currently below target overwatch height
                    float altLow = (FollowTargetPos.Z + FollowHeightOffset) - Position.Z;
                    float maxChaseTilt = altLow > 1.0f ? 0.82f : 1.00f;
                    desPitchRad = -DroneMath.Clamp(errFwd * 0.095f + desFwd * 0.030f, -0.78f, maxChaseTilt);
                    desRollRad = DroneMath.Clamp(errLat * 0.095f + desLat * 0.025f, -0.82f, 0.82f);

                    // Auto-yaw smoothly to keep the locked target dead-center in front of the quad!
                    if (distHoriz > 0.8f)
                    {
                        float tgtYawDeg = (float)(Math.Atan2(-toTgtHoriz.X, toTgtHoriz.Y) * 180.0 / Math.PI);
                        float myYawDeg = (float)(Math.Atan2(-fwdHoriz.X, fwdHoriz.Y) * 180.0 / Math.PI);
                        float yawErrDeg = DroneMath.NormalizeAngle(tgtYawDeg - myYawDeg);
                        yawCmd = DroneMath.Clamp(yawErrDeg * DroneMath.Deg2Rad * 3.4f, -4.5f, 4.5f);
                    }
                }
                else if (CruiseActive)
                {
                    if (GimbalActive && Math.Abs(input.GimbalNudgeFwd) > 0.05f)
                        CruiseTargetSpeed = DroneMath.Clamp(CruiseTargetSpeed + input.GimbalNudgeFwd * 8.0f * dt, 0f, 42f);
                    float speedErr = CruiseTargetSpeed - curFwdSpeed;
                    desPitchRad = -DroneMath.Clamp(speedErr * 0.055f + CruiseTargetSpeed * 0.022f, -0.45f, 0.78f);
                    float pilotRollNudge = GimbalActive
                        ? DroneMath.Clamp(input.GimbalNudgeRight, -1f, 1f) * 0.30f
                        : DroneMath.Clamp(input.Roll, -1f, 1f) * 0.45f;
                    desRollRad = DroneMath.Clamp(pilotRollNudge - curLatSpeed * 0.04f, -0.55f, 0.55f);
                }
                else
                {
                    // Precision D-pad hover micro-thruster while holding RB Gimbal Look (or dead-steady hover when released!)
                    float desFwd = DroneMath.Clamp(input.GimbalNudgeFwd, -1f, 1f) * 6.5f;
                    float desLat = DroneMath.Clamp(input.GimbalNudgeRight, -1f, 1f) * 6.5f;
                    desPitchRad = -DroneMath.Clamp((desFwd - curFwdSpeed) * 0.085f, -0.35f, 0.35f);
                    desRollRad = DroneMath.Clamp((desLat - curLatSpeed) * 0.085f, -0.35f, 0.35f);
                }

                Vec3 downBody = Orientation.InverseRotate(new Vec3(0f, 0f, -1f));
                float sp = (float)Math.Sin(desPitchRad), cp = (float)Math.Cos(desPitchRad);
                float sr = (float)Math.Sin(desRollRad), cr = (float)Math.Cos(desRollRad);
                Vec3 desDown = new Vec3(sr * cp, -sp, -cr * cp).Normalized();
                Vec3 levelErr = Vec3.Cross(desDown, downBody);
                if (Vec3.Dot(desDown, downBody) < -0.6f && levelErr.LengthSq() < 0.04f)
                    levelErr = new Vec3(0f, 1f, 0f);
                float levelGain = 8.4f;
                targetOmega = new Vec3(
                    DroneMath.Clamp(levelErr.X * levelGain, -8.5f, 8.5f),
                    DroneMath.Clamp(levelErr.Y * levelGain, -8.5f, 8.5f),
                    yawCmd);
            }
            else if (FlightMode == DroneFlightMode.Acro)
            {
                targetOmega = new Vec3(acroPitch, acroRoll, acroYaw);
            }
            else
            {
                float maxAngleRad = 52f * DroneMath.Deg2Rad;
                float desPitch = -DroneMath.Clamp(input.Pitch, -1f, 1f) * maxAngleRad;
                float desRoll = DroneMath.Clamp(input.Roll, -1f, 1f) * maxAngleRad;

                Vec3 downBody = Orientation.InverseRotate(new Vec3(0f, 0f, -1f));
                float sp = (float)Math.Sin(desPitch), cp = (float)Math.Cos(desPitch);
                float sr = (float)Math.Sin(desRoll), cr = (float)Math.Cos(desRoll);
                Vec3 desDown = new Vec3(sr * cp, -sp, -cr * cp).Normalized();

                Vec3 levelErr = Vec3.Cross(desDown, downBody);
                if (Vec3.Dot(desDown, downBody) < -0.6f && levelErr.LengthSq() < 0.04f)
                    levelErr = new Vec3(0f, 1f, 0f);
                float levelGain = 8.2f;
                float anglePitch = DroneMath.Clamp(levelErr.X * levelGain, -8.5f, 8.5f);
                float angleRoll = DroneMath.Clamp(levelErr.Y * levelGain, -8.5f, 8.5f);

                if (FlightMode == DroneFlightMode.Angle)
                {
                    targetOmega = new Vec3(anglePitch, angleRoll, acroYaw);
                }
                else
                {
                    float stickMag = Math.Max(Math.Abs(input.Pitch), Math.Abs(input.Roll));
                    float blend = DroneMath.Clamp((stickMag - 0.50f) / 0.30f, 0f, 1f);
                    if (Up.Z < 0.1f && stickMag > 0.25f) blend = 1f;
                    targetOmega = new Vec3(
                        anglePitch * (1f - blend) + acroPitch * blend,
                        angleRoll * (1f - blend) + acroRoll * blend,
                        acroYaw);
                }
            }

            // 3. Real Betaflight PID Rate Loop (I-term Relax + filtered D-on-measurement + Feedforward)
            float stiff = DroneMath.Clamp(Config.PidStiffness, 0.50f, 1.50f);
            Vec3 error = targetOmega - BodyOmega;

            float relaxP = DroneMath.Clamp(1f - Math.Max(Math.Abs(targetOmega.X), Math.Abs(BodyOmega.X)) / 2.2f, 0f, 1f);
            float relaxR = DroneMath.Clamp(1f - Math.Max(Math.Abs(targetOmega.Y), Math.Abs(BodyOmega.Y)) / 2.2f, 0f, 1f);
            float relaxY = DroneMath.Clamp(1f - Math.Max(Math.Abs(targetOmega.Z), Math.Abs(BodyOmega.Z)) / 2.0f, 0f, 1f);
            pidIntegral.X = DroneMath.Clamp(pidIntegral.X + error.X * dt * relaxP, -0.35f, 0.35f);
            pidIntegral.Y = DroneMath.Clamp(pidIntegral.Y + error.Y * dt * relaxR, -0.35f, 0.35f);
            pidIntegral.Z = DroneMath.Clamp(pidIntegral.Z + error.Z * dt * relaxY, -0.35f, 0.35f);

            Vec3 dRaw = (BodyOmega - prevBodyOmega) * (1f / dt);
            float dAlpha = DroneMath.Clamp(dt / (dt + 0.0045f), 0f, 1f);
            dFiltered = dFiltered + (dRaw - dFiltered) * dAlpha;
            prevBodyOmega = BodyOmega;

            Vec3 ff = (targetOmega - prevTargetOmega) * (1f / dt);
            prevTargetOmega = targetOmega;

            float uPitch = DroneMath.Clamp(stiff * (Spec.PidKp.X * error.X + Spec.PidKi.X * pidIntegral.X - Spec.PidKd.X * dFiltered.X + Spec.PidKff.X * ff.X), -0.85f, 0.85f);
            float uRoll  = DroneMath.Clamp(stiff * (Spec.PidKp.Y * error.Y + Spec.PidKi.Y * pidIntegral.Y - Spec.PidKd.Y * dFiltered.Y + Spec.PidKff.Y * ff.Y), -0.85f, 0.85f);
            float uYaw   = DroneMath.Clamp(stiff * (Spec.PidKp.Z * error.Z + Spec.PidKi.Z * pidIntegral.Z - Spec.PidKd.Z * dFiltered.Z + Spec.PidKff.Z * ff.Z), -0.65f, 0.65f);

            // 4. Quad-X Motor Mixer + Toggleable Betaflight Airmode
            // M1: Rear-Right (CW), M2: Front-Right (CCW), M3: Rear-Left (CCW), M4: Front-Left (CW)
            float m1 = -uRoll - uPitch + uYaw;
            float m2 = -uRoll + uPitch - uYaw;
            float m3 = +uRoll - uPitch - uYaw;
            float m4 = +uRoll + uPitch + uYaw;

            float effThr = ThrottleCommand;
            if (Config.AirmodeEnabled)
            {
                float mixMin = Math.Min(Math.Min(m1, m2), Math.Min(m3, m4));
                float mixMax = Math.Max(Math.Max(m1, m2), Math.Max(m3, m4));
                float range = mixMax - mixMin;
                float avail = 1.0f - Spec.MinIdle;
                if (range > avail && range > 1e-5f)
                {
                    float scale = avail / range;
                    m1 *= scale; m2 *= scale; m3 *= scale; m4 *= scale;
                    mixMin *= scale; mixMax *= scale;
                }
                if (effThr + mixMin < Spec.MinIdle) effThr = Spec.MinIdle - mixMin;
                if (effThr + mixMax > 1.0f) effThr = 1.0f - mixMax;
            }
            else if (effThr < 0.08f)
            {
                // Without Airmode: attitude authority scales down near zero throttle (authentic Betaflight behavior)
                float lowScale = DroneMath.Clamp(effThr / 0.08f, 0.15f, 1f);
                m1 *= lowScale; m2 *= lowScale; m3 *= lowScale; m4 *= lowScale;
            }

            float t1 = DroneMath.Clamp(effThr + m1, Spec.MinIdle, 1f);
            float t2 = DroneMath.Clamp(effThr + m2, Spec.MinIdle, 1f);
            float t3 = DroneMath.Clamp(effThr + m3, Spec.MinIdle, 1f);
            float t4 = DroneMath.Clamp(effThr + m4, Spec.MinIdle, 1f);

            // 5. BLDC Motor & Prop Blade Inertia Spin-Up Lag (explicitly scales with Prop Pitch!)
            float effectiveTau = Spec.MotorTauSec * (0.80f + 0.20f * pitchRatio * pitchRatio);
            float mAlpha = 1f - (float)Math.Exp(-dt / effectiveTau);
            MotorOutput[0] += (t1 - MotorOutput[0]) * mAlpha;
            MotorOutput[1] += (t2 - MotorOutput[1]) * mAlpha;
            MotorOutput[2] += (t3 - MotorOutput[2]) * mAlpha;
            MotorOutput[3] += (t4 - MotorOutput[3]) * mAlpha;

            // 6. Aerodynamics: Voltage Scaling, Ground Effect, Explicit Prop Pitch Inflow & High-Output Overdrive Boost
            float voltFactor = Config.BatterySimEnabled ? DroneMath.Clamp(CellVoltage / 3.85f, 0.72f, 1.08f) : 1.04f;
            float overdriveThrustMult = 1f + 1.40f * OverdriveLevel;
            float groundEffect = 1f;
            if (HeightAgl >= 0f && HeightAgl < 1.2f && Up.Z > 0.35f)
            {
                float ge = 1f - HeightAgl / 1.2f;
                groundEffect = 1f + 0.20f * ge * ge;
            }

            Vec3 vBody = Orientation.InverseRotate(Velocity);
            // Higher prop pitch & Overdrive sustain thrust to 200+ MPH ballistic pursuit speeds!
            float pitchSpeedMps = 42f * pitchRatio * (1f + 1.65f * OverdriveLevel);
            float inflowFactor = DroneMath.Clamp(1f - (vBody.Z / pitchSpeedMps) * 0.28f, 0.76f, 1.10f);

            float thrustEnv = voltFactor * groundEffect * inflowFactor * overdriveThrustMult;
            float f1 = MotorThrust(0, thrustEnv, pitchRatio);
            float f2 = MotorThrust(1, thrustEnv, pitchRatio);
            float f3 = MotorThrust(2, thrustEnv, pitchRatio);
            float f4 = MotorThrust(3, thrustEnv, pitchRatio);

            // Vortex-ring Propwash turbulence when dropping into own wake
            float horizSpeed = (float)Math.Sqrt(Velocity.X * Velocity.X + Velocity.Y * Velocity.Y);
            float descentWake = (-Velocity.Z - 2.3f) / 9.5f;
            float wakeRatio = DroneMath.Clamp(descentWake, 0f, 1f) * DroneMath.Clamp(1f - horizSpeed / 12.5f, 0f, 1f) * DroneMath.Clamp(Up.Z, 0f, 1f);
            PropwashLevel = DroneMath.Clamp(wakeRatio * (0.25f + 0.75f * ThrottleCommand) * Config.PropwashScale, 0f, 1f);
            Vec3 propwashTorque = Vec3.Zero;
            if (PropwashLevel > 0.02f)
            {
                propwashPhase += dt * 44f;
                float amp = PropwashLevel * Spec.ArmLengthM * Spec.MaxThrustPerMotor * 0.18f;
                propwashTorque = new Vec3(
                    (float)Math.Sin(propwashPhase * 1.13f) * amp,
                    (float)Math.Cos(propwashPhase * 1.47f) * amp,
                    (float)Math.Sin(propwashPhase * 0.73f) * amp * 0.25f);
            }

            // Bent-prop high-frequency vibration torque when prop damage is active
            Vec3 damageTorque = Vec3.Zero;
            if (Config.PropDamageEnabled && HasBentProp)
            {
                propDamageVibPhase += dt * 95f;
                float dmg = 1f - MinPropHealth;
                float vibAmp = dmg * Spec.ArmLengthM * Spec.MaxThrustPerMotor * 0.10f * (0.3f + ThrottleCommand);
                damageTorque = new Vec3(
                    (float)Math.Sin(propDamageVibPhase) * vibAmp,
                    (float)Math.Cos(propDamageVibPhase * 1.31f) * vibAmp,
                    0f);
            }

            // 7. Rigid-Body Euler Rotational Equations: J * omega_dot = tau - omega x (J * omega)
            float L = Spec.ArmLengthM;
            float kq = Spec.YawTorqueCoeff;
            Vec3 tauMotors = new Vec3(
                L * ((f2 + f4) - (f1 + f3)),        // Pitch (+X = nose up)
                L * ((f3 + f4) - (f1 + f2)),        // Roll (+Y = right wing down)
                kq * ((f1 + f4) - (f2 + f3)) * 6.6f // Yaw (+Z = CCW/left)
            );
            Vec3 tauAeroDamp = new Vec3(
                -BodyOmega.X * Spec.Inertia.X * 1.85f,
                -BodyOmega.Y * Spec.Inertia.Y * 1.85f,
                -BodyOmega.Z * Spec.Inertia.Z * 2.25f);
            Vec3 jOmega = new Vec3(Spec.Inertia.X * BodyOmega.X, Spec.Inertia.Y * BodyOmega.Y, Spec.Inertia.Z * BodyOmega.Z);
            Vec3 gyroscopic = Vec3.Cross(BodyOmega, jOmega);
            Vec3 netTorque = tauMotors + tauAeroDamp + propwashTorque + damageTorque - gyroscopic;

            Vec3 omegaDot = new Vec3(
                netTorque.X / Spec.Inertia.X,
                netTorque.Y / Spec.Inertia.Y,
                netTorque.Z / Spec.Inertia.Z);
            BodyOmega = BodyOmega + omegaDot * dt;
            IntegrateOrientation(BodyOmega, dt);

            // 8. Linear Rigid-Body Equations:
            //    Thrust + Anisotropic Drag + Air Grip (Corner Bite H-force) + Frame Lift/Downforce + Gravity
            float totalThrust = f1 + f2 + f3 + f4;
            // Subtle propwash thrust flutter in deep vortex ring
            if (PropwashLevel > 0.1f)
                totalThrust *= 1f - 0.08f * PropwashLevel * (0.5f + 0.5f * (float)Math.Sin(propwashPhase * 1.9f));

            Vec3 thrustWorld = Orientation.Rotate(new Vec3(0f, 0f, totalThrust));
            // Forward pursuit afterburner along live FPV crosshair when squeezing LT (real 3.5G rocket takeoff!)
            if (OverdriveLevel > 0.01f && !FollowActive && !GimbalActive)
            {
                Vec3 aimFwd = GetCameraOrientation().Rotate(new Vec3(0f, 1f, 0f)).Normalized();
                thrustWorld = thrustWorld + aimFwd * (34.0f * OverdriveLevel * EffectiveMassKg);
            }

            // 8a. Dynamic Wind & Thermal Updrafts (OFF by default; toggleable in Quad & Physics)
            Vec3 vAirBody = vBody;
            if (Config.DynamicWindEnabled && HeightAgl > 0.25f)
            {
                CurrentWindWorld = ComputeDynamicWind(Position, FlightSeconds);
                vAirBody = Orientation.Conjugate().Rotate(Velocity - CurrentWindWorld);
            }
            else
            {
                CurrentWindWorld = Vec3.Zero;
            }

            // 8b. Body-frame anisotropic aerodynamic drag (Overdrive tucks aero drag ~58% for 200+ MPH pursuit!)
            float dragScale = Config.AirDragScale * (1f - 0.58f * OverdriveLevel);
            Vec3 dragBody = new Vec3(
                -(Spec.LinearDrag.X * vAirBody.X + Spec.QuadDrag.X * vAirBody.X * Math.Abs(vAirBody.X)) * dragScale,
                -(Spec.LinearDrag.Y * vAirBody.Y + Spec.QuadDrag.Y * vAirBody.Y * Math.Abs(vAirBody.Y)) * dragScale,
                -(Spec.LinearDrag.Z * vAirBody.Z + Spec.QuadDrag.Z * vAirBody.Z * Math.Abs(vAirBody.Z)) * dragScale);

            // 8c. Air Grip / Corner Bite (VelociDrone + Uncrashed rotor-disk H-force & banked corner bite):
            // Keep crisp lateral cornering bite while releasing longitudinal braking during Overdrive!
            float avgRpm = 0.25f * (MotorOutput[0] + MotorOutput[1] + MotorOutput[2] + MotorOutput[3]);
            float gripK = Spec.CornerGripCoeff * Config.AirGripScale * (0.35f + 0.95f * avgRpm);
            float fwdGripFactor = 0.42f * (1f - 0.65f * OverdriveLevel);
            Vec3 gripBody = new Vec3(
                -vAirBody.X * gripK * 1.35f,         // Strong lateral cornering bite (stops sideways slide!)
                -vAirBody.Y * gripK * fwdGripFactor, // Longitudinal H-force relaxes under Overdrive boost
                -vAirBody.Z * gripK * 0.55f);        // Axial rotor inflow damping (crisp dive catch!)

            // 8d. Frame Lift / Downforce (cambered racing frame/battery aerodynamics vs forward airspeed):
            // Produces subtle downforce/anti-float stability at racing speeds without artificial hover lift.
            float fwdSpeedSq = vAirBody.Y * Math.Abs(vAirBody.Y);
            float frameNormalForce = -Spec.FrameLiftCoeff * fwdSpeedSq * (0.4f + 0.6f * Config.AirGripScale);
            // Crossflow-coupled slight lift when pitched back into airbrake flare (realistic weight transfer!)
            float flareLift = -Spec.FrameLiftCoeff * 0.45f * vAirBody.Y * vAirBody.Z;
            Vec3 aeroBody = dragBody + gripBody + new Vec3(0f, 0f, frameNormalForce + flareLift);
            Vec3 aeroWorld = Orientation.Rotate(aeroBody);

            Vec3 accel = (thrustWorld + aeroWorld) * (1f / EffectiveMassKg) + new Vec3(0f, 0f, -gravity);
            Velocity = Velocity + accel * dt;
            Position = Position + Velocity * dt;

            // 9. Electrical LiPo Model (Amps scale with Prop Pitch^2 & Overdrive Boost, mAh, Internal Resistance Sag)
            float pitchAmpScale = (0.78f + 0.22f * pitchRatio * pitchRatio) * (1f + 0.65f * OverdriveLevel);
            float motorAmps = 0f;
            for (int i = 0; i < 4; i++)
            {
                float u = MotorOutput[i];
                motorAmps += Spec.MaxAmpsPerMotor * pitchAmpScale * u * u * (float)Math.Sqrt(u);
            }
            CurrentAmps = Spec.IdleAmps + motorAmps;
            UpdateBattery(dt);
        }

        private float MotorThrust(int index, float envFactor, float pitchRatio)
        {
            float u = MotorOutput[index];
            // Lower prop pitch = smoother low-end resolution (more linear); higher pitch = steeper high-end punch
            float linWeight = DroneMath.Clamp(0.18f - 0.08f * (pitchRatio - 1f), 0.08f, 0.24f);
            float curve = linWeight * u + (1f - linWeight) * u * u;
            float pitchPeakScale = 0.88f + 0.12f * pitchRatio;
            return Spec.MaxThrustPerMotor * pitchPeakScale * curve * envFactor * PropHealth[index];
        }

        private void IntegrateOrientation(Vec3 omegaBody, float dt)
        {
            Quat wq = new Quat(omegaBody.X, omegaBody.Y, omegaBody.Z, 0f);
            Quat dq = Quat.Multiply(Orientation, wq);
            Orientation = new Quat(
                Orientation.X + 0.5f * dq.X * dt,
                Orientation.Y + 0.5f * dq.Y * dt,
                Orientation.Z + 0.5f * dq.Z * dt,
                Orientation.W + 0.5f * dq.W * dt
            ).Normalized();
        }

        private void UpdateBattery(float dt)
        {
            if (!Config.BatterySimEnabled)
            {
                BatteryPercent = 100f;
                CellVoltage = 4.20f;
                PackVoltage = Spec.Cells * CellVoltage;
                return;
            }

            MahUsed += CurrentAmps * (dt / 3.6f);
            float usableMah = Spec.CapacityMah * 0.85f;
            BatteryPercent = DroneMath.Clamp((1f - MahUsed / usableMah) * 100f, 0f, 100f);

            float soc = BatteryPercent / 100f;
            float ocvCell;
            if (soc > 0.20f)
                ocvCell = 3.65f + (soc - 0.20f) / 0.80f * 0.55f;
            else
                ocvCell = 3.30f + (soc / 0.20f) * 0.35f;

            float packOcv = ocvCell * Spec.Cells;
            float sagPack = CurrentAmps * Spec.InternalResistance;
            PackVoltage = Math.Max(Spec.Cells * 3.10f, packOcv - sagPack);
            CellVoltage = PackVoltage / Spec.Cells;
        }

        /// <summary>Resolves world collision with rebound, tumble torque, optional prop damage, and crash disarm.</summary>
        public void ApplyCollision(Vec3 surfaceNormal, Vec3 safePosition, bool isGround)
        {
            Position = safePosition;
            Vec3 n = surfaceNormal.Normalized();
            float vn = Vec3.Dot(Velocity, n);
            if (vn < 0f)
            {
                float impact = -vn;
                LastImpactSpeed = impact;
                Vec3 normalComp = n * vn;
                Vec3 tangentComp = Velocity - normalComp;
                Velocity = tangentComp * (isGround ? 0.45f : 0.60f) - normalComp * 0.26f;

                if (impact > 4.0f)
                {
                    float glitch = DroneMath.Clamp((impact - 4.0f) / 14f, 0f, 0.85f);
                    if (glitch > StaticIntensity) StaticIntensity = glitch;
                }

                // Optional realistic prop damage on hard impacts (>9.5 m/s)
                if (Config.PropDamageEnabled && impact > 9.5f)
                {
                    Vec3 hitDirBody = Orientation.InverseRotate(-n);
                    // Pick the motor corner closest to the impact direction:
                    // M1 Rear-Right (+X,-Y), M2 Front-Right (+X,+Y), M3 Rear-Left (-X,-Y), M4 Front-Left (-X,+Y)
                    int hitIdx = (hitDirBody.X >= 0f)
                        ? (hitDirBody.Y >= 0f ? 1 : 0)
                        : (hitDirBody.Y >= 0f ? 3 : 2);
                    float dmg = DroneMath.Clamp((impact - 9.0f) * 0.025f, 0.08f, 0.38f);
                    PropHealth[hitIdx] = Math.Max(0.55f, PropHealth[hitIdx] - dmg);
                }

                if (impact > 11.0f && isGround && IsInverted)
                {
                    Armed = false;
                    BodyOmega = Vec3.Zero;
                }
                else if (impact > 8.5f && !isGround)
                {
                    BodyOmega = BodyOmega + new Vec3(impact * 0.28f, -impact * 0.35f, impact * 0.20f);
                }
                if (isGround && impact < 3.5f && ThrottleCommand < 0.08f)
                {
                    BodyOmega = BodyOmega * 0.2f;
                }
            }
        }

        /// <summary>Locks RF link at full strength with zero range limit (Free Roam mode).</summary>
        public void SetUnlimitedSignal()
        {
            LinkQuality = 99f;
            RssiDbm = -38;
            SignalLostSeconds = 0f;
        }

        public void UpdateSignal(float distanceMeters, bool lineOfSightBlocked, float dt)
        {
            float effectiveDist = distanceMeters + (lineOfSightBlocked ? 85f : 0f);
            float ratio = effectiveDist / MaxSignalRange;
            if (ratio < 0f) ratio = 0f;

            float lq = 99f * (1f - ratio * ratio * 0.90f);
            if (distanceMeters >= SignalDropRange) lq = 0f;
            LinkQuality = DroneMath.Clamp(lq, 0f, 99f);

            RssiDbm = (int)Math.Round(-36f - ratio * 74f);
            if (RssiDbm < -115) RssiDbm = -115;
            if (RssiDbm > -35) RssiDbm = -35;

            if (LinkQuality < 25f)
            {
                float weakStatic = (25f - LinkQuality) / 25f * 0.55f;
                if (weakStatic > StaticIntensity) StaticIntensity = weakStatic;
            }

            if (LinkQuality <= 1f || distanceMeters >= SignalDropRange) SignalLostSeconds += dt;
            else SignalLostSeconds = 0f;
        }

        public float HomeRelativeAngleDeg(Vec3 homePos)
        {
            float dx = homePos.X - Position.X;
            float dy = homePos.Y - Position.Y;
            if (dx * dx + dy * dy < 1f) return 0f;
            float homeYaw = (float)(Math.Atan2(-dx, dy) * 180.0 / Math.PI);
            Vec3 fwd = Forward;
            float droneYaw = (float)(Math.Atan2(-fwd.X, fwd.Y) * 180.0 / Math.PI);
            return DroneMath.NormalizeAngle(homeYaw - droneYaw);
        }

        /// <summary>
        /// Returns true ONLY for real GTA V weapon groups (pistol, SMG, rifle, shotgun, MG, sniper, heavy, stun, thrown, melee).
        /// Excludes Unarmed, cellphones, scenario objects/props, flashlights, parachutes, and animal/bird attack hashes.
        /// </summary>
        public static bool IsThreatWeaponGroup(uint weaponGroupHash)
        {
            switch (weaponGroupHash)
            {
                case 0x18D5FA97U: // GROUP_PISTOL
                case 0xC6E9A5C5U: // GROUP_SMG
                case 0x39D5C192U: // GROUP_RIFLE
                case 0x33431399U: // GROUP_SHOTGUN
                case 0x451B04BCU: // GROUP_MG
                case 0xB7BBD827U: // GROUP_SNIPER
                case 0xA27A4F9FU: // GROUP_HEAVY
                case 0x29268262U: // GROUP_STUNGUN
                case 0x5C4C5883U: // GROUP_THROWN
                case 0xD49321D4U: // GROUP_MELEE
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Computes realistic 3D crosswinds, coastal/high-altitude gusts, and mountain ridge thermal updrafts (m/s).</summary>
        public static Vec3 ComputeDynamicWind(Vec3 pos, float t)
        {
            // Slowly drifting prevailing San Andreas coastal breeze (~5.0 m/s base, ~11 MPH)
            float dirRad = 0.65f + 0.35f * (float)Math.Sin(t * 0.045f + pos.X * 0.0005f);
            float altBoost = 1.0f + DroneMath.Clamp((pos.Z - 25f) / 180f, 0f, 0.85f);
            float coastBoost = pos.X < -1000f ? 1.25f : 1.0f;
            float gustWave = 0.5f + 0.5f * (float)Math.Sin(t * 0.62f + pos.Y * 0.006f) * (float)Math.Cos(t * 0.37f - pos.X * 0.005f);
            float speed = (4.6f + 4.4f * gustWave) * altBoost * coastBoost;
            float wx = (float)Math.Cos(dirRad) * speed;
            float wy = (float)Math.Sin(dirRad) * speed;
            // Subtle thermal / ridge updrafts over hills and skyscrapers
            float ridgeFactor = DroneMath.Clamp((pos.Z - 35f) / 140f, 0.15f, 1.0f);
            float updraft = ridgeFactor * (0.6f + 1.6f * (float)Math.Sin(t * 0.48f + (pos.X + pos.Y) * 0.008f));
            return new Vec3(wx, wy, updraft);
        }

        public static string FormatTimer(float seconds)
        {
            int total = Math.Max(0, (int)seconds);
            int mins = total / 60;
            int secs = total % 60;
            return mins.ToString("00", CultureInfo.InvariantCulture) + ":" + secs.ToString("00", CultureInfo.InvariantCulture);
        }

        public static string FormatLapTime(float seconds)
        {
            if (seconds < 0f) seconds = 0f;
            int mins = (int)(seconds / 60f);
            float rem = seconds - mins * 60f;
            return mins.ToString("00", CultureInfo.InvariantCulture) + ":" + rem.ToString("00.00", CultureInfo.InvariantCulture);
        }
    }
}
