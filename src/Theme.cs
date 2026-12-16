// GTA5DroneFPV - dark / neon-green panel styling shared across menus and overlays.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Drawing;

namespace GTA5DroneFPV
{
    internal static class Theme
    {
        public static readonly Color Neon = Color.FromArgb(255, 0, 255, 65);
        public static readonly Color Text = Color.FromArgb(255, 224, 224, 224);
        public static readonly Color Dim = Color.FromArgb(255, 154, 154, 168);
        public static readonly Color Blue = Color.FromArgb(255, 74, 158, 255);
        public static readonly Color Cyan = Color.FromArgb(255, 0, 225, 255);
        public static readonly Color Red = Color.FromArgb(255, 255, 90, 80);
        public static readonly Color Amber = Color.FromArgb(255, 255, 176, 0);
        public static readonly Color Panel = Color.FromArgb(150, 18, 22, 20);
        public static readonly Color Raised = Color.FromArgb(165, 28, 34, 30);
        public static readonly Color Edge = Color.FromArgb(150, 0, 255, 65);
        public static readonly Color Selection = Color.FromArgb(48, 0, 255, 65);
        public static readonly Color Stripe = Color.FromArgb(18, 255, 255, 255);

        public const float HeaderHeight = 50f;
        public const float FooterHeight = 32f;
        public const float CapHeight = UiArt.CapHeight;

        private static Icons pictures;
        private static string folder;
        private static string fontFile;
        private static Action<string> log;
        private static bool failed;

        public static void Start(Icons icons, string artFolder, string font, Action<string> logger)
        {
            pictures = icons;
            folder = artFolder;
            fontFile = font;
            log = logger;
            failed = false;
        }

        public static void Header(string title, float x, float y, float width)
        {
            string path = Make(delegate { return UiArt.Header(folder, fontFile, title, (int)width); });
            if (path != null)
                pictures.Picture(path, x + width / 2f, y + HeaderHeight / 2f, width, HeaderHeight);
            else
            {
                Screen.Box(x, y, width, HeaderHeight, Panel);
                Screen.Text(title, x + 14f, y + 12f, 0.45f, Neon);
            }
        }

        public static void SmallHeader(string title, float x, float y, float width, float height)
        {
            string path = Make(delegate { return UiArt.SmallHeader(folder, fontFile, title, (int)width, (int)height); });
            if (path != null) pictures.Picture(path, x + width / 2f, y + height / 2f, width, height);
            else
            {
                Screen.Box(x, y, width, height, Panel);
                Screen.Text(title, x + 10f, y + 7f, 0.32f, Neon);
            }
        }

        public static void Footer(string hint, float x, float y, float width)
        {
            string path = Make(delegate { return UiArt.Footer(folder, fontFile, hint, (int)width); });
            if (path != null)
                pictures.Picture(path, x + width / 2f, y + FooterHeight / 2f, width, FooterHeight);
            else
            {
                Screen.Box(x, y, width, FooterHeight, Panel);
                Screen.Text(hint, x + 14f, y + 6f, 0.26f, Dim);
            }
        }

        public static void Cap(float x, float y, float width, bool top = false)
        {
            string path = Make(delegate { return UiArt.Cap(folder, (int)width, top); });
            if (path != null) pictures.Picture(path, x + width / 2f, y + CapHeight / 2f, width, CapHeight);
            else Screen.Box(x, top ? y + CapHeight - 1.5f : y, width, 1.5f, Edge);
        }

        public static void Body(float x, float y, float width, float height)
        {
            Screen.Box(x, y, width, height, Panel);
            Screen.Box(x, y, 1.5f, height, Edge);
            Screen.Box(x + width - 1.5f, y, 1.5f, height, Edge);
        }

        private static string Make(Func<string> create)
        {
            if (failed || pictures == null) return null;
            try { return create(); }
            catch (Exception error)
            {
                failed = true;
                if (log != null) log("UI artwork fallback: " + error.Message);
                return null;
            }
        }
    }
}
