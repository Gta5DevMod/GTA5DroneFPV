// GTA5DroneFPV - dark / neon-green list & slider menu with cross-mod focus coordination.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Collections.Generic;
using System.Drawing;
using GTA;

namespace GTA5DroneFPV
{
    internal sealed class MenuEntry
    {
        public string Label;
        public Action Select;
        public string Detail;
        public int Choice = -1;
        public int Choices;
        public int SliderMin;
        public int SliderMax;
        public int SliderValue;
        public Func<int, string> SliderFormat;
        public Func<int, string> SliderDetail;
        public Action<int> OnSliderChange;

        public bool HasSlider { get { return SliderMax > SliderMin; } }

        public MenuEntry(string label, Action select)
        {
            Label = label;
            Select = select;
        }
    }

    internal sealed class MenuPage
    {
        public string Title;
        public readonly List<MenuEntry> Entries = new List<MenuEntry>();
    }

    internal sealed class SimpleMenu
    {
        private const int VisibleRows = 12;

        private sealed class Level
        {
            public Func<MenuPage> Build;
            public int Index;
            public MenuPage Page;
        }

        private readonly Stack<Level> levels = new Stack<Level>();
        private bool justOpened;
        private int sliderHoldDir;
        private int sliderHoldStart;
        private int sliderNextRepeat;

        private const string FocusKey = "GTA5DEV_ACTIVE_MENU";
        private readonly string focusId = Guid.NewGuid().ToString("N");

        public bool IsOpen
        {
            get
            {
                if (levels.Count == 0) return false;
                if (Environment.GetEnvironmentVariable(FocusKey) == focusId) return true;
                Close();
                return false;
            }
        }

        public void Open(Func<MenuPage> root)
        {
            levels.Clear();
            Push(root);
            Environment.SetEnvironmentVariable(FocusKey, focusId);
            justOpened = true;
        }

        public void Push(Func<MenuPage> build)
        {
            levels.Push(new Level { Build = build, Page = build() });
        }

        public void Back()
        {
            if (levels.Count > 0) levels.Pop();
            if (levels.Count > 0) levels.Peek().Page = levels.Peek().Build();
        }

        public void Refresh()
        {
            if (levels.Count > 0) levels.Peek().Page = levels.Peek().Build();
        }

        public void Close() { levels.Clear(); }

        public MenuEntry Process()
        {
            if (!IsOpen) return null;
            Level level = levels.Peek();
            int count = level.Page.Entries.Count;
            if (level.Index >= count) level.Index = Math.Max(0, count - 1);

            if (justOpened)
            {
                justOpened = false;
                Draw(level);
                return count > 0 ? level.Page.Entries[level.Index] : null;
            }
            if (Input.Pressed(Control.FrontendCancel))
            {
                Back();
                return DrawCurrent();
            }
            if (count > 0)
            {
                if (Input.Pressed(Control.FrontendUp))
                {
                    level.Index = (level.Index + count - 1) % count;
                    sliderHoldDir = 0;
                }
                if (Input.Pressed(Control.FrontendDown))
                {
                    level.Index = (level.Index + 1) % count;
                    sliderHoldDir = 0;
                }
                MenuEntry current = level.Page.Entries[level.Index];
                if (current.HasSlider)
                    HandleSliderInput(current);
                else
                    sliderHoldDir = 0;
                if (Input.Pressed(Control.FrontendAccept))
                {
                    sliderHoldDir = 0;
                    Action select = current.Select;
                    if (select != null) select();
                    return DrawCurrent();
                }
            }
            Draw(level);
            return count > 0 ? level.Page.Entries[level.Index] : null;
        }

        private MenuEntry DrawCurrent()
        {
            if (levels.Count == 0) return null;
            Level cur = levels.Peek();
            int c = cur.Page.Entries.Count;
            if (cur.Index >= c) cur.Index = Math.Max(0, c - 1);
            Draw(cur);
            return c > 0 ? cur.Page.Entries[cur.Index] : null;
        }

