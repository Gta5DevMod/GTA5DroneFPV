// GTA5DroneFPV - standalone GTA V Story Mode FPV Racing & Freestyle Drone Simulation Lab.
// Non-clashing hotkeys: F11 (configurable via GTA5DroneFPV.ini) or Hold LB + D-pad Left on controller.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using GTA;
using Control = GTA.Control;

namespace GTA5DroneFPV
{
    public partial class DroneScript : Script
    {
        private readonly SimpleMenu menu = new SimpleMenu();
        private readonly PromptBox prompts = new PromptBox();
        private readonly Icons icons = new Icons();
        private readonly DroneSettings settings = new DroneSettings();

        private SaveFile saveFile;
        private string savePath;
        private string logPath;
        private Keys menuKey = Keys.F11;
        private bool padChordHeld;

        public DroneScript()
        {
            string baseDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "scripts";
            savePath = Path.Combine(baseDir, "GTA5DroneFPV.save");
            logPath = Path.Combine(baseDir, "GTA5DroneFPV.log");
            string iniPath = Path.Combine(baseDir, "GTA5DroneFPV.ini");
            string artDir = Path.Combine(Path.Combine(baseDir, "GTA5DroneFPV"), "art");
            string fontFile = Path.Combine(Path.Combine(Path.Combine(baseDir, "GTA5DroneFPV"), "fonts"), "Orbitron.ttf");

            Theme.Start(icons, artDir, fontFile, Log);

            string configuredKey = DroneSettings.ReadIniMenuKey(iniPath);
            Keys parsed;
            if (Enum.TryParse(configuredKey, true, out parsed)) menuKey = parsed;

            saveFile = SaveFile.Load(savePath);
            settings.Read(saveFile);

            Tick += OnTick;
            KeyDown += OnKeyDown;
            Aborted += OnAborted;
        }

        private void OnTick(object sender, EventArgs e)
        {
            Ped player = Game.Player.Character;
            if (player == null || !player.Exists()) return;

            // Controller menu open chord when not flying: Hold LB + D-pad Left (zero clash with Schedule 0 / 0x / Persistence3)
            if (!droneActive)
            {
                bool lbHeld = Input.Held(Control.SelectWeapon);
                bool leftPad = Input.Held(Control.PhoneLeft);
                if (lbHeld && leftPad)
                {
                    if (!padChordHeld)
                    {
                        padChordHeld = true;
                        ToggleMainMenu();
                    }
                }
                else
                {
                    padChordHeld = false;
                }
            }

            if (droneActive)
            {
                UpdateDrone(player);
            }

            if (menu.IsOpen)
            {
                Input.BlockGameControls();
                menu.Process();
            }

            prompts.Draw(menu.IsOpen);
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == menuKey)
            {
                ToggleMainMenu();
            }
        }

        private void ToggleMainMenu()
        {
            if (menu.IsOpen) menu.Close();
            else OpenMainMenu();
        }

        private void SaveSettings()
        {
            try
            {
                settings.Write(saveFile);
                saveFile.Save(savePath);
            }
            catch (Exception error)
            {
                Log("Save failed: " + error.Message);
            }
        }

        private void Log(string message)
        {
            try
            {
                File.AppendAllText(logPath, "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + message + Environment.NewLine);
            }
            catch { }
        }

        private void OnAborted(object sender, EventArgs e)
        {
            StopDrone(null);
            SaveSettings();
        }
    }
}
