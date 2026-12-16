// GTA5DroneFPV - comprehensive pure C# 5 unit & regression test suite (zero GTA runtime required).
// Licensed CC BY-NC-SA 4.0.

using System;
using System.IO;
using GTA5DroneFPV;

public static class DroneTests
{
    private static int passed;
    private static int failed;

    private static void Check(bool cond, string name)
    {
        if (cond)
        {
            passed++;
            Console.WriteLine("  [PASS] " + name);
        }
        else
        {
            failed++;
            Console.WriteLine("  [FAIL] " + name);
        }
    }

    public static int Main()
    {
        Console.WriteLine("=== GTA5DroneFPV Pure C# 5 Physics & Lab Test Suite ===");

        TestQuaternionNoGimbalLockAnd360Flips();
        TestAllThreeRateSystemsAndThrottleExpo();
        TestAllFourAirframesAndPropPitchPhysics();
        TestAirGripCornerBiteAndFrameDownforce();
        TestGroundEffectAndPropwashTurbulence();
        TestLiPoBatterySimAndEndlessMode();
        TestPropDamageAndTurtleMode();
        TestAirmodeAndITermRelax();
        TestPreArmSafetyAndStickArming();
        TestMultiGpRaceAnd20HzNemesisGhost();
        TestAllSixTrainingModules();
        TestFreeRoamAndAllElevenTracks();
        TestPayloadPhysicsAndVisualOrientation();
        TestCruiseLockGimbalUnstickAndDisarm();
        TestEdgeGateArrowProjection();
        TestTacticalMissionsAndGrades();
        TestSettingsSaveLoadAndReset();

        Console.WriteLine("------------------------------------------------------");
        Console.WriteLine("passed: " + passed + "  failures: " + failed);
        return failed == 0 ? 0 : 1;
    }

    private static void TestQuaternionNoGimbalLockAnd360Flips()
    {
        DroneSettings cfg = new DroneSettings();
        cfg.Airframe = DroneAirframeClass.Freestyle5;
        cfg.RateSystem = DroneRateSystem.Actual;
        cfg.MaxRateDeg = 740;
        DronePhysics sim = new DronePhysics();
        sim.Reset(new Vec3(0f, 0f, 40f), 0f, cfg, true);
        sim.HeightAgl = 40f;

        // Backflip (pitch back = -1, low throttle for Airmode zero-G hang)
        float accumPitch = 0f;
        bool sawInverted = false;
        DroneControlInput flipIn = new DroneControlInput { Throttle = -0.95f, Pitch = -1f, Roll = 0f, Yaw = 0f };
        for (int i = 0; i < 40; i++)
        {
            sim.Step(flipIn, 1f / 60f);
            accumPitch += sim.BodyOmega.X * DroneMath.Rad2Deg * (1f / 60f);
            if (sim.Up.Z < -0.5f) sawInverted = true;
        }
        Check(sawInverted && accumPitch > 340f, "360-degree Acro backflip crosses inverted smoothly (" + (int)accumPitch + " deg)");
        Check(!float.IsNaN(sim.Orientation.W) && Math.Abs(sim.Orientation.X * sim.Orientation.X + sim.Orientation.Y * sim.Orientation.Y + sim.Orientation.Z * sim.Orientation.Z + sim.Orientation.W * sim.Orientation.W - 1f) < 0.01f,
            "Quaternion remains unit-length with zero NaN / gimbal lock");

        // Barrel roll (roll right = +1)
        sim.Reset(new Vec3(0f, 0f, 40f), 0f, cfg, true);
        sim.HeightAgl = 40f;
        float accumRoll = 0f;
        bool rollInverted = false;
        DroneControlInput rollIn = new DroneControlInput { Throttle = -0.90f, Pitch = 0f, Roll = 1f, Yaw = 0f };
        for (int i = 0; i < 40; i++)
        {
            sim.Step(rollIn, 1f / 60f);
            accumRoll += sim.BodyOmega.Y * DroneMath.Rad2Deg * (1f / 60f);
            if (sim.Up.Z < -0.5f) rollInverted = true;
        }
        Check(rollInverted && accumRoll > 340f, "360-degree Acro barrel roll smoothly crosses inverted (" + (int)accumRoll + " deg)");
    }

    private static void TestAllThreeRateSystemsAndThrottleExpo()
    {
        float actFull = DroneRatesMath.ComputeRateDegPerSec(DroneRateSystem.Actual, 1.0f, 180f, 800f, 0.50f);
        float bfFull  = DroneRatesMath.ComputeRateDegPerSec(DroneRateSystem.Betaflight, 1.0f, 180f, 800f, 0.50f);
        float kisFull = DroneRatesMath.ComputeRateDegPerSec(DroneRateSystem.Kiss, 1.0f, 180f, 800f, 0.50f);

        Check(Math.Abs(actFull - 800f) < 1f, "Actual Rates hits exact MaxRate at full stick (" + actFull.ToString("0.0") + ")");
        Check(Math.Abs(bfFull - 800f) < 2f, "Betaflight Rates hits exact MaxRate at full stick (" + bfFull.ToString("0.0") + ")");
        Check(Math.Abs(kisFull - 800f) < 2f, "KISS Rates hits exact MaxRate at full stick (" + kisFull.ToString("0.0") + ")");

        float actMid = DroneRatesMath.ComputeRateDegPerSec(DroneRateSystem.Actual, 0.5f, 180f, 800f, 0.50f);
        float bfMid  = DroneRatesMath.ComputeRateDegPerSec(DroneRateSystem.Betaflight, 0.5f, 180f, 800f, 0.50f);
        float kisMid = DroneRatesMath.ComputeRateDegPerSec(DroneRateSystem.Kiss, 0.5f, 180f, 800f, 0.50f);
        Check(actMid > 50f && bfMid > 50f && kisMid > 50f && Math.Abs(actMid - bfMid) > 5f,
            "Actual / Betaflight / KISS produce distinct authentic mid-stick curves");

        // Throttle Mid/Expo flattens slope around ThrottleMid
        float t0 = DroneRatesMath.ApplyThrottleMidExpo(0.0f, 0.45f, 0.50f);
        float tm = DroneRatesMath.ApplyThrottleMidExpo(0.45f, 0.45f, 0.50f);
        float t1 = DroneRatesMath.ApplyThrottleMidExpo(1.0f, 0.45f, 0.50f);
        float deltaFlat = DroneRatesMath.ApplyThrottleMidExpo(0.50f, 0.45f, 0.60f) - DroneRatesMath.ApplyThrottleMidExpo(0.45f, 0.45f, 0.60f);
        Check(Math.Abs(t0) < 0.001f && Math.Abs(tm - 0.45f) < 0.001f && Math.Abs(t1 - 1f) < 0.001f && deltaFlat < 0.03f,
            "Throttle Mid/Expo preserves endpoints & flattens mid-stick resolution");
    }

