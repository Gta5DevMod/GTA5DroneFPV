// GTA5DroneFPV - pure notice queue and word wrapping. No game types here.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Collections.Generic;
using System.Text;

namespace GTA5DroneFPV
{
    public enum NoticeTone { Plain, Good, Bad }

    public sealed class Notice
    {
        public string Text;
        public NoticeTone Tone;
        public int Ends;

        public string Title
        {
            get { return Tone == NoticeTone.Bad ? "FPV ALERT" : "FPV LAB"; }
        }
    }

    public sealed class NoticeList
    {
        public const int Most = 3;
        private readonly List<Notice> items = new List<Notice>();

        public void Add(string message)
        {
            Notice notice = new Notice { Text = Plain(message), Tone = ToneOf(message) };
            items.RemoveAll(delegate(Notice old) { return old.Text == notice.Text; });
            items.Add(notice);
            while (items.Count > Most) items.RemoveAt(0);
        }

        public List<Notice> Live(int now)
        {
            foreach (Notice notice in items)
                if (notice.Ends == 0) notice.Ends = now + Lifetime(notice);
            items.RemoveAll(delegate(Notice notice) { return now >= notice.Ends; });
            return items;
        }

        public static int Lifetime(Notice notice)
        {
            return Math.Min(9000, 3500 + notice.Text.Length * 40);
        }

        public static NoticeTone ToneOf(string message)
        {
            if (message.StartsWith("~r~", StringComparison.Ordinal)) return NoticeTone.Bad;
            return message.StartsWith("~g~", StringComparison.Ordinal) ? NoticeTone.Good : NoticeTone.Plain;
        }

        public static string Plain(string message)
        {
            StringBuilder text = new StringBuilder(message.Length);
            for (int i = 0; i < message.Length; i++)
            {
                if (message[i] == '~')
                {
                    int end = message.IndexOf('~', i + 1);
                    if (end > i) { i = end; continue; }
                }
                text.Append(message[i]);
            }
            return text.ToString();
        }

        public static List<string> Wrap(string text, float room, Func<string, float> measure)
        {
            List<string> lines = new List<string>();
            string line = "";
            foreach (string word in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && measure(longer) > room)
                {
                    lines.Add(line);
                    line = word;
                }
                else line = longer;
            }
            if (line.Length > 0) lines.Add(line);
            return lines;
        }
    }
}
