// GTA5DroneFPV - generates smooth rounded headers, footers, and panel caps as cached PNG files.
// Preserves the Wine/Omarchy GDI+ rounded path construction for clean rendering.
// Licensed CC BY-NC-SA 4.0.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Text;

namespace GTA5DroneFPV
{
    public static class UiArt
    {
        private const int PlateVersion = 4;
        private const int Sharpness = 2;
        public const int CapHeight = 10;

        private static readonly Color Accent = Color.FromArgb(255, 0, 255, 65);
        private static readonly Color Dark = Color.FromArgb(244, 10, 10, 10);
        private static readonly Color Body = Color.FromArgb(235, 26, 26, 26);

        private static string FileFor(string folder, string kind, string text, int width, int height)
        {
            StringBuilder name = new StringBuilder(kind + PlateVersion + "_" + width + "x" + height + "_");
            foreach (char c in text) name.Append(char.IsLetterOrDigit(c) ? c : '-');
            return Path.Combine(folder, name + ".png");
        }

        public static string Header(string folder, string fontFile, string title, int width)
        {
            return Plate(folder, fontFile, "head", title, width, 50, true, false);
        }

        public static string SmallHeader(string folder, string fontFile, string title, int width, int height)
        {
            return Plate(folder, fontFile, "head", title, width, height, true, false);
        }

        public static string Footer(string folder, string fontFile, string hint, int width)
        {
            return Plate(folder, fontFile, "foot", hint, width, 32, false, true);
        }

        public static string Cap(string folder, int width, bool top)
        {
            return Plate(folder, null, top ? "captop2" : "capend2", "", width, CapHeight, top, !top);
        }

        private static string Plate(string folder, string fontFile, string kind, string text, int width, int height,
            bool roundTop, bool roundBottom)
        {
            string path = FileFor(folder, kind, text, width, height);
            if (File.Exists(path)) return path;
            Directory.CreateDirectory(folder);
            bool footer = kind == "foot";
            int w = width * Sharpness, h = height * Sharpness;
            using (PrivateFontCollection fonts = new PrivateFontCollection())
            using (Bitmap picture = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                if (fontFile != null && File.Exists(fontFile)) fonts.AddFontFile(fontFile);
                FontFamily family = fonts.Families.Length > 0 ? fonts.Families[0] : FontFamily.GenericSansSerif;
                using (Graphics g = Graphics.FromImage(picture))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    float top = roundTop ? 20f : 0f, bottom = roundBottom ? 20f : 0f;
                    using (GraphicsPath plate = Rounded(new RectangleF(1.5f, roundTop ? 1.5f : -4f, w - 3f,
                        h - (roundTop ? 1.5f : -4f) - (roundBottom ? 1.5f : -4f)), top, bottom))
                    {
                        using (Brush fill = new SolidBrush(kind.StartsWith("cap") ? Body : Dark)) g.FillPath(fill, plate);
                        using (Pen edge = new Pen(Color.FromArgb(160, Accent), 3f)) g.DrawPath(edge, plate);
                    }
                    if (kind == "head")
                        using (Pen rule = new Pen(Color.FromArgb(200, Accent), 3f)) g.DrawLine(rule, 3, h - 2, w - 3, h - 2);
                    if (text.Length > 0) DrawTitle(g, family, text.ToUpperInvariant(), w, h, footer);
                }
                picture.Save(path, ImageFormat.Png);
            }
            return path;
        }

        private static void DrawTitle(Graphics g, FontFamily family, string text, int width, int height, bool quiet)
        {
            FontStyle style = family.IsStyleAvailable(FontStyle.Bold) && !quiet ? FontStyle.Bold : FontStyle.Regular;
            float size = height * (quiet ? 0.38f : 0.40f);
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                format.FormatFlags |= StringFormatFlags.NoWrap;
                while (size > 10f)
                {
                    using (GraphicsPath probe = new GraphicsPath())
                    {
                        probe.AddString(text, family, (int)style, size, new PointF(0f, 0f), format);
                        if (probe.GetBounds().Width <= width - 44f) break;
                    }
                    size -= 1f;
                }
                using (GraphicsPath letters = new GraphicsPath())
                {
                    letters.AddString(text, family, (int)style, size, new RectangleF(0f, 0f, width, height), format);
                    if (!quiet)
                        for (int spread = 12; spread >= 4; spread -= 4)
                            using (Pen glow = new Pen(Color.FromArgb(34, Accent), spread))
                            {
                                glow.LineJoin = LineJoin.Round;
                                g.DrawPath(glow, letters);
                            }
                    using (Brush ink = new SolidBrush(quiet ? Color.FromArgb(255, 190, 190, 202) : Accent))
                        g.FillPath(ink, letters);
                }
            }
        }

        private static GraphicsPath Rounded(RectangleF area, float top, float bottom)
        {
            GraphicsPath path = new GraphicsPath();
            float left = area.Left, topEdge = area.Top, right = area.Right, bottomEdge = area.Bottom;
            float topDiameter = top * 2f, bottomDiameter = bottom * 2f;

            path.AddLine(left + top, topEdge, right - top, topEdge);
            if (top > 0f) path.AddArc(right - topDiameter, topEdge, topDiameter, topDiameter, 270f, 90f);
            path.AddLine(right, topEdge + top, right, bottomEdge - bottom);
            if (bottom > 0f) path.AddArc(right - bottomDiameter, bottomEdge - bottomDiameter,
                bottomDiameter, bottomDiameter, 0f, 90f);
            path.AddLine(right - bottom, bottomEdge, left + bottom, bottomEdge);
            if (bottom > 0f) path.AddArc(left, bottomEdge - bottomDiameter, bottomDiameter, bottomDiameter, 90f, 90f);
            path.AddLine(left, bottomEdge - bottom, left, topEdge + top);
            if (top > 0f) path.AddArc(left, topEdge, topDiameter, topDiameter, 180f, 90f);
            path.CloseFigure();
            return path;
        }
    }
}