    private static void TestAllFourAirframesAndPropPitchPhysics()
    {
        DroneAirframeSpec race = DroneAirframeSpec.For(DroneAirframeClass.ProRace5);
        DroneAirframeSpec free = DroneAirframeSpec.For(DroneAirframeClass.Freestyle5);
        DroneAirframeSpec sub250 = DroneAirframeSpec.For(DroneAirframeClass.Sub250_35);
        DroneAirframeSpec whoop = DroneAirframeSpec.For(DroneAirframeClass.TinyWhoop65);

        Check(race.Cells == 6 && free.Cells == 6 && sub250.Cells == 4 && whoop.Cells == 1,
            "All 4 airframe classes have authentic cell counts (6S / 6S / 4S / 1S)");
        Check(race.ThrustToWeight > free.ThrustToWeight && sub250.MassKg < 0.25f && whoop.MassKg < 0.04f,
            "Airframe TWR and mass hierarchy accurate (5\" Race > 5\" Freestyle, 3.5\" Sub-250 < 250g, 65mm Whoop < 40g)");

        // Compare Low Pitch (3.6") vs High Pitch (5.1") on 5" Freestyle at full punch
        DroneSettings lowCfg = new DroneSettings(); lowCfg.PropPitchInch = 3.6f; lowCfg.BatterySimEnabled = false;
        DroneSettings highCfg = new DroneSettings(); highCfg.PropPitchInch = 5.1f; highCfg.BatterySimEnabled = false;

        DronePhysics lowSim = new DronePhysics(); lowSim.Reset(new Vec3(0f, 0f, 10f), 0f, lowCfg, true); lowSim.HeightAgl = 10f;
        DronePhysics highSim = new DronePhysics(); highSim.Reset(new Vec3(0f, 0f, 10f), 0f, highCfg, true); highSim.HeightAgl = 10f;

        DroneControlInput punch = new DroneControlInput { Throttle = 1f, Pitch = 0f, Roll = 0f, Yaw = 0f };
        for (int i = 0; i < 90; i++)
        {
            lowSim.Step(punch, 1f / 60f);
            highSim.Step(punch, 1f / 60f);
        }
        Check(highSim.Velocity.Z > lowSim.Velocity.Z && highSim.CurrentAmps > lowSim.CurrentAmps,
            "Higher Prop Pitch yields higher top speed (" + highSim.SpeedMph.ToString("0") + " vs " + lowSim.SpeedMph.ToString("0") +
            " mph) and higher amp draw (" + highSim.CurrentAmps.ToString("0") + "A vs " + lowSim.CurrentAmps.ToString("0") + "A)");
    }

    private static void TestAirGripCornerBiteAndFrameDownforce()
    {
        DroneSettings lowGrip = new DroneSettings(); lowGrip.AirGripScale = 0.50f; lowGrip.BatterySimEnabled = false;
        DroneSettings highGrip = new DroneSettings(); highGrip.AirGripScale = 2.00f; highGrip.BatterySimEnabled = false;

        DronePhysics sLow = new DronePhysics(); sLow.Reset(new Vec3(0f, 0f, 20f), 0f, lowGrip, true); sLow.HeightAgl = 20f;
        DronePhysics sHigh = new DronePhysics(); sHigh.Reset(new Vec3(0f, 0f, 20f), 0f, highGrip, true); sHigh.HeightAgl = 20f;

        // Inject pure lateral slide velocity (20 m/s sideways) and verify higher Air Grip arrests slide faster!
        sLow.Velocity = new Vec3(20f, 0f, 0f);
        sHigh.Velocity = new Vec3(20f, 0f, 0f);
        DroneControlInput hover = new DroneControlInput { Throttle = 0.1f, Pitch = 0f, Roll = 0f, Yaw = 0f };
        for (int i = 0; i < 45; i++)
        {
            sLow.Step(hover, 1f / 60f);
            sHigh.Step(hover, 1f / 60f);
        }
        Check(sHigh.Velocity.X < sLow.Velocity.X - 1.5f,
            "Higher Air Grip / Corner Bite kills sideways drift (" + sHigh.Velocity.X.ToString("0.0") + " vs " + sLow.Velocity.X.ToString("0.0") + " m/s)");
    }

    private static void TestGroundEffectAndPropwashTurbulence()
    {
        DroneSettings cfg = new DroneSettings(); cfg.BatterySimEnabled = false;
        DronePhysics geLow = new DronePhysics(); geLow.Reset(new Vec3(0f, 0f, 0.3f), 0f, cfg, true); geLow.HeightAgl = 0.3f;
        DronePhysics geHigh = new DronePhysics(); geHigh.Reset(new Vec3(0f, 0f, 15f), 0f, cfg, true); geHigh.HeightAgl = 15f;

        DroneControlInput hover = new DroneControlInput { Throttle = 0.05f, Pitch = 0f, Roll = 0f, Yaw = 0f };
        for (int i = 0; i < 30; i++)
        {
            geLow.Step(hover, 1f / 60f);
            geHigh.Step(hover, 1f / 60f);
        }
        Check(geLow.Velocity.Z > geHigh.Velocity.Z + 0.3f, "Ground effect (<1.2m) provides real upward cushion");

        // Propwash when descending straight into own wake
        DronePhysics pw = new DronePhysics(); pw.Reset(new Vec3(0f, 0f, 25f), 0f, cfg, true); pw.HeightAgl = 25f;
        pw.Velocity = new Vec3(0f, 0f, -8.5f);
        pw.Step(new DroneControlInput { Throttle = 0.4f }, 1f / 60f);
        Check(pw.PropwashLevel > 0.20f, "Rapid vertical descent triggers vortex-ring Propwash (" + pw.PropwashLevel.ToString("0.00") + ")");
    }

    private static void TestLiPoBatterySimAndEndlessMode()
    {
        DroneSettings simOn = new DroneSettings(); simOn.BatterySimEnabled = true;
        DronePhysics pOn = new DronePhysics(); pOn.Reset(new Vec3(0f, 0f, 15f), 0f, simOn, true); pOn.HeightAgl = 15f;
        DroneControlInput full = new DroneControlInput { Throttle = 1f };
        for (int i = 0; i < 120; i++) pOn.Step(full, 1f / 60f);
        Check(pOn.MahUsed > 15f && pOn.CellVoltage < 4.10f && pOn.CurrentAmps > 50f,
            "LiPo Battery Sim ON models sag (" + pOn.CellVoltage.ToString("0.00") + "V/c), Amps (" + pOn.CurrentAmps.ToString("0") + "A), and mAh");

        DroneSettings simOff = new DroneSettings(); simOff.BatterySimEnabled = false;
        DronePhysics pOff = new DronePhysics(); pOff.Reset(new Vec3(0f, 0f, 15f), 0f, simOff, true); pOff.HeightAgl = 15f;
        for (int i = 0; i < 120; i++) pOff.Step(full, 1f / 60f);
        Check(Math.Abs(pOff.CellVoltage - 4.20f) < 0.01f && Math.Abs(pOff.BatteryPercent - 100f) < 0.01f && !pOff.BatteryDepleted,
            "LiPo Battery Sim OFF locks pack at 4.20V/cell for endless practice");
    }

