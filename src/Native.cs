using System;
using System.Runtime.InteropServices;

namespace VideoPlayerDark
{
    internal static class Native
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        public static extern IntPtr SetFocus(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern uint GetDpiForWindow(IntPtr hwnd);

        /// <summary>The time (ms) of the message being handled; a message caused by a mouse press has the press's time.</summary>
        [DllImport("user32.dll")]
        public static extern int GetMessageTime();

        /// <summary>The DPI of the monitor the window is on (96 = 100 %); 0 where Windows cannot tell (before Windows 10 1607).</summary>
        public static int WindowDpi(IntPtr hwnd)
        {
            try { return (int)GetDpiForWindow(hwnd); } catch { return 0; }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);

        [DllImport("user32.dll")]
        public static extern bool MoveWindow(IntPtr hWnd, int x, int y, int w, int h, bool repaint);

        [DllImport("user32.dll")]
        public static extern bool EnableWindow(IntPtr hWnd, bool enable);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int cmd);   // 0 = SW_HIDE, 8 = SW_SHOWNA

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        public static extern int StrCmpLogicalW(string a, string b);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr LoadLibrary(string name);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        /// <summary>Dark scroll bars for lists (Windows 10 1809+; ignored elsewhere).</summary>
        public static void DarkScrollbars(IntPtr hwnd)
        {
            try { SetWindowTheme(hwnd, "DarkMode_Explorer", null); } catch { }
        }

        [DllImport("kernel32.dll")]
        static extern bool FreeLibrary(IntPtr module);