        private void HandleSliderInput(MenuEntry entry)
        {
            int now = Game.GameTime;
            int prev = entry.SliderValue;
            bool leftPressed = Input.Pressed(Control.FrontendLeft);
            bool rightPressed = Input.Pressed(Control.FrontendRight);
            if (leftPressed)
            {
                entry.SliderValue = entry.SliderValue <= entry.SliderMin ? entry.SliderMin : entry.SliderValue - 1;
                sliderHoldDir = -1;
                sliderHoldStart = now;
                sliderNextRepeat = now + 320;
                if (entry.SliderValue != prev && entry.OnSliderChange != null) entry.OnSliderChange(entry.SliderValue);
                return;
            }
            if (rightPressed)
            {
                entry.SliderValue = entry.SliderValue >= entry.SliderMax ? entry.SliderMax : entry.SliderValue + 1;
                sliderHoldDir = 1;
                sliderHoldStart = now;
                sliderNextRepeat = now + 320;
                if (entry.SliderValue != prev && entry.OnSliderChange != null) entry.OnSliderChange(entry.SliderValue);
                return;
            }
            if (sliderHoldDir == -1 && Input.Held(Control.FrontendLeft))
            {
                if (now >= sliderNextRepeat)
                {
                    int held = now - sliderHoldStart;
                    int step = held >= 1500 ? 4 : held >= 750 ? 2 : 1;
                    entry.SliderValue = Math.Max(entry.SliderMin, entry.SliderValue - step);
                    sliderNextRepeat = now + (held >= 1500 ? 50 : 75);
                    if (entry.SliderValue != prev && entry.OnSliderChange != null) entry.OnSliderChange(entry.SliderValue);
                }
            }
            else if (sliderHoldDir == 1 && Input.Held(Control.FrontendRight))
            {
                if (now >= sliderNextRepeat)
                {
                    int held = now - sliderHoldStart;
                    int step = held >= 1500 ? 4 : held >= 750 ? 2 : 1;
                    entry.SliderValue = Math.Min(entry.SliderMax, entry.SliderValue + step);
                    sliderNextRepeat = now + (held >= 1500 ? 50 : 75);
                    if (entry.SliderValue != prev && entry.OnSliderChange != null) entry.OnSliderChange(entry.SliderValue);
                }
            }
            else
            {
                sliderHoldDir = 0;
            }
        }

        private static void DrawChoiceBar(MenuEntry entry, float right, float y, bool selected)
        {
            const float gap = 2f, number = 32f;
            float segment = Math.Min(14f, 64f / entry.Choices);
            float x = right - number - entry.Choices * segment - (entry.Choices - 1) * gap;
            for (int i = 0; i < entry.Choices; i++)
                Screen.Box(x + i * (segment + gap), y + 12f, segment, 7f,
                    i == entry.Choice ? Theme.Neon : Color.FromArgb(70, 255, 255, 255));
            string at = entry.Choice < 0 ? "-" : (entry.Choice + 1).ToString();
            Screen.Text(at + "/" + entry.Choices, right, y + 6f, 0.26f, selected ? Theme.Neon : Theme.Dim, false,
                GTA.UI.Alignment.Right);
        }

        private static void DrawSliderBar(MenuEntry entry, float right, float y, bool selected)
        {
            const float readoutWidth = 76f, trackWidth = 54f, trackHeight = 7f;
            float trackX = right - readoutWidth - trackWidth;
            float trackY = y + 12f;
            int span = Math.Max(1, entry.SliderMax - entry.SliderMin);
            int val = Math.Max(entry.SliderMin, Math.Min(entry.SliderMax, entry.SliderValue));
            float ratio = (float)(val - entry.SliderMin) / span;
            float fill = Math.Max(3f, trackWidth * ratio);
            Screen.Box(trackX, trackY, trackWidth, trackHeight, Color.FromArgb(70, 255, 255, 255));
            Screen.Box(trackX, trackY, fill, trackHeight, selected ? Theme.Neon : Theme.Blue);
            string formatted = entry.SliderFormat != null ? entry.SliderFormat(val) : val.ToString();
            string text = selected ? "< " + formatted + " >" : formatted;
            Screen.Text(text, right, y + 6f, 0.25f, selected ? Theme.Neon : Theme.Dim, false,
                GTA.UI.Alignment.Right);
        }

