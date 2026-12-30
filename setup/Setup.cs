using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// Medya Oynatıcı - setup and uninstaller (one source, two builds).
//   MedyaOynatici-Setup.exe : carries payload.zip (player + engine + uninstall.exe) as a resource and installs it.
//   uninstall.exe           : built without the payload (UNINSTALLER defined); removes the installation.
// Command line: /S = silent (no questions), /uninstall = remove (the uninstaller always removes).

[assembly: AssemblyTitle("Medya Oynatıcı")]
[assembly: AssemblyProduct("Medya Oynatıcı")]
[assembly: AssemblyCompany("Medya Oynatıcı")]

namespace MedyaOynaticiSetup
{
    internal static class Setup
    {
        public const string AppName = "Medya Oynatıcı";
        public const string Version = "2.0.0";
        public const string ExeName = "MedyaOynatici.exe";
        public const string ProgId = "MedyaOynatici.Video";
        public const string RegName = "MedyaOynatici";
        public const string DirName = "MedyaOynat\u0131c\u0131";    // C:\Program Files\MedyaOynatıcı
        const string OldDirName = "MedyaOynatici";                  // the folder name of earlier versions
        public const string AudioProgId = "MedyaOynatici.Audio";
        const string UninstKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\MedyaOynatici";

        public static readonly string[] Exts = {
            ".mp4", ".m4v", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".flv", ".f4v", ".ts", ".m2ts", ".mts", ".mpg", ".mpeg",
            ".vob", ".3gp", ".3g2", ".ogv", ".ogm", ".divx", ".asf", ".rm", ".rmvb", ".mxf", ".wtv"
        };

        // Music: registered the same way, so the player is offered for "Music player" in Settings > Default apps
        public static readonly string[] AudioExts = {
            ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".oga", ".opus", ".wma", ".ape", ".aiff", ".aif", ".mka", ".wv", ".mpc",
            ".ac3", ".dts", ".mp2", ".alac"
        };

        // Subtitle files get the player's subtitle icon (altyazi.ico, installed next to the program). Only the icon is set:
        // the program that opens them is not changed.
        public static readonly string[] SubExts = { ".srt", ".ass", ".ssa", ".sub", ".vtt", ".sup", ".idx" };
        const string SubIconName = "altyazi.ico";

        public static readonly bool Tr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";
        public static string T(string tr, string en) { return Tr ? tr : en; }

        public static string DefaultDir
        {
            get
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string existing = InstalledDir;
                // an install in the folder of earlier versions is moved to the new folder name when it is updated
                if (!string.IsNullOrEmpty(existing) && !SamePath(existing, Path.Combine(pf, OldDirName))) return existing;
                return Path.Combine(pf, DirName);
            }
        }

        static bool SamePath(string a, string b) { return string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }

        public static string InstalledDir
        {
            get
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(UninstKey))
                        return k != null ? k.GetValue("InstallLocation") as string : null;
                }
                catch { return null; }
            }
        }

        static string StartMenuLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), AppName + ".lnk"); } }
        // the program was called "Oynat\u0131c\u0131" for a while: shortcuts with that name are removed too
        static string OldStartMenuLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Oynat\u0131c\u0131.lnk"); } }
        static string OldDesktopLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Oynat\u0131c\u0131.lnk"); } }
        static string DesktopLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), AppName + ".lnk"); } }

        [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, uint f, IntPtr a, IntPtr b);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public static void DarkTitle(IntPtr h)
        {
            try { int v = 1; if (DwmSetWindowAttribute(h, 20, ref v, 4) != 0) DwmSetWindowAttribute(h, 19, ref v, 4); } catch { }
        }

        public static bool HasPayload { get { return Assembly.GetExecutingAssembly().GetManifestResourceInfo("payload.zip") != null; } }

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool silent = false, uninstall = !HasPayload;
            foreach (string a in args)
            {
                string s = a.ToLowerInvariant();
                if (s == "/s" || s == "/silent" || s == "-s") silent = true;
                if (s == "/uninstall" || s == "/u") uninstall = true;
            }

            if (uninstall)
            {
                string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (HasPayload) dir = InstalledDir;
                if (string.IsNullOrEmpty(dir)) return 1;
                if (!silent && MessageBox.Show(T(AppName + " bilgisayarınızdan kaldırılsın mı?", "Remove " + AppName + " from this computer?"),
                        T(AppName + " Kaldır", "Uninstall " + AppName), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 1;
                try
                {
                    CloseRunning(silent);
                    Uninstall(dir);
                    if (!silent) MessageBox.Show(T(AppName + " kaldırıldı.", AppName + " was removed."), AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }
                catch (Exception ex)
                {
                    if (!silent) MessageBox.Show(ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
            }

            if (silent)
            {
                try { CloseRunning(true); Install(DefaultDir, true, false, false, null); return 0; }
                catch { return 1; }
            }
            Application.Run(new SetupForm());
            return 0;
        }

        /// <summary>The player cannot be replaced while it runs.</summary>
        public static bool CloseRunning(bool force)
        {
            Process[] ps = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ExeName));
            if (ps.Length == 0) return true;
            if (!force && MessageBox.Show(T(AppName + " açık. Devam etmek için kapatılsın mı?", AppName + " is running. Close it to continue?"),
                    AppName, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return false;
            foreach (Process p in ps)
            {
                try { p.CloseMainWindow(); if (!p.WaitForExit(3000)) p.Kill(); p.WaitForExit(3000); } catch { }
            }
            return true;
        }

        // ------------------------------------------------------------ install

        public static void Install(string dir, bool associate, bool desktop, bool thumbnails, Action<int, string> progress)
        {
            Action<int, string> P = progress ?? delegate { };
            P(5, T("Dosyalar kopyalanıyor...", "Copying files..."));
            Directory.CreateDirectory(dir);
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            using (ZipArchive zip = new ZipArchive(s, ZipArchiveMode.Read))
            {
                int n = 0;
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue;
                    string target = Path.Combine(dir, e.FullName.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    bool isIcaros = e.FullName.StartsWith("Icaros/", StringComparison.OrdinalIgnoreCase) || e.FullName.StartsWith("Icaros\\", StringComparison.OrdinalIgnoreCase);
                    if (isIcaros && !thumbnails) { n++; continue; }
                    try
                    {
                        using (Stream from = e.Open())
                        using (FileStream to = File.Create(target))
                            from.CopyTo(to, 1 << 20);
                    }
                    catch (IOException) { if (!isIcaros) throw; }   // an Icaros file in use by Explorer (update): the one there stays
                    n++;
                    P(5 + 70 * n / Math.Max(1, zip.Entries.Count), T("Dosyalar kopyalanıyor...", "Copying files..."));
                }
            }

            P(80, T("Kaydediliyor...", "Registering..."));
            RemoveOldVideoPlayerDark();
            string exe = Path.Combine(dir, ExeName);
            Register(exe, dir, associate);
            RemoveOldInstallFolder(dir);

            P(92, T("Kısayollar oluşturuluyor...", "Creating shortcuts..."));
            TryDelete(OldStartMenuLink);
            TryDelete(OldDesktopLink);
            Shortcut(StartMenuLink, exe, dir);
            if (desktop) Shortcut(DesktopLink, exe, dir);
            else TryDelete(DesktopLink);

            string note = null;
            if (thumbnails)
            {
                P(94, T("Küçük resim eklentisi kaydediliyor...", "Registering the thumbnail extension..."));
                note = RegisterIcaros(dir);
            }
            else
            {
                try { Directory.Delete(Path.Combine(dir, "Icaros"), true); } catch { }
            }

            RefreshIcons();
            P(100, note != null ? note : T("Kurulum tamamlandı.", "Setup finished."));
        }

        // ---- Icaros (thumbnails for mkv and other formats Windows cannot do itself)
        // Its thumbnail provider (unmodified 64-bit files, see redist\README.txt) is a part of this program: copied to <program>\Icaros\64-bit,
        // registered with RegSvr32 (Icaros' documented manual registration, default file types) and unregistered when the program is
        // removed. No entry of its own in Apps & features. An Icaros of the user (own install, codec pack) is left alone and used.
        const string IcarosSub = @"Icaros\64-bit";
        const string IcarosDll = "IcarosThumbnailProvider.dll";

        static string ThumbServer()
        {
            string clsid = ClassesValue(@".mkv\ShellEx\" + ThumbHandler);
            if (string.IsNullOrEmpty(clsid)) return null;
            try { using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(@"CLSID\" + clsid + @"\InProcServer32")) return k == null ? null : k.GetValue("") as string; }
            catch { return null; }
        }

        static bool IcarosBySetup()
        {
            try { using (RegistryKey u = Registry.LocalMachine.OpenSubKey(UninstKey)) return u != null && Convert.ToInt32(u.GetValue("IcarosBySetup", 0)) == 1; }
            catch { return false; }
        }

        static bool RunRegsvr(string dll, bool unregister)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "regsvr32.exe"),
                    (unregister ? "/u " : "") + "/s \"" + dll + "\"");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process pr = Process.Start(psi)) return pr.WaitForExit(60000) && pr.ExitCode == 0;
            }
            catch { return false; }
        }

        // returns a short message when something did not work (the player itself is installed in any case), otherwise null
        static string RegisterIcaros(string dir)
        {
            string icaros = Path.Combine(dir, "Icaros");
            string dll = Path.Combine(dir, IcarosSub, IcarosDll);
            try
            {
                if (!File.Exists(dll)) return null;      // a build without the files
                string have = ThumbServer();
                bool foreign = have != null && have.IndexOf("icaros", StringComparison.OrdinalIgnoreCase) >= 0 &&
                               !have.StartsWith(icaros, StringComparison.OrdinalIgnoreCase);
                if (foreign)
                {
                    // somebody else's Icaros already does the thumbnails: ours is not registered (it would take the place of that one)
                    try { Directory.Delete(icaros, true); } catch { }
                    return null;
                }
                if (!RunRegsvr(dll, false))
                    return T("Küçük resim eklentisi kaydedilemedi.", "The thumbnail extension could not be registered.");
                try { using (RegistryKey u = Registry.LocalMachine.CreateSubKey(UninstKey)) u.SetValue("IcarosBySetup", 1, RegistryValueKind.DWord); } catch { }
                return null;
            }
            catch (Exception ex)
            {
                return T("Küçük resim eklentisi kurulamadı: ", "The thumbnail extension could not be set up: ") + ex.Message;
            }
        }

        static void UnregisterIcaros(string dir)
        {
            try
            {
                string icaros = Path.Combine(dir, "Icaros");
                if (IcarosBySetup()) RunRegsvr(Path.Combine(dir, IcarosSub, IcarosDll), true);
                try { Directory.Delete(icaros, true); } catch { }   // the provider may still be loaded by Explorer: the closing command tries again
            }
            catch { }
        }

        /// <summary>The folder of earlier versions ("MedyaOynatici"): our own files are removed once the new folder is in place.</summary>
        static void RemoveOldInstallFolder(string newDir)
        {
            try
            {
                string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), OldDirName);
                if (SamePath(old, newDir) || !Directory.Exists(old)) return;
                if (!File.Exists(Path.Combine(old, ExeName))) return;          // not ours
                foreach (string name in new string[] { ExeName, "libmpv-2.dll", "uninstall.exe", SubIconName }) TryDelete(Path.Combine(old, name));
                try { Directory.Delete(old, false); } catch { }                 // only if nothing else is in it
            }
            catch { }
        }

        static void SetDefault(RegistryKey root, string path, string value)
        {
            using (RegistryKey k = root.CreateSubKey(path)) k.SetValue("", value);
        }

        static void Register(string exe, string dir, bool associate)
        {
            RegistryKey hklm = Registry.LocalMachine;
            string open = "\"" + exe + "\" \"%1\"";

            // App Paths (Win+R "MedyaOynatici")
            SetDefault(hklm, @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + ExeName, exe);

            // "Open with" + Default apps
            SetDefault(hklm, @"SOFTWARE\Classes\" + ProgId, T("Video dosyası", "Video file"));
            SetDefault(hklm, @"SOFTWARE\Classes\" + ProgId + @"\DefaultIcon", "\"" + exe + "\",0");
            SetDefault(hklm, @"SOFTWARE\Classes\" + ProgId + @"\shell\open\command", open);
            SetDefault(hklm, @"SOFTWARE\Classes\Applications\" + ExeName + @"\shell\open\command", open);
            using (RegistryKey k = hklm.CreateSubKey(@"SOFTWARE\Classes\Applications\" + ExeName)) k.SetValue("FriendlyAppName", AppName);
            using (RegistryKey st = hklm.CreateSubKey(@"SOFTWARE\Classes\Applications\" + ExeName + @"\SupportedTypes"))
            {
                foreach (string e in Exts) st.SetValue(e, "");
                foreach (string e in AudioExts) st.SetValue(e, "");
            }

            // music files get their own ProgId (the same program, the same icon)
            SetDefault(hklm, @"SOFTWARE\Classes\" + AudioProgId, T("Ses dosyası", "Audio file"));
            SetDefault(hklm, @"SOFTWARE\Classes\" + AudioProgId + @"\DefaultIcon", "\"" + exe + "\",0");
            SetDefault(hklm, @"SOFTWARE\Classes\" + AudioProgId + @"\shell\open\command", open);

            if (associate)
            {
                using (RegistryKey cap = hklm.CreateSubKey(@"SOFTWARE\" + RegName + @"\Capabilities"))
                {
                    cap.SetValue("ApplicationName", AppName);
                    cap.SetValue("ApplicationDescription", T("Hafif, koyu temalı video ve müzik oynatıcı", "Light dark video and music player"));
                    cap.SetValue("ApplicationIcon", "\"" + exe + "\",0");
                }
                using (RegistryKey fa = hklm.CreateSubKey(@"SOFTWARE\" + RegName + @"\Capabilities\FileAssociations"))
                {
                    foreach (string e in Exts) fa.SetValue(e, ProgId);
                    foreach (string e in AudioExts) fa.SetValue(e, AudioProgId);
                }
                foreach (string e in Exts)
                    using (RegistryKey k = hklm.CreateSubKey(@"SOFTWARE\Classes\" + e + @"\OpenWithProgids"))
                        k.SetValue(ProgId, new byte[0], RegistryValueKind.None);
                foreach (string e in AudioExts)
                    using (RegistryKey k = hklm.CreateSubKey(@"SOFTWARE\Classes\" + e + @"\OpenWithProgids"))
                        k.SetValue(AudioProgId, new byte[0], RegistryValueKind.None);
                using (RegistryKey ra = hklm.CreateSubKey(@"SOFTWARE\RegisteredApplications"))
                    ra.SetValue(RegName, @"SOFTWARE\" + RegName + @"\Capabilities");
            }

            // Settings > Apps / Control Panel > Programs
            long size = 0;
            try { foreach (string f in Directory.GetFiles(dir)) size += new FileInfo(f).Length; } catch { }
            using (RegistryKey u = hklm.CreateSubKey(UninstKey))
            {
                string un = Path.Combine(dir, "uninstall.exe");
                u.SetValue("DisplayName", AppName);
                u.SetValue("DisplayVersion", Version);
                u.SetValue("Publisher", AppName);
                u.SetValue("DisplayIcon", "\"" + exe + "\",0");
                u.SetValue("InstallLocation", dir);
                u.SetValue("UninstallString", "\"" + un + "\"");
                u.SetValue("QuietUninstallString", "\"" + un + "\" /S");
                u.SetValue("NoModify", 1, RegistryValueKind.DWord);
                u.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                u.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord);
                u.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
            }

            RegisterSubtitleIcons(dir);
        }

        // ---- thumbnails (helpers of the Icaros registration below)
        const string ThumbHandler = "{e357fccd-a995-4576-b01f-234630154e96}";   // IThumbnailProvider

        static string ClassesValue(string path)
        {
            try { using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(path)) return k == null ? null : k.GetValue("") as string; }
            catch { return null; }
        }


        // ---- subtitle icons
        // Windows takes a file's icon from the registered ProgId of its extension first (e.g. "srtfile", "VLC.srt") and only then from
        // SystemFileAssociations. So the icon is set on both: the low-priority fallback and every ProgId that is currently in charge of the
        // extension. The icon that a ProgId had before is saved under IconBackupKey and put back on uninstall.
        const string IconBackupKey = @"SOFTWARE\MedyaOynatici-IconBackup";

        static string IconValue(string ico) { return "\"" + ico + "\",0"; }

        static string DefaultValue(RegistryKey root, string path)
        {
            try { using (RegistryKey k = root.OpenSubKey(path)) return k == null ? null : k.GetValue("") as string; }
            catch { return null; }
        }

        static string ReadValue(RegistryKey root, string path, string name)
        {
            try { using (RegistryKey k = root.OpenSubKey(path)) return k == null ? null : k.GetValue(name) as string; }
            catch { return null; }
        }

        // Each subtitle extension gets a ProgId of its own: our icon plus the open command of the program that opened it before,
        // so only the icon changes. A choice made with "Always open with" outranks every icon setting, so that choice is removed
        // and the extension points to our ProgId instead.
        const string SubProgId = "MedyaOynatici.Sub";
        const string SubBackupKey = @"SOFTWARE\MedyaOynatici-SubBackup";
        const string FileExtsKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\";

        static void RegisterSubtitleIcons(string dir)
        {
            RestoreOldIconOverrides();   // earlier versions changed the icon of other programs' ProgIds
            string ico = Path.Combine(dir, SubIconName);
            if (!File.Exists(ico)) return;
            foreach (string e in SubExts)
            {
                try
                {
                    string id = SubProgId + e;
                    string choice = ReadValue(Registry.CurrentUser, FileExtsKey + e + @"\UserChoice", "ProgId");
                    string user = DefaultValue(Registry.CurrentUser, @"Software\Classes\" + e);
                    string machine = DefaultValue(Registry.LocalMachine, @"SOFTWARE\Classes\" + e);
                    string previous = !string.IsNullOrEmpty(choice) ? choice : !string.IsNullOrEmpty(user) ? user : machine;

                    string command = null;
                    if (!string.IsNullOrEmpty(previous)) command = ClassesValue(previous + @"\shell\open\command");
                    // no classic command (Store app, or nothing registered): Notepad, for the text formats
                    if (string.IsNullOrEmpty(command) && e != ".sup" && e != ".idx")
                        command = "\"" + Path.Combine(Environment.SystemDirectory, "notepad.exe") + "\" \"%1\"";

                    using (RegistryKey b = Registry.LocalMachine.CreateSubKey(SubBackupKey + @"\" + e))
                    {
                        // the first install's values are the ones to give back: an update does not overwrite them
                        if (b.GetValue("Saved") == null)
                        {
                            b.SetValue("Saved", 1, RegistryValueKind.DWord);
                            if (choice != null && choice != id) b.SetValue("Choice", choice);
                            if (user != null && user != id) b.SetValue("User", user);
                            if (machine != null && machine != id) b.SetValue("Machine", machine);
                        }
                    }

                    SetDefault(Registry.LocalMachine, @"SOFTWARE\Classes\" + id, e.Substring(1).ToUpperInvariant() + T(" altyazı dosyası", " subtitle file"));
                    SetDefault(Registry.LocalMachine, @"SOFTWARE\Classes\" + id + @"\DefaultIcon", IconValue(ico));
                    if (!string.IsNullOrEmpty(command))
                        SetDefault(Registry.LocalMachine, @"SOFTWARE\Classes\" + id + @"\shell\open\command", command);
                    SetDefault(Registry.LocalMachine, @"SOFTWARE\Classes\" + e, id);
                    SetDefault(Registry.CurrentUser, @"Software\Classes\" + e, id);
                    SetDefault(Registry.LocalMachine, @"SOFTWARE\Classes\SystemFileAssociations\" + e + @"\DefaultIcon", IconValue(ico));

                    RemoveUserChoice(e);
                }
                catch { }
            }
        }

        // Windows puts a "deny set value" rule on UserChoice, so the .NET delete calls that open the key for writing fail
        // without a word. RegDeleteKey only needs the parent key.
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegDeleteKeyW(IntPtr root, string subKey);

        static void RemoveUserChoice(string ext)
        {
            IntPtr hkcu = new IntPtr(unchecked((int)0x80000001));
            string key = FileExtsKey + ext + @"\";
            RegDeleteKeyW(hkcu, key + @"UserChoice");
            RegDeleteKeyW(hkcu, key + @"UserChoiceLatest\ProgId");   // a key with a child: the child first
            RegDeleteKeyW(hkcu, key + @"UserChoiceLatest");
        }

        static void UnregisterSubtitleIcons()
        {
            RestoreOldIconOverrides();
            foreach (string e in SubExts)
            {
                try
                {
                    string id = SubProgId + e;
                    string choice = null, user = null, machine = null;
                    using (RegistryKey b = Registry.LocalMachine.OpenSubKey(SubBackupKey + @"\" + e))
                        if (b != null)
                        {
                            choice = b.GetValue("Choice") as string;
                            user = b.GetValue("User") as string;
                            machine = b.GetValue("Machine") as string;
                        }
                    // the removed "Always open with" choice comes back as the user's default for the extension
                    GiveBack(Registry.CurrentUser, @"Software\Classes\" + e, id, choice ?? user);
                    GiveBack(Registry.LocalMachine, @"SOFTWARE\Classes\" + e, id, machine);
                    Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Classes\" + id, false);
                }
                catch { }
            }
            try { Registry.LocalMachine.DeleteSubKeyTree(SubBackupKey, false); }
            catch { }
        }

        static void GiveBack(RegistryKey root, string path, string ours, string old)
        {
            if (DefaultValue(root, path) != ours) return;   // changed by someone since: left alone
            using (RegistryKey k = root.CreateSubKey(path))
            {
                if (old != null) k.SetValue("", old);
                else k.DeleteValue("", false);
            }
        }

        static void RestoreOldIconOverrides()
        {
            foreach (string e in SubExts)
            {
                try
                {
                    string path = @"SOFTWARE\Classes\SystemFileAssociations\" + e + @"\DefaultIcon";
                    string v = DefaultValue(Registry.LocalMachine, path);
                    if (v != null && v.IndexOf(SubIconName, StringComparison.OrdinalIgnoreCase) >= 0)
                        Registry.LocalMachine.DeleteSubKey(path, false);     // only ours
                }
                catch { }
            }
            try
            {
                using (RegistryKey bk = Registry.LocalMachine.OpenSubKey(IconBackupKey))
                {
                    if (bk == null) return;
                    foreach (string name in bk.GetSubKeyNames())
                    {
                        try
                        {
                            string[] part = name.Split(new char[] { '|' }, 3);
                            if (part.Length != 3) continue;
                            RegistryKey root = part[1] == "HKCU" ? Registry.CurrentUser : Registry.LocalMachine;
                            string classes = part[1] == "HKCU" ? @"Software\Classes\" : @"SOFTWARE\Classes\";
                            string iconPath = classes + part[2] + @"\DefaultIcon";
                            string now = DefaultValue(root, iconPath);
                            if (now == null || now.IndexOf(SubIconName, StringComparison.OrdinalIgnoreCase) < 0) continue;   // someone changed it since: leave it
                            int had = 0; string icon = null;
                            using (RegistryKey b = bk.OpenSubKey(name)) { had = Convert.ToInt32(b.GetValue("HadIcon", 0)); icon = b.GetValue("Icon") as string; }
                            if (had == 1 && icon != null) SetDefault(root, iconPath, icon);
                            else root.DeleteSubKeyTree(iconPath, false);
                        }
                        catch { }
                    }
                }
                Registry.LocalMachine.DeleteSubKeyTree(IconBackupKey, false);
            }
            catch { }
        }

        /// <summary>Tells Explorer the associations changed and rebuilds its icon cache so the new icons show without a restart.</summary>
        static void RefreshIcons()
        {
            try { SHChangeNotify(0x08000000, 0x1000, IntPtr.Zero, IntPtr.Zero); } catch { }   // SHCNE_ASSOCCHANGED + SHCNF_FLUSH
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ie4uinit.exe"), "-show");
                psi.CreateNoWindow = true; psi.UseShellExecute = false; psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process p = Process.Start(psi);
                if (p != null) p.WaitForExit(5000);
            }
            catch { }
        }

        static void Unregister(string progId, string exeName, string regName)
        {
            RegistryKey hklm = Registry.LocalMachine;
            foreach (string e in Exts)
            {
                try
                {
                    using (RegistryKey k = hklm.OpenSubKey(@"SOFTWARE\Classes\" + e + @"\OpenWithProgids", true))
                        if (k != null) k.DeleteValue(progId, false);
                }
                catch { }
            }
            try { using (RegistryKey ra = hklm.OpenSubKey(@"SOFTWARE\RegisteredApplications", true)) if (ra != null) ra.DeleteValue(regName, false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + progId, false); } catch { }   // the thumbnail provider copy the program wrote for this user
            foreach (string p in new string[] { @"SOFTWARE\Classes\" + progId, @"SOFTWARE\Classes\Applications\" + exeName, @"SOFTWARE\" + regName,
                                                @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exeName })
            {
                try { hklm.DeleteSubKeyTree(p, false); } catch { }
            }
        }

        static void UnregisterAudio()
        {
            foreach (string e in AudioExts)
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\" + e + @"\OpenWithProgids", true))
                        if (k != null) k.DeleteValue(AudioProgId, false);
                }
                catch { }
            }
            try { Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Classes\" + AudioProgId, false); } catch { }
        }

        /// <summary>Cleans up the earlier "Video Player Dark" install (same program under its old name).</summary>
        static void RemoveOldVideoPlayerDark()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\VideoPlayerDark"))
                    if (k == null) return;
                Unregister("VideoPlayerDark.Video", "VideoPlayerDark.exe", "VideoPlayerDark");
                string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "VideoPlayerDark");
                if (Directory.Exists(old)) Directory.Delete(old, true);
            }
            catch { }
        }

        static void Shortcut(string link, string target, string dir)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object sh = Activator.CreateInstance(t);
                object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { link });
                Type lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { target });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { dir });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { target + ",0" });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { AppName });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
                Marshal.FinalReleaseComObject(lnk);
                Marshal.FinalReleaseComObject(sh);
            }
            catch { }
        }

        static void TryDelete(string f) { try { if (File.Exists(f)) File.Delete(f); } catch { } }

        // ------------------------------------------------------------ uninstall

        static void Uninstall(string dir)
        {
            Unregister(ProgId, ExeName, RegName);
            UnregisterAudio();
            UnregisterSubtitleIcons();
            UnregisterIcaros(dir);
            try { Registry.LocalMachine.DeleteSubKeyTree(UninstKey, false); } catch { }
            TryDelete(StartMenuLink);
            TryDelete(DesktopLink);
            TryDelete(OldStartMenuLink);
            TryDelete(OldDesktopLink);
            RefreshIcons();

            // only our own files are removed (never a whole folder the user might have chosen by mistake)
            string self = Assembly.GetExecutingAssembly().Location;
            foreach (string name in new string[] { ExeName, "libmpv-2.dll", "uninstall.exe", SubIconName })
            {
                string f = Path.Combine(dir, name);
                if (!string.Equals(f, self, StringComparison.OrdinalIgnoreCase)) TryDelete(f);
            }
            // the running uninstaller cannot delete itself: a short-lived command prompt removes it and the (then empty) folder
            if (string.Equals(Path.GetDirectoryName(self), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe",
                    "/c ping 127.0.0.1 -n 3 > nul & del /f /q \"" + self + "\" & rmdir /s /q \"" + Path.Combine(dir, "Icaros") + "\" & rmdir \"" + dir.TrimEnd('\\') + "\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
            }
            else
            {
                try { Directory.Delete(dir, false); } catch { }
            }
        }
    }

    // ================================================================ the setup window

    internal class SetupForm : Form
    {
        static readonly Color Back = Color.FromArgb(32, 32, 32), Panel = Color.FromArgb(43, 43, 43), Fore = Color.White, Dim = Color.FromArgb(165, 165, 165);
        readonly Color accent;
        readonly TextBox dirBox;
        readonly CheckBox assoc, desk, thumbs, launch;
        readonly Button browse, install, cancel;
        readonly Label status;
        int progress = -1;
        bool done, working;

        static float scale;
        static int S(int v)
        {
            if (scale == 0) using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            return (int)Math.Round(v * scale);
        }

        static Color ReadAccent()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
                {
                    byte[] pal = k != null ? k.GetValue("AccentPalette") as byte[] : null;
                    if (pal != null && pal.Length >= 16) return Color.FromArgb(pal[4], pal[5], pal[6]);
                }
            }
            catch { }
            return Color.FromArgb(76, 194, 255);
        }

        public SetupForm()
        {
            accent = ReadAccent();
            Text = Setup.AppName + " " + Setup.T("Kurulumu", "Setup");
            Font = new Font("Segoe UI", 9f);
            BackColor = Back;
            ForeColor = Fore;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(560), S(364));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            int pad = S(28), y = S(24);
            Label title = new Label();
            title.Text = Setup.AppName;
            title.Font = new Font("Segoe UI Semibold", 18f);
            title.AutoSize = true;
            title.Location = new Point(pad, y);
            Controls.Add(title);
            y += S(46);

            Label sub = new Label();
            sub.Text = Setup.T("Sürüm ", "Version ") + Setup.Version + "  ·  " + Setup.T("Koyu temalı, hafif video ve müzik oynatıcı", "A light, dark video and music player");
            sub.ForeColor = Dim;
            sub.AutoSize = true;
            sub.Location = new Point(pad, y);
            Controls.Add(sub);
            y += S(38);

            Label dl = new Label();
            dl.Text = Setup.T("Kurulum klasörü", "Install folder");
            dl.AutoSize = true;
            dl.Location = new Point(pad, y);
            Controls.Add(dl);
            y += S(22);

            dirBox = new TextBox();
            dirBox.Text = Setup.DefaultDir;
            dirBox.BorderStyle = BorderStyle.FixedSingle;
            dirBox.BackColor = Color.FromArgb(25, 25, 25);
            dirBox.ForeColor = Fore;
            dirBox.SetBounds(pad, y + S(2), ClientSize.Width - 2 * pad - S(110), dirBox.Height);
            Controls.Add(dirBox);
            browse = MakeButton(Setup.T("Değiştir...", "Browse..."), false);
            browse.SetBounds(ClientSize.Width - pad - S(100), y, S(100), S(30));
            browse.Click += delegate
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog())
                {
                    d.SelectedPath = dirBox.Text;
                    if (d.ShowDialog(this) == DialogResult.OK)
                        dirBox.Text = d.SelectedPath.EndsWith(Setup.DirName, StringComparison.OrdinalIgnoreCase) ? d.SelectedPath : Path.Combine(d.SelectedPath, Setup.DirName);
                }
            };
            Controls.Add(browse);
            y += S(42);

            assoc = MakeCheck(Setup.T("Video ve müzik dosyaları için \"Birlikte aç\" ve \"Varsayılan uygulamalar\" listesine ekle", "Add to \"Open with\" and \"Default apps\" for video and music files"), true, pad, ref y);
            desk = MakeCheck(Setup.T("Masaüstüne kısayol oluştur", "Create a desktop shortcut"), true, pad, ref y);
            thumbs = MakeCheck(Setup.T("MKV ve diğer videolar için Explorer küçük resimleri (Icaros eklentisini kurar)", "Explorer thumbnails for mkv and other videos (installs the Icaros extension)"), true, pad, ref y);
            launch = MakeCheck(Setup.T("Kurulumdan sonra başlat", "Start after setup"), true, pad, ref y);
            launch.Visible = false;

            status = new Label();
            status.ForeColor = Dim;
            status.AutoSize = false;
            status.SetBounds(pad, ClientSize.Height - S(98), ClientSize.Width - 2 * pad, S(22));
            Controls.Add(status);

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = S(62);
            footer.BackColor = Panel;
            Controls.Add(footer);

            install = MakeButton(Setup.InstalledDir != null ? Setup.T("Güncelle", "Update") : Setup.T("Kur", "Install"), true);
            cancel = MakeButton(Setup.T("İptal", "Cancel"), false);
            install.SetBounds(ClientSize.Width - pad - S(220), S(16), S(105), S(32));
            cancel.SetBounds(ClientSize.Width - pad - S(105), S(16), S(105), S(32));
            footer.Controls.Add(install);
            footer.Controls.Add(cancel);
            install.Click += delegate { if (done) Finish(); else StartInstall(); };
            cancel.Click += delegate { Close(); };
            AcceptButton = install;
            CancelButton = cancel;

            Paint += delegate (object s, PaintEventArgs e)
            {
                if (progress < 0) return;
                // a thin accent progress line, Windows 11 style
                Rectangle r = new Rectangle(pad, ClientSize.Height - S(72), ClientSize.Width - 2 * pad, S(4));
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(70, 255, 255, 255))) e.Graphics.FillRectangle(b, r);
                using (SolidBrush b = new SolidBrush(accent)) e.Graphics.FillRectangle(b, r.X, r.Y, r.Width * progress / 100, r.Height);
            };
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Setup.DarkTitle(Handle); }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (working) { e.Cancel = true; return; }
            base.OnFormClosing(e);
        }

        Button MakeButton(string text, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.BackColor = primary ? accent : Color.FromArgb(58, 58, 58);
            b.ForeColor = primary ? ((0.2126 * accent.R + 0.7152 * accent.G + 0.0722 * accent.B) / 255 > 0.5 ? Color.Black : Color.White) : Fore;
            b.FlatAppearance.BorderColor = primary ? accent : Color.FromArgb(75, 75, 75);
            b.FlatAppearance.MouseOverBackColor = primary ? ControlPaint.Light(accent, 0.2f) : Color.FromArgb(72, 72, 72);
            return b;
        }

        CheckBox MakeCheck(string text, bool on, int x, ref int y)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.Checked = on;
            c.AutoSize = true;
            c.FlatStyle = FlatStyle.Flat;
            c.FlatAppearance.CheckedBackColor = accent;
            c.ForeColor = Fore;
            c.Location = new Point(x, y);
            Controls.Add(c);
            y += S(28);
            return c;
        }

        void StartInstall()
        {
            string dir = dirBox.Text.Trim();
            if (dir.Length < 4 || !Path.IsPathRooted(dir))
            {
                MessageBox.Show(this, Setup.T("Geçerli bir klasör seçin.", "Choose a valid folder."), Setup.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!Setup.CloseRunning(false)) return;
            bool a = assoc.Checked, d = desk.Checked, th = thumbs.Checked;
            working = true;
            install.Enabled = cancel.Enabled = browse.Enabled = dirBox.Enabled = assoc.Enabled = desk.Enabled = thumbs.Enabled = false;
            progress = 0;
            Thread t = new Thread(delegate ()
            {
                string err = null;
                try
                {
                    Setup.Install(dir, a, d, th, delegate (int p, string text)
                    {
                        BeginInvoke(new Action(delegate { progress = p; status.Text = text; Invalidate(); }));
                    });
                }
                catch (Exception ex) { err = ex.Message; }
                BeginInvoke(new Action(delegate
                {
                    working = false;
                    if (err != null)
                    {
                        status.Text = Setup.T("Kurulum başarısız: ", "Setup failed: ") + err;
                        status.ForeColor = Color.FromArgb(232, 120, 120);
                        install.Enabled = cancel.Enabled = browse.Enabled = dirBox.Enabled = assoc.Enabled = desk.Enabled = thumbs.Enabled = true;
                        return;
                    }
                    done = true;
                    status.Text = Setup.T("Kurulum tamamlandı.", "Setup finished.") +
                                  (a ? Setup.T("  Varsayılan video oynatıcı ve müzik çalar yapmak için Ayarlar > Uygulamalar > Varsayılan uygulamalar.", "  To make it the default video and music player: Settings > Apps > Default apps.") : "");
                    // the finished window: the two options are gone, "start after setup" takes the first one's place and the message
                    // (two lines) has its own room below it, so nothing is drawn over anything else
                    assoc.Visible = false;
                    desk.Visible = false;
                    thumbs.Visible = false;
                    launch.Location = new Point(assoc.Left, assoc.Top);
                    launch.Visible = true;
                    status.SetBounds(assoc.Left, launch.Bottom + S(12), ClientSize.Width - 2 * assoc.Left, S(44));
                    install.Text = Setup.T("Bitir", "Finish");
                    install.Enabled = true;
                    cancel.Visible = false;
                }));
            });
            t.IsBackground = true;
            t.Start();
        }

        void Finish()
        {
            string exe = Path.Combine(dirBox.Text.Trim(), Setup.ExeName);
            if (launch.Checked)
            {
                // start the player as the normal (not elevated) user through Explorer
                try { Process.Start("explorer.exe", "\"" + exe + "\""); } catch { }
            }
            if (assoc.Checked)
            {
                try { Process.Start("ms-settings:defaultapps?registeredAppMachine=" + Uri.EscapeDataString(Setup.AppName)); }
                catch { try { Process.Start("ms-settings:defaultapps"); } catch { } }
            }
            Close();
        }
    }
}