        /// <summary>True if the named DLL can be loaded (searched like any dependency: app folder, then system folders).</summary>
        public static bool CanLoad(string dll)
        {
            try
            {
                IntPtr h = LoadLibrary(dll);
                if (h == IntPtr.Zero) return false;
                FreeLibrary(h);
                return true;
            }
            catch { return false; }
        }

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr w, IntPtr l);

        [DllImport("user32.dll")]
        static extern bool RedrawWindow(IntPtr hWnd, IntPtr rect, IntPtr rgn, uint flags);

        [DllImport("gdi32.dll")]
        static extern IntPtr GetStockObject(int obj);

        [DllImport("user32.dll", EntryPoint = "SetClassLongPtrW")]
        static extern IntPtr SetClassLongPtr64(IntPtr hWnd, int index, IntPtr value);

        [DllImport("user32.dll", EntryPoint = "SetClassLongW")]
        static extern int SetClassLong32(IntPtr hWnd, int index, int value);

        /// <summary>Makes the window class's background brush black (GCL_HBRBACKGROUND = BLACK_BRUSH), so a window never shows the
        /// default white brush in a part that has just been exposed and not painted yet (for example while the edge is dragged).</summary>
        public static void BlackClassBrush(IntPtr hwnd)
        {
            try
            {
                IntPtr br = GetStockObject(4);   // BLACK_BRUSH
                if (IntPtr.Size == 8) SetClassLongPtr64(hwnd, -10, br);
                else SetClassLong32(hwnd, -10, br.ToInt32());
            }
            catch { }
        }

        /// <summary>Same as BlackClassBrush, with a colour of our choice: a control that paints itself (and does not erase its
        /// background) shows this colour, not the default white, in the moment before its first paint.</summary>
        public static void ClassBrush(IntPtr hwnd, System.Drawing.Color c)
        {
            try
            {
                IntPtr br = CreateSolidBrush(c.R | (c.G << 8) | (c.B << 16));
                if (IntPtr.Size == 8) SetClassLongPtr64(hwnd, -10, br);
                else SetClassLong32(hwnd, -10, br.ToInt32());
            }
            catch { }
        }

        [DllImport("user32.dll")]
        static extern int FillRect(IntPtr hdc, ref RECT rect, IntPtr brush);

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateSolidBrush(int colorRef);

        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr obj);

        /// <summary>TEMPORARY diagnosis build: true = the window layers are painted in colours (form red, video panel green)
        /// instead of black, to see which layer shows when the edge is dragged.</summary>
        public const bool Diag = false;

        public static bool EraseColor(IntPtr hwnd, IntPtr hdc, int r, int g, int b)
        {
            try
            {
                RECT rc;
                if (!GetClientRect(hwnd, out rc)) return false;
                IntPtr br = CreateSolidBrush(r | (g << 8) | (b << 16));
                FillRect(hdc, ref rc, br);
                DeleteObject(br);
                return true;
            }
            catch { return false; }
        }

        [DllImport("user32.dll")]
        static extern bool GetClientRect(IntPtr hWnd, out RECT rect);

        struct RECT { public int Left, Top, Right, Bottom; }

        /// <summary>Answers WM_ERASEBKGND by filling the whole client area black right away (no wait for WM_PAINT).</summary>
        public static bool EraseBlack(IntPtr hwnd, IntPtr hdc)
        {
            try
            {
                RECT r;
                if (!GetClientRect(hwnd, out r)) return false;
                FillRect(hdc, ref r, GetStockObject(4));
                return true;
            }
            catch { return false; }
        }

        public static void SetRedraw(IntPtr hwnd, bool on) { try { SendMessage(hwnd, 0x000B /* WM_SETREDRAW */, (IntPtr)(on ? 1 : 0), IntPtr.Zero); } catch { } }

        public static void RedrawAll(IntPtr hwnd)
        {
            // RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW
            try { RedrawWindow(hwnd, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0004 | 0x0400 | 0x0080 | 0x0100); } catch { }
        }

        /// <summary>Windows's own minimise / maximise / restore / open animations of the window on (the default) or off
        /// (DWMWA_TRANSITIONS_FORCEDISABLED). Off only while the player itself changes the window (full screen).</summary>
        public static void Transitions(IntPtr hwnd, bool on)
        {
            try { int v = on ? 0 : 1; DwmSetWindowAttribute(hwnd, 3, ref v, 4); } catch { }
        }

        /// <summary>Hides / shows a window of ours without changing it (DWMWA_CLOAK): it keeps being drawn in the background, so
        /// when it appears its content is already there. Used against the white flash while the window opens and closes.</summary>
        [DllImport("dwmapi.dll")]
        static extern int DwmFlush();

        /// <summary>Waits until the desktop compositor has drawn what has been changed so far (what is shown / hidden now is
        /// really on the screen when this returns).</summary>
        public static void FlushDwm() { try { DwmFlush(); } catch { } }

        public static void Cloak(IntPtr hwnd, bool on)
        {
            try { int v = on ? 1 : 0; DwmSetWindowAttribute(hwnd, 13, ref v, 4); } catch { }
        }

        /// <summary>Dark title bar (Windows 10 1809+).</summary>
        public static void DarkTitleBar(IntPtr hwnd)
        {
            try
            {
                int v = 1;
                if (DwmSetWindowAttribute(hwnd, 20, ref v, 4) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref v, 4);
            }
            catch { }
        }

        [DllImport("user32.dll")]
        static extern bool ReleaseCapture();

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        static extern int GetWindowLong32(IntPtr hWnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        static extern int SetWindowLong32(IntPtr hWnd, int index, int value);

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        /// <summary>Moves / sizes a window that belongs to another thread WITHOUT waiting for that thread (SWP_ASYNCWINDOWPOS): the
        /// request is posted to the window's own thread. MoveWindow waits for it, and when the thread is busy drawing (the engine
        /// at every step of a window edge being dragged) the whole player waits with it.</summary>
        public static void MoveWindowAsync(IntPtr hwnd, int x, int y, int w, int h)
        {
            // SWP_NOZORDER 0x0004 | SWP_NOACTIVATE 0x0010 | SWP_NOOWNERZORDER 0x0200 | SWP_ASYNCWINDOWPOS 0x4000
            SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h, 0x0004 | 0x0010 | 0x0200 | 0x4000);
        }

        /// <summary>Hides / shows the title bar. The thin sizing frame stays, so a window without a title bar can still be resized
        /// at its edges (moving it is done by the player itself, by dragging the picture).</summary>
        public static void SetCaption(IntPtr hwnd, bool on)
        {
            try
            {
                const int GWL_STYLE = -16, WS_CAPTION = 0x00C00000;
                int style = GetWindowLong32(hwnd, GWL_STYLE);
                int wanted = on ? (style | WS_CAPTION) : (style & ~WS_CAPTION);
                if (wanted == style) return;
                SetWindowLong32(hwnd, GWL_STYLE, wanted);
                // SWP_NOSIZE | SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED: the frame is recalculated, nothing else
                SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020);
            }
            catch { }
        }

        /// <summary>Starts moving the window with the mouse, as if its title bar had been pressed (ends when the button is released).</summary>
        public static void DragMove(IntPtr hwnd)
        {
            try
            {
                ReleaseCapture();
                SendMessage(hwnd, 0x00A1 /* WM_NCLBUTTONDOWN */, (IntPtr)2 /* HTCAPTION */, IntPtr.Zero);
            }
            catch { }
        }

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int ellipseW, int ellipseH);

        [DllImport("user32.dll")]
        static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

        /// <summary>
        /// Clips a window to a rounded rectangle (radius in pixels). Used for the menus: DWM does not round the corners of
        /// those popup windows, so the corners stayed square.
        /// </summary>
        public static void RoundRegion(IntPtr hwnd, int width, int height, int radius)
        {
            try
            {
                if (width <= 0 || height <= 0) return;
                IntPtr rgn = CreateRoundRectRgn(0, 0, width + 1, height + 1, radius * 2, radius * 2);
                SetWindowRgn(hwnd, rgn, true);     // the system owns the region from here on
            }
            catch { }
        }

        /// <summary>Rounded (Windows 11) or square popup/window corners through DWM; ignored on Windows 10.</summary>
        public static void RoundCorners(IntPtr hwnd, bool round)
        {
            try
            {
                int v = round ? 2 : 1;   // DWMWCP_ROUND / DWMWCP_DONOTROUND
                DwmSetWindowAttribute(hwnd, 33, ref v, 4);
            }
            catch { }
        }
    }
}
