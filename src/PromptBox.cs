// GTA5DroneFPV - top-left notice stack with cross-mod Schedule 0 notice coordination.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using GTA;

namespace GTA5DroneFPV
{
    internal sealed class PromptBox
    {
        private const float CardLeft = 20f;
        private const float BesideMenu = 480f;
        private const float CardWidth = 340f;
        private const float CardHeading = 28f;
        private const float CardLine = 19f;
        private const float CardScale = 0.30f;
        private const float NoticeTop = 165f;
        private const string Schedule0NoticeBottomKey = "GTA5DEV_NOTICE_S0_V1";

        private readonly NoticeList notices = new NoticeList();

        public void Notify(string message)
        {
            notices.Add(message);
        }

        public void Draw(bool menuOpen)
        {
            if (GTA.UI.Screen.IsFadedOut) return;
            int now = Game.GameTime;
            float left = menuOpen ? BesideMenu : CardLeft;
            float y = menuOpen ? NoticeTop : NoticeStartTop(now);
            foreach (Notice notice in notices.Live(now))
                y = DrawNotice(notice, left, y);
        }

        private static float NoticeStartTop(int now)
        {
            string raw = Environment.GetEnvironmentVariable(Schedule0NoticeBottomKey);
            if (string.IsNullOrEmpty(raw)) return NoticeTop;
            int sep = raw.IndexOf(':');
            int stamp;
            float bottom;
            if (sep > 0 &&
                int.TryParse(raw.Substring(0, sep), NumberStyles.Integer, CultureInfo.InvariantCulture, out stamp) &&
                Math.Abs(now - stamp) <= 120 &&
                float.TryParse(raw.Substring(sep + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out bottom) &&
                bottom > NoticeTop && bottom < 620f)
                return bottom;
            return NoticeTop;
        }

        private static float TextWidth(string text)
        {
            return GTA.UI.TextElement.GetStringWidth(text, GTA.UI.Font.ChaletLondon, CardScale);
        }

        private static List<string> WrapLines(string text, float room)
        {
            List<string> lines = new List<string>();
            foreach (string paragraph in text.Split('\n'))
                lines.AddRange(NoticeList.Wrap(paragraph, room, TextWidth));
            return lines;
        }

        private static float DrawNotice(Notice notice, float left, float top)
        {
            List<string> lines = WrapLines(notice.Text, CardWidth - 24f);
            float body = lines.Count * CardLine + 8f;
            Color accent = notice.Tone == NoticeTone.Bad ? Theme.Red : Theme.Neon;
            Theme.SmallHeader(notice.Title, left, top, CardWidth, CardHeading);
            float y = top + CardHeading;
            Theme.Body(left, y, CardWidth, body);
            Screen.Box(left, y, 4f, body, accent);
            Theme.Cap(left, y + body, CardWidth);
            Color ink = notice.Tone == NoticeTone.Good ? Theme.Neon : Theme.Text;
            float ty = y + 5f;
            foreach (string line in lines)
            {
                Screen.Text(line, left + 14f, ty, CardScale, ink, false);
                ty += CardLine;
            }
            return y + body + Theme.CapHeight + 6f;
        }
    }
}
