using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    /// <summary>
    /// Other programs' global shortcuts must keep working while the player has the focus. A raw keyboard registration
    /// with RIDEV_NOHOTKEYS (made by any library inside this process) turns them off, so it is looked for, logged and
    /// removed. The Ctrl / Alt presses that reach the player are logged too, to see where a lost shortcut goes.
    /// </summary>
    internal static class KeyGuard
    {
        [StructLayout(LayoutKind.Sequential)]
        struct RawDevice { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }

        [DllImport("user32.dll", SetLastError = true)]
        static extern uint GetRegisteredRawInputDevices([Out] RawDevice[] devices, ref uint count, uint size);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterRawInputDevices(RawDevice[] devices, uint count, uint size);

        const uint RIDEV_REMOVE = 0x1, RIDEV_NOHOTKEYS = 0x200;
        static string lastReport;

        public static void Check()
        {
            try
            {
                uint size = (uint)Marshal.SizeOf(typeof(RawDevice)), count = 16;
                RawDevice[] list = new RawDevice[count];
                uint n = GetRegisteredRawInputDevices(list, ref count, size);
                if (n == uint.MaxValue) return;
                string report = "raw input registrations: " + n;
                for (int i = 0; i < n; i++)
                {
                    RawDevice d = list[i];
                    report += "  [page " + d.UsagePage + " usage " + d.Usage + " flags 0x" + d.Flags.ToString("X") + "]";
                    if (d.UsagePage == 1 && d.Usage == 6 && (d.Flags & RIDEV_NOHOTKEYS) != 0)
                    {
                        RawDevice off = d; off.Flags = RIDEV_REMOVE; off.Target = IntPtr.Zero;
                        bool ok = RegisterRawInputDevices(new RawDevice[] { off }, 1, size);
                        MpvPlayer.Log("keyboard registration that blocks global shortcuts found, removed: " + ok);
                    }
                }
                if (report != lastReport) { lastReport = report; MpvPlayer.Log(report); }
            }
            catch (Exception e) { MpvPlayer.Log("key guard: " + e.Message); }
        }

        public static void Note(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if ((keyData & (Keys.Control | Keys.Alt)) == 0 || key == Keys.ControlKey || key == Keys.Menu || key == Keys.ShiftKey) return;
            MpvPlayer.Log("key reached the player: " + keyData);
            Check();
        }
    }

    internal partial class PlayerForm
    {
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            KeyGuard.Check();
        }
    }
}