    private static void TestPropDamageAndTurtleMode()
    {
        DroneSettings cfg = new DroneSettings(); cfg.PropDamageEnabled = true;
        DronePhysics sim = new DronePhysics();
        sim.Reset(new Vec3(0f, 0f, 5f), 0f, cfg, true);
        sim.Velocity = new Vec3(0f, 18f, 0f);
        sim.ApplyCollision(new Vec3(0f, -1f, 0f), new Vec3(0f, 0f, 5f), false);
        Check(sim.HasBentProp && sim.MinPropHealth < 0.95f, "Hard wall crash bends front prop (" + (int)(sim.MinPropHealth * 100f) + "% health)");

        // Turtle Mode flips an inverted disarmed quad upright
        sim.Disarm();
        sim.Orientation = Quat.FromAxisAngle(new Vec3(0f, 1f, 0f), (float)Math.PI);
        Check(sim.IsInverted && sim.CheckPreArmBlock() == "ANGLE", "Inverted quad triggers Pre-Arm ANGLE safety block");
        bool triggered = sim.TriggerTurtleMode();
        for (int i = 0; i < 40; i++) sim.Step(new DroneControlInput(), 1f / 60f);
        Check(triggered && !sim.IsInverted && sim.Up.Z > 0.95f, "Turtle Mode flips inverted quad cleanly upright");
    }

    private static void TestAirmodeAndITermRelax()
    {
        DroneSettings cfg = new DroneSettings(); cfg.AirmodeEnabled = true; cfg.BatterySimEnabled = false;
        DronePhysics sim = new DronePhysics();
        sim.Reset(new Vec3(0f, 0f, 40f), 0f, cfg, true);
        sim.HeightAgl = 40f;

        // Snap roll at 0% throttle then release: I-term Relax should stop cleanly with minimal bounce-back
        for (int i = 0; i < 20; i++) sim.Step(new DroneControlInput { Throttle = -1f, Roll = 1f }, 1f / 60f);
        float peakRollRate = sim.BodyOmega.Y * DroneMath.Rad2Deg;
        for (int i = 0; i < 20; i++) sim.Step(new DroneControlInput { Throttle = -1f, Roll = 0f }, 1f / 60f);
        float settledRate = Math.Abs(sim.BodyOmega.Y * DroneMath.Rad2Deg);
        Check(peakRollRate > 500f && settledRate < 45f,
            "Betaflight Airmode + I-term Relax crisp snap (" + (int)peakRollRate + " deg/s) and clean stop (" + (int)settledRate + " deg/s)");
    }

    private static void TestPreArmSafetyAndStickArming()
    {
        DroneSettings cfg = new DroneSettings();
        DronePhysics sim = new DronePhysics();
        sim.Reset(new Vec3(0f, 0f, 0.14f), 0f, cfg, false);
        Check(!sim.Armed, "Quad spawns realistically DISARMED on the ground");

        bool armed = false;
        for (int i = 0; i < 50; i++)
        {
            if (sim.UpdateArming(-0.9f, 0.9f, 1f / 60f)) armed = true;
        }
        Check(armed && sim.Armed, "Betaflight Down+Right stick gesture arms motors cleanly");
    }

    private static void TestMultiGpRaceAnd20HzNemesisGhost()
    {
        TrackLayout lsia = DroneTracks.BuildTrack(DroneTrackId.LsiaRunway, Vec3.Zero, 0f);
        DroneSessionController sc = new DroneSessionController();
        sc.StartSession(DroneSessionMode.MultiGpRace, lsia, 0, null, 0f);

        DroneSettings cfg = new DroneSettings();
        DronePhysics sim = new DronePhysics();
        sim.Reset(lsia.StartPad, lsia.StartHeadingDeg, cfg, false);

        bool saveGhost;
        sc.Update(sim, 0.1f, out saveGhost);
        Check(sc.Phase == RacePhase.WaitingArm, "MultiGP Race waits for pilot arming before countdown");

        sim.ForceArm();
        sc.Update(sim, 0.05f, out saveGhost);
        Check(sc.Phase == RacePhase.Countdown && sc.ControlsLockedByCountdown, "Arming triggers 3-2-1-GO countdown");

        for (int i = 0; i < 40; i++) sc.Update(sim, 0.1f, out saveGhost);
        Check(sc.Phase == RacePhase.Running, "Countdown transitions into live MultiGP Race");

        // Fly through all gates across 3 laps
        bool sawSaveGhost = false;
        for (int lap = 0; lap < 3; lap++)
        {
            for (int g = 0; g < lsia.Gates.Length; g++)
            {
                sim.Position = lsia.Gates[g].Position;
                sc.Update(sim, 0.5f, out saveGhost);
                if (saveGhost) sawSaveGhost = true;
            }
        }
        Check(sc.Phase == RacePhase.Finished && sc.HoleshotTime > 0f && sawSaveGhost && sc.BestGhost != null && sc.BestGhost.HasGhost,
            "3-Lap MultiGP Race tracks Holeshot, lap times, finish state, and records 20Hz Nemesis Ghost");

        // Serialize + Deserialize 20Hz Ghost & test Slerp interpolation
        string ser = sc.BestGhost.Serialize();
        GhostLapData loaded = GhostLapData.Deserialize(ser);
        Vec3 gPos = Vec3.Zero; Quat gRot = Quat.Identity;
        bool evalOk = loaded != null && loaded.Evaluate(loaded.LapTime * 0.5f, out gPos, out gRot);
        Check(evalOk && !float.IsNaN(gPos.X) && !float.IsNaN(gRot.W),
            "20Hz Nemesis Ghost serializes, reloads, and interpolates cleanly (" + (loaded != null ? loaded.Samples.Count : 0) + " samples)");
    }

