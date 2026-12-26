using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    internal static class Program
    {
        public const string Version = "2.0.0";

#if PORTABLE
        public static readonly bool Portable = true;
#else
        public static readonly bool Portable = false;
#endif

        static string dataDir;

        /// <summary>
        /// Logs, shaders and (portable) settings. Installed: %APPDATA%\MedyaOynatici.
        /// Portable: a "MedyaOynatici-Veri" folder next to the program (or %APPDATA% when that folder cannot be written).
        /// </summary>
        public static string DataDir
        {
            get
            {
                if (dataDir != null) return dataDir;
                string app = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MedyaOynatici");
                if (Portable)
                {
                    string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MedyaOynatici-Veri");
                    try
                    {
                        Directory.CreateDirectory(local);
                        string probe = Path.Combine(local, ".yazma-testi");
                        File.WriteAllText(probe, "");
                        File.Delete(probe);
                        dataDir = local;
                        return dataDir;
                    }
                    catch { }
                }
                dataDir = app;
                return dataDir;
            }
        }

        static string Skip(string s)
        {
            s = s.TrimStart();
            if (s.Length == 0) return s;
            int i = 0;
            if (s[0] == '"') { i = 1; while (i < s.Length && s[i] != '"') i++; i++; }
            else { while (i < s.Length && !char.IsWhiteSpace(s[i])) i++; }
            return i >= s.Length ? "" : s.Substring(i).TrimStart();
        }

        /// <summary>
        /// Makes libmpv-2.dll loadable. Installed: it sits next to the program. Portable: it is packed inside the exe and
        /// unpacked once into the data folder; loading it by full path here makes later DllImport calls use that copy.
        /// </summary>
        static bool EnsureEngine()
        {
            // an engine that the program downloaded itself (weekly update check) wins over the built-in one
            string updated = EngineUpdater.PrepareUpdated();
            if (updated != null)
            {
                if (Native.LoadLibrary(updated) != IntPtr.Zero) return true;
                EngineUpdater.Rollback();
            }

            string beside = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, MpvNative.Dll);
            if (File.Exists(beside)) return true;

            Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream("libmpv.gz");
            if (res == null) return false;
            using (res)
            {
                string dir = Path.Combine(DataDir, "motor-" + res.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
                string dll = Path.Combine(dir, MpvNative.Dll);
                if (!File.Exists(dll))
                {
                    Directory.CreateDirectory(dir);
                    string tmp = dll + ".tmp";
                    using (GZipStream gz = new GZipStream(res, CompressionMode.Decompress))
                    using (FileStream fs = File.Create(tmp))
                        gz.CopyTo(fs, 1 << 20);
                    File.Move(tmp, dll);
                    // older unpacked engines of earlier portable versions are not needed any more
                    try
                    {
                        foreach (string d in Directory.GetDirectories(DataDir, "motor-*"))
                            if (!string.Equals(d, dir, StringComparison.OrdinalIgnoreCase)) Directory.Delete(d, true);
                    }
                    catch { }
                }
                return Native.LoadLibrary(dll) != IntPtr.Zero;
            }
        }

        [STAThread]
        static int Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate (object s, System.Threading.ThreadExceptionEventArgs e) { Crash(e.Exception); };
            AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs e) { Crash(e.ExceptionObject as Exception); };

            try
            {
                // everything after the program name (the shell passes the video as "%1")
                string rest = Skip(Environment.CommandLine).Trim();
                if (rest.StartsWith("/waitpid=", StringComparison.OrdinalIgnoreCase))
                {
                    // started by "Restart now" in the About window: wait until the old copy has ended (it saves the settings and
                    // releases the engine DLL), so a freshly downloaded engine can replace the old one
                    string num = rest.Substring(9);
                    int sp = num.IndexOf(' ');
                    if (sp >= 0) num = num.Substring(0, sp);
                    int pid;
                    if (int.TryParse(num, out pid))
                    {
                        try { using (System.Diagnostics.Process old = System.Diagnostics.Process.GetProcessById(pid)) old.WaitForExit(15000); }
                        catch { }
                    }
                    rest = Skip(rest).Trim();
                }

                Settings.Load();
                Theme.Init(Settings.Style);
                ToolStripManager.Renderer = new DarkRenderer();

                // the player engine, and the Vulkan loader that comes with the graphics driver
                bool engineOk;
                try { engineOk = EnsureEngine(); }
                catch (Exception ex) { MpvPlayer.LogPath = Path.Combine(DataDir, "app.log"); MpvPlayer.Log("engine unpack: " + ex.Message); engineOk = false; }
                if (!engineOk)
                {
                    MessageBox.Show(L.T("libmpv-2.dll was not found next to the program.\r\n\r\nReinstall the program or use the portable version."),
                                    Theme.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
                if (!Native.CanLoad("vulkan-1.dll"))
                {
                    MessageBox.Show(L.T("The player engine needs vulkan-1.dll, which comes with your graphics driver, but it was not found.\r\n\r\nUpdate your graphics driver (NVIDIA, AMD or Intel) or install the Vulkan Runtime, then start the player again."),
                                    Theme.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }

                // the file to play
                string path = null;
                if (rest.Length > 0)
                {
                    if (rest[0] == '"') { int j = rest.IndexOf('"', 1); path = j < 0 ? rest.Substring(1) : rest.Substring(1, j - 1); }
                    else path = rest;
                }
                Application.Run(new PlayerForm(path));
                return 0;
            }
            catch (Exception ex)
            {
                Crash(ex);
                return 1;
            }
        }

        static void Crash(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                File.AppendAllText(Path.Combine(DataDir, "errors.log"), DateTime.Now.ToString("s") + "  " + ex + "\r\n\r\n");
            }
            catch { }
            try
            {
                MessageBox.Show(L.T("The program hit an unexpected error:\r\n\r\n") + (ex != null ? ex.Message : "?") +
                                L.T("\r\n\r\nDetails were written to errors.log in the program's data folder."),
                                Theme.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }
}