        private const float DetailScale = 0.28f, DetailLine = 19f;

        private static void Draw(Level level)
        {
            const float left = 30f, top = 115f, width = 430f, line = 29f;
            List<MenuEntry> entries = level.Page.Entries;
            int first = Math.Max(0, Math.Min(level.Index - VisibleRows / 2, entries.Count - VisibleRows));
            int shown = Math.Min(VisibleRows, entries.Count);

            Theme.Header(level.Page.Title, left, top, width);
            float body = top + Theme.HeaderHeight;
            MenuEntry active = entries.Count > 0 ? entries[level.Index] : null;
            string detail = active == null ? null
                : (active.SliderDetail != null ? active.SliderDetail(active.SliderValue) : active.Detail);
            float rows = shown * line + 6f;
            List<string> detailLines = string.IsNullOrEmpty(detail) ? new List<string>()
                : NoticeList.Wrap(detail, width - 36f, delegate(string s)
                {
                    return GTA.UI.TextElement.GetStringWidth(s, GTA.UI.Font.ChaletLondon, DetailScale);
                });
            float detailBox = detailLines.Count == 0 ? 0f : 26f + (detailLines.Count - 1) * DetailLine;
            float height = rows + 24f + detailBox;
            Theme.Body(left, body, width, height);

            for (int row = 0; row < shown; row++)
            {
                int i = first + row;
                float y = body + 4f + row * line;
                bool selected = i == level.Index;
                if (selected)
                {
                    Screen.Box(left + 6f, y + 1f, width - 12f, line - 2f, Theme.Selection);
                    Screen.Box(left + 6f, y + 1f, 4f, line - 2f, Theme.Neon);
                }
                Screen.Text(entries[i].Label, left + 18f, y + 4f, 0.32f, selected ? Theme.Neon : Theme.Text, false);
                if (entries[i].HasSlider) DrawSliderBar(entries[i], left + width - 14f, y, selected);
                else if (entries[i].Choices > 1) DrawChoiceBar(entries[i], left + width - 14f, y, selected);
            }
            if (detailLines.Count > 0)
            {
                Screen.Box(left + 6f, body + rows, width - 12f, detailBox, Theme.Raised);
                for (int i = 0; i < detailLines.Count; i++)
                    Screen.Text(detailLines[i], left + 18f, body + rows + 4f + i * DetailLine, DetailScale, Theme.Blue, false);
            }
            Screen.Text((entries.Count == 0 ? 0 : level.Index + 1) + " / " + entries.Count, left + width - 14f,
                body + height - 22f, 0.25f, Theme.Dim, false, GTA.UI.Alignment.Right);
            string footer = active != null && active.HasSlider
                ? "LEFT / RIGHT  TUNE     ENTER / A  RESET ITEM     B / BACKSPACE  BACK"
                : "ENTER / A  SELECT      B / BACKSPACE  BACK";
            Theme.Footer(footer, left, body + height, width);
        }
    }

    internal static class Screen
    {
        public static void Box(float x, float y, float width, float height, Color color)
        {
            new GTA.UI.ContainerElement(new PointF(x, y), new SizeF(width, height), color).Draw();
        }

        public static void Text(string value, float x, float y, float scale, Color color, bool shadow = true,
            GTA.UI.Alignment alignment = GTA.UI.Alignment.Left)
        {
            new GTA.UI.TextElement(value, new PointF(x, y), scale, color, GTA.UI.Font.ChaletLondon, alignment,
                shadow, false).Draw();
        }
    }
}
