using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace VideoPlayerDark
{
    /// <summary>A film / series page, or one subtitle on it.</summary>
    internal class TaEntry
    {
        public string Url, Title, Release = "", Language = "tr";
        public double Fps;
        public int Downloads;
        public bool IsTitle;       // a film / series to open, not a subtitle
    }

    /// <summary>
    /// turkcealtyazi.org has no API: the pages are read as a browser would, only when the user searches or downloads.
    /// The parsing is deliberately tolerant; when the site changes, this file is the one to adjust.
    /// </summary>
    internal static class TurkceAltyazi
    {
        public const string Site = "https://turkcealtyazi.org";
        static readonly CookieContainer cookies = new CookieContainer();
        static readonly string[] Extensions = { ".srt", ".ass", ".ssa", ".sub", ".vtt" };

        static byte[] Request(string url, string post, string referer, out Uri finalUri)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
            HttpWebRequest r = (HttpWebRequest)WebRequest.Create(url);
            r.CookieContainer = cookies;
            r.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36";
            r.Accept = "text/html,application/xhtml+xml,application/octet-stream,*/*";
            r.Headers["Accept-Language"] = "tr-TR,tr;q=0.9,en;q=0.5";
            r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            r.Timeout = 20000;
            if (referer != null) r.Referer = referer;
            if (post != null)
            {
                byte[] body = Encoding.ASCII.GetBytes(post);
                r.Method = "POST";
                r.ContentType = "application/x-www-form-urlencoded";
                r.ContentLength = body.Length;
                using (Stream s = r.GetRequestStream()) s.Write(body, 0, body.Length);
            }
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)r.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (MemoryStream ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    finalUri = resp.ResponseUri;
                    return ms.ToArray();
                }
            }
            catch (WebException ex)
            {
                HttpWebResponse w = ex.Response as HttpWebResponse;
                if (w != null && ((int)w.StatusCode == 403 || (int)w.StatusCode == 503 || (int)w.StatusCode == 429))
                    throw new Exception(L.T("The site refused the program (bot protection). Use \"Open in browser\"."));
                throw new Exception(L.T("turkcealtyazi.org could not be reached: ") + ex.Message);
            }
        }

        static string Page(string url, out Uri finalUri)
        {
            byte[] b = Request(url, null, Site + "/", out finalUri);
            string head = Encoding.ASCII.GetString(b, 0, Math.Min(b.Length, 3000));
            bool latin5 = Regex.IsMatch(head, "charset=[\"']?(iso-8859-9|windows-1254)", RegexOptions.IgnoreCase);
            return Encoding.GetEncoding(latin5 ? 1254 : 65001).GetString(b);
        }

        public static string SearchUrl(string query)
        {
            return Site + "/find.php?cat=sub&find=" + Uri.EscapeDataString(query);
        }

        /// <summary>
        /// Text: the matching films / series. A pasted turkcealtyazi.org link or an IMDb id (tt0111161) goes straight to the
        /// subtitles of that title.
        /// </summary>
        public static List<TaEntry> Search(string query, int season, int episode)
        {
            Uri final;
            Match imdb = Regex.Match(query, @"\btt(\d{7,9})\b");
            if (query.StartsWith(Site, StringComparison.OrdinalIgnoreCase)) return Subtitles(query, season, episode);
            if (imdb.Success) return Subtitles(Site + "/mov/" + imdb.Groups[1].Value + "/page.html", season, episode);

            string html = Page(SearchUrl(query), out final);
            if (final.AbsolutePath.StartsWith("/mov/")) return ParseSubtitles(html, season, episode);
            List<TaEntry> titles = ParseTitles(html, query);
            if (titles.Count == 1) return Subtitles(titles[0].Url, season, episode);
            return titles;
        }

        public static List<TaEntry> Subtitles(string movieUrl, int season, int episode)
        {
            Uri final;
            return ParseSubtitles(Page(movieUrl, out final), season, episode);
        }

        static string Plain(string html)
        {
            string s = Regex.Replace(html, @"<(script|style)\b[\s\S]*?</\1>", " ", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, "<[^>]*>", " ");
            return Regex.Replace(WebUtility.HtmlDecode(s), @"\s+", " ").Trim();
        }

        static string Fold(string s)
        {
            s = s.ToLowerInvariant().Replace('ı', 'i').Replace('ş', 's').Replace('ğ', 'g').Replace('ü', 'u').Replace('ö', 'o').Replace('ç', 'c').Replace("\u0307", "");
            return Regex.Replace(s, "[^a-z0-9]+", " ").Trim();
        }

        /// <summary>Links to films whose name or address contains every word of the search (the page's side lists are left out so).</summary>
        internal static List<TaEntry> ParseTitles(string html, string query)
        {
            string[] words = Fold(Regex.Replace(query, @"\b(19|20)\d\d\b", " ")).Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Dictionary<string, TaEntry> byUrl = new Dictionary<string, TaEntry>();
            List<TaEntry> list = new List<TaEntry>();
            foreach (Match m in Regex.Matches(html, @"<a\b[^>]*?href\s*=\s*[""'](?:https?://(?:www\.)?turkcealtyazi\.org)?(/mov/(\d+)/([^""'#?]+\.html))[""'][^>]*>([\s\S]*?)</a>", RegexOptions.IgnoreCase))
            {
                string name = Plain(m.Groups[4].Value);
                string hay = Fold(name + " " + m.Groups[3].Value.Replace(".html", ""));
                bool all = words.Length > 0;
                foreach (string w in words) if (hay.IndexOf(w, StringComparison.Ordinal) < 0) all = false;
                if (!all) continue;
                TaEntry e;
                string after = Plain(html.Substring(m.Index + m.Length, Math.Min(200, html.Length - m.Index - m.Length)));
                Match year = Regex.Match(after, @"^\W*((?:19|20)\d\d)");
                if (byUrl.TryGetValue(m.Groups[2].Value, out e))
                {
                    if (e.Title.Length == 0) e.Title = name;
                    if (e.Release.Length == 0 && year.Success) e.Release = year.Groups[1].Value;
                    continue;
                }
                e = new TaEntry { IsTitle = true, Url = Site + m.Groups[1].Value, Title = name, Release = year.Success ? year.Groups[1].Value : "" };
                byUrl[m.Groups[2].Value] = e;
                list.Add(e);
            }
            foreach (TaEntry e in list) if (e.Title.Length == 0) e.Title = e.Url.Substring(e.Url.LastIndexOf('/') + 1).Replace(".html", "").Replace('-', ' ');
            // the closest name first
            string wanted = string.Join(" ", words);
            list.Sort(delegate (TaEntry a, TaEntry b) { return Math.Abs(Fold(a.Title).Length - wanted.Length).CompareTo(Math.Abs(Fold(b.Title).Length - wanted.Length)); });
            return list;
        }

        internal static List<TaEntry> ParseSubtitles(string html, int season, int episode)
        {
            MatchCollection links = Regex.Matches(html, @"<a\b[^>]*?href\s*=\s*[""'](?:https?://(?:www\.)?turkcealtyazi\.org)?(/sub/(\d+)/[^""'#?]+\.html)[""'][^>]*>([\s\S]*?)</a>", RegexOptions.IgnoreCase);
            int english = Regex.Match(html, "(İ|&#304;|I)ngilizce\\s+Altyaz").Index;   // 0 when there is no such heading
            List<TaEntry> list = new List<TaEntry>(), episodeMatch = new List<TaEntry>();
            HashSet<string> seen = new HashSet<string>();
            bool anyEpisodeInfo = false;
            for (int i = 0; i < links.Count; i++)
            {
                Match m = links[i];
                if (!seen.Add(m.Groups[2].Value)) continue;
                int start = m.Index + m.Length, end = i + 1 < links.Count ? links[i + 1].Index : Math.Min(html.Length, start + 1500);
                if (end - start > 2500) end = start + 2500;
                string row = html.Substring(start, end - start);
                int heading = Regex.Match(row, "<h[1-6]").Index;
                if (heading > 0) row = row.Substring(0, heading);
                row = Regex.Replace(row, @"<a\b[^>]*/member/[\s\S]*?</a>", " ", RegexOptions.IgnoreCase);   // the uploader's name says nothing about the file
                string text = Plain(row);
                Match age = Regex.Match(text, @"\b\d+\s+(yıl|ay|hafta|gün|saat|dakika)\s+önce");
                if (age.Success) text = text.Substring(0, age.Index).Trim();

                TaEntry e = new TaEntry { Url = Site + m.Groups[1].Value, Title = Plain(m.Groups[3].Value), Language = english > 0 && m.Index > english ? "en" : "tr" };
                Match fps = Regex.Match(text, @"(?<![\d.])(23[.,]976|23[.,]98|29[.,]970?|24|25|30|50|60)(?![\d.,])");
                if (fps.Success)
                {
                    e.Fps = double.Parse(fps.Value.Replace(',', '.'), CultureInfo.InvariantCulture);
                    string rest = text.Substring(fps.Index + fps.Length).Trim();
                    Match down = Regex.Match(rest, @"^\d[\d,.]*");
                    if (down.Success) { int.TryParse(Regex.Replace(down.Value, "[,.]", ""), out e.Downloads); rest = rest.Substring(down.Length).Trim(); }
                    string before = Regex.Replace(text.Substring(0, fps.Index).Trim(), @"^[1-9](?!\d)", "").Trim();   // the number of discs
                    e.Release = (before + " " + rest).Trim();
                }
                else e.Release = text;
                list.Add(e);

                if (season > 0)
                {
                    Match se = Regex.Match(text, @"\bS\s*:?\s*0*(\d{1,2})\s*[,|x.\-]?\s*(?:E|B)\s*:?\s*(\d{1,3}|Paket)\b", RegexOptions.IgnoreCase);
                    if (se.Success)
                    {
                        anyEpisodeInfo = true;
                        int n;
                        if (int.Parse(se.Groups[1].Value) == season && (!int.TryParse(se.Groups[2].Value, out n) || n == episode)) episodeMatch.Add(e);
                    }
                }
            }
            List<TaEntry> result = anyEpisodeInfo ? episodeMatch : list;
            result.Sort(delegate (TaEntry a, TaEntry b)
            {
                if (a.Language != b.Language) return a.Language == "tr" ? -1 : 1;
                return b.Downloads.CompareTo(a.Downloads);
            });
            return result;
        }

        /// <summary>The hidden fields of the download form on a subtitle page, ready to be posted.</summary>
        internal static string FormData(string html)
        {
            Match form = Regex.Match(html, @"<form\b[^>]*action\s*=\s*[""'][^""']*/ind[""'][^>]*>([\s\S]*?)</form>", RegexOptions.IgnoreCase);
            string scope = form.Success ? form.Groups[1].Value : html;
            StringBuilder sb = new StringBuilder();
            bool id = false;
            foreach (Match input in Regex.Matches(scope, @"<input\b[^>]*>", RegexOptions.IgnoreCase))
            {
                string name = Attribute(input.Value, "name"), value = Attribute(input.Value, "value");
                if (name == null || value == null) continue;
                if (!form.Success && name != "idid" && name != "altid" && name != "sidid") continue;
                if (name == "idid" || name == "altid") id = true;
                if (sb.Length > 0) sb.Append('&');
                sb.Append(Uri.EscapeDataString(name)).Append('=').Append(Uri.EscapeDataString(value));
            }
            return id ? sb.ToString() : null;
        }

        static string Attribute(string tag, string name)
        {
            Match m = Regex.Match(tag, @"\b" + name + @"\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            return WebUtility.HtmlDecode(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value);
        }

        /// <summary>Downloads the archive, unpacks it and returns the subtitle for this video as UTF-8.</summary>
        public static byte[] Download(TaEntry entry, int season, int episode, out string fileName)
        {
            Uri final;
            string data = FormData(Page(entry.Url, out final));
            if (data == null) throw new Exception(L.T("The download form was not found. Use \"Open in browser\"."));
            byte[] archive = Request(Site + "/ind", data, final.AbsoluteUri, out final);
            bool zip = archive.Length > 4 && archive[0] == 'P' && archive[1] == 'K';
            bool rar = archive.Length > 4 && archive[0] == 'R' && archive[1] == 'a' && archive[2] == 'r';
            if (!zip && !rar) throw new Exception(L.T("The site did not send a subtitle file. Use \"Open in browser\"."));

            string dir = Path.Combine(Path.GetTempPath(), "ta-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, zip ? "a.zip" : "a.rar"), output = Path.Combine(dir, "out");
                File.WriteAllBytes(file, archive);
                Directory.CreateDirectory(output);
                Unpack(file, output);
                string best = Pick(Directory.GetFiles(output, "*", SearchOption.AllDirectories), season, episode);
                if (best == null) throw new Exception(L.T("There is no subtitle for this episode in the package."));
                fileName = Path.GetFileName(best);
                return ToUtf8(File.ReadAllBytes(best));
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        // tar.exe is part of Windows 10 (1803 and newer) and reads both zip and rar
        static void Unpack(string archive, string into)
        {
            string tar = Path.Combine(Environment.SystemDirectory, "tar.exe");
            if (!File.Exists(tar)) tar = "tar";
            ProcessStartInfo p = new ProcessStartInfo(tar, "-xf \"" + archive + "\" -C \"" + into + "\"");
            p.UseShellExecute = false;
            p.CreateNoWindow = true;
            using (Process x = Process.Start(p))
            {
                if (!x.WaitForExit(30000)) { x.Kill(); throw new Exception(L.T("The package could not be unpacked.")); }
                if (x.ExitCode != 0 && Directory.GetFiles(into, "*", SearchOption.AllDirectories).Length == 0)
                    throw new Exception(L.T("The package could not be unpacked."));
            }
        }

        internal static string Pick(string[] files, int season, int episode)
        {
            List<string> subs = new List<string>();
            foreach (string f in files)
                if (Array.IndexOf(Extensions, Path.GetExtension(f).ToLowerInvariant()) >= 0) subs.Add(f);
            if (season > 0 && subs.Count > 1)
            {
                string pattern = @"(S0*" + season + @"[ ._\-]?E0*" + episode + @"|(?<!\d)0*" + season + "x0*" + episode + @")(?!\d)";
                subs = subs.FindAll(delegate (string f) { return Regex.IsMatch(Path.GetFileName(f), pattern, RegexOptions.IgnoreCase); });
            }
            subs.Sort(delegate (string a, string b) { return new FileInfo(b).Length.CompareTo(new FileInfo(a).Length); });
            return subs.Count > 0 ? subs[0] : null;
        }

        /// <summary>Most files on the site are Turkish ANSI (Windows-1254).</summary>
        internal static byte[] ToUtf8(byte[] data)
        {
            if (data.Length > 1 && ((data[0] == 0xFF && data[1] == 0xFE) || (data[0] == 0xFE && data[1] == 0xFF))) return data;   // UTF-16, read as it is
            try { new UTF8Encoding(false, true).GetString(data); return data; }
            catch (DecoderFallbackException) { }
            string text = Encoding.GetEncoding(1254).GetString(data);
            byte[] body = new UTF8Encoding(false).GetBytes(text), bom = { 0xEF, 0xBB, 0xBF };
            byte[] all = new byte[bom.Length + body.Length];
            bom.CopyTo(all, 0);
            body.CopyTo(all, bom.Length);
            return all;
        }
    }
}
