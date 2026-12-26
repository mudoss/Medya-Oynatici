using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    /// <summary>
    /// The play / pause, next and previous keys of keyboards and of headsets (a Bluetooth headset's main button arrives as
    /// "play / pause"). Browsers answer them through Windows' media session; this player registers them as global hot keys
    /// instead, so they work while another window is in front too. A hidden message-only window owns the hot keys, so they
    /// survive the player window being re-created. They are registered only while a video or song is loaded (see
    /// PlayerForm.UpdateMediaKeys): with nothing loaded the keys stay free for other programs.
    /// </summary>
    internal sealed class MediaKeys : NativeWindow, IDisposable
    {
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);

        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        const int WM_HOTKEY = 0x0312;
        const uint MOD_NOREPEAT = 0x4000;
        const uint VK_MEDIA_NEXT_TRACK = 0xB0, VK_MEDIA_PREV_TRACK = 0xB1, VK_MEDIA_PLAY_PAUSE = 0xB3;
        const int IdPlayPause = 0x4D01, IdNext = 0x4D02, IdPrev = 0x4D03;

        public event Action PlayPause, Next, Previous;
        bool active;

        public MediaKeys()
        {
            CreateParams cp = new CreateParams();
            cp.Parent = new IntPtr(-3);      // HWND_MESSAGE: a window that is never shown
            CreateHandle(cp);
        }

        /// <summary>True while the keys are registered.</summary>
        public bool Active
        {
            get { return active; }
            set
            {
                if (value == active || Handle == IntPtr.Zero) return;
                if (value)
                {
                    Reg(IdPlayPause, VK_MEDIA_PLAY_PAUSE, "play / pause");
                    Reg(IdNext, VK_MEDIA_NEXT_TRACK, "next");
                    Reg(IdPrev, VK_MEDIA_PREV_TRACK, "previous");
                }
                else
                {
                    UnregisterHotKey(Handle, IdPlayPause);
                    UnregisterHotKey(Handle, IdNext);
                    UnregisterHotKey(Handle, IdPrev);
                }
                active = value;
            }
        }

        void Reg(int id, uint vk, string name)
        {
            if (!RegisterHotKey(Handle, id, MOD_NOREPEAT, vk))
                MpvPlayer.Log("media key " + name + " could not be registered (error " + Marshal.GetLastWin32Error() + "); another program may own it");
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                Action a = id == IdPlayPause ? PlayPause : id == IdNext ? Next : id == IdPrev ? Previous : null;
                if (a != null) a();
                return;
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            Active = false;
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }
}
