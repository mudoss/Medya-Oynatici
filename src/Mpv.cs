using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace VideoPlayerDark
{
    /// <summary>The few libmpv functions we use. Strings are passed as UTF-8 pointers (mpv uses UTF-8 everywhere).</summary>
    internal static class MpvNative
    {
        public const string Dll = "libmpv-2.dll";

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr mpv_create();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int mpv_initialize(IntPtr ctx);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void mpv_terminate_destroy(IntPtr ctx);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int mpv_set_option_string(IntPtr ctx, IntPtr name, IntPtr data);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int mpv_set_property_string(IntPtr ctx, IntPtr name, IntPtr data);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr mpv_get_property_string(IntPtr ctx, IntPtr name);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int mpv_command(IntPtr ctx, IntPtr args);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int mpv_command_async(IntPtr ctx, ulong replyUserdata, IntPtr args);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int mpv_set_property_async(IntPtr ctx, ulong replyUserdata, IntPtr name, int format, IntPtr data);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int mpv_observe_property(IntPtr ctx, ulong replyUserdata, IntPtr name, int format);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr mpv_wait_event(IntPtr ctx, double timeout);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void mpv_wakeup(IntPtr ctx);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void mpv_free(IntPtr data);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr mpv_error_string(int error);
    }

    internal enum MpvEventId
    {
        None = 0, Shutdown = 1, LogMessage = 2, StartFile = 6, EndFile = 7, FileLoaded = 8, ClientMessage = 16,
        VideoReconfig = 17, AudioReconfig = 18, Seek = 20, PlaybackRestart = 21, PropertyChange = 22, QueueOverflow = 24
    }

    // property formats (mpv_format)
    internal static class MpvFormat
    {
        public const int None = 0, String = 1, Flag = 3, Int64 = 4, Double = 5;
    }

    internal sealed class MpvEvent
    {
        public MpvEventId Id;
        public int Error;
        public string Name;          // property name (PropertyChange)
        public int Format;           // MpvFormat of the value; None = "no value"
        public double Number;        // Double / Int64
        public bool Flag;            // Flag
        public string Text;          // String
        public string[] Args;        // ClientMessage: the arguments of "script-message"
        public int Reason;           // EndFile: 0 = eof, 2 = stop, 3 = quit, 4 = error
    }

    /// <summary>
    /// One libmpv player. Events are collected on a background thread and delivered on the thread that created the player
    /// (the UI thread), so handlers can touch controls directly.
    /// </summary>
    internal sealed class MpvPlayer : IDisposable
    {
        IntPtr handle;
        Thread thread;
        volatile bool stopping;
        readonly SynchronizationContext sync;
        long lastTimePosTicks;
        MpvEvent heldTimePos;      // the last position report that the rate limit dropped; sent when no newer event comes

        public event Action<MpvEvent> Event;

        /// <summary>Optional file that receives a line for every failed option/command (to diagnose version differences).</summary>
        public static string LogPath;

        public MpvPlayer()
        {
            sync = SynchronizationContext.Current;
            handle = MpvNative.mpv_create();
            if (handle == IntPtr.Zero) throw new InvalidOperationException("mpv_create failed");
        }

        // ------------------------------------------------------------ helpers

        static IntPtr ToUtf8(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s ?? "");
            IntPtr p = Marshal.AllocHGlobal(b.Length + 1);
            Marshal.Copy(b, 0, p, b.Length);
            Marshal.WriteByte(p, b.Length, 0);
            return p;
        }

        static string FromUtf8(IntPtr p)
        {
            if (p == IntPtr.Zero) return null;
            int n = 0;
            while (Marshal.ReadByte(p, n) != 0) n++;
            byte[] b = new byte[n];
            Marshal.Copy(p, b, 0, n);
            return Encoding.UTF8.GetString(b);
        }

        public static string ErrorText(int code)
        {
            try { return FromUtf8(MpvNative.mpv_error_string(code)) ?? code.ToString(CultureInfo.InvariantCulture); }
            catch { return code.ToString(CultureInfo.InvariantCulture); }
        }

        public static void Log(string line)
        {
            string path = LogPath;
            if (path == null) return;
            try { File.AppendAllText(path, DateTime.Now.ToString("s") + "  " + line + "\r\n"); }
            catch { }
        }

        // ----------------------------------------------------------- options

        public int SetOption(string name, string value)
        {
            IntPtr n = ToUtf8(name), v = ToUtf8(value);
            try
            {
                int r = MpvNative.mpv_set_option_string(handle, n, v);
                if (r < 0) Log("option " + name + "=" + value + " -> " + ErrorText(r));
                return r;
            }
            finally { Marshal.FreeHGlobal(n); Marshal.FreeHGlobal(v); }
        }

        public int Initialize()
        {
            int r = MpvNative.mpv_initialize(handle);
            if (r < 0) { Log("initialize -> " + ErrorText(r)); return r; }
            thread = new Thread(Loop);
            thread.IsBackground = true;
            thread.Name = "mpv events";
            thread.Start();
            return 0;
        }

        // -------------------------------------------------------- properties

        public int SetProperty(string name, string value)
        {
            if (handle == IntPtr.Zero) return -1;
            IntPtr n = ToUtf8(name), v = ToUtf8(value);
            try
            {
                int r = MpvNative.mpv_set_property_string(handle, n, v);
                if (r < 0) Log("property " + name + "=" + value + " -> " + ErrorText(r));
                return r;
            }
            finally { Marshal.FreeHGlobal(n); Marshal.FreeHGlobal(v); }
        }

        /// <summary>Like SetProperty, but returns at once: mpv applies the value on its own thread. Used for settings that make the video
        /// pipeline rebuild (tone mapping, shaders), which would otherwise freeze the window while a slider is dragged.</summary>
        public int SetPropertyAsync(string name, string value)
        {
            if (handle == IntPtr.Zero) return -1;
            IntPtr n = ToUtf8(name), v = ToUtf8(value), box = Marshal.AllocHGlobal(IntPtr.Size);
            try
            {
                Marshal.WriteIntPtr(box, v);                       // MPV_FORMAT_STRING takes a char** (mpv copies the text)
                int r = MpvNative.mpv_set_property_async(handle, 0, n, MpvFormat.String, box);
                if (r < 0) Log("property(async) " + name + "=" + value + " -> " + ErrorText(r));
                return r;
            }
            finally { Marshal.FreeHGlobal(n); Marshal.FreeHGlobal(v); Marshal.FreeHGlobal(box); }
        }

        public string GetString(string name)
        {
            if (handle == IntPtr.Zero) return null;
            IntPtr n = ToUtf8(name);
            try
            {
                IntPtr p = MpvNative.mpv_get_property_string(handle, n);
                if (p == IntPtr.Zero) return null;
                try { return FromUtf8(p); }
                finally { MpvNative.mpv_free(p); }
            }
            finally { Marshal.FreeHGlobal(n); }
        }

        public double GetDouble(string name, double fallback)
        {
            double d;
            string s = GetString(name);
            return s != null && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : fallback;
        }

        public int GetInt(string name, int fallback)
        {
            return (int)Math.Round(GetDouble(name, fallback));
        }

        public bool GetFlag(string name)
        {
            string s = GetString(name);
            return s == "yes" || s == "true" || s == "1";
        }

        public void Observe(string name, int format)
        {
            IntPtr n = ToUtf8(name);
            try { MpvNative.mpv_observe_property(handle, 0, n, format); }
            finally { Marshal.FreeHGlobal(n); }
        }

        // ---------------------------------------------------------- commands

        /// <summary>Sends a command with pre-split arguments (no quoting problems with paths). Returns the mpv error code.</summary>
        public int Command(params string[] args)
        {
            if (handle == IntPtr.Zero || args == null || args.Length == 0) return -1;
            IntPtr[] strings = new IntPtr[args.Length];
            IntPtr array = Marshal.AllocHGlobal(IntPtr.Size * (args.Length + 1));
            try
            {
                for (int i = 0; i < args.Length; i++)
                {
                    strings[i] = ToUtf8(args[i]);
                    Marshal.WriteIntPtr(array, i * IntPtr.Size, strings[i]);
                }
                Marshal.WriteIntPtr(array, args.Length * IntPtr.Size, IntPtr.Zero);   // NULL-terminated
                int r = MpvNative.mpv_command(handle, array);
                if (r < 0) Log("command " + string.Join(" ", args) + " -> " + ErrorText(r));
                return r;
            }
            finally
            {
                for (int i = 0; i < strings.Length; i++) if (strings[i] != IntPtr.Zero) Marshal.FreeHGlobal(strings[i]);
                Marshal.FreeHGlobal(array);
            }
        }

        /// <summary>Like Command, but returns at once (mpv runs it on its own thread).</summary>
        public int CommandAsync(params string[] args)
        {
            if (handle == IntPtr.Zero || args == null || args.Length == 0) return -1;
            IntPtr[] strings = new IntPtr[args.Length];
            IntPtr array = Marshal.AllocHGlobal(IntPtr.Size * (args.Length + 1));
            try
            {
                for (int i = 0; i < args.Length; i++)
                {
                    strings[i] = ToUtf8(args[i]);
                    Marshal.WriteIntPtr(array, i * IntPtr.Size, strings[i]);
                }
                Marshal.WriteIntPtr(array, args.Length * IntPtr.Size, IntPtr.Zero);
                int r = MpvNative.mpv_command_async(handle, 0, array);
                if (r < 0) Log("command(async) " + string.Join(" ", args) + " -> " + ErrorText(r));
                return r;
            }
            finally
            {
                for (int i = 0; i < strings.Length; i++) if (strings[i] != IntPtr.Zero) Marshal.FreeHGlobal(strings[i]);
                Marshal.FreeHGlobal(array);
            }
        }

        // ------------------------------------------------------------ events

        void Post(MpvEvent e)
        {
            Action<MpvEvent> h = Event;
            if (h == null) return;
            if (sync != null) sync.Post(delegate { Action<MpvEvent> h2 = Event; if (h2 != null && !stopping) h2(e); }, null);
            else h(e);
        }

        void Loop()
        {
            while (!stopping)
            {
                IntPtr ev = IntPtr.Zero;
                try { ev = MpvNative.mpv_wait_event(handle, heldTimePos != null ? 0.05 : 0.5); }
                catch (Exception ex) { Log("wait_event: " + ex.Message); break; }

                int id = Marshal.ReadInt32(ev, 0);
                if (id == 0)                                 // timeout
                {
                    // a paused video reports no more positions after a seek: the dropped last one must still reach the bar
                    if (heldTimePos != null) { MpvEvent held = heldTimePos; heldTimePos = null; Post(held); }
                    continue;
                }
                MpvEvent e = new MpvEvent();
                e.Id = (MpvEventId)id;
                e.Error = Marshal.ReadInt32(ev, 4);
                IntPtr data = Marshal.ReadIntPtr(ev, 16);    // after: id(4) error(4) reply_userdata(8)

                switch (e.Id)
                {
                    case MpvEventId.PropertyChange:
                        ParseProperty(e, data);
                        if (e.Name == "time-pos")             // arrives for every video frame; the bar needs ~12 per second
                        {
                            long now = DateTime.UtcNow.Ticks;
                            if (now - lastTimePosTicks < 800000L) { heldTimePos = e; continue; }
                            lastTimePosTicks = now;
                            heldTimePos = null;
                        }
                        break;
                    case MpvEventId.ClientMessage:
                        ParseMessage(e, data);
                        break;
                    case MpvEventId.EndFile:
                        if (data != IntPtr.Zero) e.Reason = Marshal.ReadInt32(data, 0);
                        break;
                }
                Post(e);
                if (e.Id == MpvEventId.Shutdown) break;
            }
        }

        static void ParseProperty(MpvEvent e, IntPtr data)
        {
            if (data == IntPtr.Zero) return;
            // mpv_event_property { char *name; mpv_format format; void *data; }
            e.Name = FromUtf8(Marshal.ReadIntPtr(data, 0));
            e.Format = Marshal.ReadInt32(data, IntPtr.Size);
            IntPtr value = Marshal.ReadIntPtr(data, IntPtr.Size * 2);
            if (value == IntPtr.Zero) { e.Format = MpvFormat.None; return; }
            switch (e.Format)
            {
                case MpvFormat.Double:
                    e.Number = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(value));
                    break;
                case MpvFormat.Int64:
                    e.Number = Marshal.ReadInt64(value);
                    break;
                case MpvFormat.Flag:
                    e.Flag = Marshal.ReadInt32(value) != 0;
                    break;
                case MpvFormat.String:
                    e.Text = FromUtf8(Marshal.ReadIntPtr(value));
                    break;
            }
        }

        static void ParseMessage(MpvEvent e, IntPtr data)
        {
            if (data == IntPtr.Zero) { e.Args = new string[0]; return; }
            // mpv_event_client_message { int num_args; const char **args; }
            int n = Marshal.ReadInt32(data, 0);
            IntPtr args = Marshal.ReadIntPtr(data, IntPtr.Size);
            e.Args = new string[Math.Max(0, n)];
            for (int i = 0; i < n; i++) e.Args[i] = FromUtf8(Marshal.ReadIntPtr(args, i * IntPtr.Size));
        }

        public void Dispose()
        {
            if (handle == IntPtr.Zero) return;
            stopping = true;
            try { MpvNative.mpv_wakeup(handle); } catch { }
            if (thread != null && thread.IsAlive) thread.Join(2000);
            IntPtr h = handle;
            handle = IntPtr.Zero;
            try { MpvNative.mpv_terminate_destroy(h); } catch { }
        }
    }
}
