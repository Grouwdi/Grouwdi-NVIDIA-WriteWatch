using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NvWriteWatch
{
    class AppSettings
    {
        public int ThresholdMB = 100;
        public int WindowMinutes = 5;
        public int RepeatMinutes = 15;
        public bool AlertToast = true;
        public bool AlertPopup = true;
        public bool AlertSound = true;
        public bool AlertLog = true;
        public bool StartWithWindows = false;
        public bool StartMinimized = true;
        public bool MinimizeToTray = true;
        public bool CloseToTray = true;

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunValue = "NvWriteWatch";

        public static string Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NvWriteWatch"); }
        }
        public static string FilePath { get { return Path.Combine(Dir, "settings.ini"); } }
        public static string LogPath { get { return Path.Combine(Dir, "alerts.log"); } }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) map[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
                foreach (var f in typeof(AppSettings).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    string v;
                    if (!map.TryGetValue(f.Name, out v)) continue;
                    if (f.FieldType == typeof(int))
                    {
                        int n;
                        if (int.TryParse(v, out n)) f.SetValue(s, n);
                    }
                    else if (f.FieldType == typeof(bool))
                    {
                        f.SetValue(s, v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    }
                }
            }
            catch { }
            s.ThresholdMB = Clamp(s.ThresholdMB, 1, 100000);
            s.WindowMinutes = Clamp(s.WindowMinutes, 1, 120);
            s.RepeatMinutes = Clamp(s.RepeatMinutes, 1, 1440);
            return s;
        }

        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var sb = new StringBuilder();
                foreach (var f in typeof(AppSettings).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    object v = f.GetValue(this);
                    sb.Append(f.Name).Append('=').Append(v is bool ? ((bool)v ? "1" : "0") : v.ToString()).AppendLine();
                }
                File.WriteAllText(FilePath, sb.ToString());
            }
            catch { }
        }

        /// <summary>Adds or removes the per-user "start with Windows" entry (no admin rights needed).</summary>
        public string ApplyStartup()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (StartWithWindows)
                        k.SetValue(RunValue, "\"" + Application.ExecutablePath + "\"" + (StartMinimized ? " --tray" : ""));
                    else
                        k.DeleteValue(RunValue, false);
                }
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }
}
