// GTA5DroneFPV - 4 modes (Freestyle, 3-Lap MultiGP Race, Time Trial + 20 Hz Nemesis Ghost,
// 6-Module Educational Training Lab) and 4 tracks (LSIA Runway, LS River Canal, Bando Industrial, Dynamic).
// Pure C# 5, no game types here.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GTA5DroneFPV
{
    public struct GateWaypoint
    {
        public Vec3 Position;
        public float HeadingDeg;
        public float Radius;
        public float DesiredAgl; // AGL offset used when probing terrain height
        public string Tag;

        public GateWaypoint(Vec3 pos, float headingDeg, float radius, float desiredAgl, string tag)
        {
            Position = pos;
            HeadingDeg = headingDeg;
            Radius = radius;
            DesiredAgl = desiredAgl;
            Tag = tag;
        }
    }

    public sealed class TrackLayout
    {
        public DroneTrackId Id;
        public string Name;
        public Vec3 StartPad;
        public float StartHeadingDeg;
        public bool IsFixedWorldTrack;
        public GateWaypoint[] Gates;
    }

    public struct GhostSample
    {
        public float Time;
        public Vec3 Position;
        public Quat Orientation;
    }

    public sealed class GhostLapData
    {
        public float LapTime;
        public float[] GateSplits;
        public List<GhostSample> Samples = new List<GhostSample>();

        public bool HasGhost { get { return LapTime > 0f && Samples != null && Samples.Count >= 2; } }

        public bool Evaluate(float timeSec, out Vec3 pos, out Quat rot)
        {
            if (!HasGhost)
            {
                pos = Vec3.Zero;
                rot = Quat.Identity;
                return false;
            }
            if (timeSec <= Samples[0].Time)
            {
                pos = Samples[0].Position;
                rot = Samples[0].Orientation;
                return true;
            }
            int last = Samples.Count - 1;
            if (timeSec >= Samples[last].Time)
            {
                pos = Samples[last].Position;
                rot = Samples[last].Orientation;
                return true;
            }
            // Binary search for bracketing samples
            int lo = 0, hi = last;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (Samples[mid].Time <= timeSec) lo = mid;
                else hi = mid;
            }
            GhostSample a = Samples[lo];
            GhostSample b = Samples[hi];
            float span = b.Time - a.Time;
            float t = span > 1e-5f ? DroneMath.Clamp((timeSec - a.Time) / span, 0f, 1f) : 0f;
            pos = Vec3.Lerp(a.Position, b.Position, t);
            rot = Quat.Slerp(a.Orientation, b.Orientation, t);
            return true;
        }

        public string Serialize()
        {
            if (!HasGhost) return "";
            StringBuilder sb = new StringBuilder();
            sb.Append(LapTime.ToString("0.000", CultureInfo.InvariantCulture)).Append('|');
            if (GateSplits != null)
            {
                for (int i = 0; i < GateSplits.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(GateSplits[i].ToString("0.00", CultureInfo.InvariantCulture));
                }
            }
            sb.Append('|');
            for (int i = 0; i < Samples.Count; i++)
            {
                GhostSample s = Samples[i];
                if (i > 0) sb.Append(';');
                sb.Append(s.Time.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                  .Append(s.Position.X.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                  .Append(s.Position.Y.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                  .Append(s.Position.Z.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                  .Append(s.Orientation.X.ToString("0.000", CultureInfo.InvariantCulture)).Append(',')
                  .Append(s.Orientation.Y.ToString("0.000", CultureInfo.InvariantCulture)).Append(',')
                  .Append(s.Orientation.Z.ToString("0.000", CultureInfo.InvariantCulture)).Append(',')
                  .Append(s.Orientation.W.ToString("0.000", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        public static GhostLapData Deserialize(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string[] parts = raw.Split('|');
            if (parts.Length < 3) return null;
            float lap;
            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out lap) || lap <= 0f)
                return null;

            GhostLapData data = new GhostLapData { LapTime = lap };
            if (parts[1].Length > 0)
            {
                string[] sp = parts[1].Split(',');
                data.GateSplits = new float[sp.Length];
                for (int i = 0; i < sp.Length; i++)
                {
                    float v;
                    data.GateSplits[i] = float.TryParse(sp[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0f;
                }
            }
            string[] frames = parts[2].Split(';');
            for (int i = 0; i < frames.Length; i++)
            {
                string[] f = frames[i].Split(',');
                if (f.Length != 8) continue;
                float t, x, y, z, qx, qy, qz, qw;
                if (float.TryParse(f[0], NumberStyles.Float, CultureInfo.InvariantCulture, out t) &&
                    float.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
                    float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out y) &&
                    float.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out z) &&
                    float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out qx) &&
                    float.TryParse(f[5], NumberStyles.Float, CultureInfo.InvariantCulture, out qy) &&
                    float.TryParse(f[6], NumberStyles.Float, CultureInfo.InvariantCulture, out qz) &&
                    float.TryParse(f[7], NumberStyles.Float, CultureInfo.InvariantCulture, out qw))
                {
                    data.Samples.Add(new GhostSample
                    {
                        Time = t,
                        Position = new Vec3(x, y, z),
                        Orientation = new Quat(qx, qy, qz, qw).Normalized()
                    });
                }
            }
            return data.HasGhost ? data : null;
        }
    }

    public static class DroneTracks
    {
        public static readonly DroneTrackId[] MenuOrder =
        {
            DroneTrackId.LsiaRunway,
            DroneTrackId.LsRiverCanal,
            DroneTrackId.BandoIndustrial,
            DroneTrackId.SandyShores,
            DroneTrackId.McKenzieGrapeseed,
            DroneTrackId.RedwoodLights,
            DroneTrackId.RonWindFarm,
            DroneTrackId.MountChiliad,
            DroneTrackId.GalileoObservatory,
            DroneTrackId.DelPerroCoast,
            DroneTrackId.DynamicHere
        };

        /// <summary>Builds a track layout from relative (right, forward, agl) waypoints around a start pad.</summary>
        private static TrackLayout BuildRelative(
            DroneTrackId id, string name, Vec3 startPad, float headingDeg, bool fixedWorld, float[,] specs, float defaultRadius)
        {
            double rad = headingDeg * Math.PI / 180.0;
            Vec3 fwd = new Vec3(-(float)Math.Sin(rad), (float)Math.Cos(rad), 0f);
            Vec3 right = new Vec3(fwd.Y, -fwd.X, 0f);

            int count = specs.GetLength(0);
            GateWaypoint[] gates = new GateWaypoint[count];
            for (int i = 0; i < count; i++)
            {
                Vec3 pt = startPad + right * specs[i, 0] + fwd * specs[i, 1] + new Vec3(0f, 0f, specs[i, 2]);
                gates[i] = new GateWaypoint(pt, headingDeg, defaultRadius, specs[i, 2], "G" + (i + 1).ToString(CultureInfo.InvariantCulture));
            }
            ComputeGateHeadings(gates);
            return new TrackLayout
            {
                Id = id,
                Name = name,
                StartPad = startPad,
                StartHeadingDeg = headingDeg,
                IsFixedWorldTrack = fixedWorld,
                Gates = gates
            };
        }

        public static void ComputeGateHeadings(GateWaypoint[] gates)
        {
            if (gates == null || gates.Length == 0) return;
            for (int i = 0; i < gates.Length; i++)
            {
                Vec3 cur = gates[i].Position;
                Vec3 next = gates[(i + 1) % gates.Length].Position;
                Vec3 d = next - cur;
                gates[i].HeadingDeg = (float)(Math.Atan2(-d.X, d.Y) * 180.0 / Math.PI);
            }
        }

        public static TrackLayout BuildTrack(DroneTrackId trackId, Vec3 playerPos, float playerHeading)
        {
            if (trackId == DroneTrackId.LsiaRunway)
            {
                // Los Santos International Airport Runway Pro Circuit (wide high-speed MultiGP layout)
                Vec3 pad = new Vec3(-1336.0f, -3044.0f, 13.94f);
                float hdg = 330f;
                float[,] layout =
                {
                    {   0f,  34f,  3.2f }, // G1: Holeshot straight
                    {  14f,  84f,  4.5f }, // G2: Fast sweeper entry
                    {  44f, 128f,  7.0f }, // G3: Wide right apex
                    {  64f,  88f, 14.5f }, // G4: High Split-S tower gate
                    {  56f,  46f,  3.2f }, // G5: Dive recovery gate
                    {  24f,  66f,  4.0f }, // G6: Technical chicane left
                    {  -8f,  96f,  5.5f }, // G7: Chicane exit climb
                    { -38f,  62f,  3.0f }, // G8: Low ground-effect skim gate
                    { -24f,  20f,  4.2f }, // G9: Hairpin turn to finish
                    {   0f,  10f,  3.2f }  // G10: Start/Finish gate
                };
                return BuildRelative(trackId, "LSIA Runway Pro Circuit", pad, hdg, true, layout, 4.2f);
            }

            if (trackId == DroneTrackId.LsRiverCanal)
            {
                // Verified La Mesa concrete storm drain floor (flat concrete channel running south)
                Vec3 pad = new Vec3(709.3f, -1082.0f, 22.0f);
                float hdg = 180f;
                float[,] layout =
                {
                    {   0f,  30f,  3.2f }, // G1: Straight trench holeshot
                    { -10f,  74f,  4.2f }, // G2: West concrete wall skim
                    {  10f, 120f,  4.2f }, // G3: East bank slalom
                    {  -6f, 168f, 11.5f }, // G4: Bridge powerloop high gate
                    {   2f, 198f,  3.4f }, // G5: Low channel apex
                    {  11f, 148f,  5.0f }, // G6: Return east bank
                    {  -9f,  96f,  4.2f }, // G7: Return west slalom
                    {   0f,  22f,  3.2f }  // G8: Finish sprint
                };
                return BuildRelative(trackId, "LS River Concrete Canal", pad, hdg, true, layout, 4.2f);
            }

            if (trackId == DroneTrackId.BandoIndustrial)
            {
                // Wide-open Port of Los Santos / Terminal container & gantry-crane industrial yard (clear G1!)
                Vec3 pad = new Vec3(1120.4f, -2965.1f, 5.8f);
                float hdg = 0f;
                float[,] layout =
                {
                    {   0f,  28f,  4.0f }, // G1: Wide open tarmac launch
                    {  18f,  66f,  7.0f }, // G2: Container lane sweeper
                    {  38f, 102f, 15.0f }, // G3: Crane climb gate
                    {  12f, 126f, 19.0f }, // G4: High gantry dive entry
                    { -18f,  96f,  5.5f }, // G5: Dive recovery gate
                    { -32f,  54f,  8.5f }, // G6: Shipping yard crossover
                    { -14f,  22f,  4.5f }, // G7: Return chicane
                    {   0f,  10f,  3.8f }  // G8: Yard finish
                };
                return BuildRelative(trackId, "Bando / Industrial Port Yard", pad, hdg, true, layout, 4.4f);
            }

            if (trackId == DroneTrackId.SandyShores)
            {
                // Blaine County Sandy Shores Airfield (high-speed desert runway & hangar MultiGP circuit)
                Vec3 pad = new Vec3(1682.2f, 3280.0f, 40.6f);
                float hdg = 285f;
                float[,] layout =
                {
                    {   0f,  36f,  3.4f }, // G1: Desert runway holeshot
                    {  16f,  90f,  4.8f }, // G2: High-speed sweeper
                    {  48f, 138f,  7.5f }, // G3: Wide dirt apex
                    {  66f,  96f, 15.0f }, // G4: Desert Split-S tower gate
                    {  54f,  48f,  3.5f }, // G5: Dive pullout
                    {  20f,  72f,  4.2f }, // G6: Midfield chicane
                    { -16f, 104f,  6.0f }, // G7: Hangar line climb
                    { -42f,  64f,  3.2f }, // G8: Low dust-skim gate
                    { -22f,  22f,  4.2f }, // G9: Hairpin return
                    {   0f,  10f,  3.4f }  // G10: Finish line
                };
                return BuildRelative(trackId, "Sandy Shores Airfield (Desert)", pad, hdg, true, layout, 4.4f);
            }

            if (trackId == DroneTrackId.McKenzieGrapeseed)
            {
                // McKenzie Field / Grapeseed Country Farmland & Dirt Airstrip
                Vec3 pad = new Vec3(2124.6f, 4805.3f, 40.5f);
                float hdg = 288f;
                float[,] layout =
                {
                    {   0f,  32f,  3.5f }, // G1: Dirt strip holeshot
                    { -14f,  82f,  5.0f }, // G2: Field sweeper left
                    { -40f, 126f,  8.5f }, // G3: Farmland outer apex
                    { -12f, 152f, 14.5f }, // G4: High barn dive gate
                    {  22f, 118f,  4.2f }, // G5: Low crop-skim recovery
                    {  36f,  68f,  6.0f }, // G6: Orchard return curve
                    {  16f,  26f,  3.8f }, // G7: Final approach
                    {   0f,  10f,  3.4f }  // G8: Airstrip finish
                };
                return BuildRelative(trackId, "McKenzie Field / Grapeseed", pad, hdg, true, layout, 4.4f);
            }

            if (trackId == DroneTrackId.RedwoodLights)
            {
                // Redwood Lights Motocross Dirt Track (Grand Senora Desert)
                Vec3 pad = new Vec3(1088.0f, 2156.0f, 54.0f);
                float hdg = 350f;
                float[,] layout =
                {
                    {   0f,  28f,  3.6f }, // G1: Dirt start straight
                    {  22f,  64f,  5.5f }, // G2: Berm sweeper right
                    {  48f,  96f,  8.0f }, // G3: Tabletop jump crest
                    {  28f, 132f, 13.5f }, // G4: Bowl dive tower gate
                    { -10f, 114f,  4.2f }, // G5: Whoops low skim
                    { -36f,  78f,  6.5f }, // G6: Outer dirt hairpin
                    { -22f,  34f,  4.0f }, // G7: Rhythm exit
                    {   0f,  10f,  3.5f }  // G8: Dirt finish
                };
                return BuildRelative(trackId, "Redwood Lights Dirt Track", pad, hdg, true, layout, 4.5f);
            }

            if (trackId == DroneTrackId.RonWindFarm)
            {
                // RON Alternates Wind Farm (Blaine County turbine valley & ridge slalom)
                Vec3 pad = new Vec3(2350.0f, 1850.0f, 65.0f);
                float hdg = 105f;
                float[,] layout =
                {
                    {   0f,  34f,  4.5f }, // G1: Valley launch
                    {  24f,  84f,  8.0f }, // G2: Turbine corridor right
                    {  56f, 134f, 16.0f }, // G3: High blade-sweep climb
                    {  20f, 174f, 22.0f }, // G4: Ridge dive gate
                    { -22f, 136f,  7.0f }, // G5: Valley floor dive pullout
                    { -44f,  82f,  9.5f }, // G6: Rolling hill sweeper
                    { -20f,  32f,  5.0f }, // G7: Return ridge
                    {   0f,  12f,  4.2f }  // G8: Pad finish
                };
                return BuildRelative(trackId, "RON Alternates Wind Farm", pad, hdg, true, layout, 4.8f);
            }

            if (trackId == DroneTrackId.MountChiliad)
            {
                // Mount Chiliad Summit & Ridge Mountain-Surfing Circuit
                Vec3 pad = new Vec3(450.7f, 5566.6f, 796.0f);
                float hdg = 205f;
                float[,] layout =
                {
                    {   0f,  34f,  5.5f }, // G1: Summit ridge launch
                    {  28f,  86f, 10.0f }, // G2: West cliff sweep
                    {  62f, 138f, 14.0f }, // G3: Mountain-surf drop-in
                    {  24f, 176f, 18.0f }, // G4: Canyon saddle turn
                    { -28f, 144f, 14.0f }, // G5: East face climb
                    { -48f,  88f, 11.0f }, // G6: Ridge-crest skim
                    { -20f,  38f,  7.0f }, // G7: Summit approach
                    {   0f,  12f,  5.0f }  // G8: Peak finish
                };
                return BuildRelative(trackId, "Mount Chiliad Summit & Ridge", pad, hdg, true, layout, 5.0f);
            }

            if (trackId == DroneTrackId.GalileoObservatory)
            {
                // Galileo Observatory & Vinewood Hills Ridge Run
                Vec3 pad = new Vec3(-438.8f, 1076.1f, 352.4f);
                float hdg = 175f;
                float[,] layout =
                {
                    {   0f,  32f,  4.5f }, // G1: Terrace launch overlooking LS
                    {  26f,  78f,  8.5f }, // G2: West hillside sweeper
                    {  52f, 124f, 14.0f }, // G3: Canyon rim dive entry
                    {  14f, 152f, 16.0f }, // G4: Skyline powerloop gate
                    { -28f, 116f,  7.5f }, // G5: East slope climb
                    { -38f,  66f,  6.0f }, // G6: Ridge return
                    { -16f,  26f,  4.8f }, // G7: Observatory approach
                    {   0f,  10f,  4.2f }  // G8: Plaza finish
                };
                return BuildRelative(trackId, "Galileo Observatory & Hills", pad, hdg, true, layout, 4.6f);
            }

            if (trackId == DroneTrackId.DelPerroCoast)
            {
                // Del Perro Pier & Vespucci Beach Coastal Slalom
                Vec3 pad = new Vec3(-1650.0f, -1033.0f, 13.0f);
                float hdg = 140f;
                float[,] layout =
                {
                    {   0f,  34f,  4.0f }, // G1: Beachfront launch
                    {  18f,  84f,  5.5f }, // G2: Surf-line sweeper
                    {  34f, 136f,  9.5f }, // G3: Ocean breeze climb
                    {   8f, 168f, 15.0f }, // G4: High boardwalk dive gate
                    { -20f, 128f,  4.2f }, // G5: Sand-skim pullout
                    { -30f,  76f,  5.5f }, // G6: Boardwalk chicane
                    { -14f,  30f,  4.2f }, // G7: Pier return
                    {   0f,  10f,  3.8f }  // G8: Beach finish
                };
                return BuildRelative(trackId, "Del Perro Pier & Vespucci Coast", pad, hdg, true, layout, 4.5f);
            }

            // Dynamic Track: spawn 8-gate circuit directly ahead of current player position
            float[,] dyn =
            {
                {   0f,  26f,  3.4f },
                {  14f,  58f,  5.5f },
                {  36f,  84f,  9.5f },
                {  54f,  58f, 15.5f },
                {  44f,  24f,  3.8f },
                {  20f,  10f,  2.8f },
                { -16f,  34f,  6.0f },
                {  -8f,  10f,  3.4f }
            };
            return BuildRelative(DroneTrackId.DynamicHere, "Dynamic Track (Here)", playerPos, playerHeading, false, dyn, 4.0f);
        }

        public static TrackLayout BuildTrainingLayout(int moduleIndex, Vec3 origin, float headingDeg)
        {
            if (moduleIndex == 0)
            {
                // Module 1: Arming & Hover (hover box right ahead)
                float[,] g = { { 0f, 6f, 3.0f } };
                return BuildRelative(DroneTrackId.DynamicHere, "Module 1: Arming & Hover", origin, headingDeg, false, g, 4.5f);
            }
            if (moduleIndex == 1)
            {
                // Module 2: Throttle & Altitude (low ring -> high ring -> low ring)
                float[,] g =
                {
                    { 0f, 12f,  4.0f },
                    { 0f, 16f, 12.0f },
                    { 0f, 20f,  4.0f }
                };
                return BuildRelative(DroneTrackId.DynamicHere, "Module 2: Throttle & Altitude", origin, headingDeg, false, g, 4.5f);
            }
            if (moduleIndex == 2)
            {
                // Module 3: Coordinated Turns (4 wide sweeping banked gates)
                float[,] g =
                {
                    {   0f, 26f, 5.0f },
                    {  24f, 56f, 6.0f },
                    {  10f, 88f, 6.0f },
                    { -18f, 64f, 5.0f }
                };
                return BuildRelative(DroneTrackId.DynamicHere, "Module 3: Coordinated Turns", origin, headingDeg, false, g, 5.0f);
            }
            if (moduleIndex == 3)
            {
                // Module 4: Racing Gates (tight 6-gate MultiGP sequence)
                float[,] g =
                {
                    {   0f, 24f, 3.5f },
                    {  12f, 52f, 4.5f },
                    {  -8f, 78f, 5.5f },
                    { -28f, 58f, 4.0f },
                    { -16f, 28f, 3.5f },
                    {   0f, 12f, 3.5f }
                };
                return BuildRelative(DroneTrackId.DynamicHere, "Module 4: Racing Gates", origin, headingDeg, false, g, 4.0f);
            }
            if (moduleIndex == 4)
            {
                // Module 5: Acro Backflip & Barrel Roll (open airspace high marker)
                float[,] g = { { 0f, 20f, 16.0f } };
                return BuildRelative(DroneTrackId.DynamicHere, "Module 5: Acro Backflip & Roll", origin, headingDeg, false, g, 8.0f);
            }
            // Module 6: Split-S & Powerloop (High Split-S entry -> Low exit -> Tower Powerloop gate)
            float[,] g6 =
            {
                { 0f, 28f, 18.0f }, // High Split-S entry
                { 0f, 28f,  3.8f }, // Low Split-S pullout
                { 0f, 56f,  4.0f }  // Powerloop tower gate
            };
            return BuildRelative(DroneTrackId.DynamicHere, "Module 6: Split-S & Powerloop", origin, headingDeg, false, g6, 5.2f);
        }

        public static string TrainingModuleName(int index)
        {
            switch (index)
            {
                case 0: return "1. Arming & Stable Hover";
                case 1: return "2. Throttle & Altitude";
                case 2: return "3. Coordinated Turns";
                case 3: return "4. Racing Gates & Lines";
                case 4: return "5. Acro Backflip & Roll";
                default: return "6. Split-S & Powerloop";
            }
        }
    }

    public enum RacePhase
    {
        Idle = 0,
        WaitingArm = 1,
        Countdown = 2,
        Running = 3,
        Finished = 4
    }

    /// <summary>
    /// Coordinates MultiGP 3-Lap Race, Time Trial + 20 Hz Nemesis Ghost, and the 6-Module Educational Training Lab.
    /// </summary>
    public sealed class DroneSessionController
    {
        public const int RaceTotalLaps = 3;
        public const float GhostSampleInterval = 0.05f; // 20 Hz exact
        public const int MaxGhostSamples = 2400;        // 120 seconds max per lap

        public DroneSessionMode Mode;
        public TrackLayout Layout;
        public RacePhase Phase;

        // Race / Time Trial telemetry
        public float CountdownSeconds;
        public int CurrentLap;
        public int GateIndex;
        public float CurrentLapTime;
        public float TotalRaceTime;
        public float HoleshotTime;
        public float[] LapTimes = new float[RaceTotalLaps];
        public float LastLapTime;
        public float BestSessionLap;
        public float SavedBestLap;
        public float LastSplitDelta;
        public float SplitDeltaBannerTimer;
        public bool NewPersonalBest;

        // 20 Hz Nemesis Ghost
        public GhostLapData BestGhost;
        private readonly List<GhostSample> liveRecording = new List<GhostSample>();
        private float[] liveGateSplits;
        private float ghostRecordAccum;
        public bool GhostActive;
        public Vec3 GhostPos;
        public Quat GhostRot;

        // 6-Module Training Curriculum state
        public int TrainingModule;
        public int TrainingStep;
        public float TrainingHoldSeconds;
        public float TrainingFlipAccumDeg;
        public bool TrainingSawInverted;
        public bool TrainingComplete;
        public string TrainingPrompt;
        public string TrainingHint;
        public float TrainingProgress;

        // Sound/event triggers consumed by DroneWorld
        public bool EventGatePassed;
        public bool EventLapComplete;
        public bool EventRaceFinished;
        public bool EventCountdownTick;
        public bool EventGoSignal;
        public bool EventTrainingStepComplete;

        private int lastCountdownInt;

        public void StartSession(DroneSessionMode mode, TrackLayout layout, int trainingModule, GhostLapData savedGhost, float savedBestLap)
        {
            Mode = mode;
            Layout = layout;
            TrainingModule = Math.Max(0, Math.Min(5, trainingModule));
            BestGhost = savedGhost;
            SavedBestLap = savedBestLap;
            if (BestGhost != null && (SavedBestLap <= 0f || BestGhost.LapTime < SavedBestLap))
                SavedBestLap = BestGhost.LapTime;

            ResetRunState();
        }

        public void ResetRunState()
        {
            CurrentLap = 1;
            GateIndex = 0;
            CurrentLapTime = 0f;
            TotalRaceTime = 0f;
            HoleshotTime = 0f;
            for (int i = 0; i < LapTimes.Length; i++) LapTimes[i] = 0f;
            LastLapTime = 0f;
            BestSessionLap = 0f;
            LastSplitDelta = 0f;
            SplitDeltaBannerTimer = 0f;
            NewPersonalBest = false;

            liveRecording.Clear();
            liveGateSplits = Layout != null && Layout.Gates != null ? new float[Layout.Gates.Length] : null;
            ghostRecordAccum = 0f;
            GhostActive = false;

            TrainingStep = 0;
            TrainingHoldSeconds = 0f;
            TrainingFlipAccumDeg = 0f;
            TrainingSawInverted = false;
            TrainingComplete = false;
            TrainingProgress = 0f;
            UpdateTrainingPrompts();

            if (Mode == DroneSessionMode.MultiGpRace)
            {
                Phase = RacePhase.WaitingArm;
                CountdownSeconds = 3.0f;
                lastCountdownInt = 4;
            }
            else if (Mode == DroneSessionMode.TimeTrialGhost)
            {
                Phase = RacePhase.Running;
                CountdownSeconds = 0f;
            }
            else if (Mode == DroneSessionMode.TrainingLab)
            {
                Phase = RacePhase.Running;
                CountdownSeconds = 0f;
            }
            else
            {
                Phase = RacePhase.Idle;
                CountdownSeconds = 0f;
            }
        }

        public bool ControlsLockedByCountdown
        {
            get { return Mode == DroneSessionMode.MultiGpRace && Phase == RacePhase.Countdown; }
        }

        public bool HasActiveTargetGate
        {
            get
            {
                if (Layout == null || Layout.Gates == null || Layout.Gates.Length == 0) return false;
                if (Mode == DroneSessionMode.Freestyle || Mode == DroneSessionMode.FreeRoam || Mode == DroneSessionMode.TacticalOps || Mode == DroneSessionMode.DeliveryOps) return false;
                if (Mode == DroneSessionMode.MultiGpRace && Phase == RacePhase.Finished) return false;
                if (Mode == DroneSessionMode.TrainingLab && TrainingComplete) return false;
                return GateIndex >= 0 && GateIndex < Layout.Gates.Length;
            }
        }

        public Vec3 ActiveTargetGatePos
        {
            get { return HasActiveTargetGate ? Layout.Gates[GateIndex].Position : Vec3.Zero; }
        }

        public void Update(DronePhysics sim, float dt, out bool saveGhostNow)
        {
            saveGhostNow = false;
            EventGatePassed = false;
            EventLapComplete = false;
            EventRaceFinished = false;
            EventCountdownTick = false;
            EventGoSignal = false;
            EventTrainingStepComplete = false;

            if (SplitDeltaBannerTimer > 0f)
            {
                SplitDeltaBannerTimer -= dt;
                if (SplitDeltaBannerTimer < 0f) SplitDeltaBannerTimer = 0f;
            }

            if (Mode == DroneSessionMode.Freestyle || Mode == DroneSessionMode.FreeRoam || Mode == DroneSessionMode.TacticalOps || Mode == DroneSessionMode.DeliveryOps)
            {
                GhostActive = false;
                return;
            }

            if (Mode == DroneSessionMode.TrainingLab)
            {
                GhostActive = false;
                UpdateTraining(sim, dt);
                return;
            }

            // MultiGP Race Countdown handling
            if (Mode == DroneSessionMode.MultiGpRace)
            {
                if (Phase == RacePhase.WaitingArm)
                {
                    if (sim.Armed)
                    {
                        Phase = RacePhase.Countdown;
                        CountdownSeconds = 3.0f;
                        lastCountdownInt = 4;
                    }
                    return;
                }
                if (Phase == RacePhase.Countdown)
                {
                    CountdownSeconds -= dt;
                    int ceil = (int)Math.Ceiling(CountdownSeconds);
                    if (ceil < lastCountdownInt && ceil >= 1)
                    {
                        lastCountdownInt = ceil;
                        EventCountdownTick = true;
                    }
                    if (CountdownSeconds <= 0f)
                    {
                        CountdownSeconds = 0f;
                        Phase = RacePhase.Running;
                        EventGoSignal = true;
                    }
                    return;
                }
                if (Phase == RacePhase.Finished)
                {
                    GhostActive = false;
                    return;
                }
            }

            // Running (MultiGP Race or Time Trial + Nemesis Ghost)
            if (!sim.Armed) return;

            CurrentLapTime += dt;
            if (Mode == DroneSessionMode.MultiGpRace) TotalRaceTime += dt;

            // Record 20 Hz ghost samples during active lap
            ghostRecordAccum += dt;
            if (liveRecording.Count == 0 || (ghostRecordAccum >= GhostSampleInterval && liveRecording.Count < MaxGhostSamples))
            {
                ghostRecordAccum = 0f;
                liveRecording.Add(new GhostSample
                {
                    Time = CurrentLapTime,
                    Position = sim.Position,
                    Orientation = sim.Orientation
                });
            }

            // Evaluate 20 Hz Nemesis Ghost playback in Time Trial (or Race if PB exists)
            if (BestGhost != null && BestGhost.HasGhost && (Mode == DroneSessionMode.TimeTrialGhost || Mode == DroneSessionMode.MultiGpRace))
            {
                GhostActive = BestGhost.Evaluate(CurrentLapTime, out GhostPos, out GhostRot);
            }
            else
            {
                GhostActive = false;
            }

            if (Layout == null || Layout.Gates == null || Layout.Gates.Length == 0) return;
            GateWaypoint target = Layout.Gates[GateIndex];
            if (Vec3.Distance(sim.Position, target.Position) <= target.Radius)
            {
                // Record split time & compare vs PB ghost
                if (liveGateSplits != null && GateIndex < liveGateSplits.Length)
                {
                    liveGateSplits[GateIndex] = CurrentLapTime;
                    if (BestGhost != null && BestGhost.GateSplits != null && GateIndex < BestGhost.GateSplits.Length && BestGhost.GateSplits[GateIndex] > 0f)
                    {
                        LastSplitDelta = CurrentLapTime - BestGhost.GateSplits[GateIndex];
                        SplitDeltaBannerTimer = 2.2f;
                    }
                }

                // MultiGP Holeshot = Gate 1 split on Lap 1
                if (Mode == DroneSessionMode.MultiGpRace && CurrentLap == 1 && GateIndex == 0 && HoleshotTime <= 0f)
                {
                    HoleshotTime = CurrentLapTime;
                }

                GateIndex++;
                if (GateIndex >= Layout.Gates.Length)
                {
                    // Lap finished!
                    GateIndex = 0;
                    LastLapTime = CurrentLapTime;
                    if (BestSessionLap <= 0f || LastLapTime < BestSessionLap) BestSessionLap = LastLapTime;
                    if (Mode == DroneSessionMode.MultiGpRace && CurrentLap >= 1 && CurrentLap <= RaceTotalLaps)
                        LapTimes[CurrentLap - 1] = LastLapTime;

                    // Check Personal Best & save 20 Hz Nemesis Ghost
                    if (SavedBestLap <= 0f || LastLapTime < SavedBestLap)
                    {
                        SavedBestLap = LastLapTime;
                        NewPersonalBest = true;
                        GhostLapData pb = new GhostLapData
                        {
                            LapTime = LastLapTime,
                            GateSplits = liveGateSplits != null ? (float[])liveGateSplits.Clone() : null,
                            Samples = new List<GhostSample>(liveRecording)
                        };
                        BestGhost = pb;
                        saveGhostNow = true;
                    }

                    liveRecording.Clear();
                    ghostRecordAccum = 0f;
                    CurrentLapTime = 0f;

                    if (Mode == DroneSessionMode.MultiGpRace && CurrentLap >= RaceTotalLaps)
                    {
                        Phase = RacePhase.Finished;
                        EventRaceFinished = true;
                    }
                    else
                    {
                        CurrentLap++;
                        EventLapComplete = true;
                    }
                }
                else
                {
                    EventGatePassed = true;
                }
            }
        }

        private void UpdateTraining(DronePhysics sim, float dt)
        {
            if (TrainingComplete) return;

            if (TrainingModule == 0)
            {
                // Module 1: Arming & Stable Hover
                if (TrainingStep == 0)
                {
                    TrainingProgress = sim.Armed ? 1f : sim.ArmProgress;
                    if (sim.Armed)
                    {
                        TrainingStep = 1;
                        TrainingHoldSeconds = 0f;
                        EventTrainingStepComplete = true;
                    }
                }
                else
                {
                    bool inBand = sim.Armed && sim.HeightAgl >= 1.5f && sim.HeightAgl <= 5.5f && sim.Velocity.Length() <= 4.0f;
                    if (inBand) TrainingHoldSeconds += dt;
                    else TrainingHoldSeconds = Math.Max(0f, TrainingHoldSeconds - dt * 0.5f);
                    TrainingProgress = DroneMath.Clamp(TrainingHoldSeconds / 3.0f, 0f, 1f);
                    if (TrainingHoldSeconds >= 3.0f)
                    {
                        TrainingComplete = true;
                        EventTrainingStepComplete = true;
                    }
                }
            }
            else if (TrainingModule == 1)
            {
                // Module 2: Throttle Control & Altitude (Gate 0 low -> Gate 1 high hold -> Gate 2 low)
                GateIndex = Math.Min(TrainingStep, Layout.Gates.Length - 1);
                GateWaypoint g = Layout.Gates[GateIndex];
                float dist = Vec3.Distance(sim.Position, g.Position);
                if (TrainingStep == 1)
                {
                    if (sim.Armed && dist <= g.Radius) TrainingHoldSeconds += dt;
                    else TrainingHoldSeconds = Math.Max(0f, TrainingHoldSeconds - dt * 0.4f);
                    TrainingProgress = DroneMath.Clamp(TrainingHoldSeconds / 1.5f, 0f, 1f);
                    if (TrainingHoldSeconds >= 1.5f)
                    {
                        TrainingStep = 2;
                        TrainingHoldSeconds = 0f;
                        EventTrainingStepComplete = true;
                    }
                }
                else
                {
                    TrainingProgress = DroneMath.Clamp(1f - dist / 25f, 0f, 0.95f);
                    if (sim.Armed && dist <= g.Radius)
                    {
                        TrainingStep++;
                        EventGatePassed = true;
                        if (TrainingStep >= Layout.Gates.Length)
                        {
                            TrainingComplete = true;
                            EventTrainingStepComplete = true;
                        }
                    }
                }
            }
            else if (TrainingModule == 2 || TrainingModule == 3)
            {
                // Module 3: Coordinated Turns | Module 4: Racing Gates
                GateWaypoint g = Layout.Gates[GateIndex];
                TrainingProgress = (float)GateIndex / Layout.Gates.Length;
                if (sim.Armed && Vec3.Distance(sim.Position, g.Position) <= g.Radius)
                {
                    GateIndex++;
                    EventGatePassed = true;
                    if (GateIndex >= Layout.Gates.Length)
                    {
                        GateIndex = Layout.Gates.Length - 1;
                        TrainingProgress = 1f;
                        TrainingComplete = true;
                        EventTrainingStepComplete = true;
                    }
                }
            }
            else if (TrainingModule == 4)
            {
                // Module 5: Acro Backflip & Barrel Roll
                if (TrainingStep == 0)
                {
                    bool ready = sim.Armed && sim.FlightMode == DroneFlightMode.Acro && sim.HeightAgl >= 10f;
                    TrainingProgress = sim.FlightMode == DroneFlightMode.Acro ? DroneMath.Clamp(sim.HeightAgl / 10f, 0f, 1f) : 0.1f;
                    if (ready)
                    {
                        TrainingStep = 1;
                        TrainingFlipAccumDeg = 0f;
                        TrainingSawInverted = false;
                        EventTrainingStepComplete = true;
                    }
                }
                else if (TrainingStep == 1)
                {
                    // Accumulate Pitch Backflip rotation
                    float dp = Math.Abs(sim.BodyOmega.X) * DroneMath.Rad2Deg * dt;
                    if (dp > 1.2f) TrainingFlipAccumDeg += dp;
                    else if (sim.Up.Z > 0.85f && TrainingFlipAccumDeg < 220f) TrainingFlipAccumDeg *= 0.96f;
                    if (sim.Up.Z < -0.35f) TrainingSawInverted = true;
                    TrainingProgress = DroneMath.Clamp(TrainingFlipAccumDeg / 320f, 0f, 1f);
                    if (TrainingSawInverted && TrainingFlipAccumDeg >= 300f && sim.Up.Z > 0.72f)
                    {
                        TrainingStep = 2;
                        TrainingFlipAccumDeg = 0f;
                        TrainingSawInverted = false;
                        EventTrainingStepComplete = true;
                    }
                }
                else
                {
                    // Accumulate Barrel Roll rotation
                    float dr = Math.Abs(sim.BodyOmega.Y) * DroneMath.Rad2Deg * dt;
                    if (dr > 1.2f) TrainingFlipAccumDeg += dr;
                    else if (sim.Up.Z > 0.85f && TrainingFlipAccumDeg < 220f) TrainingFlipAccumDeg *= 0.96f;
                    if (sim.Up.Z < -0.35f) TrainingSawInverted = true;
                    TrainingProgress = DroneMath.Clamp(TrainingFlipAccumDeg / 320f, 0f, 1f);
                    if (TrainingSawInverted && TrainingFlipAccumDeg >= 300f && sim.Up.Z > 0.72f)
                    {
                        TrainingProgress = 1f;
                        TrainingComplete = true;
                        EventTrainingStepComplete = true;
                    }
                }
            }
            else
            {
                // Module 6: Split-S & Powerloop
                if (TrainingStep == 0)
                {
                    // Pass High Entry Gate (Gate 0)
                    GateIndex = 0;
                    TrainingProgress = 0.15f;
                    if (sim.Armed && Vec3.Distance(sim.Position, Layout.Gates[0].Position) <= Layout.Gates[0].Radius)
                    {
                        TrainingStep = 1;
                        TrainingSawInverted = false;
                        EventGatePassed = true;
                    }
                }
                else if (TrainingStep == 1)
                {
                    // Flip inverted & dive through Low Exit Gate (Gate 1)
                    GateIndex = 1;
                    if (sim.Up.Z < -0.25f) TrainingSawInverted = true;
                    TrainingProgress = TrainingSawInverted ? 0.55f : 0.35f;
                    if (sim.Armed && TrainingSawInverted && Vec3.Distance(sim.Position, Layout.Gates[1].Position) <= Layout.Gates[1].Radius)
                    {
                        TrainingStep = 2;
                        TrainingFlipAccumDeg = 0f;
                        TrainingSawInverted = false;
                        EventTrainingStepComplete = true;
                    }
                }
                else if (TrainingStep == 2)
                {
                    // Fly under Tower Gate (Gate 2) to begin Powerloop
                    GateIndex = 2;
                    TrainingProgress = 0.65f;
                    if (sim.Armed && Vec3.Distance(sim.Position, Layout.Gates[2].Position) <= Layout.Gates[2].Radius)
                    {
                        TrainingStep = 3;
                        TrainingFlipAccumDeg = 0f;
                        TrainingSawInverted = false;
                        EventGatePassed = true;
                    }
                }
                else
                {
                    // Complete vertical Powerloop (pitch >= 280 deg + saw inverted) and return through Gate 2!
                    GateIndex = 2;
                    float dp = Math.Abs(sim.BodyOmega.X) * DroneMath.Rad2Deg * dt;
                    if (dp > 1.0f) TrainingFlipAccumDeg += dp;
                    if (sim.Up.Z < -0.35f) TrainingSawInverted = true;
                    TrainingProgress = 0.70f + 0.30f * DroneMath.Clamp(TrainingFlipAccumDeg / 280f, 0f, 1f);
                    if (TrainingSawInverted && TrainingFlipAccumDeg >= 270f && sim.Up.Z > 0.65f &&
                        Vec3.Distance(sim.Position, Layout.Gates[2].Position) <= Layout.Gates[2].Radius * 1.4f)
                    {
                        TrainingProgress = 1f;
                        TrainingComplete = true;
                        EventTrainingStepComplete = true;
                    }
                }
            }

            UpdateTrainingPrompts();
        }

        private void UpdateTrainingPrompts()
        {
            if (TrainingComplete)
            {
                TrainingPrompt = "MODULE COMPLETE!";
                TrainingHint = "Press R / X to replay, or open F11 / D-pad Up for the next module.";
                return;
            }
            if (TrainingModule == 0)
            {
                if (TrainingStep == 0)
                {
                    TrainingPrompt = "STEP 1/2: ARM MOTORS";
                    TrainingHint = "Hold Left Stick DOWN+RIGHT (or S+D) until motors arm.";
                }
                else
                {
                    TrainingPrompt = "STEP 2/2: STABLE HOVER (" + TrainingHoldSeconds.ToString("0.0", CultureInfo.InvariantCulture) + "/3.0s)";
                    TrainingHint = "Hold steady between 1.5m and 5.5m AGL with minimal drift.";
                }
            }
            else if (TrainingModule == 1)
            {
                if (TrainingStep == 0)
                {
                    TrainingPrompt = "STEP 1/3: LOW RING CLIMB";
                    TrainingHint = "Lift smoothly into the green 4m altitude ring.";
                }
                else if (TrainingStep == 1)
                {
                    TrainingPrompt = "STEP 2/3: HIGH ALTITUDE HOLD (" + TrainingHoldSeconds.ToString("0.0", CultureInfo.InvariantCulture) + "/1.5s)";
                    TrainingHint = "Climb to the 12m ring and hold altitude smoothly.";
                }
                else
                {
                    TrainingPrompt = "STEP 3/3: CONTROLLED DESCENT";
                    TrainingHint = "Ease throttle down cleanly through the final 4m ring.";
                }
            }
            else if (TrainingModule == 2)
            {
                TrainingPrompt = "COORDINATED TURNS: GATE " + (GateIndex + 1) + "/" + (Layout != null ? Layout.Gates.Length : 4);
                TrainingHint = "Combine Roll + Yaw together to carve smooth banked turns.";
            }
            else if (TrainingModule == 3)
            {
                TrainingPrompt = "RACING LINE: GATE " + (GateIndex + 1) + "/" + (Layout != null ? Layout.Gates.Length : 6);
                TrainingHint = "Look ahead to the cyan NEXT gate before exiting the green gate.";
            }
            else if (TrainingModule == 4)
            {
                if (TrainingStep == 0)
                {
                    TrainingPrompt = "STEP 1/3: ACRO ALTITUDE";
                    TrainingHint = "Switch to ACRO (Y / Tab) and climb above 10m AGL.";
                }
                else if (TrainingStep == 1)
                {
                    TrainingPrompt = "STEP 2/3: 360 BACKFLIP (" + ((int)TrainingFlipAccumDeg) + " deg)";
                    TrainingHint = "Pop throttle, drop throttle low, pull Pitch back 360 deg, catch!";
                }
                else
                {
                    TrainingPrompt = "STEP 3/3: 360 BARREL ROLL (" + ((int)TrainingFlipAccumDeg) + " deg)";
                    TrainingHint = "Drop throttle low, snap full Roll 360 deg, then catch throttle!";
                }
            }
            else
            {
                if (TrainingStep == 0)
                {
                    TrainingPrompt = "STEP 1/4: SPLIT-S ENTRY";
                    TrainingHint = "Climb and pass through the 18m high gate.";
                }
                else if (TrainingStep == 1)
                {
                    TrainingPrompt = "STEP 2/4: INVERTED SPLIT-S DIVE";
                    TrainingHint = "Roll upside down, chop throttle, dive through the low gate!";
                }
                else if (TrainingStep == 2)
                {
                    TrainingPrompt = "STEP 3/4: POWERLOOP ENTRY";
                    TrainingHint = "Fly cleanly under the green tower gate at speed.";
                }
                else
                {
                    TrainingPrompt = "STEP 4/4: VERTICAL POWERLOOP (" + ((int)TrainingFlipAccumDeg) + " deg)";
                    TrainingHint = "Punch up, pitch back 360 deg over the gate, come back through!";
                }
            }
        }

        public static string GhostSaveKey(DroneTrackId track)
        {
            return "ghost." + ((int)track).ToString(CultureInfo.InvariantCulture);
        }

        public static string BestLapSaveKey(DroneTrackId track)
        {
            return "bestlap." + ((int)track).ToString(CultureInfo.InvariantCulture);
        }
    }
}
