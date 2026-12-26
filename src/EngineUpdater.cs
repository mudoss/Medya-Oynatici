using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;

namespace VideoPlayerDark
{
    /// <summary>
    /// Keeps the player engine (libmpv-2.dll) up to date. Once a week, in the background, it asks GitHub for the newest build of
    /// the engine (the same source build.ps1 uses). A newer one is downloaded into the data folder ("engine\new") and used from the
    /// NEXT start of the program, because a loaded DLL cannot be replaced. If a started updated engine never gets as far as opening
    /// its video window, the next start throws it away and goes back to the engine that was built into the program.
    /// </summary>
    internal static class EngineUpdater
    {
        const string Repo = "shinchiro/mpv-winbuild-cmake";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string Dir { get { return Path.Combine(Program.DataDir, "engine"); } }
        static string NewDir { get { return Path.Combine(Dir, "new"); } }
        static string UpdatedDll { get { return Path.Combine(Dir, MpvNative.Dll); } }
        static string Marker { get { return Path.Combine(Dir, "trying.txt"); } }
        static string TagFile(string dir) { return Path.Combine(dir, "version.txt"); }

        static string ReadTag(string dir)
        {
            try { string f = TagFile(dir); return File.Exists(f) ? File.ReadAllText(f).Trim() : ""; }
            catch { return ""; }
        }

        static string runningTag;      // set at start-up when an updated engine is the one that gets loaded

        /// <summary>The release tag of the engine running right now ("" when unknown).</summary>
        public static string RunningTag { get { return runningTag != null ? runningTag : BundledTag(); } }

        /// <summary>The tag of a downloaded engine that waits for the next start ("" when there is none).</summary>
        public static string PendingTag
        {
            get
            {
                string t = ReadTag(NewDir);
                return t.Length > 0 && !string.Equals(t, RunningTag, StringComparison.OrdinalIgnoreCase) ? t : "";
            }
        }

        /// <summary>The newest version this program already has (running, or downloaded and waiting); "" when unknown.</summary>
        static string CurrentTag()
        {
            string c = ReadTag(NewDir);
            if (c.Length == 0) c = File.Exists(UpdatedDll) ? ReadTag(Dir) : BundledTag();
            if (c.Length == 0) c = Settings.EngineBaseline;
            return c;
        }