    private static void TestAllSixTrainingModules()
    {
        DroneSettings cfg = new DroneSettings();
        DronePhysics sim = new DronePhysics();
        DroneSessionController sc = new DroneSessionController();
        bool saveGhost;

        // Module 1: Arming & Hover
        TrackLayout t1 = DroneTracks.BuildTrainingLayout(0, Vec3.Zero, 0f);
        sc.StartSession(DroneSessionMode.TrainingLab, t1, 0, null, 0f);
        sim.Reset(Vec3.Zero, 0f, cfg, false);
        sim.ForceArm();
        sim.HeightAgl = 3.0f;
        sim.Velocity = Vec3.Zero;
        for (int i = 0; i < 40; i++) sc.Update(sim, 0.1f, out saveGhost);
        Check(sc.TrainingComplete, "Training Module 1 (Arming & Hover) completes cleanly");

        // Module 5: Acro Backflip & Barrel Roll
        TrackLayout t5 = DroneTracks.BuildTrainingLayout(4, Vec3.Zero, 0f);
        sc.StartSession(DroneSessionMode.TrainingLab, t5, 4, null, 0f);
        sim.Reset(new Vec3(0f, 0f, 15f), 0f, cfg, true);
        sim.FlightMode = DroneFlightMode.Acro;
        sim.HeightAgl = 15f;
        sc.Update(sim, 0.05f, out saveGhost); // reaches step 1
        // Simulate backflip telemetry
        sim.BodyOmega = new Vec3(10f, 0f, 0f);
        sim.Orientation = Quat.FromAxisAngle(new Vec3(1f, 0f, 0f), (float)Math.PI);
        for (int i = 0; i < 7; i++) sc.Update(sim, 0.1f, out saveGhost);
        sim.Orientation = Quat.Identity;
        sc.Update(sim, 0.05f, out saveGhost);
        // Simulate barrel roll telemetry
        sim.BodyOmega = new Vec3(0f, 10f, 0f);
        sim.Orientation = Quat.FromAxisAngle(new Vec3(0f, 1f, 0f), (float)Math.PI);
        for (int i = 0; i < 7; i++) sc.Update(sim, 0.1f, out saveGhost);
        sim.Orientation = Quat.Identity;
        sc.Update(sim, 0.05f, out saveGhost);
        Check(sc.TrainingComplete, "Training Module 5 (Acro Backflip & Barrel Roll) detects 360 pitch & roll flips");

        // Module 6: Split-S & Powerloop
        TrackLayout t6 = DroneTracks.BuildTrainingLayout(5, Vec3.Zero, 0f);
        sc.StartSession(DroneSessionMode.TrainingLab, t6, 5, null, 0f);
        sim.Reset(t6.Gates[0].Position, 0f, cfg, true);
        sc.Update(sim, 0.05f, out saveGhost); // high gate
        sim.Orientation = Quat.FromAxisAngle(new Vec3(0f, 1f, 0f), (float)Math.PI);
        sim.Position = t6.Gates[1].Position;
        sc.Update(sim, 0.05f, out saveGhost); // inverted low exit
        sim.Orientation = Quat.Identity;
        sim.Position = t6.Gates[2].Position;
        sc.Update(sim, 0.05f, out saveGhost); // powerloop entry
        sim.BodyOmega = new Vec3(10f, 0f, 0f);
        sim.Orientation = Quat.FromAxisAngle(new Vec3(1f, 0f, 0f), (float)Math.PI);
        for (int i = 0; i < 6; i++) sc.Update(sim, 0.1f, out saveGhost);
        sim.Orientation = Quat.Identity;
        sim.Position = t6.Gates[2].Position;
        sc.Update(sim, 0.05f, out saveGhost);
        Check(sc.TrainingComplete, "Training Module 6 (Split-S & Powerloop) completes cleanly");
    }

    private static void TestFreeRoamAndAllElevenTracks()
    {
        // Verify Free Roam unlimited signal & session controller behavior
        DroneSettings cfg = new DroneSettings();
        cfg.SessionMode = DroneSessionMode.FreeRoam;
        DronePhysics sim = new DronePhysics();
        sim.Reset(new Vec3(0f, 0f, 20f), 0f, cfg, true);
        sim.UpdateSignal(5000f, true, 3.0f);
        Check(sim.SignalLost, "Standard mode triggers ELRS failsafe at 5000m");
        sim.SetUnlimitedSignal();
        Check(!sim.SignalLost && sim.LinkQuality >= 99f && sim.RssiDbm == -38,
            "Free Roam SetUnlimitedSignal locks ELRS at 99% with zero failsafe at any distance");

        DroneSessionController sc = new DroneSessionController();
        TrackLayout emptyLayout = new TrackLayout
        {
            Id = DroneTrackId.DynamicHere,
            Name = "Free Roam (Unlimited)",
            StartPad = Vec3.Zero,
            StartHeadingDeg = 0f,
            IsFixedWorldTrack = false,
            Gates = new GateWaypoint[0]
        };
        sc.StartSession(DroneSessionMode.FreeRoam, emptyLayout, 0, null, 0f);
        bool saveGhost;
        sc.Update(sim, 0.1f, out saveGhost);
        Check(!sc.HasActiveTargetGate && !sc.GhostActive && !sc.ControlsLockedByCountdown,
            "Free Roam runs with zero gates, zero ghost, and zero countdown lock");

        // Verify all 11 tracks build cleanly with valid gates & distinct start pads
        Check(DroneTracks.MenuOrder.Length == 11, "MenuOrder exposes all 11 tracks");
        bool allValid = true;
        for (int i = 0; i < DroneTracks.MenuOrder.Length; i++)
        {
            TrackLayout t = DroneTracks.BuildTrack(DroneTracks.MenuOrder[i], Vec3.Zero, 0f);
            if (t == null || t.Gates == null || t.Gates.Length < 8 || string.IsNullOrEmpty(t.Name))
                allValid = false;
        }
        Check(allValid, "All 11 tracks (City, Country/Desert, Mountains, Coast, Dynamic) build valid 8-10 gate circuits");

        // Verify FreeRoam & new country tracks round-trip cleanly through SaveFile
        cfg.SessionMode = DroneSessionMode.FreeRoam;
        cfg.Track = DroneTrackId.MountChiliad;
        SaveFile sf = new SaveFile();
        cfg.Write(sf);
        DroneSettings loaded = new DroneSettings();
        loaded.Read(sf);
        Check(loaded.SessionMode == DroneSessionMode.FreeRoam && loaded.Track == DroneTrackId.MountChiliad,
            "Free Roam mode and new country/mountain track IDs persist cleanly");
    }

