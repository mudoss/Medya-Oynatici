using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace VideoPlayerDark
{
    /// <summary>
    /// User settings. The installed program keeps them in the registry (HKCU\Software\MedyaOynatici);
    /// the portable program keeps them in MedyaOynatici.ini in its data folder, so nothing is left on the PC.
    /// </summary>
    internal static class Settings
    {
        const string Key = @"Software\MedyaOynatici";
        const string OldKey = @"Software\VideoPlayerDark";   // settings of the earlier "Video Player Dark" are taken over once

        // window
        public static int X, Y, W, H;
        public static bool Maximized;
        public static bool AlwaysOnTop;
        public static int Style = 0;              // 0 = match the OS, 1 = Windows 10, 2 = Windows 11
        public static string LastDir = "";

        // playback
        public static int Volume = 80;            // 0..100
        public static bool Mute;
        public static bool Surround;             // audio output: false = stereo (default), true = 5.1 / the device's own layout
        public static bool Sharpen;
        public static int SharpenAmount = 50;    // 1..200 %
        public static bool HdrOn;                // HDR -> SDR brightness setting on (off = mpv decides)
        public static int HdrNits = 200;         // HDR -> SDR: peak brightness of the screen in nits, 0..400

        // subtitle look (mpv colours are "#RRGGBB"); the defaults live in ResetSubtitleDefaults()
        public static string SubFont;
        public static int SubSize;
        public static string SubColor;
        public static string SubBorderColor;
        public static double SubBorderSize;
        public static double SubShadow;
        public static bool SubBold;
        public static int SubPos;                 // 0 = top, 100 = bottom
        public static bool SubOverride;           // force our style onto styled (ASS) subtitles
        public static int OsdSize;                // on-screen messages

        // OpenSubtitles.com
        public static string OsApiKey = "";
        public static string OsUser = "";
        public static string OsPassword = "";     // kept encrypted for the current Windows user (DPAPI)
        public static string OsLangs = "tr";      // comma separated language codes to search
        public static bool SubTurkce;              // subtitle search source: turkcealtyazi.org

        // player engine (libmpv) updates
        public static string KeyMap = "";            // keyboard shortcuts the user changed (see Keymap.cs)

        public static bool EngineAutoUpdate = true;
        public static string EngineLastCheck = "";   // yyyy-MM-dd of the last successful check
        public static string EngineBaseline = "";    // version taken as "current" when the built-in engine's version is unknown
        public static string EngineBadTag = "";      // a version that failed to start; not fetched again

        static Settings() { ResetSubtitleDefaults(); }

        /// <summary>The single place that defines the default subtitle and OSD look (also used by the Reset button).</summary>
        public static void ResetSubtitleDefaults()
        {
            SubFont = "Microsoft YaHei UI Light";
            SubSize = 27;
            SubColor = "#FFE100";
            SubBorderColor = "#000000";
            SubBorderSize = 1.5;
            SubShadow = 0.0;
            SubBold = false;
            SubPos = 99;
            SubOverride = false;
            OsdSize = 25;
        }

        // ------------------------------------------------------------ storage

        static Dictionary<string, string> data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static string IniPath { get { return Path.Combine(Program.DataDir, "MedyaOynatici.ini"); } }

        static int I(string n, int d)
        {
            string v; int r;
            return data.TryGetValue(n, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out r) ? r : d;
        }

        static string S(string n, string d)
        {
            string v;
            return data.TryGetValue(n, out v) && v != null ? v : d;
        }

        static double D(string n, double d)
        {
            string v; double r;
            return data.TryGetValue(n, out v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out r) ? r : d;
        }

        static bool B(string n, bool d) { return I(n, d ? 1 : 0) != 0; }

        static void ReadRegistry(string key)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key))
            {
                if (k == null) return;
                foreach (string n in k.GetValueNames())
                {
                    object v = k.GetValue(n);
                    if (v is int) data[n] = ((int)v).ToString(CultureInfo.InvariantCulture);
                    else if (v is string) data[n] = (string)v;
                }
            }
        }

        static void ReadIni()
        {
            if (!File.Exists(IniPath)) return;
            foreach (string line in File.ReadAllLines(IniPath, Encoding.UTF8))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0 || line.StartsWith(";") || line.StartsWith("[")) continue;
                data[line.Substring(0, eq).Trim()] = line.Substring(eq + 1);
            }
        }

        public static void Load()
        {
            try
            {
                data.Clear();
                if (Program.Portable) ReadIni();
                else
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key))
                        ReadRegistry(k != null ? Key : OldKey);
                }

                X = I("X", 0); Y = I("Y", 0); W = I("W", 0); H = I("H", 0);
                Maximized = B("Maximized", false);
                AlwaysOnTop = B("AlwaysOnTop", false);
                Style = I("Style", 0);
                LastDir = S("LastDir", "");
                Volume = Math.Max(0, Math.Min(100, I("Volume", 80)));
                Mute = B("Mute", false);
                Surround = B("Surround", false);
                Sharpen = B("Sharpen", false);
                SharpenAmount = Math.Max(1, Math.Min(200, I("SharpenAmount", 50)));
                HdrOn = B("HdrOn", false);
                HdrNits = Math.Max(0, Math.Min(400, I("HdrNits", 200)));
                SubFont = S("SubFont", SubFont);
                SubSize = Math.Max(10, Math.Min(150, I("SubSize", SubSize)));
                SubColor = S("SubColor", SubColor);
                SubBorderColor = S("SubBorderColor", SubBorderColor);
                SubBorderSize = D("SubBorderSize", SubBorderSize);
                SubShadow = D("SubShadow", SubShadow);
                // older versions kept these two in the engine's scaled units (about 1.5 pixels per unit on a 1080p window): the
                // outline goes to the new default (1.5 px), the shadow is converted
                if (S("SubUnits", "") != "px") { SubBorderSize = 1.5; SubShadow = Math.Round(SubShadow * 1.5 * 10) / 10; }
                SubBorderSize = Math.Max(0, Math.Min(10, SubBorderSize));
                SubShadow = Math.Max(0, Math.Min(10, SubShadow));
                SubBold = B("SubBold", SubBold);
                SubPos = Math.Max(0, Math.Min(100, I("SubPos", SubPos)));
                SubOverride = B("SubOverride", SubOverride);
                OsdSize = Math.Max(12, Math.Min(100, I("OsdSize", OsdSize)));
                OsApiKey = S("OsApiKey", "");
                OsUser = S("OsUser", "");
                OsPassword = Unprotect(S("OsPassword", ""));
                OsLangs = S("OsLangs", "tr");
                if (OsLangs.Trim().Length == 0) OsLangs = "tr";
                SubTurkce = S("SubTurkce", "0") == "1";
                KeyMap = S("KeyMap", "");
                EngineAutoUpdate = B("EngineAutoUpdate", true);
                EngineLastCheck = S("EngineLastCheck", "");
                EngineBaseline = S("EngineBaseline", "");
                EngineBadTag = S("EngineBadTag", "");
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                Dictionary<string, object> v = new Dictionary<string, object>();
                v["X"] = X; v["Y"] = Y; v["W"] = W; v["H"] = H;
                v["Maximized"] = Maximized ? 1 : 0;
                v["AlwaysOnTop"] = AlwaysOnTop ? 1 : 0;
                v["Style"] = Style;
                v["LastDir"] = LastDir ?? "";
                v["Volume"] = Volume;
                v["Mute"] = Mute ? 1 : 0;
                v["Surround"] = Surround ? 1 : 0;
                v["Sharpen"] = Sharpen ? 1 : 0;
                v["SharpenAmount"] = SharpenAmount;
                v["HdrOn"] = HdrOn ? 1 : 0;
                v["HdrNits"] = HdrNits;
                v["SubFont"] = SubFont;
                v["SubSize"] = SubSize;
                v["SubColor"] = SubColor;
                v["SubBorderColor"] = SubBorderColor;
                v["SubBorderSize"] = SubBorderSize.ToString(CultureInfo.InvariantCulture);
                v["SubShadow"] = SubShadow.ToString(CultureInfo.InvariantCulture);
                v["SubUnits"] = "px";
                v["SubBold"] = SubBold ? 1 : 0;
                v["SubPos"] = SubPos;
                v["SubOverride"] = SubOverride ? 1 : 0;
                v["OsdSize"] = OsdSize;
                v["OsApiKey"] = OsApiKey ?? "";
                v["OsUser"] = OsUser ?? "";
                v["OsPassword"] = Protect(OsPassword ?? "");
                v["OsLangs"] = OsLangs ?? "tr";
                v["SubTurkce"] = SubTurkce ? "1" : "0";
                v["KeyMap"] = KeyMap ?? "";
                v["EngineAutoUpdate"] = EngineAutoUpdate ? 1 : 0;
                v["EngineLastCheck"] = EngineLastCheck ?? "";
                v["EngineBaseline"] = EngineBaseline ?? "";
                v["EngineBadTag"] = EngineBadTag ?? "";

                if (Program.Portable)
                {
                    StringBuilder sb = new StringBuilder("[MedyaOynatici]\r\n");
                    foreach (KeyValuePair<string, object> kv in v)
                    {
                        string s = kv.Value is int ? ((int)kv.Value).ToString(CultureInfo.InvariantCulture) : (string)kv.Value;
                        sb.Append(kv.Key).Append('=').Append(s.Replace("\r", "").Replace("\n", "")).Append("\r\n");
                    }
                    Directory.CreateDirectory(Program.DataDir);
                    File.WriteAllText(IniPath, sb.ToString(), new UTF8Encoding(false));
                    return;
                }
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key))
                    foreach (KeyValuePair<string, object> kv in v)
                    {
                        if (kv.Value is int) k.SetValue(kv.Key, (int)kv.Value, RegistryValueKind.DWord);
                        else k.SetValue(kv.Key, (string)kv.Value);
                    }
            }
            catch { }
        }

        // the OpenSubtitles password is never stored in plain text
        static string Protect(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return "";
            try { return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser)); }
            catch { return ""; }
        }

        static string Unprotect(string stored)
        {
            if (string.IsNullOrEmpty(stored)) return "";
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(stored), null, DataProtectionScope.CurrentUser)); }
            catch { return ""; }
        }
    }
}
