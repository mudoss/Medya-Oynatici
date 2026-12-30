using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    internal class SubResult
    {
        public long FileId;
        public string FileName, Lang, Release, Title;
        public int Downloads;
        public double Fps;     // the frame rate the subtitle was made for (0 = not known)
        public bool HashMatch, HearingImpaired, MachineTranslated;
    }

    /// <summary>
    /// Client of the OpenSubtitles.com REST API (https://api.opensubtitles.com/api/v1).
    /// Every request needs an API key (free, from opensubtitles.com/consumers); logging in raises the daily download limit.
    /// All methods block: call them from a background thread.
    /// </summary>
    internal static class OpenSubtitlesApi
    {
        const string DefaultBase = "https://api.opensubtitles.com/api/v1";
        static string baseUrl = DefaultBase;
        static string token;
        static string tokenFor;
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        public static string UserAgent { get { return "MedyaOynatici v" + Program.Version; } }

        static string appKey;

        /// <summary>
        /// The program's OpenSubtitles.com API key. Like MPC-HC / K-Lite, the key belongs to the program (it is put into the exe
        /// at build time from "opensubtitles-anahtar.txt"); users only log in with their own user name and password.
        /// </summary>
        public static string AppKey
        {
            get
            {
                if (appKey != null) return appKey;
                appKey = "";
                try
                {
                    using (Stream st = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("os.key"))
                        if (st != null) using (StreamReader r = new StreamReader(st, Encoding.UTF8)) appKey = r.ReadToEnd().Trim();
                }
                catch { }
                if (appKey.Length == 0) appKey = (Settings.OsApiKey ?? "").Trim();   // a key entered in an earlier version
                return appKey;
            }
        }

        public static bool HasKey { get { return AppKey.Length > 0; } }

        /// <summary>True when the key was put into the exe at build time (then the login window does not ask for one).</summary>
        public static bool KeyEmbedded
        {
            get
            {
                try
                {
                    using (Stream st = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("os.key"))
                    {
                        if (st == null) return false;
                        using (StreamReader r = new StreamReader(st, Encoding.UTF8)) return r.ReadToEnd().Trim().Length > 0;
                    }
                }
                catch { return false; }
            }
        }

        /// <summary>Sets the key typed in the login window (used only when no key is built into the exe).</summary>
        public static void SetKey(string key) { Settings.OsApiKey = (key ?? "").Trim(); appKey = null; }

        public static bool LoggedInSettings { get { return (Settings.OsUser ?? "").Trim().Length > 0 && !string.IsNullOrEmpty(Settings.OsPassword); } }

        /// <summary>Checks a user name and password (used by the login window). Throws with a readable message on failure.</summary>
        public static void TestLogin(string user, string pass)
        {
            string ou = Settings.OsUser, op = Settings.OsPassword;
            Settings.OsUser = user; Settings.OsPassword = pass;
            try { token = null; tokenFor = null; EnsureLogin(); }
            catch { Settings.OsUser = ou; Settings.OsPassword = op; token = null; tokenFor = null; throw; }
        }

        public static void Logout() { token = null; tokenFor = null; baseUrl = DefaultBase; }

        // ------------------------------------------------------------ http

        class ApiError : Exception
        {
            public readonly int Status;
            public ApiError(int status, string message) : base(message) { Status = status; }
        }

        static string Request(string method, string url, object body)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.UserAgent = UserAgent;
            req.Accept = "application/json";
            req.Timeout = 20000;
            req.ReadWriteTimeout = 30000;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            if (!HasKey) throw new ApiError(401, L.T("Enter your user name, password and API key."));
            req.Headers["Api-Key"] = AppKey;
            if (token != null) req.Headers["Authorization"] = "Bearer " + token;
            if (body != null)
            {
                byte[] data = Encoding.UTF8.GetBytes(Json.Serialize(body));
                req.ContentType = "application/json";
                req.ContentLength = data.Length;
                using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
            }
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    return r.ReadToEnd();
            }
            catch (WebException ex)
            {
                HttpWebResponse resp = ex.Response as HttpWebResponse;
                if (resp == null) throw new ApiError(0, L.T("Could not reach OpenSubtitles.com. Check your internet connection.") + "\r\n(" + ex.Message + ")");
                string text = "";
                try { using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) text = r.ReadToEnd(); } catch { }
                int status = (int)resp.StatusCode;
                resp.Close();
                string msg = null;
                try
                {
                    Dictionary<string, object> d = Json.DeserializeObject(text) as Dictionary<string, object>;
                    if (d != null)
                    {
                        msg = Str(d, "message");
                        if (msg == null && d.ContainsKey("errors"))
                        {
                            object[] errs = d["errors"] as object[];
                            if (errs != null && errs.Length > 0) msg = Convert.ToString(errs[0], CultureInfo.InvariantCulture);
                        }
                    }
                }
                catch { }
                if (status == 401 || status == 403) msg = L.T("OpenSubtitles.com did not accept the user name or password.") + (msg != null ? "\r\n(" + msg + ")" : "");
                else if (status == 429) msg = L.T("Too many requests. Wait a few seconds and try again.");
                throw new ApiError(status, msg ?? ("HTTP " + status));
            }
        }

        static Dictionary<string, object> RequestJson(string method, string url, object body)
        {
            return Json.DeserializeObject(Request(method, url, body)) as Dictionary<string, object> ?? new Dictionary<string, object>();
        }

        static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;
        }

        static long Num(Dictionary<string, object> d, string key)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return 0;
            try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); } catch { return 0; }
        }

        static double Dbl(Dictionary<string, object> d, string key)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return 0;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return 0; }
        }

        static bool Flag(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) && v is bool && (bool)v;
        }

        // ------------------------------------------------------------ api

        /// <summary>Logs in once per session when a user name is set (raises the download limit).</summary>
        static void EnsureLogin()
        {
            string user = (Settings.OsUser ?? "").Trim();
            if (user.Length == 0 || string.IsNullOrEmpty(Settings.OsPassword)) { token = null; return; }
            if (token != null && tokenFor == user) return;
            token = null;
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["username"] = user;
            body["password"] = Settings.OsPassword;
            Dictionary<string, object> r = RequestJson("POST", DefaultBase + "/login", body);
            token = Str(r, "token");
            tokenFor = user;
            string b = Str(r, "base_url");
            baseUrl = string.IsNullOrEmpty(b) ? DefaultBase : "https://" + b.Trim().TrimEnd('/') + "/api/v1";
        }

        public static List<SubResult> Search(string query, int season, int episode, string hash, string langs)
        {
            EnsureLogin();
            List<SubResult> all = new List<SubResult>();
            HashSet<long> seen = new HashSet<long>();
            // parameters in alphabetical order and lower case, as the API asks (otherwise it answers with a redirect)
            if (!string.IsNullOrEmpty(hash))
                Collect(RequestJson("GET", baseUrl + "/subtitles?languages=" + Esc(langs) + "&moviehash=" + hash, null), all, seen);
            if (!string.IsNullOrEmpty(query))
            {
                string url = baseUrl + "/subtitles?";
                if (episode > 0) url += "episode_number=" + episode.ToString(CultureInfo.InvariantCulture) + "&";
                url += "languages=" + Esc(langs) + "&query=" + Esc(query.ToLowerInvariant());
                if (season > 0) url += "&season_number=" + season.ToString(CultureInfo.InvariantCulture);
                Collect(RequestJson("GET", url, null), all, seen);
            }
            all.Sort(delegate (SubResult a, SubResult b)
            {
                if (a.HashMatch != b.HashMatch) return a.HashMatch ? -1 : 1;
                if (a.MachineTranslated != b.MachineTranslated) return a.MachineTranslated ? 1 : -1;
                return b.Downloads.CompareTo(a.Downloads);
            });
            return all;
        }

        static string Esc(string s) { return Uri.EscapeDataString(s ?? ""); }

        static void Collect(Dictionary<string, object> resp, List<SubResult> into, HashSet<long> seen)
        {
            object[] data = resp.ContainsKey("data") ? resp["data"] as object[] : null;
            if (data == null) return;
            foreach (object o in data)
            {
                Dictionary<string, object> item = o as Dictionary<string, object>;
                Dictionary<string, object> a = item != null && item.ContainsKey("attributes") ? item["attributes"] as Dictionary<string, object> : null;
                if (a == null) continue;
                object[] files = a.ContainsKey("files") ? a["files"] as object[] : null;
                if (files == null || files.Length == 0) continue;
                Dictionary<string, object> feat = a.ContainsKey("feature_details") ? a["feature_details"] as Dictionary<string, object> : null;
                foreach (object fo in files)
                {
                    Dictionary<string, object> f = fo as Dictionary<string, object>;
                    long id = Num(f, "file_id");
                    if (id == 0 || seen.Contains(id)) continue;
                    seen.Add(id);
                    SubResult r = new SubResult();
                    r.FileId = id;
                    r.FileName = Str(f, "file_name");
                    r.Lang = Str(a, "language") ?? "";
                    r.Release = Str(a, "release") ?? "";
                    r.Downloads = (int)Num(a, "download_count");
                    r.Fps = Dbl(a, "fps");
                    r.HashMatch = Flag(a, "moviehash_match");
                    r.HearingImpaired = Flag(a, "hearing_impaired");
                    r.MachineTranslated = Flag(a, "machine_translated") || Flag(a, "ai_translated");
                    if (feat != null)
                    {
                        r.Title = Str(feat, "movie_name") ?? Str(feat, "title");
                        long year = Num(feat, "year");
                        if (year > 0 && r.Title != null && r.Title.IndexOf(year.ToString(CultureInfo.InvariantCulture)) < 0) r.Title += " (" + year + ")";
                    }
                    into.Add(r);
                }
            }
        }

        /// <summary>Downloads one subtitle file. Returns its bytes; remaining = downloads left today (-1 = unknown).</summary>
        public static byte[] Download(long fileId, out string fileName, out int remaining)
        {
            EnsureLogin();
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["file_id"] = fileId;
            Dictionary<string, object> r = RequestJson("POST", baseUrl + "/download", body);
            string link = Str(r, "link");
            fileName = Str(r, "file_name");
            remaining = r.ContainsKey("remaining") ? (int)Num(r, "remaining") : -1;
            if (string.IsNullOrEmpty(link)) throw new ApiError(0, Str(r, "message") ?? L.T("OpenSubtitles.com did not return a download link."));
            using (WebClient wc = new WebClient())
            {
                wc.Headers[HttpRequestHeader.UserAgent] = UserAgent;
                return wc.DownloadData(link);
            }
        }

        /// <summary>The OpenSubtitles "movie hash": file size + 64-bit sums of the first and last 64 KB.</summary>
        public static string Hash(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long size = fs.Length;
                    const int chunk = 65536;
                    if (size < chunk * 2) return null;
                    ulong h = (ulong)size;
                    byte[] buf = new byte[chunk];
                    for (int part = 0; part < 2; part++)
                    {
                        fs.Position = part == 0 ? 0 : size - chunk;
                        int read = 0;
                        while (read < chunk) { int n = fs.Read(buf, read, chunk - read); if (n <= 0) break; read += n; }
                        for (int i = 0; i + 8 <= read; i += 8) unchecked { h += BitConverter.ToUInt64(buf, i); }
                    }
                    return h.ToString("x16");
                }
            }
            catch { return null; }
        }

        static bool UsableQuery(string q)
        {
            if (string.IsNullOrEmpty(q) || q.Length < 4) return false;
            foreach (char c in q) if (char.IsLetter(c)) return true;
            return false;
        }

        /// <summary>
        /// The search text for a video: from its file name; if that is useless (for example "2.mkv"), from the title the
        /// player shows (media-title), and then from the folder name. <paramref name="source"/> is the name that was used.
        /// </summary>
        public static string PickQuery(string videoPath, string mediaTitle, out int season, out int episode, out string source)
        {
            string file = Path.GetFileName(videoPath ?? "");
            string folder = "";
            try { folder = Path.GetFileName(Path.GetDirectoryName(videoPath ?? "")) ?? ""; } catch { }
            string[] candidates = { file, mediaTitle ?? "", folder };
            foreach (string c in candidates)
            {
                if (string.IsNullOrEmpty(c)) continue;
                string name = c;
                // a title has no extension; a dot-separated title must not lose its last word as a fake extension
                if (!object.ReferenceEquals(c, file)) name = c + ".x";
                int se, ep;
                string q = QueryFromName(name, out se, out ep);
                if (UsableQuery(q)) { season = se; episode = ep; source = name; return q; }
            }
            season = 0; episode = 0; source = file;
            return QueryFromName(file, out season, out episode);
        }

        /// <summary>A search text from a file name: "The.Movie.2019.1080p.BluRay.mkv" -> "The Movie 2019"; series episodes -> name + season/episode.</summary>
        public static string QueryFromName(string fileName, out int season, out int episode)
        {
            season = 0; episode = 0;
            string s = Path.GetFileNameWithoutExtension(fileName ?? "");
            s = Regex.Replace(s, @"\[[^\]]*\]|\([^\)]*\)", " ");
            s = Regex.Replace(s, @"[._]+", " ");
            Match ep = Regex.Match(s, @"\b[Ss](\d{1,2})[ ]?[Ee](\d{1,3})\b");
            if (!ep.Success) ep = Regex.Match(s, @"\b(\d{1,2})x(\d{2,3})\b");
            if (ep.Success)
            {
                season = int.Parse(ep.Groups[1].Value, CultureInfo.InvariantCulture);
                episode = int.Parse(ep.Groups[2].Value, CultureInfo.InvariantCulture);
                s = s.Substring(0, ep.Index);
            }
            else
            {
                Match y = Regex.Match(s, @"\b(19|20)\d{2}\b");
                if (y.Success && y.Index > 0) s = s.Substring(0, y.Index + y.Length);
                else
                {
                    Match junk = Regex.Match(s, @"\b(2160p|1080p|720p|480p|4k|uhd|bluray|blu ray|brrip|bdrip|web ?dl|webrip|hdtv|dvdrip|x264|x265|h ?264|h ?265|hevc|xvid|remux)\b", RegexOptions.IgnoreCase);
                    if (junk.Success && junk.Index > 0) s = s.Substring(0, junk.Index);
                }
            }
            return Regex.Replace(s, @"\s+", " ").Trim(' ', '-');
        }
    }

    /// <summary>The languages offered for the search (codes as OpenSubtitles.com uses them).</summary>
    internal static class SubLanguages
    {
        public static readonly string[][] All =
        {
            new string[] { "tr", "Türkçe", "Turkish" }, new string[] { "en", "İngilizce", "English" },
            new string[] { "de", "Almanca", "German" }, new string[] { "fr", "Fransızca", "French" },
            new string[] { "es", "İspanyolca", "Spanish" }, new string[] { "it", "İtalyanca", "Italian" },
            new string[] { "pt-PT", "Portekizce", "Portuguese" }, new string[] { "pt-BR", "Portekizce (Brezilya)", "Portuguese (Brazil)" },
            new string[] { "nl", "Felemenkçe", "Dutch" }, new string[] { "ru", "Rusça", "Russian" },
            new string[] { "ar", "Arapça", "Arabic" }, new string[] { "fa", "Farsça", "Persian" },
            new string[] { "az", "Azerbaycanca", "Azerbaijani" }, new string[] { "el", "Yunanca", "Greek" },
            new string[] { "bg", "Bulgarca", "Bulgarian" }, new string[] { "ro", "Romence", "Romanian" },
            new string[] { "pl", "Lehçe", "Polish" }, new string[] { "cs", "Çekçe", "Czech" },
            new string[] { "hu", "Macarca", "Hungarian" }, new string[] { "sv", "İsveççe", "Swedish" },
            new string[] { "da", "Danca", "Danish" }, new string[] { "no", "Norveççe", "Norwegian" },
            new string[] { "fi", "Fince", "Finnish" }, new string[] { "uk", "Ukraynaca", "Ukrainian" },
            new string[] { "he", "İbranice", "Hebrew" }, new string[] { "ja", "Japonca", "Japanese" },
            new string[] { "ko", "Korece", "Korean" }, new string[] { "zh-CN", "Çince (basit)", "Chinese (simplified)" },
        };

        public static string Name(string code)
        {
            foreach (string[] l in All) if (string.Equals(l[0], code, StringComparison.OrdinalIgnoreCase)) return L.Turkish ? l[1] : l[2];
            return code;
        }

        public static List<string> Parse(string s)
        {
            List<string> r = new List<string>();
            foreach (string p in (s ?? "").Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (!r.Contains(p.Trim())) r.Add(p.Trim());
            if (r.Count == 0) r.Add("tr");
            return r;
        }
    }

    /// <summary>Search and download subtitles from OpenSubtitles.com for the playing video (like VLC's subtitle download).</summary>
    /// <summary>
    /// The result list of the search window, drawn by itself (no Windows list view): one double-buffered paint for everything, so
    /// there is no flicker while a column border is dragged, no white header remainder and no white scroll bar.
    /// </summary>
    internal sealed class ResultList : Control
    {
        public sealed class Col { public string Text; public int Width; public bool Right; }
        public sealed class Row { public string[] Cells; public object Tag; }

        public readonly List<Col> Columns = new List<Col>();
        readonly List<Row> rows = new List<Row>();
        /// <summary>Text colour of a cell (row, column); null = the normal colour</summary>
        public Func<Row, int, Color?> CellColor;
        public event EventHandler SelectedIndexChanged;
        public event EventHandler RowActivated;

        const int SpringCol = 1;                 // the Subtitle column takes what the others leave
        int sel = -1, hot = -1, scrollY;
        int dragCol = -1, dragX, dragWi, dragWj; // a column border being dragged (the column left of it and the one right of it)
        bool thumbDrag, thumbHot; int thumbGrab;
        int updating;

        public ResultList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
            TabStop = true;
        }

        // ------------------------------------------------------------ content
        public void AddColumn(string text, int width, bool right) { Columns.Add(new Col { Text = text, Width = width, Right = right }); }
        public int Count { get { return rows.Count; } }
        public Row SelectedRow { get { return sel >= 0 && sel < rows.Count ? rows[sel] : null; } }
        public int SelectedIndex
        {
            get { return sel; }
            set
            {
                if (value < -1 || value >= rows.Count) return;
                bool changed = sel != value;
                sel = value;
                EnsureVisible(sel);
                Invalidate();
                if (changed && SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public void Clear()
        {
            rows.Clear();
            bool had = sel != -1;
            sel = -1; hot = -1; scrollY = 0;
            Relayout();
            if (had && SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }

        public void AddRow(string[] cells, object tag)
        {
            rows.Add(new Row { Cells = cells, Tag = tag });
            if (updating == 0) Relayout();
        }

        public void BeginUpdate() { updating++; }
        public void EndUpdate() { if (updating > 0) updating--; if (updating == 0) Relayout(); }

        // ------------------------------------------------------------ geometry
        int HeaderH { get { return Font.Height + Theme.S(12); } }
        int RowH { get { return Font.Height + Theme.S(10); } }
        int SbW { get { return Theme.S(10); } }
        int BodyH { get { return Math.Max(0, Height - 2 - HeaderH); } }
        int ContentH { get { return rows.Count * RowH; } }
        bool NeedScroll { get { return ContentH > BodyH; } }
        int Avail { get { return Width - 2 - (NeedScroll ? SbW : 0); } }
        int MaxScroll { get { return Math.Max(0, ContentH - BodyH); } }
        int MinWidth(int i) { return i == SpringCol ? Theme.S(160) : Theme.S(50); }

        // the columns always fill the list exactly: the Subtitle column absorbs what the others leave
        void Relayout()
        {
            if (Columns.Count > SpringCol && Width > 0)
            {
                int other = 0;
                for (int i = 0; i < Columns.Count; i++) if (i != SpringCol) other += Columns[i].Width;
                Columns[SpringCol].Width = Math.Max(MinWidth(SpringCol), Avail - other);
            }
            scrollY = Math.Max(0, Math.Min(scrollY, MaxScroll));
            Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Relayout(); }

        void EnsureVisible(int i)
        {
            if (i < 0) return;
            int top = i * RowH, bottom = top + RowH;
            if (top < scrollY) scrollY = top;
            else if (bottom > scrollY + BodyH) scrollY = bottom - BodyH;
            scrollY = Math.Max(0, Math.Min(scrollY, MaxScroll));
        }

        int RowAt(int y, int x)
        {
            if (x < 1 || x >= 1 + Avail) return -1;
            int rel = y - (1 + HeaderH);
            if (rel < 0 || rel >= BodyH) return -1;
            int i = (rel + scrollY) / RowH;
            return i >= 0 && i < rows.Count ? i : -1;
        }

        int DividerAt(int x, int y)
        {
            if (y < 1 || y > 1 + HeaderH) return -1;
            int edge = 1;
            for (int i = 0; i < Columns.Count - 1; i++)
            {
                edge += Columns[i].Width;
                if (Math.Abs(x - edge) <= Theme.S(4)) return i;
            }
            return -1;
        }

        Rectangle ThumbRect()
        {
            int body = BodyH, track = body;
            int thumbH = Math.Max(Theme.S(28), (int)((long)track * body / Math.Max(1, ContentH)));
            int range = Math.Max(1, track - thumbH);
            int y = 1 + HeaderH + (int)((long)range * scrollY / Math.Max(1, MaxScroll));
            return new Rectangle(1 + Avail + Theme.S(2), y, SbW - Theme.S(4), thumbH);
        }

        // ------------------------------------------------------------ paint
        static Color HeaderBack { get { return Theme.Win11 ? Color.FromArgb(44, 44, 44) : Color.FromArgb(43, 43, 43); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            int hh = HeaderH, rh = RowH, bodyTop = 1 + hh, bodyH = BodyH, avail = Avail;
            if (rows.Count > 0 && bodyH > 0)
            {
                g.SetClip(new Rectangle(1, bodyTop, avail, bodyH));
                int first = scrollY / rh, y = bodyTop - (scrollY % rh);
                for (int i = first; i < rows.Count && y < bodyTop + bodyH; i++, y += rh) DrawRow(g, i, y, avail, rh);
                g.ResetClip();
            }
            // header over the whole width (also above the scroll bar)
            using (SolidBrush b = new SolidBrush(HeaderBack)) g.FillRectangle(b, 1, 1, Width - 2, hh);
            using (Pen p = new Pen(Color.FromArgb(70, 70, 70)))
            {
                g.DrawLine(p, 1, bodyTop - 1, Width - 2, bodyTop - 1);
                int edge = 1;
                for (int i = 0; i < Columns.Count; i++)
                {
                    Col c = Columns[i];
                    TextFormatFlags al = c.Right ? TextFormatFlags.Right : TextFormatFlags.Left;
                    TextRenderer.DrawText(g, c.Text, Font, new Rectangle(edge + Theme.S(8), 1, c.Width - Theme.S(16), hh), Theme.Dim,
                        al | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    edge += c.Width;
                    if (i < Columns.Count - 1) g.DrawLine(p, edge - 1, 1 + 4, edge - 1, hh - 5);
                }
            }
            if (NeedScroll)
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(Theme.Win11 ? 34 : 28, Theme.Win11 ? 34 : 28, Theme.Win11 ? 34 : 28)))
                    g.FillRectangle(b, 1 + avail, bodyTop, SbW, bodyH);
                Rectangle t = ThumbRect();
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(thumbDrag || thumbHot ? Color.FromArgb(150, 150, 150) : Color.FromArgb(100, 100, 100)))
                using (System.Drawing.Drawing2D.GraphicsPath gp = Theme.RoundRect(t, Math.Min(t.Width / 2f, Theme.S(4))))
                    g.FillPath(b, gp);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.Default;
            }
            using (Pen p = new Pen(Color.FromArgb(60, 60, 60))) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }

        void DrawRow(Graphics g, int i, int y, int w, int rh)
        {
            bool selected = i == sel, hovered = i == hot && !selected;
            Color bg = selected ? (Theme.Win11 ? Color.FromArgb(62, 62, 62) : Theme.Alpha(Theme.Accent, 150))
                     : hovered ? (Theme.Win11 ? Color.FromArgb(46, 46, 46) : Color.FromArgb(38, 38, 38)) : BackColor;
            using (SolidBrush b = new SolidBrush(bg)) g.FillRectangle(b, 1, y, w, rh);
            if (selected && Theme.Win11)
                using (SolidBrush b = new SolidBrush(Theme.AccentText))
                    g.FillRectangle(b, 2, y + rh / 2 - Theme.S(7), Theme.S(3), Theme.S(14));
            Row row = rows[i];
            int x = 1;
            for (int c = 0; c < Columns.Count && c < row.Cells.Length; c++)
            {
                Col col = Columns[c];
                Color? cc = CellColor != null ? CellColor(row, c) : null;
                TextFormatFlags al = col.Right ? TextFormatFlags.Right : TextFormatFlags.Left;
                TextRenderer.DrawText(g, row.Cells[c], Font, new Rectangle(x + Theme.S(8), y, col.Width - Theme.S(16), rh), cc ?? Theme.Fore,
                    al | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                x += col.Width;
            }
        }

        // ------------------------------------------------------------ mouse
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            int d = DividerAt(e.X, e.Y);
            if (d >= 0)
            {
                dragCol = d; dragX = e.X; dragWi = Columns[d].Width; dragWj = Columns[d + 1].Width;
                Capture = true;
                return;
            }
            if (NeedScroll && e.X >= 1 + Avail && e.Y > 1 + HeaderH)
            {
                Rectangle t = ThumbRect();
                if (t.Contains(e.X, e.Y)) { thumbDrag = true; thumbGrab = e.Y - t.Y; Capture = true; }
                else { ScrollTo(scrollY + (e.Y < t.Y ? -BodyH : BodyH)); }
                Invalidate();
                return;
            }
            int i = RowAt(e.Y, e.X);
            if (i >= 0) SelectedIndex = i;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragCol >= 0)
            {
                int i = dragCol, j = i + 1;
                int delta = e.X - dragX;
                delta = Math.Max(MinWidth(i) - dragWi, Math.Min(delta, dragWj - MinWidth(j)));
                Columns[i].Width = dragWi + delta;
                Columns[j].Width = dragWj - delta;
                Invalidate();
                return;
            }
            if (thumbDrag)
            {
                Rectangle t = ThumbRect();
                int range = Math.Max(1, BodyH - t.Height);
                int y = e.Y - thumbGrab - (1 + HeaderH);
                ScrollTo((int)((long)MaxScroll * Math.Max(0, Math.Min(y, range)) / range));
                return;
            }
            Cursor = DividerAt(e.X, e.Y) >= 0 ? Cursors.VSplit : Cursors.Default;
            int h = RowAt(e.Y, e.X);
            bool th = NeedScroll && ThumbRect().Contains(e.X, e.Y);
            if (h != hot || th != thumbHot) { hot = h; thumbHot = th; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragCol >= 0 || thumbDrag) { dragCol = -1; thumbDrag = false; Capture = false; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hot != -1 || thumbHot) { hot = -1; thumbHot = false; Invalidate(); }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && RowAt(e.Y, e.X) >= 0 && RowActivated != null) RowActivated(this, EventArgs.Empty);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int lines = Math.Max(1, SystemInformation.MouseWheelScrollLines);
            ScrollTo(scrollY - e.Delta / 120 * lines * RowH);
        }

        void ScrollTo(int y)
        {
            int v = Math.Max(0, Math.Min(y, MaxScroll));
            if (v == scrollY) return;
            scrollY = v;
            Invalidate();
        }

        // ------------------------------------------------------------ keyboard
        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up: case Keys.Down: case Keys.PageUp: case Keys.PageDown: case Keys.Home: case Keys.End: return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (rows.Count == 0) return;
            int page = Math.Max(1, BodyH / RowH - 1), n = sel;
            switch (e.KeyCode)
            {
                case Keys.Up: n = Math.Max(0, sel - 1); break;
                case Keys.Down: n = Math.Min(rows.Count - 1, sel + 1); break;
                case Keys.PageUp: n = Math.Max(0, sel - page); break;
                case Keys.PageDown: n = Math.Min(rows.Count - 1, sel + page); break;
                case Keys.Home: n = 0; break;
                case Keys.End: n = rows.Count - 1; break;
                default: return;
            }
            e.Handled = true;
            SelectedIndex = n;
        }
    }

    internal class SubtitleSearchForm : DarkForm
    {
        readonly string videoPath;
        readonly Action<string> load;
        readonly TextBox query;
        readonly DarkButton langBtn, searchBtn, downloadBtn, accountBtn, closeBtn;
        readonly ResultList list;
        readonly Label status;
        readonly double videoFps;   // frame rate of the video that is playing (0 = not known)
        List<SubResult> results = new List<SubResult>();
        int season, episode;
        string sourceName;
        string hash;
        bool busy;
        readonly DarkButton sourceBtn, browserBtn;
        bool turkce;              // the source: turkcealtyazi.org instead of OpenSubtitles
        string browserUrl;        // the page "Open in browser" shows

        public SubtitleSearchForm(string videoPath, string title, double videoFps, Action<string> load)
        {
            this.videoPath = videoPath;
            this.videoFps = videoFps;
            this.load = load;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = L.T("Download subtitles") + " - OpenSubtitles.com";
            ClientSize = new Size(Theme.S(820), Theme.S(520));
            MinimumSize = new Size(Theme.S(640), Theme.S(360));

            int h = Theme.BtnH;

            query = Theme.Box();
            query.Text = OpenSubtitlesApi.PickQuery(videoPath, title, out season, out episode, out sourceName);
            query.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            Controls.Add(query);

            langBtn = Theme.Btn("", 0, 0, false);
            langBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            langBtn.Click += delegate { ShowLanguages(); };
            Controls.Add(langBtn);

            sourceBtn = Theme.Btn("", 0, 0, false);
            sourceBtn.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            sourceBtn.Click += delegate { if (!busy) { Settings.SubTurkce = !turkce; Settings.Save(); UseSource(Settings.SubTurkce); StartSearch(); } };
            Controls.Add(sourceBtn);
            browserBtn = Theme.Btn(L.T("Open in browser"), 0, 0, false);
            browserBtn.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            browserBtn.Click += delegate { OpenInBrowser(); };
            Controls.Add(browserBtn);

            searchBtn = Theme.Btn(L.T("Search"), 0, 0, true);
            searchBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            searchBtn.Click += delegate { StartSearch(); };
            Controls.Add(searchBtn);

            list = new ResultList();
            list.BackColor = Theme.Win11 ? Color.FromArgb(39, 39, 39) : Color.FromArgb(25, 25, 25);
            list.ForeColor = Theme.Fore;
            list.Font = Theme.UI;
            list.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
            list.AddColumn(L.T("Language"), Theme.S(100), false);
            list.AddColumn(L.T("Subtitle"), Theme.S(440), false);
            list.AddColumn(L.T("Downloads"), Theme.S(80), true);
            list.AddColumn(L.T("Subtitle") + " FPS", Theme.S(96), true);
            list.AddColumn(L.T("Video") + " FPS", Theme.S(96), true);
            list.CellColor = CellColor;
            list.RowActivated += delegate { StartDownload(); };
            list.SelectedIndexChanged += delegate { UpdateButtons(); };
            Controls.Add(list);

            status = new Label();
            status.AutoSize = false;
            status.AutoEllipsis = true;
            status.ForeColor = Theme.Dim;
            status.BackColor = Color.Transparent;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.Anchor = AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right;
            status.UseMnemonic = false;
            Controls.Add(status);

            accountBtn = Theme.Btn(L.T("Log in"), 0, 0, false);
            downloadBtn = Theme.Btn(L.T("Download"), 0, 0, true);
            closeBtn = Theme.Btn(L.T("Close"), 0, 0, false);
            accountBtn.Anchor = downloadBtn.Anchor = closeBtn.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            accountBtn.Click += delegate { if (ShowAccount()) { UpdateAccountButton(); if (results.Count == 0) StartSearch(); } };
            downloadBtn.Click += delegate { StartDownload(); };
            closeBtn.Click += delegate { Close(); };
            Controls.Add(accountBtn); Controls.Add(downloadBtn); Controls.Add(closeBtn);
            CancelButton = closeBtn;
            AcceptButton = searchBtn;

            Layout2();
            Resize += delegate { Layout2(); };

            UpdateLangButton();
            UpdateAccountButton();
            UseSource(Settings.SubTurkce);
            UpdateButtons();
            // the search starts by itself with a text taken from the file name (and the file's own hash)
            Shown += delegate
            {
                if (!turkce && (!OpenSubtitlesApi.LoggedInSettings || !OpenSubtitlesApi.HasKey)) { ShowAccount(); UpdateAccountButton(); }
                StartSearch();
            };
        }

        void Layout2()
        {
            int pad = Theme.S(14), h = Theme.BtnH;
            int w = ClientSize.Width, ht = ClientSize.Height;
            searchBtn.Location = new Point(w - pad - searchBtn.Width, pad);
            langBtn.Location = new Point(searchBtn.Left - Theme.S(8) - langBtn.Width, pad);
            sourceBtn.Location = new Point(pad, pad);
            int qx = sourceBtn.Right + Theme.S(8), qr = turkce ? searchBtn.Left : langBtn.Left;
            query.SetBounds(qx, pad + (h - query.Height) / 2, qr - Theme.S(8) - qx, query.Height);
            list.SetBounds(pad, pad + h + Theme.S(10), w - 2 * pad, ht - (pad + h + Theme.S(10)) - pad - h - Theme.S(12));
            closeBtn.Location = new Point(w - pad - closeBtn.Width, ht - pad - h);
            downloadBtn.Location = new Point(closeBtn.Left - Theme.S(8) - downloadBtn.Width, closeBtn.Top);
            accountBtn.Location = new Point(downloadBtn.Left - Theme.S(8) - accountBtn.Width, closeBtn.Top);
            browserBtn.Location = new Point(downloadBtn.Left - Theme.S(8) - browserBtn.Width, closeBtn.Top);
            status.SetBounds(pad, closeBtn.Top, Math.Max(0, (turkce ? browserBtn.Left : accountBtn.Left) - 2 * pad), h);
        }

        void UpdateAccountButton()
        {
            string u = (Settings.OsUser ?? "").Trim();
            accountBtn.Text = OpenSubtitlesApi.LoggedInSettings ? u : L.T("Log in");
            accountBtn.Width = Theme.BtnW(accountBtn.Text);
            Layout2();
        }

        // frame rates are shown rounded to a whole number (23.976 -> 24, 29.97 -> 30)
        static double FpsRound(double fps) { return Math.Round(fps, MidpointRounding.AwayFromZero); }

        static string FpsText(double fps)
        {
            return fps > 0 ? FpsRound(fps).ToString("0", CultureInfo.InvariantCulture) : "-";
        }

        // text colour of a cell: the subtitle made for this very file in the accent colour, a subtitle for another frame rate than
        // the video's (it drifts out of sync) in amber
        Color? CellColor(ResultList.Row row, int col)
        {
            SubResult r = row.Tag as SubResult;
            if (r == null) return null;
            if (col == 1 && r.HashMatch) return Theme.AccentText;
            if (col == 3 && r.Fps > 0 && videoFps > 0 && FpsRound(r.Fps) != FpsRound(videoFps)) return Color.FromArgb(235, 170, 60);   // what is shown differs
            return null;
        }

        // ---- languages

        void UpdateLangButton()
        {
            List<string> langs = SubLanguages.Parse(Settings.OsLangs);
            List<string> names = new List<string>();
            foreach (string c in langs) names.Add(SubLanguages.Name(c));
            langBtn.Text = L.T("Languages") + ": " + string.Join(", ", names.ToArray());
            langBtn.Width = Math.Min(Theme.S(320), Theme.BtnW(langBtn.Text));
            Layout2();
        }

        // The languages: a dark list of 10 rows at most (the rest is scrolled with the wheel or the scroll bar), ticked with a click;
        // it stays open while languages are ticked and the search runs again when it closes.
        ToolStripDropDown langPopup;
        DateTime langClosedAt = DateTime.MinValue;

        void ShowLanguages()
        {
            // a click on the button while the list is open closes it first (click outside): it must not open again at once
            if (langPopup != null && (langPopup.Visible || (DateTime.UtcNow - langClosedAt).TotalMilliseconds < 250)) return;
            List<string[]> all = new List<string[]>(SubLanguages.All);
            DarkList list = new DarkList();
            list.Font = Theme.UI;
            list.SelectionMode = SelectionMode.None;
            foreach (string[] l in all) list.Items.Add(L.Turkish ? l[1] : l[2]);
            list.CheckedAt = delegate (int i) { return SubLanguages.Parse(Settings.OsLangs).Contains(all[i][0]); };
            int rows = Math.Min(all.Count, 10);
            list.Size = new Size(Math.Max(langBtn.Width, Theme.S(260)), rows * list.ItemHeight + Theme.S(2));

            list.MouseClick += delegate (object s, MouseEventArgs me)
            {
                int i = list.IndexFromPoint(me.Location);
                if (i < 0 || i >= all.Count) return;
                string code = all[i][0];
                List<string> cur = SubLanguages.Parse(Settings.OsLangs);
                if (cur.Contains(code)) { if (cur.Count > 1) cur.Remove(code); }   // at least one language stays selected
                else cur.Add(code);
                Settings.OsLangs = string.Join(",", cur.ToArray());
                list.Invalidate(list.GetItemRectangle(i));
                UpdateLangButton();
            };
            list.KeyDown += delegate (object s, KeyEventArgs ke) { if (ke.KeyCode == Keys.Escape && langPopup != null) langPopup.Close(); };

            ToolStripControlHost host = new ToolStripControlHost(list);
            host.Margin = Padding.Empty;
            host.Padding = Padding.Empty;
            host.AutoSize = false;
            host.Size = list.Size;

            ToolStripDropDown popup = new ToolStripDropDown();
            popup.Padding = new Padding(1);
            popup.Items.Add(host);
            popup.BackColor = Theme.MenuBack;
            string before = Settings.OsLangs;
            popup.Closed += delegate { langClosedAt = DateTime.UtcNow; Settings.Save(); if (Settings.OsLangs != before && OpenSubtitlesApi.HasKey) StartSearch(); };
            langPopup = popup;
            popup.Show(langBtn, new Point(0, langBtn.Height));
            list.Focus();   // so the mouse wheel scrolls the list
        }

        // ---- account

        bool ShowAccount()
        {
            using (OsAccountForm f = new OsAccountForm())
            {
                f.TopMost = TopMost;
                return f.ShowDialog(this) == DialogResult.OK;
            }
        }

        // ---- search / download

        void SetStatus(string text) { status.Text = text; }

        void SetBusy(bool b)
        {
            busy = b;
            Cursor = b ? Cursors.AppStarting : Cursors.Default;
            UpdateButtons();
        }

        void UpdateButtons()
        {
            searchBtn.Enabled = !busy;
            accountBtn.Enabled = !busy;
            langBtn.Enabled = !busy;
            downloadBtn.Enabled = !busy && list.SelectedIndex >= 0;
            sourceBtn.Enabled = !busy;
        }

        // ---- the second source: turkcealtyazi.org

        void UseSource(bool useTurkce)
        {
            turkce = useTurkce;
            sourceBtn.Text = turkce ? "TürkçeAltyazı" : "OpenSubtitles";
            sourceBtn.Width = Theme.BtnW(sourceBtn.Text);
            Text = L.T("Download subtitles") + " - " + (turkce ? "turkcealtyazi.org" : "OpenSubtitles.com");
            langBtn.Visible = accountBtn.Visible = !turkce;
            browserBtn.Visible = turkce;
            results = new List<SubResult>();
            list.Clear();
            AcceptButton = searchBtn;
            Layout2();
        }

        void OpenInBrowser()
        {
            TaEntry e = list.SelectedIndex >= 0 ? list.SelectedRow.Tag as TaEntry : null;
            string url = e != null ? e.Url : browserUrl ?? TurkceAltyazi.Site;
            try { System.Diagnostics.Process.Start(url); }
            catch (Exception ex) { SetStatus(ex.Message); }
        }

        void ShowEntries(List<TaEntry> found)
        {
            list.Clear();
            list.BeginUpdate();
            foreach (TaEntry e in found)
            {
                string name = e.IsTitle ? e.Title + (e.Release.Length > 0 ? " (" + e.Release + ")" : "") + "  ▸"
                                        : (e.Release.Length > 0 ? e.Release : e.Title);
                list.AddRow(new string[] { e.IsTitle ? "" : SubLanguages.Name(e.Language), name,
                                           e.IsTitle ? "" : e.Downloads.ToString("N0", CultureInfo.CurrentCulture),
                                           e.IsTitle ? "" : FpsText(e.Fps), e.IsTitle ? "" : FpsText(videoFps) }, e);
            }
            list.EndUpdate();
            if (list.Count > 0) { list.SelectedIndex = 0; list.Focus(); AcceptButton = downloadBtn; }
            bool titles = found.Count > 0 && found[0].IsTitle;
            SetStatus(found.Count == 0 ? L.T("Nothing found. Try the original title, or paste the page link or IMDb id (tt...).")
                      : titles ? L.T("Double-click the film or series.") : L.F("{0} subtitles found. Double-click one to download it.", found.Count));
        }

        void SearchTurkce(string q, int s, int ep)
        {
            browserUrl = q.StartsWith(TurkceAltyazi.Site) ? q : TurkceAltyazi.SearchUrl(q);
            list.Clear();
            AcceptButton = searchBtn;
            SetStatus(L.T("Searching..."));
            List<TaEntry> found = null;
            RunAsync(delegate { found = TurkceAltyazi.Search(q, s, ep); },
                     delegate { ShowEntries(found); },
                     delegate (string err) { SetStatus(err.Replace("\r\n", " ")); });
        }

        void DownloadTurkce(TaEntry e)
        {
            int s = season, ep = episode;
            if (e.IsTitle)
            {
                browserUrl = e.Url;
                SetStatus(L.T("Searching..."));
                List<TaEntry> found = null;
                RunAsync(delegate { found = TurkceAltyazi.Subtitles(e.Url, s, ep); },
                         delegate { ShowEntries(found); },
                         delegate (string err) { SetStatus(err.Replace("\r\n", " ")); });
                return;
            }
            SetStatus(L.T("Downloading..."));
            byte[] data = null;
            string name = null;
            RunAsync(delegate { data = TurkceAltyazi.Download(e, s, ep, out name); },
            delegate
            {
                string saved = Save(data, name, e.Language);
                if (saved == null) { SetStatus(L.T("The subtitle could not be saved.")); return; }
                load(saved);
                SetStatus(L.F("Loaded: {0}", Path.GetFileName(saved)));
            },
            delegate (string err) { SetStatus(err.Replace("\r\n", " ")); });
        }

        void RunAsync(Action work, Action done, Action<string> fail)
        {
            SetBusy(true);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = null;
                try { work(); }
                catch (Exception ex) { err = ex.Message; }
                try
                {
                    if (IsDisposed || !IsHandleCreated) return;
                    BeginInvoke(new Action(delegate
                    {
                        if (IsDisposed) return;
                        SetBusy(false);
                        if (err == null) done(); else fail(err);
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        void StartSearch()
        {
            if (busy) return;
            if (!turkce && !OpenSubtitlesApi.HasKey) { SetStatus(L.T("Log in to download subtitles.")); return; }
            string q = query.Text.Trim();
            int s = season, ep = episode;
            int s2, e2;
            // the user may have typed a new text: read season / episode from it again
            string parsed = OpenSubtitlesApi.QueryFromName(q + ".x", out s2, out e2);
            if (s2 > 0) { q = parsed; s = s2; ep = e2; }
            else if (q != OpenSubtitlesApi.QueryFromName(sourceName, out s2, out e2)) { s = 0; ep = 0; }
            if (turkce) { SearchTurkce(q, s, ep); return; }
            List<string> codes = SubLanguages.Parse(Settings.OsLangs);
            codes.Sort(StringComparer.OrdinalIgnoreCase);
            string langs = string.Join(",", codes.ToArray()).ToLowerInvariant();

            list.Clear();
            SetStatus(L.T("Searching..."));
            List<SubResult> found = null;
            RunAsync(delegate
            {
                if (hash == null) hash = OpenSubtitlesApi.Hash(videoPath) ?? "";
                found = OpenSubtitlesApi.Search(q, s, ep, hash, langs);
            },
            delegate
            {
                results = found;
                list.BeginUpdate();
                foreach (SubResult r in results)
                {
                    string name = !string.IsNullOrEmpty(r.Release) ? r.Release : r.FileName;
                    if (!string.IsNullOrEmpty(r.Title) && (name == null || name.IndexOf(r.Title, StringComparison.OrdinalIgnoreCase) < 0)) name = r.Title + "  ·  " + name;
                    list.AddRow(new string[] { SubLanguages.Name(r.Lang), name ?? "", r.Downloads.ToString("N0", CultureInfo.CurrentCulture),
                                               FpsText(r.Fps), FpsText(videoFps) }, r);
                }
                list.EndUpdate();
                if (list.Count > 0) { list.SelectedIndex = 0; list.Focus(); AcceptButton = downloadBtn; }
                SetStatus(results.Count == 0 ? L.T("No subtitles found. Try a shorter search text or other languages.")
                                             : L.F("{0} subtitles found. Double-click one to download it.", results.Count));
            },
            delegate (string err) { SetStatus(err.Replace("\r\n", " ")); });
        }

        void StartDownload()
        {
            if (busy || list.SelectedIndex < 0) return;
            TaEntry ta = list.SelectedRow.Tag as TaEntry;
            if (ta != null) { DownloadTurkce(ta); return; }
            SubResult r = list.SelectedRow.Tag as SubResult;
            if (r == null) return;
            if (!OpenSubtitlesApi.LoggedInSettings || !OpenSubtitlesApi.HasKey)
            {
                if (!ShowAccount()) { SetStatus(L.T("Log in to download subtitles.")); return; }
                UpdateAccountButton();
            }
            SetStatus(L.T("Downloading..."));
            byte[] data = null;
            string name = null;
            int remaining = -1;
            RunAsync(delegate { data = OpenSubtitlesApi.Download(r.FileId, out name, out remaining); },
            delegate
            {
                string saved = Save(data, string.IsNullOrEmpty(name) ? r.FileName : name, r.Lang);
                if (saved == null) { SetStatus(L.T("The subtitle could not be saved.")); return; }
                load(saved);
                SetStatus(L.F("Loaded: {0}", Path.GetFileName(saved)) + (remaining >= 0 ? "   ·   " + L.F("Downloads left today: {0}", remaining) : ""));
            },
            delegate (string err) { SetStatus(err.Replace("\r\n", " ")); });
        }

        /// <summary>Saves next to the video as "Video.tr.srt", replacing an earlier one of the same name (or in the data folder when the video's folder is read-only).</summary>
        string Save(byte[] data, string fileName, string lang)
        {
            string ext = Path.GetExtension(fileName ?? "");
            if (string.IsNullOrEmpty(ext) || Array.IndexOf(PlayerForm.SubExt, ext.ToLowerInvariant()) < 0) ext = ".srt";
            string baseName = Path.GetFileNameWithoutExtension(videoPath) + (string.IsNullOrEmpty(lang) ? "" : "." + lang.ToLowerInvariant());
            string[] dirs = { Path.GetDirectoryName(videoPath), Path.Combine(Program.DataDir, "Altyazilar") };
            foreach (string dir in dirs)
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    // the same name again replaces the earlier download (no "(2)", "(3)" copies that sub-auto would load as well)
                    string p = Path.Combine(dir, baseName + ext);
                    File.WriteAllBytes(p, data);
                    return p;
                }
                catch { }
            }
            return null;
        }
    }

    /// <summary>OpenSubtitles.com login: user name and password only.</summary>
    internal class OsAccountForm : DarkForm
    {
        readonly TextBox user, pass, key;
        readonly Label error;
        readonly DarkButton ok, cancel, logout;

        public OsAccountForm()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = L.T("Log in to OpenSubtitles.com");

            int pad = Theme.S(24), gap = Theme.S(12), fw = Theme.S(240), y = Theme.S(22);
            // labels share one column whose width fits the longer label, so both rows line up
            int lw = Math.Max(Math.Max(TextRenderer.MeasureText(L.T("User name"), Theme.UI).Width, TextRenderer.MeasureText(L.T("Password"), Theme.UI).Width), TextRenderer.MeasureText(L.T("API key"), Theme.UI).Width) + Theme.S(4);

            user = Field(L.T("User name"), Settings.OsUser, pad, lw, gap, fw, ref y, false);
            pass = Field(L.T("Password"), Settings.OsPassword, pad, lw, gap, fw, ref y, true);
            if (!OpenSubtitlesApi.KeyEmbedded) key = Field(L.T("API key"), Settings.OsApiKey, pad, lw, gap, fw, ref y, false);
            int right = pad + lw + gap + fw;

            LinkLabel link = new LinkLabel();
            link.Text = L.T("No account? Sign up free");
            link.LinkColor = Theme.AccentText;
            link.ActiveLinkColor = Theme.Blend(Theme.AccentText, Color.White, 0.3f);
            link.BackColor = Color.Transparent;
            link.AutoSize = true;
            link.Location = new Point(pad + lw + gap - Theme.S(3), y - Theme.S(4));
            link.LinkClicked += delegate { try { Process.Start("https://www.opensubtitles.com/users/sign_up"); } catch { } };
            Controls.Add(link);
            y += Theme.S(24);

            if (key != null)
            {
                LinkLabel keyLink = new LinkLabel();
                keyLink.Text = L.T("Get a free API key");
                keyLink.LinkColor = Theme.AccentText;
                keyLink.ActiveLinkColor = Theme.Blend(Theme.AccentText, Color.White, 0.3f);
                keyLink.BackColor = Color.Transparent;
                keyLink.AutoSize = true;
                keyLink.Location = new Point(pad + lw + gap - Theme.S(3), y - Theme.S(4));
                keyLink.LinkClicked += delegate { try { Process.Start("https://www.opensubtitles.com/consumers"); } catch { } };
                Controls.Add(keyLink);
                y += Theme.S(24);
            }

            error = new Label();
            error.AutoSize = false;
            error.ForeColor = Theme.MutedRed;
            error.BackColor = Color.Transparent;
            error.UseMnemonic = false;
            error.SetBounds(pad, y, right - pad, Theme.S(36));
            Controls.Add(error);
            y += Theme.S(40);

            ok = Theme.Btn(L.T("Log in"), 0, y, true);
            cancel = Theme.Btn(L.T("Cancel"), 0, y, false);
            cancel.Left = right - cancel.Width;
            ok.Left = cancel.Left - Theme.S(8) - ok.Width;
            logout = Theme.Btn(L.T("Log out"), pad, y, false);
            logout.Visible = OpenSubtitlesApi.LoggedInSettings;
            ok.Click += delegate { TryLogin(); };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            logout.Click += delegate
            {
                Settings.OsUser = ""; Settings.OsPassword = "";
                Settings.Save();
                OpenSubtitlesApi.Logout();
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(ok); Controls.Add(cancel); Controls.Add(logout);
            AcceptButton = ok;
            CancelButton = cancel;
            ClientSize = new Size(right + pad, y + Theme.BtnH + Theme.S(20));
            Shown += delegate { (user.Text.Length == 0 ? user : pass).Focus(); };
        }

        TextBox Field(string label, string value, int pad, int lw, int gap, int fw, ref int y, bool password)
        {
            TextBox t = Theme.Box();
            t.Text = value ?? "";
            t.UseSystemPasswordChar = password;
            t.SetBounds(pad + lw + gap, y, fw, t.Height);
            Controls.Add(t);
            Label l = new Label();
            l.Text = label;
            l.AutoSize = true;
            l.ForeColor = Theme.Fore;
            l.BackColor = Color.Transparent;
            Controls.Add(l);
            l.Location = new Point(pad, y + (t.Height - l.PreferredHeight) / 2);   // vertically centred on its box
            y += t.Height + Theme.S(12);
            return t;
        }

        void TryLogin()
        {
            string u = user.Text.Trim(), p = pass.Text;
            string oldKey = Settings.OsApiKey;
            if (key != null)
            {
                if (u.Length == 0 || p.Length == 0 || key.Text.Trim().Length == 0) { error.ForeColor = Theme.MutedRed; error.Text = L.T("Enter your user name, password and API key."); return; }
                OpenSubtitlesApi.SetKey(key.Text);
            }
            else if (u.Length == 0 || p.Length == 0) { error.Text = L.T("Enter your user name and password."); return; }
            ok.Enabled = cancel.Enabled = false;
            error.ForeColor = Theme.Dim;
            error.Text = L.T("Logging in...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = null;
                try { OpenSubtitlesApi.TestLogin(u, p); }
                catch (Exception ex) { err = ex.Message; }
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (IsDisposed) return;
                        ok.Enabled = cancel.Enabled = true;
                        if (err != null && key != null) OpenSubtitlesApi.SetKey(oldKey);
                        if (err != null) { error.ForeColor = Theme.MutedRed; error.Text = err.Replace("\r\n", " "); return; }
                        Settings.Save();
                        DialogResult = DialogResult.OK;
                        Close();
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }
    }
}
