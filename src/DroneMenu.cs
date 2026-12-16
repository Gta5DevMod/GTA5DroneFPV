// GTA5DroneFPV - dark / neon-green Omarchy Lab Menu with organized submenus and live sliders:
// Mode & Tracks, Quad & Physics, Betaflight PID & Rates, Controls & HUD, and Reset All to Defaults.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Globalization;

namespace GTA5DroneFPV
{
    public partial class DroneScript
    {
        private int controlsGuideTab;

        private void OpenMainMenu()
        {
            controlsGuideTab = settings.ControllerLayout == DroneControllerLayout.Triggers ? 1 : 0;
            menu.Open(MainMenuPage);
        }

        private MenuPage MainMenuPage()
        {
            if (droneActive)
                return InFlightPausePage();

            MenuPage page = new MenuPage { Title = "GTA5DRONEFPV" };

            page.Entries.Add(new MenuEntry("Launch FPV Drone", delegate
            {
                settings.SessionMode = DroneSessionMode.FreeRoam;
                SaveSettings();
                LaunchDroneSession();
            })
            {
                Detail = "Free Flight (Unlimited Range) — spawns right in front of your feet every time  |  Quad: " + settings.AirframeLabel
            });

            page.Entries.Add(new MenuEntry("Missions  >", delegate { menu.Push(MissionsHubPage); })
            {
                Detail = "16 Tactical Ops (LSPD / SWAT & Military Special Ops) + 5 Heavy-Lift Cargo Winch Delivery Contracts."
            });
            page.Entries.Add(new MenuEntry("Training  >", delegate { menu.Push(TrainingHubPage); })
            {
                Detail = "Free Roam Unlimited, Freestyle, 3-Lap MultiGP Race, Time Trial + 20Hz Nemesis Ghost, 6-Module Curriculum & 11 Tracks."
            });
            page.Entries.Add(new MenuEntry("Configuration  >", delegate { menu.Push(ConfigurationPage); })
            {
                Detail = "Quad & Physics, Betaflight PID & Rates, Controls & HUD, Controls Guide, and Reset All to Defaults."
            });

            return page;
        }

