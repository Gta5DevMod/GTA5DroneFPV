// GTA5DroneFPV - input helpers for menus and flight control.
// Licensed CC BY-NC-SA 4.0.

using GTA;
using GTA.Native;

namespace GTA5DroneFPV
{
    internal static class Input
    {
        private static readonly Control[] Blocked =
        {
            Control.Phone, Control.CharacterWheel, Control.SelectWeapon, Control.Sprint, Control.Jump, Control.Enter,
            Control.Attack, Control.Aim, Control.Reload, Control.Cover, Control.Context, Control.MeleeAttackLight,
            Control.MeleeAttackHeavy, Control.MeleeAttackAlternate, Control.FrontendPauseAlternate,
            Control.VehicleCinCam, Control.VehicleRadioWheel, Control.VehicleNextRadio, Control.VehiclePrevRadio,
            Control.VehicleHeadlight, Control.VehicleDuck, Control.VehicleRoof, Control.VehicleAim,
            Control.VehicleAttack, Control.VehicleAttack2, Control.VehicleSelectNextWeapon, Control.SkipCutscene
        };

        public static void BlockGameControls()
        {
            foreach (Control control in Blocked) Game.DisableControlThisFrame(control);
        }

        public static bool Held(Control control)
        {
            return Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, (int)control) ||
                   Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, (int)control);
        }

        public static bool Pressed(Control control)
        {
            return Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, (int)control) ||
                   Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)control);
        }

        public static float DisabledAxis(Control control)
        {
            return Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, (int)control);
        }

        public static bool DisabledHeld(Control control)
        {
            return Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, (int)control);
        }

        public static bool DisabledPressed(Control control)
        {
            return Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)control);
        }
    }
}
