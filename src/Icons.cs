// GTA5DroneFPV - cached CustomSprite helper for UI header/footer/cap plates.
// Licensed CC BY-NC-SA 4.0.

using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace GTA5DroneFPV
{
    internal sealed class Icons
    {
        private readonly Dictionary<string, GTA.UI.CustomSprite> pictures =
            new Dictionary<string, GTA.UI.CustomSprite>();

        public void Picture(string path, float x, float y, float width, float height)
        {
            Turned(path, x, y, width, height, 0f, Color.White);
        }

        public void Turned(string path, float x, float y, float width, float height, float degrees, Color color)
        {
            GTA.UI.CustomSprite sprite;
            if (!pictures.TryGetValue(path, out sprite))
            {
                if (!File.Exists(path)) return;
                sprite = new GTA.UI.CustomSprite(path, new SizeF(width, height), new PointF(x, y), Color.White, 0f, true);
                pictures[path] = sprite;
            }
            sprite.Size = new SizeF(width, height);
            sprite.Position = new PointF(x, y);
            sprite.Rotation = degrees;
            sprite.Color = color;
            sprite.Draw();
        }
    }
}
