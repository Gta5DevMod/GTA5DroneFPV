// GTA5DroneFPV - plain key=value save file, shared across Story Mode characters. No game types here.
// Licensed CC BY-NC-SA 4.0.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GTA5DroneFPV
{
    public sealed class SaveFile
    {
        public const string Heading = "# GTA5DroneFPV save, version 1.";
        private readonly List<KeyValuePair<string, string>> entries = new List<KeyValuePair<string, string>>();

        public int Count { get { return entries.Count; } }

        public static SaveFile Load(string path)
        {
            SaveFile save = new SaveFile();
            if (!File.Exists(path)) return save;
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int equals = line.IndexOf('=');
                if (equals <= 0) continue;
                save.entries.Add(new KeyValuePair<string, string>(
                    line.Substring(0, equals).Trim(),
                    line.Substring(equals + 1).Trim()));
            }
            return save;
        }

        public void Save(string path) { Save(path, Heading); }

        public void Save(string path, string heading)
        {
            StringBuilder text = new StringBuilder(heading + Environment.NewLine);
            foreach (KeyValuePair<string, string> entry in entries)
                text.Append(entry.Key).Append('=').Append(entry.Value).Append(Environment.NewLine);
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, text.ToString(), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }

        public string Get(string key)
        {
            foreach (KeyValuePair<string, string> entry in entries)
                if (entry.Key == key) return entry.Value;
            return null;
        }

        public int GetInt(string key, int fallback)
        {
            int value;
            string text = Get(key);
            return text != null && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                ? value : fallback;
        }

        public float GetFloat(string key, float fallback)
        {
            float value;
            string text = Get(key);
            return text != null && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                ? value : fallback;
        }

        public bool GetBool(string key, bool fallback)
        {
            string text = Get(key);
            if (text == null) return fallback;
            return text == "1" || text.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        public void Set(string key, string value)
        {
            RemoveAll(key);
            Add(key, value);
        }

        public void SetInt(string key, int value)
        {
            Set(key, value.ToString(CultureInfo.InvariantCulture));
        }

        public void SetFloat(string key, float value)
        {
            Set(key, value.ToString("0.###", CultureInfo.InvariantCulture));
        }

        public void SetBool(string key, bool value)
        {
            Set(key, value ? "1" : "0");
        }

        public void Add(string key, string value)
        {
            if (key.IndexOf('=') >= 0 || key.IndexOf('\n') >= 0 || (value ?? "").IndexOf('\n') >= 0)
                throw new ArgumentException("Save entries must be single lines without '=' in the key.");
            entries.Add(new KeyValuePair<string, string>(key, value ?? ""));
        }

        public void RemoveAll(string key)
        {
            entries.RemoveAll(delegate(KeyValuePair<string, string> entry) { return entry.Key == key; });
        }
    }
}