        /// <summary>The release tag of the engine that is built into this program ("" when unknown).</summary>
        static string BundledTag()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("engine.tag"))
                {
                    if (s == null) return "";
                    using (StreamReader r = new StreamReader(s)) return r.ReadToEnd().Trim();
                }
            }
            catch { return ""; }
        }

        // ------------------------------------------------------------------ start-up (called before the engine is loaded)

        /// <summary>Returns the path of an updated engine to load, or null to use the built-in one.</summary>
        public static string PrepareUpdated()
        {
            try
            {
                ApplyPending();
                if (!File.Exists(UpdatedDll)) return null;
                // the marker is written at every start and removed once the engine has opened its video window; one that is
                // old means the last start with this engine did not get that far
                if (File.Exists(Marker) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(Marker)).TotalMinutes > 2)
                {
                    Rollback();
                    return null;
                }
                Directory.CreateDirectory(Dir);
                File.WriteAllText(Marker, DateTime.UtcNow.ToString("o", Inv));
                runningTag = ReadTag(Dir);
                return UpdatedDll;
            }
            catch { return null; }
        }

        /// <summary>The engine started properly.</summary>
        public static void Confirm()
        {
            try { if (File.Exists(Marker)) File.Delete(Marker); } catch { }
        }

        /// <summary>Removes the updated engine (it failed to start) and remembers its version so it is not fetched again.</summary>
        public static void Rollback()
        {
            try
            {
                string bad = ReadTag(Dir);
                if (bad.Length > 0) { Settings.EngineBadTag = bad; Settings.Save(); }
                MpvPlayer.LogPath = Path.Combine(Program.DataDir, "app.log");
                MpvPlayer.Log("updated engine " + bad + " did not start; using the built-in engine");
                runningTag = null;
            }
            catch { }
            try { Directory.Delete(Dir, true); } catch { }
        }

        static void ApplyPending()
        {
            string nd = Path.Combine(NewDir, MpvNative.Dll);
            if (!Directory.Exists(NewDir)) return;
            if (!File.Exists(nd) || !File.Exists(TagFile(NewDir)))
            {
                try { Directory.Delete(NewDir, true); } catch { }
                return;
            }
            try
            {
                Directory.CreateDirectory(Dir);
                if (File.Exists(UpdatedDll)) File.Delete(UpdatedDll);      // fails while another copy of the program uses it: try again next start
                File.Move(nd, UpdatedDll);
                File.Copy(TagFile(NewDir), TagFile(Dir), true);
                if (File.Exists(Marker)) File.Delete(Marker);
                Directory.Delete(NewDir, true);
            }
            catch { }
        }

        // ------------------------------------------------------------------ weekly check (background)

        /// <summary>Starts the check if the last one is a week old. onDownloaded runs (on the checking thread) after a new engine was stored.</summary>
        public static void StartWeeklyCheck(Action onDownloaded)
        {
            if (!Settings.EngineAutoUpdate) return;
            // an empty file "motor-guncelleme-kapali.txt" in the data folder switches the weekly engine update off
            try { if (File.Exists(Path.Combine(Program.DataDir, "motor-guncelleme-kapali.txt"))) return; } catch { }
            DateTime last;
            if (DateTime.TryParseExact(Settings.EngineLastCheck ?? "", "yyyy-MM-dd", Inv, DateTimeStyles.None, out last) &&
                (DateTime.Now.Date - last.Date).TotalDays < 7) return;

            Thread t = new Thread(delegate ()
            {
                try { if (CheckAndDownload() && onDownloaded != null) onDownloaded(); }
                catch (Exception ex) { MpvPlayer.Log("engine update: " + ex.Message); }
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Name = "engine update";
            t.Start();
        }

        public enum CheckResult { UpToDate, Downloaded, BadVersion, Failed }

        /// <summary>
        /// The manual check (runs on the calling thread, so call it from a background thread). A newer engine is downloaded
        /// at once; it is used from the next start. onFound gets the new version's tag before the download starts.
        /// </summary>
        public static CheckResult CheckNow(Action<string> onFound, out string tag)
        {
            tag = "";
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                string latest = LatestTag();
                if (string.IsNullOrEmpty(latest)) return CheckResult.Failed;
                tag = latest;
                Settings.EngineLastCheck = DateTime.Now.ToString("yyyy-MM-dd", Inv);
                Settings.Save();

                if (string.Equals(ReadTag(NewDir), latest, StringComparison.OrdinalIgnoreCase)) return CheckResult.Downloaded;   // already downloaded
                string current = CurrentTag();
                if (current.Length > 0 && string.Equals(current, latest, StringComparison.OrdinalIgnoreCase)) return CheckResult.UpToDate;
                if (string.Equals(latest, Settings.EngineBadTag, StringComparison.OrdinalIgnoreCase)) return CheckResult.BadVersion;

                if (onFound != null) onFound(latest);
                return Download(latest) ? CheckResult.Downloaded : CheckResult.Failed;
            }
            catch (Exception ex)
            {
                MpvPlayer.Log("engine check: " + ex.Message);
                return CheckResult.Failed;
            }
        }

        static string LatestTag()
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://github.com/" + Repo + "/releases/latest");
            req.AllowAutoRedirect = false;
            req.UserAgent = "MedyaOynatici";
            req.Timeout = 20000;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                string loc = resp.Headers["Location"];
                if (string.IsNullOrEmpty(loc)) return null;
                return loc.Substring(loc.LastIndexOf('/') + 1).Trim();
            }
        }

        /// <summary>True when a newer engine was downloaded and is waiting for the next start.</summary>
        static bool CheckAndDownload()
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;   // TLS 1.2 (GitHub needs it; .NET 4.5 does not enable it by default)
            string latest = LatestTag();
            if (string.IsNullOrEmpty(latest)) return false;

            Settings.EngineLastCheck = DateTime.Now.ToString("yyyy-MM-dd", Inv);
            Settings.Save();

            string current = ReadTag(NewDir);                       // a downloaded one that has not started yet
            if (current.Length == 0) current = File.Exists(UpdatedDll) ? ReadTag(Dir) : BundledTag();
            if (current.Length == 0) current = Settings.EngineBaseline;
            if (current.Length == 0)
            {
                // the version of the built-in engine is not known: take today's as the starting point, update when a newer one comes
                Settings.EngineBaseline = latest;
                Settings.Save();
                return false;
            }
            if (string.Equals(current, latest, StringComparison.OrdinalIgnoreCase)) return false;
            if (string.Equals(latest, Settings.EngineBadTag, StringComparison.OrdinalIgnoreCase)) return false;

            bool ok = Download(latest);
            if (!ok)
            {
                // something went wrong (no connection, broken file): try again tomorrow, not in a week
                Settings.EngineLastCheck = DateTime.Now.AddDays(-6).ToString("yyyy-MM-dd", Inv);
                Settings.Save();
            }
            return ok;
        }

        static bool Download(string tag)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "medyaoynatici-engine-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tmp);
                string html;
                using (WebClient wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "MedyaOynatici";
                    html = wc.DownloadString("https://github.com/" + Repo + "/releases/expanded_assets/" + tag);
                }
                Match m = Regex.Match(html, "href=\"(/" + Repo + "/releases/download/[^\"]+/mpv-dev-x86_64-\\d[^\"]*\\.7z)\"");
                if (!m.Success) { MpvPlayer.Log("engine update: no download link for " + tag); return false; }

                string arc = Path.Combine(tmp, "mpv-dev.7z");
                using (WebClient wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "MedyaOynatici";
                    wc.DownloadFile("https://github.com" + m.Groups[1].Value, arc);
                }

                // 7zr.exe (the small official 7-Zip console program) is packed into this program at build time
                string z = Path.Combine(tmp, "7zr.exe");
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("7zr.exe"))
                {
                    if (s == null) { MpvPlayer.Log("engine update: 7zr.exe is not part of this build"); return false; }
                    using (FileStream fs = File.Create(z)) s.CopyTo(fs);
                }
                ProcessStartInfo psi = new ProcessStartInfo(z, "e -y \"-o" + tmp + "\" \"" + arc + "\" libmpv-2.dll");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WorkingDirectory = tmp;
                using (Process p = Process.Start(psi))
                {
                    if (!p.WaitForExit(180000)) { try { p.Kill(); } catch { } return false; }
                }

                string dll = Path.Combine(tmp, MpvNative.Dll);
                if (!LooksLikeEngine(dll)) { MpvPlayer.Log("engine update: the downloaded file is not a usable engine"); return false; }

                if (Directory.Exists(NewDir)) Directory.Delete(NewDir, true);
                Directory.CreateDirectory(NewDir);
                string part = Path.Combine(NewDir, MpvNative.Dll + ".tmp");
                File.Copy(dll, part, true);
                File.Move(part, Path.Combine(NewDir, MpvNative.Dll));
                File.WriteAllText(TagFile(NewDir), tag);                 // written last: it marks the download as complete
                MpvPlayer.Log("engine update " + tag + " downloaded; it will be used at the next start");
                return true;
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { }
            }
        }

        /// <summary>A 64 bit Windows DLL of a plausible size (a broken or partial download is refused).</summary>
        static bool LooksLikeEngine(string path)
        {
            try
            {
                FileInfo fi = new FileInfo(path);
                if (!fi.Exists || fi.Length < 5 * 1024 * 1024) return false;
                using (FileStream fs = File.OpenRead(path))
                using (BinaryReader br = new BinaryReader(fs))
                {
                    if (br.ReadUInt16() != 0x5A4D) return false;                    // "MZ"
                    fs.Position = 0x3C;
                    int pe = br.ReadInt32();
                    if (pe <= 0 || pe > fi.Length - 8) return false;
                    fs.Position = pe;
                    if (br.ReadUInt32() != 0x00004550) return false;                // "PE\0\0"
                    return br.ReadUInt16() == 0x8664;                               // x64
                }
            }
            catch { return false; }
        }
    }
}