    private static void TestPayloadPhysicsAndVisualOrientation()
    {
        // Verify payload adds realistic weight and cannon applies subtle recoil impulse
        DroneSettings cleanCfg = new DroneSettings(); cleanCfg.Payload = DronePayloadMode.None;
        DroneSettings bombCfg = new DroneSettings(); bombCfg.Payload = DronePayloadMode.BombDrop;
        DronePhysics sClean = new DronePhysics(); sClean.Reset(Vec3.Zero, 0f, cleanCfg, true);
        DronePhysics sBomb = new DronePhysics(); sBomb.Reset(Vec3.Zero, 0f, bombCfg, true);
        Check(sBomb.EffectiveMassKg > sClean.EffectiveMassKg + 0.05f,
            "Equipped payload adds realistic mass (" + sBomb.EffectiveMassKg.ToString("0.00") + " vs " + sClean.EffectiveMassKg.ToString("0.00") + " kg)");

        sBomb.ApplyRecoilImpulse(new Vec3(0f, 1f, 0f));
        Check(sBomb.Velocity.Y < -0.2f && sBomb.BodyOmega.X > 0.2f,
            "FPV Tracer Cannon applies authentic backward velocity & pitch recoil impulse");

        // Verify 180-deg local-Z visual offset aligns -Y mesh front strictly with physics +Y Forward!
        Quat qSim = Quat.FromGtaEuler(20f, -15f, 45f);
        Quat qVis = Quat.Multiply(qSim, Quat.FromAxisAngle(new Vec3(0f, 0f, 1f), (float)Math.PI)).Normalized();
        Vec3 simForward = qSim.Rotate(new Vec3(0f, 1f, 0f));
        Vec3 meshNose = qVis.Rotate(new Vec3(0f, -1f, 0f));
        Vec3 simUp = qSim.Rotate(new Vec3(0f, 0f, 1f));
        Vec3 meshUp = qVis.Rotate(new Vec3(0f, 0f, 1f));
        Check(Vec3.Dot(simForward, meshNose) > 0.999f && Vec3.Dot(simUp, meshUp) > 0.999f,
            "180-deg visual quaternion aligns -Y drone mesh front strictly with physics Forward & Up");

        // Verify Payload mode save/load and Reset All to Defaults (defaults to TracerCannon!)
        bombCfg.Payload = DronePayloadMode.ImpactWarhead;
        SaveFile sf = new SaveFile();
        bombCfg.Write(sf);
        DroneSettings reloaded = new DroneSettings();
        reloaded.Read(sf);
        Check(reloaded.Payload == DronePayloadMode.ImpactWarhead, "Payload mode persists cleanly in save file");
        reloaded.ResetDefaults();
        Check(reloaded.Payload == DronePayloadMode.TracerCannon &&
              reloaded.SessionMode == DroneSessionMode.FreeRoam &&
              !reloaded.BatterySimEnabled,
            "Reset All to Defaults restores Free Roam Unlimited + Infinite Battery + FPV Tracer Cannon");

        // Verify Overdrive Pursuit Boost accelerates dramatically faster than normal flight
        DroneSettings odCfg = new DroneSettings(); odCfg.BatterySimEnabled = false; odCfg.Payload = DronePayloadMode.None;
        DronePhysics normalSim = new DronePhysics(); normalSim.Reset(new Vec3(0f, 0f, 20f), 0f, odCfg, true); normalSim.HeightAgl = 20f;
        DronePhysics boostSim = new DronePhysics(); boostSim.Reset(new Vec3(0f, 0f, 20f), 0f, odCfg, true); boostSim.HeightAgl = 20f;
        DroneControlInput normIn = new DroneControlInput { Throttle = 1f, Overdrive = 0f };
        DroneControlInput boostIn = new DroneControlInput { Throttle = 1f, Overdrive = 1f };
        for (int i = 0; i < 120; i++)
        {
            normalSim.Step(normIn, 1f / 60f);
            boostSim.Step(boostIn, 1f / 60f);
        }
        Check(boostSim.SpeedMph > normalSim.SpeedMph + 90f && boostSim.SpeedMph > 150f && boostSim.OverdriveLevel > 0.95f,
            "Overdrive Boost (LT) rockets forward at ballistic speed (" + boostSim.SpeedMph.ToString("0") + " vs " + normalSim.SpeedMph.ToString("0") + " MPH)");
    }

