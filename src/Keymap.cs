using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    /// <summary>One thing the keyboard can do, with the keys it has by default.</summary>
    internal class KeyActionDef
    {
        public readonly string Id, Tr, En;
        public readonly string[] Defaults;

        public KeyActionDef(string id, string tr, string en, params string[] defaults)
        {
            Id = id; Tr = tr; En = en; Defaults = defaults;
        }

        public string Label { get { return L.Turkish ? Tr : En; } }
    }

    /// <summary>
    /// The keyboard shortcuts. A key is written as a text ("P", "Ctrl+O", "Shift+Left", "F11", "."). The ones the user changed
    /// are kept in Settings.KeyMap; everything else is the default list below.
    /// Printable keys are matched by the character typed (so they work on every keyboard layout); arrows, function keys,
    /// Space, Enter... and anything with Ctrl or Alt are matched by the key itself.
    /// </summary>
    internal static class Keymap
    {
        public static readonly KeyActionDef[] All = new KeyActionDef[]
        {
            new KeyActionDef("play",        "Oynat / Duraklat",      "Play / Pause",            "Space", "P"),
            new KeyActionDef("prev",        "Önceki dosya",          "Previous file",           "B"),
            new KeyActionDef("next",        "Sonraki dosya",         "Next file",               "N"),
            new KeyActionDef("open",        "Dosya aç",              "Open file",               "O", "Ctrl+O"),
            new KeyActionDef("full",        "Tam ekran",             "Full screen",             "F", "F11", "Enter"),
            new KeyActionDef("exitfull",    "Tam ekrandan çık",      "Leave full screen",       "Esc"),
            new KeyActionDef("top",         "Her zaman üstte",       "Always on top",           "T"),
            new KeyActionDef("screenshot",  "Ekran görüntüsü",       "Screenshot",              "Ctrl+S"),
            new KeyActionDef("info",        "Medya bilgisi",         "Media info",              "I"),
            new KeyActionDef("seekb5",      "5 saniye geri",         "Back 5 seconds",          "Left"),
            new KeyActionDef("seekf5",      "5 saniye ileri",        "Forward 5 seconds",       "Right"),
            new KeyActionDef("seekb1",      "1 saniye geri (tam)",   "Back 1 second (exact)",   "Shift+Left"),
            new KeyActionDef("seekf1",      "1 saniye ileri (tam)",  "Forward 1 second (exact)", "Shift+Right"),
            new KeyActionDef("seekb30",     "30 saniye geri",        "Back 30 seconds",         "Ctrl+Left"),
            new KeyActionDef("seekf30",     "30 saniye ileri",       "Forward 30 seconds",      "Ctrl+Right"),
            new KeyActionDef("home",        "Başa dön",              "Back to the start",       "Home"),
            new KeyActionDef("framenext",   "Sonraki kare",          "Next frame",              "."),
            new KeyActionDef("frameprev",   "Önceki kare",           "Previous frame",          ","),
            new KeyActionDef("volup",       "Sesi artır",            "Volume up",               "Up"),
            new KeyActionDef("voldown",     "Sesi azalt",            "Volume down",             "Down"),
            new KeyActionDef("mute",        "Sesi kapat / aç",       "Mute / unmute",           "M"),
            new KeyActionDef("adelayminus", "Ses gecikmesi -50 ms",  "Audio delay -50 ms",      "Ctrl+Down"),
            new KeyActionDef("adelayplus",  "Ses gecikmesi +50 ms",  "Audio delay +50 ms",      "Ctrl+Up"),
            new KeyActionDef("sdelayminus", "Altyazı gecikmesi -250 ms", "Subtitle delay -250 ms", "F2"),
            new KeyActionDef("sdelayplus",  "Altyazı gecikmesi +250 ms", "Subtitle delay +250 ms", "F3"),
            new KeyActionDef("subs",        "Altyazıyı göster / gizle", "Show / hide subtitles", "V"),
            new KeyActionDef("subnext",     "Sonraki altyazı izi",   "Next subtitle track",     "J"),
            new KeyActionDef("subprev",     "Önceki altyazı izi",    "Previous subtitle track", "Shift+J"),
            new KeyActionDef("audionext",   "Sonraki ses izi",       "Next audio track",        "A"),
            new KeyActionDef("subsearch",   "Altyazı indir",         "Download subtitles",      "D"),
            new KeyActionDef("settings",    "Ayarlar",               "Settings",                "F4"),
            new KeyActionDef("speeddown",   "Hızı azalt",            "Slower",                  "["),
            new KeyActionDef("speedup",     "Hızı artır",            "Faster",                  "]"),
            new KeyActionDef("speedreset",  "Hızı sıfırla",          "Reset speed",             "Backspace"),
            new KeyActionDef("sharpen",     "Netleştir",             "Sharpen",                 "S"),
            new KeyActionDef("rotater",     "Sağa döndür",           "Rotate right",            "R"),
            new KeyActionDef("rotatel",     "Sola döndür",           "Rotate left",             "Shift+R"),
            new KeyActionDef("zoomin",      "Yakınlaştır",           "Zoom in",                 "Ü", "+", "="),
            new KeyActionDef("zoomout",     "Uzaklaştır",            "Zoom out",                "Ğ", "-"),
            new KeyActionDef("zoomreset",   "Yakınlaştırmayı sıfırla", "Reset zoom",            "Ctrl+0"),
            new KeyActionDef("viewminimal", "Görünüm: Minimal (sadece video)",          "View: Minimal (video only)",        "1"),
            new KeyActionDef("viewcompact", "Görünüm: Kompakt (video + ilerleme çubuğu)", "View: Compact (video and seek bar)", "2"),
            new KeyActionDef("viewnormal",  "Görünüm: Normal",                           "View: Normal",                      "3"),
        };

        static readonly Dictionary<string, List<string>> map = new Dictionary<string, List<string>>();
        static readonly Dictionary<string, string> lookup = new Dictionary<string, string>();
        static bool loaded;

        // ------------------------------------------------------------------ the table

        static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            foreach (KeyActionDef a in All) map[a.Id] = new List<string>(a.Defaults);
            try
            {
                string s = Settings.KeyMap ?? "";
                foreach (string part in s.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int eq = part.IndexOf('=');
                    if (eq <= 0) continue;
                    string id = part.Substring(0, eq);
                    if (!map.ContainsKey(id)) continue;
                    List<string> keys = new List<string>();
                    foreach (string k in part.Substring(eq + 1).Split('|'))
                    {
                        if (k.Length == 0) continue;
                        string t = Uri.UnescapeDataString(k);
                        if (t.Length > 0 && !keys.Contains(t)) keys.Add(t);
                    }
                    map[id] = keys;
                }
            }
            catch { }
            Rebuild();
        }

        static void Rebuild()
        {
            lookup.Clear();
            foreach (KeyActionDef a in All)
                foreach (string t in map[a.Id])
                    if (!lookup.ContainsKey(t)) lookup[t] = a.Id;
        }

        /// <summary>Stores the changed lists in the settings (only the actions that differ from their defaults).</summary>
        static void Commit()
        {
            Rebuild();
            StringBuilder sb = new StringBuilder();
            foreach (KeyActionDef a in All)
            {
                List<string> keys = map[a.Id];
                bool same = keys.Count == a.Defaults.Length;
                if (same) for (int i = 0; i < keys.Count; i++) if (keys[i] != a.Defaults[i]) same = false;
                if (same) continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(a.Id).Append('=');
                for (int i = 0; i < keys.Count; i++)
                {
                    if (i > 0) sb.Append('|');
                    sb.Append(Uri.EscapeDataString(keys[i]));
                }
            }
            Settings.KeyMap = sb.ToString();
            Settings.Save();
        }

        static KeyActionDef Def(string id)
        {
            foreach (KeyActionDef a in All) if (a.Id == id) return a;
            return null;
        }

        /// <summary>The action a key is bound to (null if none).</summary>
        public static string Find(string token)
        {
            EnsureLoaded();
            string id;
            return token != null && lookup.TryGetValue(token, out id) ? id : null;
        }

        public static List<string> KeysOf(string id)
        {
            EnsureLoaded();
            List<string> l;
            return map.TryGetValue(id, out l) ? new List<string>(l) : new List<string>();
        }

        public static string Display(string token)
        {
            return L.Turkish && token == "Space" ? "Boşluk" : token;
        }

        public static string DisplayList(string id)
        {
            List<string> keys = KeysOf(id);
            for (int i = 0; i < keys.Count; i++) keys[i] = Display(keys[i]);
            return string.Join(",   ", keys.ToArray());
        }

        /// <summary>
        /// Gives a key to an action (replacing its other keys, or in addition to them). A key belongs to one action only:
        /// if another one had it, it loses it, and that action's name is returned.
        /// </summary>
        public static string Assign(string id, string token, bool add)
        {
            EnsureLoaded();
            string stolen = null;
            foreach (KeyActionDef a in All)
            {
                if (a.Id == id) continue;
                if (map[a.Id].Remove(token)) stolen = a.Label;
            }
            List<string> mine = map[id];
            if (add) { if (!mine.Contains(token)) mine.Add(token); }
            else { mine.Clear(); mine.Add(token); }
            Commit();
            return stolen;
        }

        public static void Clear(string id)
        {
            EnsureLoaded();
            map[id].Clear();
            Commit();
        }

        /// <summary>Back to the default keys of one action (they are taken from any other action that has them now).</summary>
        public static void ResetAction(string id)
        {
            EnsureLoaded();
            KeyActionDef def = Def(id);
            if (def == null) return;
            foreach (string t in def.Defaults)
                foreach (KeyActionDef a in All)
                    if (a.Id != id) map[a.Id].Remove(t);
            map[id] = new List<string>(def.Defaults);
            Commit();
        }

        public static void ResetAll()
        {
            EnsureLoaded();
            foreach (KeyActionDef a in All) map[a.Id] = new List<string>(a.Defaults);
            Commit();
        }

        // ------------------------------------------------------------------ keys as text

        /// <summary>Name of a key that is matched by the key itself; named = not a printable character.</summary>
        static string KeyName(Keys k, out bool named)
        {
            named = false;
            if (k >= Keys.A && k <= Keys.Z) return ((char)k).ToString();
            if (k >= Keys.D0 && k <= Keys.D9) return ((char)k).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return ((char)('0' + (k - Keys.NumPad0))).ToString();
            if (k >= Keys.F1 && k <= Keys.F24) { named = true; return "F" + (k - Keys.F1 + 1); }
            named = true;
            switch (k)
            {
                case Keys.Space: return "Space";
                case Keys.Return: return "Enter";
                case Keys.Escape: return "Esc";
                case Keys.Back: return "Backspace";
                case Keys.Tab: return "Tab";
                case Keys.Left: return "Left";
                case Keys.Right: return "Right";
                case Keys.Up: return "Up";
                case Keys.Down: return "Down";
                case Keys.Home: return "Home";
                case Keys.End: return "End";
                case Keys.PageUp: return "PageUp";
                case Keys.PageDown: return "PageDown";
                case Keys.Insert: return "Insert";
                case Keys.Delete: return "Delete";
            }
            named = false;
            switch (k)
            {
                case Keys.OemPeriod: case Keys.Decimal: return ".";
                case Keys.Oemcomma: return ",";
                case Keys.OemMinus: case Keys.Subtract: return "-";
                case Keys.Oemplus: return "=";
                case Keys.Add: return "+";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
            }
            return null;
        }

        /// <summary>
        /// For ProcessCmdKey: the key as text, or null when it is a printable key without Ctrl / Alt (those arrive as a
        /// typed character, see FromChar).
        /// </summary>
        public static string FromKeyData(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            bool named;
            string name = KeyName(key, out named);
            if (name == null) return null;
            bool ctrl = (keyData & Keys.Control) != 0, alt = (keyData & Keys.Alt) != 0, shift = (keyData & Keys.Shift) != 0;
            if (!named && !ctrl && !alt) return null;
            StringBuilder sb = new StringBuilder();
            if (ctrl) sb.Append("Ctrl+");
            if (alt) sb.Append("Alt+");
            if (shift) sb.Append("Shift+");
            sb.Append(name);
            return sb.ToString();
        }

        /// <summary>For KeyPress: a typed character as text (null for control characters and Space, which are keys).</summary>
        public static string FromChar(char c)
        {
            if (c < 32 || c == 127 || c == ' ') return null;
            if (char.IsLetter(c))
            {
                char u = char.ToUpperInvariant(c);
                bool shift = (Control.ModifierKeys & Keys.Shift) != 0;
                bool ascii = u >= 'A' && u <= 'Z';
                // i, I, ı and İ are one key family on a Turkish keyboard; other letters outside A-Z (ğ, ü...) ignore Shift too
                if (u == '\u0130' || u == 'I' || !ascii) shift = false;
                if (u == '\u0130') u = 'I';
                return (shift ? "Shift+" : "") + u;
            }
            return c.ToString();
        }
    }
}