        private MenuPage InFlightPausePage()
        {
            string modeTag = settings.SessionMode == DroneSessionMode.TacticalOps ? "TACTICAL OPS"
                : settings.SessionMode == DroneSessionMode.DeliveryOps ? "DELIVERY OPS"
                : settings.SessionMode == DroneSessionMode.FreeRoam ? "FREE ROAM"
                : settings.SessionMode == DroneSessionMode.MultiGpRace ? "MULTIGP RACE"
                : settings.SessionMode == DroneSessionMode.TimeTrialGhost ? "TIME TRIAL"
                : settings.SessionMode == DroneSessionMode.TrainingLab ? "TRAINING"
                : "FREESTYLE";
            MenuPage page = new MenuPage { Title = "FLIGHT PAUSED  -  " + modeTag };

            page.Entries.Add(new MenuEntry("Resume Flight", delegate { menu.Close(); })
            {
                Detail = "Jump straight back into live FPV goggles with your current quad and settings."
            });
            page.Entries.Add(new MenuEntry("Missions  >", delegate { menu.Push(MissionsHubPage); })
            {
                Detail = "Switch directly into any of the 16 Tactical Ops or 5 Cargo Winch Delivery Contracts."
            });
            page.Entries.Add(new MenuEntry("Quick Payload: " + settings.PayloadLabel, delegate
            {
                settings.Payload = (DronePayloadMode)(((int)settings.Payload + 1) % 6);
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                Choice = (int)settings.Payload,
                Choices = 6,
                Detail = "1-tap mid-flight swap: Tracer Cannon, C4 Bomb Drop, Warhead, Laser Designator (Airstrike), EMP Pulse, or None."
            });
            page.Entries.Add(new MenuEntry("Reset to Start Pad", delegate { ResetToStartPad(); menu.Close(); })
            {
                Detail = "Reset quad upright on the start pad with fresh pack & repaired props (or replay the active mission)."
            });
            page.Entries.Add(new MenuEntry("Training  >", delegate { menu.Push(TrainingHubPage); })
            {
                Detail = "Switch directly to Free Roam Unlimited, MultiGP Race, Time Trial Ghost, 11 Tracks, or 6 Training Modules."
            });
            page.Entries.Add(new MenuEntry("Configuration  >", delegate { menu.Push(ConfigurationPage); })
            {
                Detail = "Live-tune Quad & Physics, Betaflight PID & Rates, Controls & HUD, Controls Guide, or Reset All."
            });
            page.Entries.Add(new MenuEntry("Recall Drone & Exit", delegate { menu.Close(); StopDrone("FPV Drone recalled."); })
            {
                Detail = "Disarm, clean up any active operation, and return camera to Story Mode."
            });

            return page;
        }

        private MenuPage MissionsHubPage()
        {
            MenuPage page = new MenuPage { Title = "MISSIONS" };

            page.Entries.Add(new MenuEntry("Spawn: " + (settings.MissionSpawnNearby ? "Nearby (Here)" : "Iconic Map Spot"), delegate
            {
                settings.MissionSpawnNearby = !settings.MissionSpawnNearby;
                SaveSettings();
                menu.Refresh();
            })
            {
                Choice = settings.MissionSpawnNearby ? 1 : 0,
                Choices = 2,
                Detail = "Iconic Map Spot deploys you to each mission's custom San Andreas AO; Nearby spawns the mission right around you."
            });

            page.Entries.Add(new MenuEntry("Tactical Missions (16)  >", delegate { menu.Push(TacticalMissionsPage); })
            {
                Detail = "8 LSPD / SWAT Operations + 8 Military Special Ops: Mile High & Maze Bank Sieges, 4-Supercar Pack, Boss Convoy, Oilfield Raid & more!"
            });
            page.Entries.Add(new MenuEntry("Delivery Missions (7)  >", delegate { menu.Push(DeliveryMissionsPage); })
            {
                Detail = "Heavy-Lift Cargo Drone (8S Winch) contracts: skyscrapers, cranes, Chiliad, yachts, & moving Highway/Rail flatbeds!"
            });

            return page;
        }

        private MenuPage ConfigurationPage()
        {
            MenuPage page = new MenuPage { Title = "CONFIGURATION" };

            page.Entries.Add(new MenuEntry("Quad & Physics  >", delegate { menu.Push(QuadPhysicsPage); })
            {
                Detail = "Select Airframe (5 classes incl. Cargo Winch 8S), Payload, Prop Pitch, Gravity, Drag, Air Grip, Propwash, LiPo & Prop Damage."
            });
            page.Entries.Add(new MenuEntry("Betaflight PID & Rates  >", delegate { menu.Push(PidRatesPage); })
            {
                Detail = "Switch Actual / Betaflight / KISS rates, Max Rates, Center Sens, Expo, Throttle Mid/Expo, PID Stiffness, Airmode, Uptilt & FOV."
            });
            page.Entries.Add(new MenuEntry("Controls & HUD  >", delegate { menu.Push(ControlsHudPage); })
            {
                Detail = "Toggle Mode 2 (FPV) vs Triggers (Easy), default flight mode, FPV/Chase cam, Stick Visualizer & Sim Lab HUD."
            });
            page.Entries.Add(new MenuEntry("Controls Guide  >", delegate { menu.Push(ControlsGuidePage); })
            {
                Detail = "View every button and gesture for Xbox Mode 2, Triggers Easy, and Keyboard/Mouse in case you forget."
            });
            page.Entries.Add(new MenuEntry("Reset All to Defaults", delegate
            {
                settings.ResetDefaults();
                if (droneActive) { droneSim.SyncLiveSettings(settings); ApplyDroneCameraMode(); }
                SaveSettings();
                menu.Refresh();
                prompts.Notify("~g~All FPV Lab physics, rates, PID, and HUD settings restored to defaults.");
            })
            {
                Detail = "One-click safety reset for every physics, rate, PID, camera, and HUD setting (keeps track PBs, ghosts & mission ranks)."
            });

            return page;
        }

        private MenuPage TrainingHubPage()
        {
            MenuPage page = new MenuPage { Title = "TRAINING & TRACKS" };

            page.Entries.Add(new MenuEntry("Quick Launch: Free Roam (Unlimited)", delegate
            {
                settings.SessionMode = DroneSessionMode.FreeRoam;
                SaveSettings();
                LaunchDroneSession();
            })
            {
                Detail = "Take off right where you're standing with unlimited range and zero signal drop."
            });

            // Cycle training/sandbox modes (Freestyle, MultiGP Race, Time Trial, Training Lab, Free Roam)
            int curTrainMode = (int)settings.SessionMode;
            if (curTrainMode > 4) curTrainMode = 4;
            string curTrainLabel = curTrainMode == 0 ? "Freestyle"
                : curTrainMode == 1 ? "3-Lap MultiGP Race"
                : curTrainMode == 2 ? "Time Trial + Ghost"
                : curTrainMode == 3 ? "Training Curriculum"
                : "Free Roam (Unlimited)";
            page.Entries.Add(new MenuEntry("Mode: " + curTrainLabel, delegate
            {
                int next = (curTrainMode + 1) % 5;
                settings.SessionMode = (DroneSessionMode)next;
                SaveSettings();
                menu.Refresh();
            })
            {
                Choice = curTrainMode,
                Choices = 5,
                Detail = "Freestyle, 3-Lap MultiGP Race, Time Trial + 20Hz Ghost, 6-Module Training Curriculum, or Free Roam (Unlimited)."
            });

            page.Entries.Add(new MenuEntry("Select Track  >  (" + settings.TrackLabel + ")", delegate { menu.Push(TrackPickerPage); })
            {
                Detail = "Browse all 11 tracks across Los Santos, Country/Desert, Mountains, Coast, and Dynamic Track (with saved PBs)."
            });

            page.Entries.Add(new MenuEntry("Training Module: " + DroneTracks.TrainingModuleName(settings.TrainingModuleIndex), delegate
            {
                settings.TrainingModuleIndex = (settings.TrainingModuleIndex + 1) % 6;
                settings.SessionMode = DroneSessionMode.TrainingLab;
                SaveSettings();
                menu.Refresh();
            })
            {
                Choice = settings.TrainingModuleIndex,
                Choices = 6,
                Detail = "1: Arm/Hover, 2: Throttle/Alt, 3: Coordinated Turns, 4: Racing Gates, 5: Acro Backflip & Roll, 6: Split-S & Powerloop."
            });

            float trackPb = saveFile.GetFloat(DroneSessionController.BestLapSaveKey(settings.Track), 0f);
            string pbStr = trackPb > 0f ? DronePhysics.FormatLapTime(trackPb) : "None yet";
            page.Entries.Add(new MenuEntry("Clear PB & Ghost (" + pbStr + ")", delegate
            {
                saveFile.RemoveAll(DroneSessionController.BestLapSaveKey(settings.Track));
                saveFile.RemoveAll(DroneSessionController.GhostSaveKey(settings.Track));
                SaveSettings();
                if (droneActive && session.Layout != null && session.Layout.Id == settings.Track)
                {
                    session.BestGhost = null;
                    session.SavedBestLap = 0f;
                    session.GhostActive = false;
                }
                menu.Refresh();
                prompts.Notify("Cleared Personal Best & 20Hz Nemesis Ghost for " + settings.TrackLabel + ".");
            })
            {
                Detail = "Deletes the saved Personal Best lap and 20Hz Nemesis Ghost for the currently selected track."
            });

            page.Entries.Add(new MenuEntry(droneActive ? "Switch to Selected Training / Track" : "Launch Selected Training / Track", delegate
            {
                if ((int)settings.SessionMode > 4)
                {
                    settings.SessionMode = DroneSessionMode.FreeRoam;
                    SaveSettings();
                }
                LaunchDroneSession();
            })
            {
                Detail = "Immediately start flying with the mode, track, or curriculum module selected above."
            });

            return page;
        }

        private MenuPage TacticalMissionsPage()
        {
            MenuPage page = new MenuPage { Title = "TACTICAL MISSIONS (16 OPS)" };

            page.Entries.Add(new MenuEntry("Spawn: " + (settings.MissionSpawnNearby ? "Nearby (Here)" : "Iconic Map Spot"), delegate
            {
                settings.MissionSpawnNearby = !settings.MissionSpawnNearby;
                SaveSettings();
                menu.Refresh();
            })
            {
                Choice = settings.MissionSpawnNearby ? 1 : 0,
                Choices = 2,
                Detail = "Iconic Map Spot deploys you to each mission's custom Los Santos/Blaine County AO; Nearby spawns the op right around you."
            });

            page.Entries.Add(new MenuEntry("LSPD / SWAT Operations (8)  >", delegate { menu.Push(LspdMissionsPage); })
            {
                Detail = "Pursuit Overwatch, Thermal SAR, SWAT Barricade (8), Undercover SUV Drop, Mile High Siege (12), 100 MPH Interceptor, Maze Bank Siege (12), & 4-Supercar Pack!"
            });

            page.Entries.Add(new MenuEntry("Military Special Ops (8)  >", delegate { menu.Push(MilitaryMissionsPage); })
            {
                Detail = "Armored Convoy C4, Night Radar Strike, Rooftop CAS (8), Pacific Boat Raid, Chopper Hunt, Airfield Blitz (10), Boss Convoy, & Oilfield Siege (12)!"
            });

            return page;
        }

        private MenuPage LspdMissionsPage()
        {
            return BuildMissionBranchPage("LSPD / SWAT OPS (8)", TacticalMissionSpec.LspdMissions);
        }

        private MenuPage MilitaryMissionsPage()
        {
            return BuildMissionBranchPage("MILITARY SPECIAL OPS (8)", TacticalMissionSpec.MilitaryMissions);
        }

        private MenuPage DeliveryMissionsPage()
        {
            MenuPage page = new MenuPage { Title = "DELIVERY MISSIONS (7)" };

            page.Entries.Add(new MenuEntry("Spawn: " + (settings.MissionSpawnNearby ? "Nearby (Here)" : "Iconic Map Spot"), delegate
            {
                settings.MissionSpawnNearby = !settings.MissionSpawnNearby;
                SaveSettings();
                menu.Refresh();
            })
            {
                Choice = settings.MissionSpawnNearby ? 1 : 0,
                Choices = 2,
                Detail = "Iconic Map Spot deploys to custom LS/Chiliad/Port/Ocean routes; Nearby creates pickup & drop pads right around you."
            });

            for (int i = 0; i < DeliveryMissionSpec.AllDeliveries.Length; i++)
            {
                DeliveryMissionId did = DeliveryMissionSpec.AllDeliveries[i];
                DeliveryMissionSpec spec = DeliveryMissionSpec.For(did);
                string bestRank = saveFile.Get(DeliveryMissionState.RankSaveKey(did));
                float bestTime = saveFile.GetFloat(DeliveryMissionState.TimeSaveKey(did), 0f);
                string recTag = !string.IsNullOrEmpty(bestRank)
                    ? ("  [" + bestRank + " " + DronePhysics.FormatTimer(bestTime) + "]")
                    : "";
                string fragTag = spec.IsFragile ? " | FRAGILE" : "";

                page.Entries.Add(new MenuEntry(spec.Title + recTag, delegate
                {
                    settings.SessionMode = DroneSessionMode.DeliveryOps;
                    settings.DeliveryMission = did;
                    SaveSettings();
                    LaunchDroneSession();
                })
                {
                    Detail = spec.Briefing + "  (S-Rank <= " + ((int)spec.SRankSeconds) + "s" + fragTag + ")"
                });
            }

            return page;
        }

        private MenuPage BuildMissionBranchPage(string title, TacticalMissionId[] list)
        {
            MenuPage page = new MenuPage { Title = title };
            for (int i = 0; i < list.Length; i++)
            {
                TacticalMissionId mid = list[i];
                TacticalMissionSpec spec = TacticalMissionSpec.For(mid);
                string bestRank = saveFile.Get(TacticalMissionState.RankSaveKey(mid));
                float bestTime = saveFile.GetFloat(TacticalMissionState.TimeSaveKey(mid), 0f);
                string recTag = !string.IsNullOrEmpty(bestRank)
                    ? ("  [" + bestRank + " " + DronePhysics.FormatTimer(bestTime) + "]")
                    : "";
                string limitTag = spec.TimeLimitSeconds > 0f
                    ? (" | Limit " + DronePhysics.FormatTimer(spec.TimeLimitSeconds))
                    : "";

                page.Entries.Add(new MenuEntry(spec.Title + recTag, delegate
                {
                    settings.SessionMode = DroneSessionMode.TacticalOps;
                    settings.TacticalMission = mid;
                    SaveSettings();
                    LaunchDroneSession();
                })
                {
                    Detail = spec.Briefing + "  (S-Rank <= " + ((int)spec.SRankSeconds) + "s" + limitTag + ")"
                });
            }
            return page;
        }

        private MenuPage TrackPickerPage()
        {
            MenuPage page = new MenuPage { Title = "SELECT TRACK (11)" };
            for (int i = 0; i < DroneTracks.MenuOrder.Length; i++)
            {
                DroneTrackId tid = DroneTracks.MenuOrder[i];
                bool selected = settings.Track == tid;
                float pb = saveFile.GetFloat(DroneSessionController.BestLapSaveKey(tid), 0f);
                string pbTag = pb > 0f ? ("  [PB " + DronePhysics.FormatLapTime(pb) + "]") : "";
                string prefix = selected ? "* " : "";
                page.Entries.Add(new MenuEntry(prefix + DroneSettings.TrackNameOf(tid), delegate
                {
                    settings.Track = tid;
                    SaveSettings();
                    menu.Back();
                    prompts.Notify("~g~Track selected: " + DroneSettings.TrackNameOf(tid));
                })
                {
                    Detail = TrackRegionDetail(tid) + pbTag
                });
            }
            return page;
        }

        private static string TrackRegionDetail(DroneTrackId id)
        {
            switch (id)
            {
                case DroneTrackId.LsiaRunway: return "City Airport: Fast 10-gate MultiGP runway circuit with Split-S tower & ground-effect skim.";
                case DroneTrackId.LsRiverCanal: return "City Trench: La Mesa concrete storm drain slalom & bridge powerloop.";
                case DroneTrackId.BandoIndustrial: return "City Industrial: Open Port of Los Santos gantry-crane & container shipping yard.";
                case DroneTrackId.SandyShores: return "Blaine County Desert: Wide-open Sandy Shores Airfield runway & hangar speed circuit.";
                case DroneTrackId.McKenzieGrapeseed: return "Country Farmland: Grapeseed dirt airstrip, barns & sweeping crop-skim turns.";
                case DroneTrackId.RedwoodLights: return "Country Motocross: Grand Senora dirt berms, tabletop crests & rhythm bowls.";
                case DroneTrackId.RonWindFarm: return "Country Hills: High-speed slalom & ridge dives through the giant wind turbines.";
                case DroneTrackId.MountChiliad: return "Mountain Peak: High-altitude summit launch & ridge-surfing drop-ins.";
                case DroneTrackId.GalileoObservatory: return "Vinewood Hills: Elevated observatory terrace, hillside canyon dive & skyline loop.";
                case DroneTrackId.DelPerroCoast: return "Pacific Coast: Open Vespucci beachfront & Del Perro Pier boardwalk slalom.";
                default: return "Anywhere: Spawns an 8-gate technical circuit right ahead of where you are standing.";
            }
        }

        private MenuPage QuadPhysicsPage()
        {
            MenuPage page = new MenuPage { Title = "QUAD & PHYSICS LAB" };

            page.Entries.Add(new MenuEntry("Payload: " + settings.PayloadLabel, delegate
            {
                settings.Payload = (DronePayloadMode)(((int)settings.Payload + 1) % 6);
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                Choice = (int)settings.Payload,
                Choices = 6,
                Detail = "None, C4 Bomb Drop, Warhead, Tracer Cannon, Laser Target Designator (hold RT for Airstrike), or EMP Stun Pulse."
            });

            page.Entries.Add(new MenuEntry("Airframe: " + settings.AirframeLabel, delegate
            {
                DroneAirframeClass next = (DroneAirframeClass)(((int)settings.Airframe + 1) % 5);
                settings.SelectAirframe(next);
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                Choice = (int)settings.Airframe,
                Choices = 5,
                Detail = "5 Pro-tuned classes: 5\" Pro Race (6S), 5\" Freestyle (6S), 3.5\" Sub-250 (4S), 65mm Tiny Whoop (1S), & Heavy-Lift Cargo (8S Winch)."
            });

            // Prop Pitch: 30..51 => 3.0" .. 5.1"
            page.Entries.Add(new MenuEntry("Propeller Pitch", delegate
            {
                settings.PropPitchInch = DroneAirframeSpec.For(settings.Airframe).DefaultPropPitch;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 30,
                SliderMax = 51,
                SliderValue = (int)Math.Round(settings.PropPitchInch * 10f),
                SliderFormat = delegate(int v) { return (v / 10f).ToString("0.0", CultureInfo.InvariantCulture) + "\""; },
                SliderDetail = delegate(int v) { return "Prop Pitch " + (v / 10f).ToString("0.0", CultureInfo.InvariantCulture) + "\": Higher pitch = higher top speed & amp draw; lower pitch = smoother low-end resolution & faster spool."; },
                OnSliderChange = delegate(int v) { settings.PropPitchInch = v / 10f; SyncLiveAndSave(); }
            });

            // Gravity: 10..30 => 0.50x .. 1.50x (step 0.05)
            page.Entries.Add(new MenuEntry("Gravity Scale", delegate
            {
                settings.GravityScale = 1.00f;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 10,
                SliderMax = 30,
                SliderValue = (int)Math.Round(settings.GravityScale * 20f),
                SliderFormat = delegate(int v) { return (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + "x"; },
                SliderDetail = delegate(int v) { return "Gravity " + (v * 0.05f * 9.81f).ToString("0.00", CultureInfo.InvariantCulture) + " m/s^2 (1.00x = real Earth gravity, zero float)."; },
                OnSliderChange = delegate(int v) { settings.GravityScale = v * 0.05f; SyncLiveAndSave(); }
            });

            // Air Drag: 10..36 => 0.50x .. 1.80x
            page.Entries.Add(new MenuEntry("Air Drag", delegate
            {
                settings.AirDragScale = 1.00f;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 10,
                SliderMax = 36,
                SliderValue = (int)Math.Round(settings.AirDragScale * 20f),
                SliderFormat = delegate(int v) { return (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + "x"; },
                SliderDetail = delegate(int v) { return "Body-frame anisotropic aerodynamic drag (" + (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + "x). Controls terminal velocity & braking."; },
                OnSliderChange = delegate(int v) { settings.AirDragScale = v * 0.05f; SyncLiveAndSave(); }
            });

            // Air Grip / Corner Bite: 10..40 => 0.50x .. 2.00x
            page.Entries.Add(new MenuEntry("Air Grip / Corner Bite", delegate
            {
                settings.AirGripScale = 1.15f;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 10,
                SliderMax = 40,
                SliderValue = (int)Math.Round(settings.AirGripScale * 20f),
                SliderFormat = delegate(int v) { return (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + "x"; },
                SliderDetail = delegate(int v) { return "Rotor-disk H-force & corner bite (" + (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + "x). Higher grip carves tighter corners without sliding on ice."; },
                OnSliderChange = delegate(int v) { settings.AirGripScale = v * 0.05f; SyncLiveAndSave(); }
            });

            // Propwash: 0..20 => 0.0x .. 2.0x
            page.Entries.Add(new MenuEntry("Propwash Turbulence", delegate
            {
                settings.PropwashScale = 1.00f;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 0,
                SliderMax = 20,
                SliderValue = (int)Math.Round(settings.PropwashScale * 10f),
                SliderFormat = delegate(int v) { return (v * 0.1f).ToString("0.0", CultureInfo.InvariantCulture) + "x"; },
                SliderDetail = delegate(int v) { return "Vortex-ring oscillation when dropping straight into your own rotor wake (" + (v * 0.1f).ToString("0.0", CultureInfo.InvariantCulture) + "x)."; },
                OnSliderChange = delegate(int v) { settings.PropwashScale = v * 0.1f; SyncLiveAndSave(); }
            });

            page.Entries.Add(new MenuEntry("Battery Sim: " + (settings.BatterySimEnabled ? "ON (Realistic LiPo)" : "OFF (Endless Practice)"), delegate
            {
                settings.BatterySimEnabled = !settings.BatterySimEnabled;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                Choice = settings.BatterySimEnabled ? 1 : 0,
                Choices = 2,
                Detail = "ON models real 1S/4S/6S voltage sag, Amps & mAh drain. OFF locks pack at 4.20V/cell for endless practice."
            });

            page.Entries.Add(new MenuEntry("Prop Damage: " + (settings.PropDamageEnabled ? "ON" : "OFF"), delegate
            {
                settings.PropDamageEnabled = !settings.PropDamageEnabled;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                Choice = settings.PropDamageEnabled ? 1 : 0,
                Choices = 2,
                Detail = "ON bends props on hard crashes, reducing thrust & adding vibration until pad reset (R / X)."
            });
            page.Entries.Add(new MenuEntry("Dynamic Wind & Updrafts: " + (settings.DynamicWindEnabled ? "ON" : "OFF"), delegate
            {
                settings.DynamicWindEnabled = !settings.DynamicWindEnabled;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                Choice = settings.DynamicWindEnabled ? 1 : 0,
                Choices = 2,
                Detail = "OFF by default. When enabled, adds realistic crosswinds, coastal gusts, and mountain ridge thermal updrafts."
            });

            return page;
        }

        private MenuPage PidRatesPage()
        {
            MenuPage page = new MenuPage { Title = "BETAFLIGHT PID & RATES" };

            page.Entries.Add(new MenuEntry("Rate System: " + settings.RateSystemLabel, delegate
            {
                settings.RateSystem = (DroneRateSystem)(((int)settings.RateSystem + 1) % 3);
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                Choice = (int)settings.RateSystem,
                Choices = 3,
                Detail = "Switch between exact Actual Rates (BF 4.x), classic Betaflight Rates (RC/Super/Expo), and KISS Rates."
            });

            // Max Rates: 15..60 => 300..1200 deg/s (step 20)
            page.Entries.Add(new MenuEntry("Max Rates (P/R)", delegate
            {
                settings.MaxRateDeg = 740;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 15,
                SliderMax = 60,
                SliderValue = settings.MaxRateDeg / 20,
                SliderFormat = delegate(int v) { return (v * 20) + " d/s"; },
                SliderDetail = delegate(int v) { return "Full-stick rotation speed: " + (v * 20) + " deg/s (Yaw automatically scales to 82%)."; },
                OnSliderChange = delegate(int v) { settings.MaxRateDeg = v * 20; SyncLiveAndSave(); }
            });

            // Center Sensitivity: 6..36 => 60..360 deg/s (step 10)
            page.Entries.Add(new MenuEntry("Center Sensitivity", delegate
            {
                settings.CenterSensDeg = 180;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 6,
                SliderMax = 36,
                SliderValue = settings.CenterSensDeg / 10,
                SliderFormat = delegate(int v) { return (v * 10) + " d/s"; },
                SliderDetail = delegate(int v) { return "Center-stick precision (" + (v * 10) + " deg/s). Lower values smooth micro-corrections through racing gates."; },
                OnSliderChange = delegate(int v) { settings.CenterSensDeg = v * 10; SyncLiveAndSave(); }
            });

            // Expo: 0..17 => 0.00..0.85 (step 0.05)
            page.Entries.Add(new MenuEntry("Rate Expo", delegate
            {
                settings.RateExpo = 0.50f;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 0,
                SliderMax = 17,
                SliderValue = (int)Math.Round(settings.RateExpo * 20f),
                SliderFormat = delegate(int v) { return (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture); },
                SliderDetail = delegate(int v) { return "Stick curve expo (" + (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + "). Softens mid-stick while keeping crisp full-stick flips."; },
                OnSliderChange = delegate(int v) { settings.RateExpo = v * 0.05f; SyncLiveAndSave(); }
            });

            // Throttle Mid: 4..16 => 0.20..0.80 (step 0.05)
            page.Entries.Add(new MenuEntry("Throttle Mid", delegate
            {
                settings.ThrottleMid = 0.45f;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 4,
                SliderMax = 16,
                SliderValue = (int)Math.Round(settings.ThrottleMid * 20f),
                SliderFormat = delegate(int v) { return (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture); },
                SliderDetail = delegate(int v) { return "Betaflight Throttle Mid (" + (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + "): sets where Throttle Expo flattens the curve."; },
                OnSliderChange = delegate(int v) { settings.ThrottleMid = v * 0.05f; SyncLiveAndSave(); }
            });

            // Throttle Expo: 0..16 => 0.00..0.80 (step 0.05)
            page.Entries.Add(new MenuEntry("Throttle Expo", delegate
            {
                settings.ThrottleExpo = 0.30f;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 0,
                SliderMax = 16,
                SliderValue = (int)Math.Round(settings.ThrottleExpo * 20f),
                SliderFormat = delegate(int v) { return (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture); },
                SliderDetail = delegate(int v) { return "Betaflight Throttle Expo (" + (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + "): adds fine hover & cornering throttle resolution."; },
                OnSliderChange = delegate(int v) { settings.ThrottleExpo = v * 0.05f; SyncLiveAndSave(); }
            });

            // PID Stiffness: 10..30 => 0.50x..1.50x (step 0.05)
            page.Entries.Add(new MenuEntry("PID Stiffness", delegate
            {
                settings.PidStiffness = 1.00f;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 10,
                SliderMax = 30,
                SliderValue = (int)Math.Round(settings.PidStiffness * 20f),
                SliderFormat = delegate(int v) { return (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + "x"; },
                SliderDetail = delegate(int v) { return "Master Betaflight PID loop gain (" + (v * 0.05f).ToString("0.00", CultureInfo.InvariantCulture) + "x) with I-term Relax & D-on-measurement."; },
                OnSliderChange = delegate(int v) { settings.PidStiffness = v * 0.05f; SyncLiveAndSave(); }
            });

            page.Entries.Add(new MenuEntry("Betaflight Airmode: " + (settings.AirmodeEnabled ? "ON" : "OFF"), delegate
            {
                settings.AirmodeEnabled = !settings.AirmodeEnabled;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                Choice = settings.AirmodeEnabled ? 1 : 0,
                Choices = 2,
                Detail = "ON keeps full PID authority at 0% throttle for crisp zero-G backflips & split-S dives."
            });

            // Camera Uptilt: 0..12 => 0..60 deg (step 5)
            page.Entries.Add(new MenuEntry("Camera Uptilt", delegate
            {
                settings.CameraUptiltDeg = 25;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 0,
                SliderMax = 12,
                SliderValue = settings.CameraUptiltDeg / 5,
                SliderFormat = delegate(int v) { return (v * 5) + " deg"; },
                SliderDetail = delegate(int v) { return "FPV lens uptilt (" + (v * 5) + " deg): 10-25 deg Freestyle/Cruising, 30-55 deg High-Speed MultiGP Racing."; },
                OnSliderChange = delegate(int v) { settings.CameraUptiltDeg = v * 5; SyncLiveAndSave(); }
            });

            // FPV FOV: 18..26 => 90..130 deg (step 5)
            page.Entries.Add(new MenuEntry("FPV Camera FOV", delegate
            {
                settings.CameraFovDeg = 105;
                SyncLiveAndSave();
                menu.Refresh();
            })
            {
                SliderMin = 18,
                SliderMax = 26,
                SliderValue = settings.CameraFovDeg / 5,
                SliderFormat = delegate(int v) { return (v * 5) + " deg"; },
                SliderDetail = delegate(int v) { return "Wide-angle FPV goggle FOV (" + (v * 5) + " deg, range 90-130 deg)."; },
                OnSliderChange = delegate(int v) { settings.CameraFovDeg = v * 5; SyncLiveAndSave(); }
            });

            return page;
        }

        private MenuPage ControlsHudPage()
        {
            MenuPage page = new MenuPage { Title = "CONTROLS & HUD" };

            page.Entries.Add(new MenuEntry("Controller: " + settings.LayoutLabel, delegate
            {
                settings.ControllerLayout = settings.ControllerLayout == DroneControllerLayout.Mode2
                    ? DroneControllerLayout.Triggers : DroneControllerLayout.Mode2;
                SaveSettings();
                menu.Refresh();
            })
            {
                Choice = (int)settings.ControllerLayout,
                Choices = 2,
                Detail = "Mode 2: LS Thr/Yaw, RS Pitch/Roll (real FPV radio). Triggers: RT/LT Up/Down, LS Pitch/Roll, RS Yaw."
            });

            page.Entries.Add(new MenuEntry("Default Flight Mode: " + settings.FlightModeLabel, delegate
            {
                settings.DefaultFlightMode = (DroneFlightMode)(((int)settings.DefaultFlightMode + 1) % 3);
                if (droneActive) droneSim.FlightMode = settings.DefaultFlightMode;
                SaveSettings();
                menu.Refresh();
            })
            {
                Choice = (int)settings.DefaultFlightMode,
                Choices = 3,
                Detail = "ACRO (full 3D), HORIZON (self-level + full flips), ANGLE (auto-level trainer). Also switchable live with Y / Tab."
            });

            page.Entries.Add(new MenuEntry("Default Camera: " + settings.CameraLabel, delegate
            {
                settings.DefaultCameraMode = settings.DefaultCameraMode == DroneCameraMode.Fpv
                    ? DroneCameraMode.Chase : DroneCameraMode.Fpv;
                if (droneActive) { droneSim.CameraMode = settings.DefaultCameraMode; ApplyDroneCameraMode(); }
                SaveSettings();
                menu.Refresh();
            })
            {
                Choice = (int)settings.DefaultCameraMode,
                Choices = 2,
                Detail = "FPV Goggles (hard-attached 360 quaternion lens) or 3rd Person Chase. Also toggleable live with RB / V."
            });

            page.Entries.Add(new MenuEntry("Stick Visualizer & Mixer: " + (settings.ShowStickVisualizer ? "ON" : "OFF"), delegate
            {
                settings.ShowStickVisualizer = !settings.ShowStickVisualizer;
                SaveSettings();
                menu.Refresh();
            })
            {
                Choice = settings.ShowStickVisualizer ? 1 : 0,
                Choices = 2,
                Detail = "Show twin-gimbal live sticks and M1-M4 Quad-X mixer bars. Also toggleable live with M / D-pad Down."
            });
            page.Entries.Add(new MenuEntry("Wingman Chase Drone: " + (settings.WingmanEnabled ? "ON" : "OFF"), delegate
            {
                settings.WingmanEnabled = !settings.WingmanEnabled;
                SaveSettings();
                menu.Refresh();
            })
            {
                Choice = settings.WingmanEnabled ? 1 : 0,
                Choices = 2,
                Detail = "Spawns an autonomous AI wingman quad that flies formation off your wing or orbits your LB-locked target."
            });

            page.Entries.Add(new MenuEntry("HUD Style: " + settings.HudStyleLabel, delegate
            {
                settings.HudStyle = settings.HudStyle == DroneHudStyle.SimLab
                    ? DroneHudStyle.BetaflightOsd : DroneHudStyle.SimLab;
                SaveSettings();
                menu.Refresh();
            })
            {
                Choice = (int)settings.HudStyle,
                Choices = 2,
                Detail = "Sim Lab displays sticks + motor mixer telemetry; Clean Betaflight OSD keeps view minimal."
            });

            page.Entries.Add(new MenuEntry("View Controls Guide  >", delegate { menu.Push(ControlsGuidePage); })
            {
                Detail = "Full quick-reference list of all flight, Gimbal Look, AI Cam, Target Follow, Cruise, and Payload controls."
            });

            return page;
        }

        private MenuPage ControlsGuidePage()
        {
            MenuPage page = new MenuPage { Title = "CONTROLS GUIDE" };
            string layoutName = controlsGuideTab == 0 ? "Xbox Controller (Mode 2)"
                : controlsGuideTab == 1 ? "Xbox Controller (Triggers)"
                : "Keyboard & Mouse";

            page.Entries.Add(new MenuEntry("Showing: " + layoutName, delegate
            {
                controlsGuideTab = (controlsGuideTab + 1) % 3;
                menu.Refresh();
            })
            {
                Choice = controlsGuideTab,
                Choices = 3,
                Detail = "Press Enter / A to switch between Xbox Mode 2, Xbox Triggers Easy, and Keyboard & Mouse."
            });

            if (controlsGuideTab == 0)
            {
                AddGuideRow(page, "Open Menu:  LB + D-Left / D-Up", "On foot: Hold LB + D-pad Left. While flying: press D-pad Up to pause and tune settings.");
                AddGuideRow(page, "Arm / Kill Motors:  LS Dn+Rt / Hold LB", "Hold Left Stick Down+Right to Arm. Hold LB (0.5s) or LS Down+Left to Kill Motors (works while perched on cars!).");
                AddGuideRow(page, "Fly (Mode 2):  LS Thr/Yaw, RS Pit/Rol", "Real FPV radio layout: Left Stick = Throttle & Yaw, Right Stick = Pitch & Roll.");
                AddGuideRow(page, "Overdrive Boost:  Hold LT", "Squeeze LT for realistic high-KV pursuit overdrive (~150 MPH) to catch speeding cars & choppers (works during AI Follow too!).");
                AddGuideRow(page, "Night Vision / Thermal:  D-pad Right", "Press D-pad Right to cycle Normal -> Night Vision (NVG) -> Thermal (FLIR). Stacks cleanly with AI Cam!");
                AddGuideRow(page, "Cruise / Autopilot:  L3 (Click LS)", "Click Left Stick (L3) while flying to lock your current forward speed & altitude smoothly.");
                AddGuideRow(page, "Cam / Gimbal + Nudge:  RB (+D-pad)", "Tap RB: FPV/Chase. Hold RB + RS: Pan/Tilt down to -90 deg. While holding RB, press D-pad Up/Down/Left/Right to micro-nudge your hover!");
                AddGuideRow(page, "Optical Camera Zoom:  A", "Tap A to cycle smooth 1x -> 2x -> 4x -> 8x telephoto recon zoom (auto-steadies Gimbal Pan/Tilt at high zoom!).");
                AddGuideRow(page, "AI Cam:  Tap B", "Quick tap B to toggle AI Cam (Green = Civilian/Wildlife, Blue = Friendly Police/Military, Red = Armed/Hostile, Cyan = Pilot & Vehicles).");
                AddGuideRow(page, "AI Lock & Follow:  LB (AI Cam ON)", "Hover crosshair near a person or vehicle ([LB LOCK]), press LB to lock on & autonomously follow. LS Up/Down trims height.");
                AddGuideRow(page, "Flip / Reset Pad:  Tap / Hold X", "Tap X anytime to flip upright if stuck, tilted, or upside down. Hold X (0.6s) to instant-reset back to the start pad.");
                AddGuideRow(page, "Fire / Drop Payload:  RT", "When a Payload is equipped (Quad & Physics > Payload), pull RT to fire Tracer Cannon, drop C4, or detonate Warhead.");
                AddGuideRow(page, "Flight Mode / HUD:  Y  /  D-Down", "Press Y to cycle ACRO/HORIZON/ANGLE. Tap D-pad Down = Sticks HUD; Hold D-pad Down (0.45s) = Clean HUD (Crosshair + Horizon + AI Cam only!).");
                AddGuideRow(page, "Exit / Recall Drone:  Hold B (0.55s)", "Hold B until the red bar fills to recall your drone and return to your character.");
            }
            else if (controlsGuideTab == 1)
            {
                AddGuideRow(page, "Open Menu:  LB + D-Left / D-Up", "On foot: Hold LB + D-pad Left. While flying: press D-pad Up to pause and tune settings.");
                AddGuideRow(page, "Arm / Kill Motors:  LS Dn+Rt / Dn+Lt", "Hold Left Stick Down+Right to Arm, Down+Left to Kill Motors (works while perched on cars!).");
                AddGuideRow(page, "Fly (Easy):  RT/LT Thr, LS Pit/Rol", "Triggers Easy layout: RT = Up, LT = Down, Left Stick = Pitch & Roll, Right Stick = Yaw.");
                AddGuideRow(page, "Night Vision / Thermal:  D-pad Right", "Press D-pad Right to cycle Normal -> Night Vision (NVG) -> Thermal (FLIR). Stacks cleanly with AI Cam!");
                AddGuideRow(page, "Cruise / Autopilot:  L3 (Click LS)", "Click Left Stick (L3) to lock forward speed & altitude smoothly.");
                AddGuideRow(page, "Cam / Gimbal + Nudge:  RB (+D-pad)", "Tap RB: FPV/Chase. Hold RB + RS: Pan/Tilt down to -90 deg. While holding RB, press D-pad Up/Down/Left/Right to micro-nudge your hover!");
                AddGuideRow(page, "Optical Camera Zoom:  A", "Tap A to cycle smooth 1x -> 2x -> 4x -> 8x telephoto recon zoom (auto-steadies Gimbal Pan/Tilt at high zoom!).");
                AddGuideRow(page, "AI Cam:  Tap B", "Quick tap B to toggle AI Cam (Green = Civilian/Wildlife, Blue = Friendly Police/Military, Red = Armed/Hostile, Cyan = Pilot & Vehicles).");
                AddGuideRow(page, "AI Lock & Follow:  LB (or R3 w/ Gun)", "While AI Cam is ON, press LB (or R3 if a Payload is equipped) to lock onto & follow your crosshair target.");
                AddGuideRow(page, "Flip / Reset Pad:  Tap / Hold X", "Tap X anytime to flip upright if stuck or upside down. Hold X (0.6s) to reset back to the start pad.");
                AddGuideRow(page, "Fire / Drop Payload:  LB", "When a Payload is equipped (Quad & Physics > Payload), press LB to fire Tracer Cannon, drop C4, or detonate Warhead.");
                AddGuideRow(page, "Flight Mode / HUD:  Y  /  D-Down", "Press Y to cycle ACRO/HORIZON/ANGLE. Tap D-pad Down = Sticks HUD; Hold D-pad Down (0.45s) = Clean HUD (Crosshair + Horizon + AI Cam only!).");
                AddGuideRow(page, "Exit / Recall Drone:  Hold B (0.55s)", "Hold B until the red bar fills to recall your drone and return to your character.");
            }
            else
            {
                AddGuideRow(page, "Open Menu:  F11", "Press F11 anytime on foot or mid-flight (configurable via MenuKey in GTA5DroneFPV.ini).");
                AddGuideRow(page, "Arm / Kill Motors:  S+D  /  S+A", "Hold S+D to Arm; hold S+A to Kill Motors (works while perched on cars!).");
                AddGuideRow(page, "Fly:  WASD + Arrows / Mouse", "W/S = Throttle, A/D = Yaw, Arrow Keys or Mouse = Pitch & Roll.");
                AddGuideRow(page, "Overdrive Boost:  Hold Left Shift", "Hold Left Shift for realistic high-KV pursuit overdrive (~150 MPH) to catch speeding cars & choppers!");
                AddGuideRow(page, "Night Vision / Thermal:  N", "Press N to cycle Normal -> Night Vision (NVG) -> Thermal (FLIR). Stacks cleanly with AI Cam!");
                AddGuideRow(page, "Cruise / Autopilot:  C", "Press C while flying to lock your current forward speed & altitude smoothly.");
                AddGuideRow(page, "Cam / Gimbal + Nudge:  V (+IJKL)", "Tap V: FPV/Chase. Hold V + Mouse/Arrows: Pan/Tilt down to -90 deg. While holding V, press I/K/J/L to micro-nudge your hover!");
                AddGuideRow(page, "Optical Camera Zoom:  Z", "Press Z to cycle smooth 1x -> 2x -> 4x -> 8x telephoto recon zoom (auto-steadies Gimbal Pan/Tilt at high zoom!).");
                AddGuideRow(page, "AI Cam:  T", "Press T to toggle AI Cam target boxes (Green = Civilian/Wildlife, Blue = Friendly Police/Military, Red = Armed/Hostile, Cyan = Pilot & Vehicles).");
                AddGuideRow(page, "AI Lock & Follow:  G (AI Cam ON)", "Hover crosshair near a person or vehicle ([G LOCK]), press G to lock on & autonomously follow. W/S trims height.");
                AddGuideRow(page, "Flip / Reset Pad:  Tap / Hold R", "Tap R to flip upright if stuck or upside down. Hold R (0.6s) to reset back to the start pad.");
                AddGuideRow(page, "Fire / Drop Payload:  LMB / Space", "When a Payload is equipped (Quad & Physics > Payload), click Left Mouse or press Space to fire/drop.");
                AddGuideRow(page, "Flight Mode / HUD:  Tab  /  M", "Press Tab to cycle ACRO/HORIZON/ANGLE. Tap M = Sticks HUD; Hold M (0.45s) = Clean HUD (Crosshair + Horizon + AI Cam only!).");
                AddGuideRow(page, "Exit / Recall Drone:  Hold Esc", "Hold Esc or Backspace (0.55s) until the red bar fills to recall your drone and return to your character.");
            }

            return page;
        }

        private static void AddGuideRow(MenuPage page, string label, string detail)
        {
            page.Entries.Add(new MenuEntry(label, delegate { }) { Detail = detail });
        }

        private void SyncLiveAndSave()
        {
            if (droneActive)
            {
                droneSim.SyncLiveSettings(settings);
                ApplyDroneCameraMode();
            }
            SaveSettings();
        }
    }
}