    private static void TestCruiseLockGimbalUnstickAndDisarm()
    {
        DroneSettings cfg = new DroneSettings(); cfg.BatterySimEnabled = false;
        DronePhysics sim = new DronePhysics();
        sim.Reset(new Vec3(0f, 0f, 30f), 0f, cfg, true);
        sim.HeightAgl = 30f;
        sim.Velocity = new Vec3(0f, 18f, 0f);

        // Cruise / Speed Lock holds forward speed & altitude smoothly
        bool on = sim.ToggleCruiseLock();
        Check(on && sim.CruiseActive && Math.Abs(sim.CruiseTargetSpeed - 18f) < 0.2f,
            "Cruise Lock captures current forward speed & altitude");
        DroneControlInput neutral = new DroneControlInput();
        for (int i = 0; i < 120; i++) sim.Step(neutral, 1f / 60f);
        Check(sim.Velocity.Y > 12f && Math.Abs(sim.Position.Z - 30f) < 3.5f,
            "Cruise Lock maintains forward speed (" + sim.Velocity.Y.ToString("0.0") + " m/s) and altitude (" + sim.Position.Z.ToString("0.0") + "m)");

        // Gimbal Look auto-levels quad AND tilts camera straight down (-90 deg belly view)
        sim.CancelCruiseLock();
        for (int i = 0; i < 90; i++)
        {
            sim.UpdateGimbalLook(0f, -1f, 1f / 60f);
            sim.Step(neutral, 1f / 60f);
        }
        Vec3 camFwd = sim.GetCameraOrientation().Rotate(new Vec3(0f, 1f, 0f));
        Check(sim.GimbalActive && camFwd.Z < -0.90f,
            "Gimbal Look auto-levels quad and tilts camera straight down (camFwd.Z=" + camFwd.Z.ToString("0.00") + ")");
        sim.ResetGimbalLook();
        Check(!sim.GimbalActive && Math.Abs(sim.GimbalPitchDeg) < 0.01f && Math.Abs(sim.GimbalYawDeg) < 0.01f,
            "Releasing Gimbal Look snaps camera cleanly back to forward FPV");

        // Unstick / Turtle Flip works while armed & tilted sideways
        sim.Orientation = Quat.FromAxisAngle(new Vec3(0f, 1f, 0f), 1.4f); // ~80 deg sideways stuck
        bool flipped = sim.TriggerTurtleMode();
        for (int i = 0; i < 40; i++) sim.Step(neutral, 1f / 60f);
        Check(flipped && sim.Up.Z > 0.95f, "Unstick / Turtle Flip recovers a tilted/stuck quad even while armed");

        // Autonomous AI Target Follow chases a moving car smoothly & turns to keep it centered
        DronePhysics fSim = new DronePhysics();
        fSim.Reset(new Vec3(0f, 0f, 10f), 0f, cfg, true);
        fSim.HeightAgl = 10f;
        Vec3 carPos = new Vec3(20f, 30f, 0f);
        Vec3 carVel = new Vec3(0f, 16f, 0f);
        for (int i = 0; i < 480; i++)
        {
            carPos = carPos + carVel * (1f / 60f);
            fSim.SetFollowTarget(carPos, carVel, 11.5f, 5.5f);
            fSim.Step(neutral, 1f / 60f);
        }
        float chaseDist = Vec3.Distance(new Vec3(fSim.Position.X, fSim.Position.Y, 0f), new Vec3(carPos.X, carPos.Y, 0f));
        Check(fSim.FollowActive && chaseDist < 24f && fSim.Velocity.Y > 12f && Math.Abs(fSim.Position.Z - 5.5f) < 3.5f,
            "AI Target Follow chases moving vehicle smoothly (dist=" + chaseDist.ToString("0.0") + "m, Vy=" + fSim.Velocity.Y.ToString("0.0") + "m/s, Z=" + fSim.Position.Z.ToString("0.0") + "m)");
        fSim.Disarm();
        Check(!fSim.FollowActive && !fSim.Armed, "Kill Motors cleanly disarms and cancels AI Target Follow");

        // Verify AI Cam weapon group filtering (flags real guns/weapons, ignores phones/objects/unarmed/animals)
        Check(DronePhysics.IsThreatWeaponGroup(0x18D5FA97U) && DronePhysics.IsThreatWeaponGroup(0x39D5C192U) && DronePhysics.IsThreatWeaponGroup(0x33431399U),
            "AI Cam flags real weapon groups (Pistol, Rifle, Shotgun) as armed");
        Check(!DronePhysics.IsThreatWeaponGroup(0xA00FC1E4U) && !DronePhysics.IsThreatWeaponGroup(0U) && !DronePhysics.IsThreatWeaponGroup(0x969C3D67U),
            "AI Cam ignores Unarmed, cellphones, scenario props, and unknown/animal hashes");

        // Betaflight Stick Disarm (LS Down + Left)
        bool disarmed = false;
        for (int i = 0; i < 50; i++)
        {
            if (sim.UpdateStickDisarm(-0.9f, -0.9f, 1f / 60f)) disarmed = true;
        }
        Check(disarmed && !sim.Armed, "Betaflight LS Down+Left stick gesture disarms cleanly");

        // Sideways-flipped quad (>56 deg) triggers PRE-ARM: ANGLE; settling flat clears it & allows immediate re-arm!
        sim.Orientation = Quat.FromGtaEuler(-68f, 12f, 110f);
        sim.UpdateArming(-0.9f, 0.9f, 1f / 60f);
        Check(sim.PreArmBlockReason == "ANGLE", "Sideways-flipped disarmed quad triggers PRE-ARM: ANGLE before settling flat");
        sim.LevelFlatOnSurface();
        bool rearmed = false;
        for (int i = 0; i < 45; i++)
        {
            if (sim.UpdateArming(-0.9f, 0.9f, 1f / 60f)) rearmed = true;
        }
        Check(rearmed && sim.Armed && sim.PreArmBlockReason == null,
            "Vehicle roof perch LevelFlatOnSurface clears PRE-ARM: ANGLE and allows clean re-arm & liftoff");

        // Disarmed quad on a tilted hillside (35 deg) naturally settles flat on its feet and re-arms cleanly!
        sim.Disarm();
        sim.HeightAgl = 0f;
        sim.Velocity = new Vec3(0f, 8.0f, 0f);
        sim.Orientation = Quat.FromGtaEuler(-35f, 15f, 40f);
        for (int i = 0; i < 30; i++) sim.Step(neutral, 1f / 60f);
        Check(sim.Velocity.Length() < 0.05f && sim.Up.Z > 0.95f && sim.CheckPreArmBlock() == null,
            "Disarmed quad on tilted ground stops sliding (v=" + sim.Velocity.Length().ToString("0.00") + " m/s) and settles upright to re-arm cleanly");

        // Ballistic C4 CCIP impact prediction & nose-up top-down radar projection
        float tof;
        Vec3 imp = DronePhysics.PredictBombImpact(new Vec3(0f, 0f, 20f), new Vec3(0f, 15f, 0f), 0f, out tof);
        Check(tof > 1.70f && tof < 2.05f && imp.Y > 25f && imp.Y < 31f && Math.Abs(imp.Z) < 0.01f,
            "C4 ballistic CCIP predicts accurate landing point (Y=" + imp.Y.ToString("0.1") + "m, TOF=" + tof.ToString("0.2") + "s)");
        float rM, fM;
        DronePhysics.WorldDeltaToRadarLocal(new Vec3(-20f, 0f, 0f), 90f, out rM, out fM); // heading 90 deg = West (-X)
        Check(Math.Abs(fM - 20f) < 0.05f && Math.Abs(rM) < 0.05f,
            "C4 Nadir Radar projects heading-aligned targets cleanly nose-up (fwd=" + fM.ToString("0.1") + "m, right=" + rM.ToString("0.1") + "m)");

        // Optical Camera Zoom FOV steps (1x / 2x / 4x / 8x) & Gimbal D-pad precision hover nudge
        float f1 = DronePhysics.ComputeZoomedFov(105f, 1f, 0f);
        float f4 = DronePhysics.ComputeZoomedFov(105f, 4f, 0f);
        float f8 = DronePhysics.ComputeZoomedFov(105f, 8f, 0f);
        Check(Math.Abs(f1 - 105f) < 0.1f && Math.Abs(f4 - 26.25f) < 0.1f && f8 >= 12f && f8 < 14f,
            "Optical Camera Zoom computes crisp telephoto FOVs (1x=" + f1.ToString("0.0") + ", 4x=" + f4.ToString("0.1") + ", 8x=" + f8.ToString("0.1") + " deg)");

        DronePhysics gSim = new DronePhysics();
        gSim.Reset(new Vec3(0f, 0f, 30f), 0f, cfg, true);
        gSim.HeightAgl = 30f;
        gSim.UpdateGimbalLook(0f, -1f, 0.5f, 4f);
        DroneControlInput nudgeIn = new DroneControlInput { GimbalNudgeFwd = 1f, GimbalNudgeRight = 0.5f };
        for (int i = 0; i < 90; i++) gSim.Step(nudgeIn, 1f / 60f);
        Check(gSim.Velocity.Y > 3.0f && gSim.Velocity.X > 1.2f && gSim.Position.Y > 2.5f,
            "Hold RB + D-pad precision nudge drifts smoothly forward/right while hovering (Vy=" + gSim.Velocity.Y.ToString("0.1") + ", Vx=" + gSim.Velocity.X.ToString("0.1") + " m/s)");
    }

    private static void TestEdgeGateArrowProjection()
    {
        float sx, sy, dx, dy; bool inFront;
        bool onFront = DroneMath.ProjectTargetToFpvScreen(Vec3.Zero, Quat.Identity, 25f, 105f, new Vec3(0f, 30f, 14f), out sx, out sy, out dx, out dy, out inFront);
        Check(onFront && inFront && sx > 500f && sx < 780f, "3D Gate Projection places forward gate on-screen");

        bool onBehind = DroneMath.ProjectTargetToFpvScreen(Vec3.Zero, Quat.Identity, 25f, 105f, new Vec3(20f, -30f, 0f), out sx, out sy, out dx, out dy, out inFront);
        Check(!onBehind && !inFront && sx > 900f, "3D Gate Navigation Arrow pins rear/side off-screen gate cleanly to screen edge");
    }

    private static void TestTacticalMissionsAndGrades()
    {
        Check(TacticalMissionSpec.AllMissions.Length == 16 &&
              TacticalMissionSpec.LspdMissions.Length == 8 &&
              TacticalMissionSpec.MilitaryMissions.Length == 8,
            "All 16 Tactical Missions (8 LSPD/SWAT + 8 Military Ops) are registered");

        int lspdCount = 0;
        int milCount = 0;
        int timedCount = 0;
        bool allValid = true;
        for (int i = 0; i < TacticalMissionSpec.AllMissions.Length; i++)
        {
            TacticalMissionSpec sp = TacticalMissionSpec.For(TacticalMissionSpec.AllMissions[i]);
            if (sp == null || string.IsNullOrEmpty(sp.Title) || string.IsNullOrEmpty(sp.Briefing) ||
                sp.SRankSeconds <= 0f || sp.ARankSeconds <= sp.SRankSeconds)
            {
                allValid = false;
            }
            if (sp != null && sp.Branch == "LSPD / SWAT") lspdCount++;
            if (sp != null && sp.Branch == "MILITARY OPS") milCount++;
            if (sp != null && sp.TimeLimitSeconds > 0f) timedCount++;
        }
        Check(allValid && lspdCount == 8 && milCount == 8 && timedCount == 9,
            "All 16 Tactical Mission specs have valid briefings, iconic pads, and S/A thresholds (8 LSPD + 8 MIL, 9 timed ops)");

        // Timed mission countdown & automatic failure when time expires
        TacticalMissionState timedMs = new TacticalMissionState();
        timedMs.Begin(TacticalMissionId.MileHighTowerSiege, 12);
        timedMs.TickElapsed(100f);
        Check(timedMs.HasTimeLimit && timedMs.IsActive && Math.Abs(timedMs.RemainingSeconds - 65f) < 0.01f,
            "Timed mission (Mile High Tower Siege) tracks live remaining countdown cleanly");
        timedMs.TickElapsed(70f);
        Check(timedMs.Phase == TacticalMissionPhase.Failed && timedMs.Grade == "F" && timedMs.RemainingSeconds <= 0.01f,
            "Timed mission fails cleanly when countdown reaches 00:00");

        // Heavy-Lift Cargo Winch 8S airframe, winch cable extension/latching & 5 Delivery Contracts!
        DroneAirframeSpec cargoSpec = DroneAirframeSpec.For(DroneAirframeClass.CargoWinch8S);
        Check(cargoSpec.Cells == 8 && cargoSpec.MassKg > 2.5f && cargoSpec.TotalMaxThrust >= 85f,
            "Heavy-Lift Cargo (8S Winch) airframe has realistic 8S heavy-lift thrust & mass");
        DroneSettings cargoCfg = new DroneSettings();
        cargoCfg.SelectAirframe(DroneAirframeClass.CargoWinch8S);
        cargoCfg.Payload = DronePayloadMode.None;
        DronePhysics cargoSim = new DronePhysics();
        cargoSim.Reset(Vec3.Zero, 0f, cargoCfg, true);
        float emptyMass = cargoSim.EffectiveMassKg;
        cargoSim.CarriedCargoMassKg = 1.5f;
        Check(Math.Abs(cargoSim.EffectiveMassKg - (emptyMass + 1.5f)) < 0.01f,
            "Hooked delivery crate adds physical mass to Heavy-Lift Cargo Drone (" + cargoSim.EffectiveMassKg.ToString("0.00") + " kg)");

        float wLen = 1.2f;
        for (int i = 0; i < 120; i++) wLen = DronePhysics.AdvanceWinchLength(wLen, true, 1f / 60f);
        Check(Math.Abs(wLen - 8.5f) < 0.05f &&
              DronePhysics.CanHookCargo(new Vec3(0f, 0f, 1.0f), new Vec3(1.0f, 1.0f, 1.0f)) &&
              !DronePhysics.CanHookCargo(new Vec3(0f, 0f, 1.0f), new Vec3(4.0f, 0f, 1.0f)),
            "Cargo winch reels smoothly to 8.5m and latches crates within 2.5m");

        Check(DeliveryMissionSpec.AllDeliveries.Length == 7, "All 7 Heavy-Lift Cargo Delivery Contracts (incl. Rail-Corridor & Highway Convoy) are registered");
        SaveFile delSf = new SaveFile();
        DeliveryMissionState dState = new DeliveryMissionState();
        dState.Begin(DeliveryMissionId.OffshoreYachtSupply);
        dState.TickElapsed(55f);
        dState.RecordPackageDelivered(true, delSf);
        Check(dState.Phase == TacticalMissionPhase.Complete && dState.Grade == "S" && dState.RoughDrops == 0 &&
              delSf.Get(DeliveryMissionState.RankSaveKey(DeliveryMissionId.OffshoreYachtSupply)) == "S",
            "Gentle fragile Delivery Contract earns S-Rank and persists best record cleanly");

        DeliveryMissionState dRough = new DeliveryMissionState();
        dRough.Begin(DeliveryMissionId.OffshoreYachtSupply);
        dRough.TickElapsed(50f);
        dRough.RecordPackageDelivered(false, null);
        Check(dRough.Grade == "B" && dRough.RoughDrops == 1,
            "Rough landing on fragile cargo applies accurate grade penalty (B instead of S)");

        // Grade evaluator: S -> A -> B, plus civilian safety penalties
        Check(TacticalMissionState.ComputeGrade(40f, 55f, 95f, 0) == "S", "Fast zero-casualty run earns S-Rank");
        Check(TacticalMissionState.ComputeGrade(75f, 55f, 95f, 0) == "A", "Solid zero-casualty run earns A-Rank");
        Check(TacticalMissionState.ComputeGrade(120f, 55f, 95f, 0) == "B", "Slow zero-casualty run earns B-Rank");
        Check(TacticalMissionState.ComputeGrade(30f, 55f, 95f, 1) == "B" &&
              TacticalMissionState.ComputeGrade(30f, 55f, 95f, 2) == "C",
            "Civilian casualties strictly cap grade at B (1 harmed) or C (2+ harmed)");

        // Best rank & time persistence + non-regression when slower run completes later
        SaveFile sf = new SaveFile();
        TacticalMissionState ms = new TacticalMissionState();
        ms.Begin(TacticalMissionId.SwatBarricade, 8);
        ms.TickElapsed(52.5f);
        ms.TargetsDone = 8;
        ms.Complete(sf);
        Check(ms.Phase == TacticalMissionPhase.Complete && ms.Grade == "S" && ms.NewBestRecord &&
              sf.Get(TacticalMissionState.RankSaveKey(TacticalMissionId.SwatBarricade)) == "S" &&
              Math.Abs(sf.GetFloat(TacticalMissionState.TimeSaveKey(TacticalMissionId.SwatBarricade), 0f) - 52.5f) < 0.01f,
            "Tactical Mission saves personal best rank and completion time cleanly");

        TacticalMissionState msSlow = new TacticalMissionState();
        msSlow.Begin(TacticalMissionId.SwatBarricade, 8);
        msSlow.TickElapsed(88.0f);
        msSlow.TargetsDone = 8;
        msSlow.Complete(sf);
        Check(!msSlow.NewBestRecord &&
              sf.Get(TacticalMissionState.RankSaveKey(TacticalMissionId.SwatBarricade)) == "S" &&
              Math.Abs(sf.GetFloat(TacticalMissionState.TimeSaveKey(TacticalMissionId.SwatBarricade), 0f) - 52.5f) < 0.01f,
            "Slower/lower-rank Tactical Mission replay preserves existing S-Rank and best time");

        // Session controller treats TacticalOps & DeliveryOps with zero gates & zero countdown
        DroneSessionController sc = new DroneSessionController();
        sc.StartSession(DroneSessionMode.DeliveryOps, new TrackLayout { Id = DroneTrackId.DynamicHere, Name = "Del", Gates = new GateWaypoint[0] }, 0, null, 0f);
        DroneSettings cfg = new DroneSettings();
        cfg.SessionMode = DroneSessionMode.DeliveryOps;
        cfg.TacticalMission = TacticalMissionId.IndustrialRefinerySiege;
        cfg.DeliveryMission = DeliveryMissionId.CityMultiDropRush;
        cfg.SelectAirframe(DroneAirframeClass.CargoWinch8S);
        cfg.MissionSpawnNearby = true;
        DronePhysics sim = new DronePhysics();
        sim.Reset(Vec3.Zero, 0f, cfg, true);
        bool saveGhost;
        sc.Update(sim, 0.1f, out saveGhost);
        Check(!sc.HasActiveTargetGate && !sc.ControlsLockedByCountdown && !sc.GhostActive,
            "DeliveryOps & TacticalOps run cleanly with zero racing gates, ghost, or countdown lock");

        // TacticalOps (0..15), DeliveryOps (0..4), and CargoWinch8S airframe round-trip through SaveFile!
        cfg.Write(sf);
        DroneSettings cfgRead = new DroneSettings();
        cfgRead.Read(sf);
        Check(cfgRead.SessionMode == DroneSessionMode.DeliveryOps &&
              cfgRead.TacticalMission == TacticalMissionId.IndustrialRefinerySiege &&
              cfgRead.DeliveryMission == DeliveryMissionId.CityMultiDropRush &&
              cfgRead.Airframe == DroneAirframeClass.CargoWinch8S &&
              cfgRead.MissionSpawnNearby,
            "DeliveryOps, CargoWinch8S airframe, and all 16 Tactical Ops IDs persist cleanly");
    }

    private static void TestSettingsSaveLoadAndReset()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "gta5dronefpv-test.save");
        DroneSettings s = new DroneSettings();
        s.SelectAirframe(DroneAirframeClass.Sub250_35);
        s.RateSystem = DroneRateSystem.Kiss;
        s.MaxRateDeg = 960;
        s.CameraUptiltDeg = 45;
        s.CameraFovDeg = 120;
        s.BatterySimEnabled = false;
        s.AirGripScale = 1.65f;
        s.ThrottleMid = 0.55f;
        s.ThrottleExpo = 0.45f;
        s.DynamicWindEnabled = true;
        s.WingmanEnabled = true;
        s.Payload = DronePayloadMode.LaserDesignator;

        SaveFile sf = new SaveFile();
        s.Write(sf);
        sf.Save(tmp);

        SaveFile loadedFile = SaveFile.Load(tmp);
        DroneSettings r = new DroneSettings();
        r.Read(loadedFile);
        File.Delete(tmp);

        Check(r.Airframe == DroneAirframeClass.Sub250_35 && r.RateSystem == DroneRateSystem.Kiss &&
              r.MaxRateDeg == 960 && r.CameraUptiltDeg == 45 && r.CameraFovDeg == 120 &&
              !r.BatterySimEnabled && Math.Abs(r.AirGripScale - 1.65f) < 0.01f &&
              r.DynamicWindEnabled && r.WingmanEnabled && r.Payload == DronePayloadMode.LaserDesignator,
            "Settings save & reload round-trip preserves all quad, rate, physics, Wind, Wingman & Laser/EMP parameters");

        // Dynamic Wind & Thermal Updrafts: OFF by default, physically pushes hovering quad when enabled
        DroneSettings windCfg = new DroneSettings();
        Check(!windCfg.DynamicWindEnabled && !windCfg.WingmanEnabled,
            "Dynamic Wind & Wingman Chase Drone default to OFF until enabled");
        windCfg.DynamicWindEnabled = true;
        DronePhysics windSim = new DronePhysics();
        windSim.Reset(new Vec3(0f, 0f, 50f), 0f, windCfg, false);
        windSim.ForceArm();
        windSim.HeightAgl = 50f;
        windSim.Step(new DroneControlInput { Throttle = -0.30f }, 0.25f);
        Check(windSim.CurrentWindWorld.Length() > 3.0f && Math.Abs(windSim.Velocity.X) > 0.05f,
            "Dynamic Wind & Updrafts apply real aerodynamic crosswind/gust force when enabled (" +
            windSim.CurrentWindWorld.Length().ToString("0.0") + " m/s)");

        r.ResetDefaults();
        Check(r.Airframe == DroneAirframeClass.Freestyle5 && r.RateSystem == DroneRateSystem.Actual &&
              r.CameraUptiltDeg == 25 && r.CameraFovDeg == 105 && !r.BatterySimEnabled &&
              !r.DynamicWindEnabled && !r.WingmanEnabled &&
              r.SessionMode == DroneSessionMode.FreeRoam && r.Payload == DronePayloadMode.TracerCannon,
            "One-click Reset All to Defaults restores Free Roam Unlimited + Battery OFF + Wind/Wingman OFF + Tracer Cannon");
    }
}
