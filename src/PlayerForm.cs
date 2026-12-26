using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    /// <summary>The panel mpv draws into. It paints nothing itself.</summary>
    /// <summary>A layer over the engine's video window that shows the last picture while a new file loads. The engine's window
    /// itself is not touched (no hiding, no showing again, which is where the flicker came from): its black moment between two
    /// files happens under this layer, and the layer goes away once the new picture is there.</summary>
    internal class FreezeLayer : Control
    {
        Bitmap pic;

        public FreezeLayer()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            BackColor = Color.Black;
            Visible = false;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.BlackClassBrush(Handle);
        }

        public void ShowPicture(Bitmap b)
        {
            Bitmap old = pic;
            pic = b;
            if (old != null) old.Dispose();
            Visible = true;
            BringToFront();      // above the engine's window (it was created after this layer)
            Invalidate();
            Update();
        }

        public void Release()
        {
            Visible = false;
            Bitmap old = pic;
            pic = null;
            if (old != null) old.Dispose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Bitmap f = pic;
            if (f == null) { g.Clear(Color.Black); return; }
            try
            {
                double sc = Math.Min((double)ClientSize.Width / f.Width, (double)ClientSize.Height / f.Height);
                int w = Math.Max(1, (int)Math.Round(f.Width * sc)), h = Math.Max(1, (int)Math.Round(f.Height * sc));
                int x = (ClientSize.Width - w) / 2, y = (ClientSize.Height - h) / 2;
                // only the free strips are painted black (the picture itself is not painted over: no flicker)
                if (y > 0) { g.FillRectangle(Brushes.Black, 0, 0, ClientSize.Width, y); g.FillRectangle(Brushes.Black, 0, y + h, ClientSize.Width, ClientSize.Height - y - h); }
                if (x > 0) { g.FillRectangle(Brushes.Black, 0, y, x, h); g.FillRectangle(Brushes.Black, x + w, y, ClientSize.Width - x - w, h); }
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                g.DrawImage(f, x, y, w, h);
            }
            catch { }
        }
    }

    internal class VideoHost : Panel
    {
        public VideoHost()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Black;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style |= 0x02000000 | 0x04000000;   // WS_CLIPCHILDREN | WS_CLIPSIBLINGS
                return cp;
            }
        }

        // The panel itself is always black. (It used to paint nothing at all, so the area the video window had just left
        // showed leftover pixels, which looked like a white flash while resizing.) The engine's own window is a child with
        // WS_CLIPCHILDREN, so painting black here never draws over the picture and cannot flicker.
        // While the engine's video window is hidden (size change, a new file loading) the last picture is shown here instead of
        // a black panel: no black flicker, and it is still our own painting (nothing white can show).
        Bitmap freeze;
        public void SetFreeze(Bitmap b)
        {
            Bitmap old = freeze;
            freeze = b;
            if (IsHandleCreated) Invalidate();
            if (old != null) old.Dispose();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Native.Diag ? Color.Lime : Color.Black);
            Bitmap f = freeze;
            if (f == null || Native.Diag) return;
            try
            {
                double sc = Math.Min((double)ClientSize.Width / f.Width, (double)ClientSize.Height / f.Height);   // the picture keeps its shape
                int w = Math.Max(1, (int)Math.Round(f.Width * sc)), h = Math.Max(1, (int)Math.Round(f.Height * sc));
                e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                e.Graphics.DrawImage(f, (ClientSize.Width - w) / 2, (ClientSize.Height - h) / 2, w, h);
            }
            catch { }
        }
        protected override void OnPaint(PaintEventArgs e) { }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.BlackClassBrush(Handle);
        }

        // Newly exposed parts (the window edge being dragged) are erased black immediately, not left unpainted (white)
        // until the next WM_PAINT arrives.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0014)   // WM_ERASEBKGND
            {
                if (Native.Diag ? Native.EraseColor(Handle, m.WParam, 0, 255, 0) : Native.EraseBlack(Handle, m.WParam)) { m.Result = (IntPtr)1; return; }
            }
            base.WndProc(ref m);
        }
    }

    /// <summary>
    /// A plain black window laid over the player while it changes its frame (full screen, view presets). The player window is
    /// not shown during such a change (an old-style frame was drawn for a moment otherwise); this black window takes its place
    /// instead of what is behind it showing through.
    /// </summary>
    sealed class CoverForm : Form
    {
        public CoverForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
            TopMost = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        Bitmap snap;
        Rectangle picRect = Rectangle.Empty;   // where the picture goes, in screen coordinates (empty: the whole cover)

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Color.Black);
            Bitmap f = snap;
            if (f == null) return;
            try
            {
                Rectangle t = picRect.IsEmpty ? ClientRectangle : new Rectangle(picRect.X - Bounds.X, picRect.Y - Bounds.Y, picRect.Width, picRect.Height);
                double sc = Math.Min((double)t.Width / f.Width, (double)t.Height / f.Height);   // the picture keeps its shape
                int w = Math.Max(1, (int)Math.Round(f.Width * sc)), h = Math.Max(1, (int)Math.Round(f.Height * sc));
                e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                e.Graphics.DrawImage(f, t.X + (t.Width - w) / 2, t.Y + (t.Height - h) / 2, w, h);
            }
            catch { }
        }

        /// <summary>The picture is moved to its final place (screen coordinates) while the window is still hidden.</summary>
        public void Retarget(Rectangle screenRect)
        {
            picRect = screenRect;
            Invalidate();
            Update();
            Native.FlushDwm();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080;   // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.Transitions(Handle, false);             // no fading in or out
            Native.RoundCorners(Handle, false);
            Native.BlackClassBrush(Handle);
        }

        /// <summary>Covers the area and returns once the cover is really on the screen.</summary>
        public void Cover(Rectangle area) { Cover(area, null); }

        /// <summary>snap: a picture of the window as it was (instead of a black cover), so the change is not seen as a black moment.</summary>
        public void Cover(Rectangle area, Bitmap picture) { Cover(area, picture, Rectangle.Empty); }

        public void Cover(Rectangle area, Bitmap picture, Rectangle pictureRect)
        {
            Bitmap old = snap;
            snap = picture;
            picRect = pictureRect;
            if (old != null) old.Dispose();
            Bounds = area;
            if (!Visible) Show();
            Invalidate();
            Refresh();
            Native.FlushDwm();
        }

        public void Uncover() { if (Visible) Hide(); }
    }

    /// <summary>
    /// A window laid over the video that catches the mouse (and dropped files). The video surface belongs to the player engine
    /// and never reports mouse input to us, so this nearly invisible (1 % opaque) window receives the double-click, right-click,
    /// movement, wheel and drag-and-drop instead. It never takes the keyboard focus.
    /// </summary>
    internal class InputOverlay : Form
    {
        public event Action DoubleClicked, RightClicked, Moved, DragWindow;
        public event Action<bool> SideButton;      // mouse side buttons: false = back (M4), true = forward (M5)
        public event Action<int> Wheel;
        Cursor blank;
        Point lastScreenPos = new Point(int.MinValue, int.MinValue);

        public InputOverlay(Form owner)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
            Opacity = 0.01;
            Owner = owner;
            AllowDrop = true;
            SetStyle(ControlStyles.Selectable, false);   // a click must not move the keyboard focus to this window
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080;   // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }

        // A click on this window used to activate it for a moment (the player window's title bar went inactive) and the
        // player window was activated again right after: that was the title bar blinking on every click. The click is
        // delivered as usual, but the window is never activated by it.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0021) { m.Result = (IntPtr)3; return; }   // WM_MOUSEACTIVATE -> MA_NOACTIVATE
            base.WndProc(ref m);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle, false);
        }

        DateTime lastDown = DateTime.MinValue;
        Point lastDownAt;
        bool leftDown;
        Point downScreen;

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.XButton1 || e.Button == MouseButtons.XButton2)
            {
                if (SideButton != null) SideButton(e.Button == MouseButtons.XButton2);
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                leftDown = true;
                downScreen = Control.MousePosition;
                // double-click detection done here (two quick presses close together) instead of relying on the form's own
                DateTime now = DateTime.UtcNow;
                Size dc = SystemInformation.DoubleClickSize;
                bool close = Math.Abs(e.X - lastDownAt.X) <= Math.Max(4, dc.Width / 2) && Math.Abs(e.Y - lastDownAt.Y) <= Math.Max(4, dc.Height / 2);
                if (close && (now - lastDown).TotalMilliseconds <= Math.Max(250, SystemInformation.DoubleClickTime))
                {
                    lastDown = DateTime.MinValue;
                    if (DoubleClicked != null) DoubleClicked();
                }
                else { lastDown = now; lastDownAt = e.Location; }
            }
            // keyboard keeps going to the player window; no call when it is already the active one (a needless
            // activation made its title bar blink on every click)
            if (Owner != null && Form.ActiveForm != Owner) Owner.Activate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) leftDown = false;
            if (e.Button == MouseButtons.Right && RightClicked != null) RightClicked();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (leftDown)
            {
                // the left button is held and the pointer moved a few pixels: the player moves the window
                Point q = Control.MousePosition;
                Size ds = SystemInformation.DragSize;
                if ((Control.MouseButtons & MouseButtons.Left) == 0) leftDown = false;
                else if (Math.Abs(q.X - downScreen.X) >= Math.Max(Theme.S(6), ds.Width) || Math.Abs(q.Y - downScreen.Y) >= Math.Max(Theme.S(6), ds.Height))
                {
                    leftDown = false;
                    lastDown = DateTime.MinValue;       // a drag is not the first half of a double click
                    if (DragWindow != null) DragWindow();
                    return;
                }
            }
            // Windows also sends WM_MOUSEMOVE when a window under the pointer is shown or hidden, or the cursor changes,
            // without the mouse having moved. Reacting to those made the full screen bar hide, reappear, hide... (flicker).
            Point p = Control.MousePosition;
            if (p == lastScreenPos) return;
            bool first = lastScreenPos.X == int.MinValue;
            lastScreenPos = p;
            if (!first && Moved != null) Moved();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Wheel != null) Wheel(e.Delta);
        }

        public void HideCursor(bool hide)
        {
            if (!hide) { Cursor = Cursors.Default; return; }
            if (blank == null)
            {
                using (Bitmap b = new Bitmap(32, 32))
                    blank = new Cursor(b.GetHicon());
            }
            Cursor = blank;
        }
    }

    /// <summary>
    /// In full screen the control bar lives in this window along the bottom edge of the screen (a separate window, because a native
    /// video surface always paints over WinForms controls placed on top of it). It never takes the keyboard focus.
    /// </summary>
    internal class BarOverlay : Form
    {
        public BarOverlay(Form owner)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Theme.BarBack;
            Owner = owner;
            AllowDrop = true;
            SetStyle(ControlStyles.Selectable, false);
        }

        bool erasedOnce;

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080;   // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0021) { m.Result = (IntPtr)3; return; }   // WM_MOUSEACTIVATE -> MA_NOACTIVATE
            if (m.Msg == 0x0014 && !erasedOnce)                       // WM_ERASEBKGND: the bar's colour at once the first time, never white
            {
                erasedOnce = true;
                Color c = Theme.BarBack;
                if (Native.EraseColor(Handle, m.WParam, c.R, c.G, c.B)) { m.Result = (IntPtr)1; return; }
            }
            base.WndProc(ref m);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle, false);
            Native.ClassBrush(Handle, Theme.BarBack);
            Native.Transitions(Handle, false);   // no fade while it is shown / hidden: it showed as a ghost bar while the window changes
        }

        public void Attach(PlayerBar bar, Rectangle screen)
        {
            int h = bar.PreferredHeight;
            Bounds = new Rectangle(screen.X, screen.Bottom - h, screen.Width, h);   // the full width, like in a window
            bar.Dock = DockStyle.Fill;
            Controls.Add(bar);
        }

        public void Detach(PlayerBar bar)
        {
            Hide();
            Controls.Remove(bar);
        }
    }

    internal partial class PlayerForm : DarkForm
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static readonly string[] VideoExt = {
            ".mp4", ".m4v", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".flv", ".f4v", ".ts", ".m2ts", ".mts", ".mpg", ".mpeg",
            ".vob", ".3gp", ".3g2", ".ogv", ".ogm", ".divx", ".asf", ".rm", ".rmvb", ".mxf", ".wtv", ".dvr-ms"
        };
        public static readonly string[] AudioExt = {
            ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".oga", ".opus", ".wma", ".ape", ".aiff", ".aif", ".mka", ".wv", ".mpc",
            ".ac3", ".dts", ".mp2", ".alac"
        };
        public static readonly string[] SubExt = { ".srt", ".ass", ".ssa", ".sub", ".vtt", ".sup", ".idx" };

        readonly VideoHost host;
        readonly PlayerBar bar;
        readonly System.Windows.Forms.Timer hideTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer durGoneTimer = new System.Windows.Forms.Timer();   // clears the time only if the engine really has none
        readonly string startPath;
        BarOverlay overlay;
        InputOverlay input;
        readonly System.Windows.Forms.Timer childTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer showTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer revealTimer = new System.Windows.Forms.Timer();   // opens the window once its first picture is ready
        readonly System.Windows.Forms.Timer coverTimer = new System.Windows.Forms.Timer();    // the picture size of a new file, once it has settled
        readonly System.Windows.Forms.Timer pxTimer = new System.Windows.Forms.Timer();       // re-applies the pixel-sized outline / shadow after the window size has settled
        readonly System.Windows.Forms.Timer warmTimer = new System.Windows.Forms.Timer();     // one hidden resize of the video window before that
        bool revealed;
        FormWindowState lastState;
        MpvPlayer mpv;
        IntPtr child = IntPtr.Zero;

        bool full;
        FormWindowState prevState;
        FormBorderStyle prevBorder;
        Rectangle prevBounds;
        DateTime lastMove = DateTime.UtcNow;
        Point lastCursor;

        // video state
        int rotation;
        bool flipH, flipV, sharpen;
        string scaleMode = "fit";
        string aspect = "-1";
        int playlistPos = -1, playlistCount;

        internal MpvPlayer Mpv { get { return mpv; } }
        internal int MenusShown;                                   // counters used by the automated tests
        internal bool IsFullscreen { get { return full; } }

        public PlayerForm(string path)
        {
            startPath = path;
            BackColor = Native.Diag ? Color.Red : Color.Black;   // the video area is black; no grey or white can show while the size changes
            Text = Theme.AppName;
            ClientSize = new Size(Theme.S(1100), Theme.S(680));
            MinimumSize = new Size(Theme.S(340), Theme.S(240));
            AllowDrop = true;
            KeyPreview = true;

            host = new VideoHost();
            host.Dock = DockStyle.Fill;
            host.AllowDrop = true;
            host.Resize += delegate { FixChild(); };
            Controls.Add(host);

            bar = new PlayerBar();
            bar.Dock = DockStyle.Bottom;
            bar.Height = bar.PreferredHeight;
            bar.AllowDrop = true;
            bar.Command += OnBarCommand;
            bar.SideButton += OnSideButton;
            bar.SeekRequested += OnBarSeek;
            bar.VolumeRequested += delegate (int v) { if (mpv != null) { mpv.SetProperty("volume", v.ToString(Inv)); if (bar.Muted) mpv.SetProperty("mute", "no"); } };
            Controls.Add(bar);

            WireDrop(this); WireDrop(host); WireDrop(bar);

            loadGuard.Interval = 4000;
            loadGuard.Tick += delegate { loadGuard.Stop(); EndLoadCover(); };
            unfreezeTimer.Tick += delegate { unfreezeTimer.Stop(); if (freezeLayer != null) freezeLayer.Release(); };
            freezeTimer.Interval = 250;
            freezeTimer.Tick += delegate { freezeTimer.Stop(); if (!childHidden) host.SetFreeze(null); };
            durGoneTimer.Interval = 1500;
            durGoneTimer.Tick += delegate
            {
                durGoneTimer.Stop();
                if (mpv == null || mpv.GetDouble("duration", 0) > 0) return;
                bar.Duration = 0; bar.HasMedia = false; bar.UpdatePosition(0); bar.Invalidate();
                UpdateMediaKeys();
            };
            hideTimer.Interval = 300;
            hideTimer.Tick += delegate { HideOverlayWhenIdle(); };

            childTimer.Interval = 250;
            childTimer.Tick += delegate { FindChild(); };

            showTimer.Interval = 400;
            showTimer.Tick += delegate { showTimer.Stop(); ShowChild(); };
            lastState = WindowState;

            sharpen = Settings.Sharpen;
            bar.SharpenOn = sharpen;
            ApplyPlacement();
            Load += delegate { InitMpv(); };
            revealTimer.Interval = 1500;   // the latest the window opens, if the steps below do not finish
            revealTimer.Tick += delegate { Reveal(); };
            fadeTimer.Interval = 15;
            fadeTimer.Tick += delegate
            {
                double o = Opacity + 0.12;
                if (o >= 1.0) { Opacity = 1.0; fadeTimer.Stop(); } else Opacity = o;
            };
            coverTimer.Interval = 120;
            coverTimer.Tick += delegate { coverTimer.Stop(); ApplyCoverMode(); };
            warmTimer.Interval = 150;
            warmTimer.Tick += delegate
            {
                warmTimer.Stop();
                // the engine's video window is not there yet: look again shortly (at most about 1.2 s; the window opens anyway then)
                // a file is opening: wait for its first picture, so the one hide / show of the video window is not seen as a flicker
                if (child == IntPtr.Zero && warmTries++ < 8) { warmTimer.Interval = 150; warmTimer.Start(); return; }
                // a picture is already showing: the hide / show would be seen, so it is not done at all
                if (firstFrameSeen) { warmDone = true; return; }
                WarmUpChild();
            };
            pxTimer.Interval = 150;
            pxTimer.Tick += delegate { pxTimer.Stop(); ApplyPxLook(); };
            Shown += delegate { SetupInput(); if (!revealed) { revealTimer.Start(); warmTimer.Start(); } };
            LocationChanged += delegate { HideInputWhileSizing(); PositionInput(); };
            SizeChanged += delegate
            {
                long probe0 = System.Diagnostics.Stopwatch.GetTimestamp();
                try { SizeChangedBody(); } finally { if (sizing) { long dt = System.Diagnostics.Stopwatch.GetTimestamp() - probe0; rsSteps++; rsTicks += dt; if (dt > rsMaxTicks) rsMaxTicks = dt; } }
            };
            host.SizeChanged += delegate { PositionInput(); };
        }

        // ---- measuring a window edge drag (summary in app.log when it ends): where does the time go?
        int rsSteps; long rsTicks, rsMaxTicks, rsStartPaintTicks, rsStartPaintMax; int rsStartPaints;
        double rsDropped, rsDelayed;
        // ---- playback statistics (app.log): every 5 s while a file plays, for the first ten minutes after it was opened.
        // Shows where a stutter comes from: dropped / delayed frames, A/V offset, process CPU use, and how late this timer
        // fired ("ui lag" = the program's own window thread was blocked for that long).
        readonly System.Windows.Forms.Timer statsTimer = new System.Windows.Forms.Timer();
        int statsLoadedAt = Environment.TickCount, statsLastTick = Environment.TickCount;
        TimeSpan statsLastCpu = TimeSpan.Zero;
        double stVoDrop, stDecDrop, stDelayed, stMistimed;

        void LogPlaybackStats()
        {
            try
            {
                int now = Environment.TickCount;
                int wall = unchecked(now - statsLastTick);
                statsLastTick = now;
                if (mpv == null || IsDisposed) return;
                if (string.IsNullOrEmpty(mpv.GetString("path")) || mpv.GetFlag("pause")) return;
                if (unchecked(now - statsLoadedAt) > 600000) return;
                TimeSpan cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
                double cpuPct = statsLastCpu == TimeSpan.Zero || wall <= 0 ? 0 : (cpu - statsLastCpu).TotalMilliseconds * 100.0 / (wall * Environment.ProcessorCount);
                statsLastCpu = cpu;
                double voDrop = mpv.GetDouble("frame-drop-count", 0), decDrop = mpv.GetDouble("decoder-frame-drop-count", 0);
                double delayed = mpv.GetDouble("vo-delayed-frame-count", 0), mistimed = mpv.GetDouble("mistimed-frame-count", 0);
                MpvPlayer.Log(string.Format(Inv,
                    "stats: pos {0:0.0} s; dropped +{1:0} (vo) +{2:0} (decoder); delayed +{3:0}; mistimed +{4:0}; avsync {5:0.000} s; cpu {6:0}%; ui lag {7} ms; cache {8:0.0} s, {9:0} KB/s{10}",
                    mpv.GetDouble("time-pos", 0),
                    Math.Max(0, voDrop - stVoDrop), Math.Max(0, decDrop - stDecDrop), Math.Max(0, delayed - stDelayed), Math.Max(0, mistimed - stMistimed),
                    mpv.GetDouble("avsync", 0), cpuPct, Math.Max(0, wall - statsTimer.Interval),
                    mpv.GetDouble("demuxer-cache-duration", 0), mpv.GetDouble("cache-speed", 0) / 1024.0,
                    mpv.GetFlag("paused-for-cache") ? "; PAUSED FOR CACHE" : ""));
                stVoDrop = voDrop; stDecDrop = decDrop; stDelayed = delayed; stMistimed = mistimed;
            }
            catch { }
        }

        System.Diagnostics.Stopwatch rsWatch = new System.Diagnostics.Stopwatch();

        static double Ms(long ticks) { return ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }

        void ProbeStart()
        {
            rsSteps = 0; rsTicks = 0; rsMaxTicks = 0;
            rsStartPaints = PlayerBar.PaintCount; rsStartPaintTicks = PlayerBar.PaintTicks; PlayerBar.PaintMaxTicks = 0;
            if (mpv != null) { rsDropped = mpv.GetDouble("frame-drop-count", 0); rsDelayed = mpv.GetDouble("vo-delayed-frame-count", 0); }
            rsWatch.Reset(); rsWatch.Start();
        }

        void ProbeEnd()
        {
            rsWatch.Stop();
            if (rsSteps < 3 || rsWatch.ElapsedMilliseconds < 100) return;
            int paints = PlayerBar.PaintCount - rsStartPaints;
            double paintAvg = paints > 0 ? Ms(PlayerBar.PaintTicks - rsStartPaintTicks) / paints : 0;
            double drop = mpv != null ? mpv.GetDouble("frame-drop-count", 0) - rsDropped : 0;
            double delayed = mpv != null ? mpv.GetDouble("vo-delayed-frame-count", 0) - rsDelayed : 0;
            MpvPlayer.Log(string.Format(Inv, "resize: {0} steps in {1} ms ({2:0} steps/s); window handler avg {3:0.0} / max {4:0.0} ms; bar paints {5}, avg {6:0.0} / max {7:0.0} ms; video frames dropped {8}, delayed {9}",
                rsSteps, rsWatch.ElapsedMilliseconds, rsSteps * 1000.0 / Math.Max(1, rsWatch.ElapsedMilliseconds), Ms(rsTicks) / rsSteps, Ms(rsMaxTicks),
                paints, paintAvg, Ms(PlayerBar.PaintMaxTicks), drop, delayed));
        }

        void SizeChangedBody()
        {
            {
                HideInputWhileSizing();
                PositionInput();
                // maximise / restore: the video window is hidden while the size changes and shown again once the engine has
                // drawn at the new size, so the old picture is never stretched
                if (WindowState != lastState) { lastState = WindowState; if (!switching && !sizing) { HideChild(); FixChild(); ScheduleShowChild(); } }
            }
        }

        void WireDrop(Control c)
        {
            c.DragEnter += OnDragEnter;
            c.DragOver += OnDragEnter;
            c.DragDrop += OnDragDrop;
        }

        // ================================================================ mpv start-up

        static string AppData { get { return Program.DataDir; } }

        void Opt(string name, string value) { mpv.SetOption(name, value); }

        /// <summary>Engine options the person can change without a new build: "mpv-ayar.txt" in the data folder, one
        /// "option=value" per line ("#" starts a comment). Applied after the built-in ones, so they win. A template with the
        /// options worth trying is written the first time.</summary>
        void LoadUserOptions()
        {
            string path = Path.Combine(AppData, "mpv-ayar.txt");
            try
            {
                if (!File.Exists(path))
                {
                    File.WriteAllText(path,
                        "# Motor (mpv) ayarlari. Her satir:  ayar=deger   ('#' ile baslayan satirlar yok sayilir)\r\n" +
                        "# Degistirdikten sonra oynaticiyi kapatip yeniden ac. Hatali ayarlar app.log dosyasina yazilir.\r\n" +
                        "#\r\n" +
                        "# hizli-sarma: yes (varsayilan) = sarma en yakin anahtar kareye gider (anlik, MPC'deki 'seek to keyframe' gibi);\r\n" +
                        "#              no = tam biraktigin kareye gider (daha hassas ama yavas)\r\n" +
                        "#hizli-sarma=no\r\n" +
                        "# surukleme-duraklat: yes (varsayilan) = cubugu surukleyip ararken video duraklar (goruntu yine canli degisir), birakinca devam eder;\r\n" +
                        "#              no = surukleme sirasinda video oynamaya devam eder\r\n" +
                        "#surukleme-duraklat=yes\r\n" +
                        "# surukleme-onizleme: yes (varsayilan) = surukleme sirasinda goruntu canli degisir (fare 100 ms durunca da, MPC gibi);\r\n"+
                        "#              no = surukleme sirasinda sadece cubuk hareket eder, birakinca TEK seferde o ana atlar\r\n"+
                        "#surukleme-onizleme=yes\r\n" +
                        "# surukleme-adim: 24 (varsayilan) = fare en az bu kadar piksel ilerleyince goruntu yenilenir; buyuk deger = daha az onizleme\r\n" +
                        "#surukleme-adim=24\r\n" +
                        "# surukleme-hiz: 700 (varsayilan) = fare saniyede bu kadar pikselden hizli giderken canli goruntu istenmez; 0 = hep istenir\r\n" +
                        "#surukleme-hiz=700\r\n" +
                        "# kapak-gecikmesi: 180 (varsayilan) = yeni video gelirken eski goruntu, yeni videonun ilk karesi bildirildikten sonra kac ms daha tutulsun;\r\n" +
                        "#              dusuk deger = video daha cabuk gorunur, cok dusuk olursa video basinda siyah titreme geri gelebilir (0 = hemen)\r\n" +
                        "#kapak-gecikmesi=100\r\n" +
                        "# fare-yan-tuslar: yes (varsayilan) = farenin yan tuslari (M4 geri, M5 ileri) onceki / sonraki dosya;\r\n" +
                        "#              no = kapali\r\n" +
                        "#fare-yan-tuslar=no\r\n" +
                        "# medya-tuslari: yes (varsayilan) = kulaklik / klavyenin oynat-duraklat, sonraki, onceki tuslari (video yuklu iken) bu oynaticiyi yonetir, baska pencere onde olsa da;\r\n" +
                        "#              no = kapali\r\n" +
                        "#medya-tuslari=no\r\n" +
                        "# acilis-animasyonu: windows (varsayilan) = pencere hemen gosterilir, Windows'un kendi acilis animasyonu oynar;\r\n" +
                        "#              fade = pencere hazir olana kadar gizli kalir, sonra yumusak belirir (beyaz parlama olmaz);\r\n" +
                        "#              no = hazir olana kadar gizli kalir, sonra bir anda belirir\r\n" +
                        "#acilis-animasyonu=fade\r\n" +
                        "#\r\n" +
                        "# Sarmadan sonraki goruntu akisi icin denenebilecekler (basindaki '#' isaretini kaldirarak, teker teker dene):\r\n" +
                        "#swapchain-depth=1\r\n" +
                        "#vo=gpu\r\n" +
                        "#d3d11-flip=yes\r\n" +
                        "# video-sync: display-resample (varsayilan) = goruntu ekranin hizinda (ornegin 180 Hz) yenilenir, pencere boyutu ve\r\n" +
                        "#              yakinlastirma akici olur; audio = eski davranis (video karesi hizinda yenilenir)\r\n" +
                        "#video-sync=audio\r\n" +
                        "#interpolation=no\r\n",
                        new System.Text.UTF8Encoding(false));
                    return;
                }
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string name = line.Substring(0, eq).Trim(), val = line.Substring(eq + 1).Trim();
                    if (name.Length == 0) continue;
                    MpvPlayer.Log("user option: " + name + "=" + val);
                    if (name == "acilis-animasyonu")
                    {
                        string v = val.ToLowerInvariant();
                        openAnim = v == "fade" ? "fade" : (v == "no" || v == "hayir" || v == "0" || v == "false") ? "no" : "windows";
                        continue;
                    }
                    if (name == "surukleme-hiz")   // rail pixels per second above which no live pictures are asked for while dragging
                    {
                        int v;
                        if (int.TryParse(val, out v)) scrubFastPx = Math.Max(0, Math.Min(20000, v));
                        continue;
                    }
                    if (name == "surukleme-adim")   // pixels of pointer movement between two live pictures while dragging
                    {
                        int px;
                        if (int.TryParse(val, out px)) scrubPx = Math.Max(1, Math.Min(400, px));
                        continue;
                    }
                    if (name == "kapak-gecikmesi")   // ms the kept picture stays after the new file's first picture is reported (0 = at once)
                    {
                        int ms;
                        if (int.TryParse(val, out ms)) coverRelease = Math.Max(0, Math.Min(1000, ms));
                        continue;
                    }
                    if (name == "hizli-sarma" || name == "surukleme-duraklat" || name == "surukleme-onizleme" || name == "fare-yan-tuslar" || name == "medya-tuslari")   // this program's own options
                    {
                        string v = val.ToLowerInvariant();
                        bool on = !(v == "no" || v == "hayir" || v == "0" || v == "false");
                        if (name == "hizli-sarma") fastSeek = on;
                        else if (name == "surukleme-duraklat") scrubPause = on;
                        else if (name == "surukleme-onizleme") scrubPreview = on;
                        else if (name == "fare-yan-tuslar") sideButtons = on;
                        else mediaKeysOn = on;
                        continue;
                    }
                    Opt(name, val);
                }
            }
            catch (Exception ex) { MpvPlayer.Log("mpv-ayar.txt: " + ex.Message); }
        }

        void InitMpv()
        {
            try { Directory.CreateDirectory(AppData); } catch { }
            MpvPlayer.LogPath = Path.Combine(AppData, "app.log");
            Shaders.Ensure();

            try { mpv = new MpvPlayer(); }
            catch (Exception ex)
            {
                MpvPlayer.Log("create: " + ex.Message);
                DarkMsg.Show(this, L.F("The player engine could not be started (error {0}).\r\n\r\nDetails: {1}", ex.GetType().Name, Path.Combine(AppData, "mpv.log")),
                             Theme.AppName, 0, L.T("OK"));
                BeginInvoke(new Action(Close));
                return;
            }
            mpv.Event += OnMpvEvent;
            freezeLayer = new FreezeLayer();
            freezeLayer.Dock = DockStyle.Fill;
            host.Controls.Add(freezeLayer);
            IntPtr layerHandle = freezeLayer.Handle;   // its window is created now (hidden), not at the first file change

            Opt("wid", host.Handle.ToInt64().ToString(Inv));
            Opt("config", "no");
            Opt("load-scripts", "no");
            Opt("ytdl", "no");
            Opt("terminal", "no");
            Opt("osc", "no");
            Opt("input-default-bindings", "no");   // all keys and mouse are handled by this program, not by the engine
            Opt("input-vo-keyboard", "no");
            Opt("input-cursor", "no");
            Opt("keep-open", "yes");
            Opt("idle", "yes");
            Opt("force-window", "yes");
            Opt("hwdec", "auto-safe");
            Opt("vo", "gpu-next");   // explicit (not just the engine default); mpv-ayar.txt can still override it with vo=gpu
            // video-sync=audio (the engine's default): pictures follow the sound. It was "display-resample" before (the picture thread
            // then works at the rate of the screen, which made window drags smoother), but on a 180 Hz screen with 24 fps films it
            // gave minutes of stutter after every file was opened (fixed by going back to "audio", confirmed 2026-12-19).
            // mpv-ayar.txt: video-sync=display-resample = the earlier behaviour.
            Opt("video-sync", "audio");
            // Swap chain model. The engine's default is the "flip" model, where Windows itself stretches the last picture to the new
            // window size the moment the window changes (the picture is pulled up / down before it settles). The classic "blt" model
            // (what MPC uses) shows what the engine has really drawn. mpv-ayar.txt: d3d11-flip=yes = the engine's default.
            Opt("d3d11-flip", "no");
            // Video output: "gpu-next" (better HDR and colour handling), set explicitly above. If the picture stutters for a
            // moment after a seek (mpv.log: "Timed frames shown +36 vsyncs off"), the older renderer avoids it: put
            // vo=gpu in mpv-ayar.txt.
            // Buffer: the engine's own defaults (150 MiB ahead, 50 MiB back). Seeks go to the nearest keyframe, which is
            // fast even from the disk, so a large buffer gives nothing and only costs memory. Keyboard seeks keep the
            // engine's default precision too (arrow keys are fast, exact seeks are asked for explicitly).
            Opt("cache-pause", "no");                 // no pause to "fill the cache" after a jump
            // No big stream buffer (the engine's own 128 KiB): with 4 MiB every jump of the demuxer between two places of the file
            // read 4 MiB again. An MP4 whose video and sound are stored far apart (typical for big MP4 files, unlike MKV) makes the
            // demuxer jump between them hundreds of times while the file opens: gigabytes read, a very late start. (A bigger buffer
            // can still be set in mpv-ayar.txt: stream-buffer-size=4MiB)
            Opt("cursor-autohide", "no");
            // Stereo by default: the player mixes a 5.1 track down itself and the sound card / headset gets a plain stereo stream
            // (a 6-channel stream made some headsets' own surround processing pop and pump). 5.1 is chosen in the audio menu.
            Opt("audio-channels", Settings.Surround ? "auto-safe" : "stereo");
            Opt("volume-max", "100");               // no amplification above 100 %
            // MPC-HC (K-Lite) "Normalize" algoritması (AudioSwitcher.cpp), MPC varsayılanları: en fazla %400, geri yükseltme açık.
            // Kazanç 4 kattan başlar; tepe 0,98'i aşacaksa hemen düşer; ses kısık kalınca (tepe x kazanç < 0,75) saniyede 0,05 artar;
            // kaynak zaten 0,98 ve üstündeyse olduğu gibi geçer, kazanç en fazla 1,5'e iner ve yavaşça 1'e yaklaşır.
            // st(0)=kazanç, st(1)=bloğun tepesi (1024 örnek), st(2)=bu örneğin bütün kanallardaki tepesi. Gösterge 0..100 kalır.
            const string peak = "max(max(max(abs(val(0)),abs(val(1))),max(abs(val(2)),abs(val(3)))),max(max(abs(val(4)),abs(val(5))),max(abs(val(6)),abs(val(7)))))";
            Opt("af", "@guc:lavfi=[aeval=exprs='if(eq(n,0),st(0,4));"
                + "st(2," + peak + ");"
                + "st(1,max(ld(1),ld(2)));"
                + "if(gte(ld(2),0.98),st(0,min(ld(0),1.5)),if(gt(ld(2)*ld(0),0.98),st(0,0.98/ld(2))));"
                + "if(eq(mod(n,1024),1023),"
                +     "if(gte(ld(1),0.98),if(gt(ld(0),1),st(0,max(1,ld(0)-51.2/s))),"
                +         "if(lt(ld(1)*ld(0),0.75),st(0,min(4,ld(0)+51.2/s))));"
                +     "st(1,0));"
                + "val(ch)*if(gte(ld(2),0.98),1,ld(0))':c=same]");
            Opt("volume", Settings.Volume.ToString(Inv));
            Opt("mute", Settings.Mute ? "yes" : "no");
            Opt("osd-bar", "no");                   // no big bar in the middle of the picture; messages are text only
            Opt("osd-on-seek", "no");
            Opt("sub-auto", "fuzzy");
            Opt("sub-file-paths", "sub;subs;Subs;Subtitles;Altyazi;Altyazı");
            // default track order: Turkish first, then English (audio and subtitles); a track with another language is used only if neither exists
            Opt("alang", "tr,tur,en,eng");
            Opt("slang", "tr,tur,en,eng");
            Opt("osd-level", "1");
            Opt("msg-level", "all=warn");
            Opt("log-file", Path.Combine(AppData, "mpv.log"));
            Opt("screenshot-directory", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            Opt("screenshot-template", "%F_%P");
            LoadUserOptions();

            int r = mpv.Initialize();
            if (r < 0)
            {
                DarkMsg.Show(this, L.F("The player engine could not be started (error {0}).\r\n\r\nDetails: {1}", MpvPlayer.ErrorText(r), Path.Combine(AppData, "mpv.log")),
                             Theme.AppName, 0, L.T("OK"));
                BeginInvoke(new Action(Close));
                return;
            }

            mpv.Observe("time-pos", MpvFormat.Double);
            mpv.Observe("duration", MpvFormat.Double);
            mpv.Observe("pause", MpvFormat.Flag);
            mpv.Observe("volume", MpvFormat.Double);
            mpv.Observe("mute", MpvFormat.Flag);
            mpv.Observe("playlist-pos", MpvFormat.Int64);
            mpv.Observe("playlist-count", MpvFormat.Int64);
            mpv.Observe("media-title", MpvFormat.String);
            mpv.Observe("sub-visibility", MpvFormat.Flag);
            mpv.Observe("osd-width", MpvFormat.Int64);
            mpv.Observe("osd-height", MpvFormat.Int64);
            mpv.Observe("hwdec-current", MpvFormat.String);
            mpv.Observe("current-vo", MpvFormat.String);
            mpv.Observe("dwidth", MpvFormat.Int64);
            mpv.Observe("dheight", MpvFormat.Int64);

            ApplyLook();
            ApplyShaders();
            MpvPlayer.Log("engine started");
            statsTimer.Interval = 5000;
            statsTimer.Tick += delegate { LogPlaybackStats(); };
            statsTimer.Start();
            EngineUpdater.StartWeeklyCheck(delegate
            {
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (!IsDisposed) Osd(L.T("Player engine updated. It will be used the next time you start the program."), 6000);
                    }));
                }
                catch { }
            });
            FindChild();
            if (child == IntPtr.Zero) childTimer.Start();
            // The one hide / resize / show of the video window (against the white flash when it is first clipped) is done NOW, before
            // the first picture exists and before the window is on screen. Done after the first picture (as it was) it hid the playing
            // video for a moment: that was the flicker at the start of a video opened by double click.
            WarmUpChild();

            if (startPath != null) OpenPath(startPath);
            else { Osd(L.T("Drop a video here or press O"), 600000); dropHint = true; }
        }

        /// <summary>Finds the engine's video window, keeps it sized to the panel and disables it so it can never take focus or input.</summary>
        void FindChild()
        {
            if (child == IntPtr.Zero)
            {
                IntPtr c = Native.FindWindowEx(host.Handle, IntPtr.Zero, null, null);
                while (c != IntPtr.Zero && freezeLayer != null && c == freezeLayer.Handle) c = Native.FindWindowEx(host.Handle, c, null, null);   // not our own layer
                child = c;
            }
            if (child == IntPtr.Zero) return;
            if (childTimer.Enabled) { childTimer.Stop(); }
            EngineUpdater.Confirm();   // the engine opened its video window: an updated engine has proven itself
            Native.EnableWindow(child, false);
            Native.BlackClassBrush(child);
            MpvPlayer.Log("video window found and disabled");
            FixChild();
            FocusVideo();
        }

        // While the window edge is dragged the video window follows it (FixChild, asynchronously). For maximise / restore / full
        // screen it is hidden (black panel) and resized once, then shown when the engine has drawn at the new size.
        bool sizing, switching, childHidden;
        Size frozenSize;

        void FixChild()
        {
            if (child == IntPtr.Zero) return;
            if (switching) return;
            // While the edge is dragged the video window follows the window at every step (it used to stay at its old size until the
            // end of the drag: the picture did not grow with the window, which felt like stuttering). It is moved with a request
            // that does not wait for the engine's thread (MoveWindow did, and then both threads waited for each other); its black
            // class brush paints what is new in it, so there is no white while the engine catches up (d3d11-flip=no: the old picture
            // is not stretched in the meantime).
            if (sizing)
            {
                if (!childHidden) Native.MoveWindowAsync(child, 0, 0, host.ClientSize.Width, host.ClientSize.Height);
                return;
            }
            Native.MoveWindow(child, 0, 0, host.ClientSize.Width, host.ClientSize.Height, true);
        }

        /// <summary>Hides the engine's video window (the black panel shows instead) while the size changes.</summary>
        void HideChild() { HideChild((Bitmap)null); }

        /// <summary>freeze: the panel shows the picture that is on screen now (taken BEFORE the size changes) until the video
        /// window is shown again, instead of black.</summary>
        void HideChild(bool freeze) { HideChild(freeze ? CaptureHost() : null); }

        void HideChild(Bitmap shot)
        {
            showTimer.Stop();
            awaitSize = false;
            freezeTimer.Stop();
            if (!childHidden) host.SetFreeze(shot);
            else if (shot != null) shot.Dispose();
            if (child != IntPtr.Zero) { Native.ShowWindow(child, 0); childHidden = true; }
        }

        Bitmap CaptureHost() { return CaptureRect(host.RectangleToScreen(host.ClientRectangle)); }

        /// <summary>A picture of a part of the screen (the layered mouse layer and pop-ups are not in it), or null.</summary>
        Bitmap CaptureRect(Rectangle r)
        {
            try
            {
                if (HoldCloak || !Visible || WindowState == FormWindowState.Minimized || child == IntPtr.Zero || childHidden) return null;
                if (r.Width < 16 || r.Height < 16) return null;
                Bitmap b = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                return b;
            }
            catch { return null; }
        }

        // A new file: the video window is hidden (showing the last picture) until the first picture of the new file is ready, so
        // the engine's black moment between two files is never seen.
        bool awaitFirstFrame;
        int coverRelease = 180;   // ms, "kapak-gecikmesi" in mpv-ayar.txt
        bool newFileLoaded;      // the engine has reported FileLoaded for the file the cover is waiting for
        System.Diagnostics.Stopwatch coverWatch;
        System.Diagnostics.Stopwatch fsWatch;
        readonly System.Windows.Forms.Timer loadGuard = new System.Windows.Forms.Timer();     // shows the video window anyway if no picture comes
        readonly System.Windows.Forms.Timer freezeTimer = new System.Windows.Forms.Timer();   // drops the kept picture once the video window is back

        FreezeLayer freezeLayer;
        readonly System.Windows.Forms.Timer unfreezeTimer = new System.Windows.Forms.Timer();

        void BeginLoadCover()
        {
            loadSeq = System.Diagnostics.Stopwatch.StartNew();
            MpvPlayer.Log("load: a new file is requested");
            newFileLoaded = false;
            if (HoldCloak || !IsHandleCreated || !Visible || child == IntPtr.Zero || childHidden || switching || sizing || mpv == null || freezeLayer == null)
            {
                MpvPlayer.Log("cover: NOT used (holdCloak=" + HoldCloak + " visible=" + Visible + " child=" + (child != IntPtr.Zero) + " childHidden=" + childHidden + " switching=" + switching + " sizing=" + sizing + ")");
                return;
            }
            if (string.IsNullOrEmpty(mpv.GetString("path"))) return;   // the very first file: there is no picture to keep
            Bitmap shot = CaptureHost();
            if (shot == null) { MpvPlayer.Log("cover: NOT used (no screenshot)"); return; }
            unfreezeTimer.Stop();
            freezeLayer.ShowPicture(shot);     // the engine's window is left alone
            coverWatch = System.Diagnostics.Stopwatch.StartNew();
            MpvPlayer.Log("cover: shown (" + shot.Width + "x" + shot.Height + ")");
            awaitFirstFrame = true;
            loadGuard.Stop(); loadGuard.Start();
        }

        void EndLoadCover()
        {
            if (!firstFrameSeen)
            {
                firstFrameSeen = true;
                MpvPlayer.Log("timing: first picture at " + runWatch.ElapsedMilliseconds + " ms");
                if (!revealed && openAnim != "windows") { revealTimer.Stop(); revealTimer.Interval = 40; revealTimer.Start(); }   // opening hidden: open as soon as the picture is there
            }
            if (!awaitFirstFrame) return;
            awaitFirstFrame = false;
            loadGuard.Stop();
            // not at once: right at "playback restart" the engine's window can still be empty (black for a moment)
            unfreezeTimer.Stop();
            if (coverRelease <= 0) { if (freezeLayer != null) freezeLayer.Release(); }
            else { unfreezeTimer.Interval = coverRelease; unfreezeTimer.Start(); }
            if (coverWatch != null) MpvPlayer.Log("cover: new picture reported after " + coverWatch.ElapsedMilliseconds + " ms, released " + coverRelease + " ms later");
        }

        // The video window is shown again when the engine reports (osd-width / osd-height) that it has taken over the new
        // size, plus a few ms for it to draw one frame at that size. If that report never comes, a timer shows it anyway.
        bool awaitSize;
        int osdW, osdH;

        void ScheduleShowChild()
        {
            showTimer.Stop();
            awaitSize = true;
            bool already = mpv != null && osdW == host.ClientSize.Width && osdH == host.ClientSize.Height;
            showTimer.Interval = already ? 30 : 300;
            showTimer.Start();
        }

        bool fsFreeze;

        readonly System.Diagnostics.Stopwatch fsEngineWatch = new System.Diagnostics.Stopwatch();
        void OnOsdSize()
        {
            if (fsEngineWatch.IsRunning && !switching && osdW == host.ClientSize.Width && osdH == host.ClientSize.Height)
            {
                fsEngineWatch.Stop();
                MpvPlayer.Log("timing: engine took the new size " + fsEngineWatch.ElapsedMilliseconds + " ms after the full screen change");
            }
            if (fsFreeze && !switching && osdW == host.ClientSize.Width && osdH == host.ClientSize.Height)
            {
                // the engine has taken the new size: a few frames to draw at it, then the picture layer goes
                fsFreeze = false;
                unfreezeTimer.Stop(); unfreezeTimer.Interval = 140; unfreezeTimer.Start();
            }
            if (!awaitSize || child == IntPtr.Zero || switching || sizing) return;
            if (osdW != host.ClientSize.Width || osdH != host.ClientSize.Height) return;
            showTimer.Stop();
            showTimer.Interval = 16;
            showTimer.Start();
        }

        void ShowChild()
        {
            if (child == IntPtr.Zero || IsDisposed) return;
            if (sizing) return;                    // the end of the drag shows it
            awaitSize = false;
            FixChild();
            Native.ShowWindow(child, 8);
            childHidden = false;
            freezeTimer.Stop(); freezeTimer.Start();
            if (fsWatch != null) { MpvPlayer.Log("timing: video window back " + fsWatch.ElapsedMilliseconds + " ms after the full screen click"); fsWatch = null; }
            if (!revealed) { revealTimer.Stop(); revealTimer.Interval = 150; revealTimer.Start(); }   // open the window once it has drawn
            // nudge the engine to draw the current frame again at the new size (also while paused)
            if (mpv != null) mpv.SetPropertyAsync("video-pan-x", "0");
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // (Windows's own animations stay on: minimise, restore, maximise. They are only switched off while the player itself
            // changes the window to / from full screen, see ToggleFull.)
            // The window starts invisible (cloaked) and is shown a moment after it is on screen: until the engine has drawn its
            // first picture a new window flashes white. It is drawn in the background meanwhile, so it appears complete.
            if (HoldCloak) Native.Cloak(Handle, true);
            Native.BlackClassBrush(Handle);
            // opened on a monitor with another scale than the one the window was built for (no WM_DPICHANGED comes for that)
            int d = Native.WindowDpi(Handle);
            if (d > 0 && d != Theme.Dpi) ApplyDpi(d, Rectangle.Empty);
        }

        /// <summary>The window is now on a monitor with another scale (dpi / 96): fonts, minimum size, bar and lists are made for it.
        /// suggested = the size Windows proposes for the window on the new monitor (empty: the size is left as it is).</summary>
        void ApplyDpi(int dpi, Rectangle suggested)
        {
            float oldScale = Theme.Scale;
            bool changed = Theme.SetDpi(dpi);
            SuspendLayout();
            try
            {
                if (changed)
                {
                    float k = Theme.Scale / oldScale;
                    Theme.ReFont(this);
                    if (overlay != null && !overlay.IsDisposed) Theme.ReFont(overlay);
                    if (coverUserW > 0) coverUserW = (int)Math.Round(coverUserW * k);
                    ApplyMinimumSize();
                    bar.RestyleBar();
                    bar.Height = bar.PreferredHeight;
                    if (musicPanel != null) { musicList.ItemHeight = Theme.S(26); LayoutPlaylist(); }
                }
                if (!suggested.IsEmpty && !full && WindowState == FormWindowState.Normal) Bounds = suggested;
            }
            finally { ResumeLayout(true); }
            if (!changed) return;
            if (IsHandleCreated) { FixChild(); PositionInput(); }
            if (full && overlay != null && !overlay.IsDisposed) overlay.Attach(bar, Screen.FromControl(this).Bounds);
            Invalidate(true);
        }

        // The first time the video window is clipped (the edge dragged smaller) it flashed white; after one hide / resize / show
        // it never did again. So that one cycle is done once, right after start, while the window is still invisible (cloaked).
        bool warmDone;

        void WarmUpChild()
        {
            if (child == IntPtr.Zero || switching || sizing || warmDone) return;
            if (revealed && openAnim != "windows") return;                       // (a cloaked opening that already ended)
            warmDone = true;
            Size s = host.ClientSize;
            if (s.Width < 16 || s.Height < 16) return;
            // hide, one size smaller, full size, show: all in one go, with no timer and no waiting for the engine. It runs before
            // the first picture exists, so nothing of it can be seen.
            Native.ShowWindow(child, 0);
            Native.MoveWindow(child, 0, 0, s.Width - 2, s.Height - 2, false);
            Native.MoveWindow(child, 0, 0, s.Width, s.Height, false);
            Native.ShowWindow(child, 8);
            if (startPath == null && !revealed && openAnim != "windows") { revealTimer.Stop(); revealTimer.Interval = 40; revealTimer.Start(); }   // no file to wait for
        }

        // How the window appears ("acilis-animasyonu" in mpv-ayar.txt):
        //  (now every start keeps the window invisible until the video window is ready: "windows" behaves like "no")
        //  windows: shown the normal way at once, so Windows plays its own opening animation (default)
        //  fade:    kept invisible (cloaked) until the first picture is drawn, then faded in by the player
        //  no:      kept invisible until the first picture is drawn, then it appears at once (no white flash, no animation)
        string openAnim = "windows";
        bool HoldCloak { get { return !revealed && openAnim != "windows"; } }   // the window is cloaked (invisible) only while it opens, and only if asked to
        bool firstFrameSeen;
        int warmTries;
        readonly System.Diagnostics.Stopwatch runWatch = System.Diagnostics.Stopwatch.StartNew();   // for app.log timings
        readonly System.Windows.Forms.Timer fadeTimer = new System.Windows.Forms.Timer();

        void Reveal()
        {
            revealTimer.Stop();
            if (revealed) return;
            revealed = true;
            MpvPlayer.Log("timing: window opened at " + runWatch.ElapsedMilliseconds + " ms");
            if (!IsHandleCreated || openAnim == "windows") return;          // not cloaked: nothing to reveal
            if (openAnim == "fade" && WindowState != FormWindowState.Minimized)
            {
                Opacity = 0;
                Native.Cloak(Handle, false);
                fadeTimer.Start();
                return;
            }
            Native.Cloak(Handle, false);
        }

        /// <summary>Gives the keyboard focus to our own window (the engine's window must never have it).</summary>
        void FocusVideo()
        {
            if (!IsDisposed && IsHandleCreated) { Activate(); Native.SetFocus(Handle); }
        }

        void SetupInput()
        {
            if (input != null || mpv == null) return;
            input = new InputOverlay(this);
            input.DoubleClicked += delegate { ToggleFull(); };
            input.RightClicked += delegate { ShowMenu(); };
            input.Moved += delegate { OnMouseMoved(); };
            input.DragWindow += delegate { if (!full) Native.DragMove(Handle); };   // press and drag anywhere on the video moves the window
            input.Wheel += delegate (int delta) { StepVolume(delta > 0 ? 5 : -5); };
            input.SideButton += OnSideButton;
            WireDrop(input);
            PositionInput();
            input.Show();
            PositionInput();
            MpvPlayer.Log("input overlay shown at " + input.Bounds);
            FocusVideo();
        }

        bool inputHiddenBySizing;

        /// <summary>The mouse layer follows a moving window with a delay, so it is hidden while the window moves or is resized;
        /// but only from the first real change, so a click that starts (and ends) a move without moving does not hide / show it.</summary>
        void HideInputWhileSizing()
        {
            if (!sizing || full || input == null || input.IsDisposed || !input.Visible) return;
            input.Hide();
            inputHiddenBySizing = true;
        }

        void PositionInput()
        {
            if (input == null || input.IsDisposed) return;
            Rectangle r = full ? Screen.FromControl(this).Bounds : host.RectangleToScreen(host.ClientRectangle);
            if (input.Bounds != r) input.Bounds = r;
        }

        /// <summary>Runs an mpv command without the engine's own on-screen feedback (our messages are translated).</summary>
        void Cmd(params string[] cmd)
        {
            if (mpv == null) return;
            string[] a = new string[cmd.Length + 1];
            a[0] = "no-osd";
            Array.Copy(cmd, 0, a, 1, cmd.Length);
            mpv.Command(a);
        }

        static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

        /// <summary>Applies subtitle and OSD appearance. Failed settings are written to app.log (names can differ between mpv versions).</summary>
        internal void ApplyLook()
        {
            if (mpv == null) return;
            mpv.SetProperty("sub-font", Settings.SubFont);
            mpv.SetProperty("sub-font-size", Settings.SubSize.ToString(Inv));
            mpv.SetProperty("sub-color", Settings.SubColor);
            mpv.SetProperty("sub-border-color", Settings.SubBorderColor);
            mpv.SetProperty("sub-shadow-color", "#99000000");
            mpv.SetProperty("sub-bold", Settings.SubBold ? "yes" : "no");
            ApplySubPos();
            mpv.SetProperty("sub-ass-override", Settings.SubOverride ? "force" : "scale");
            mpv.SetProperty("osd-font", Theme.Win11 ? "Segoe UI Variable Display" : "Segoe UI");
            mpv.SetProperty("osd-font-size", Settings.OsdSize.ToString(Inv));
            mpv.SetProperty("osd-color", Hex(Theme.AccentText));
            mpv.SetProperty("osd-border-color", "#000000");
            ApplyPxLook();
            ApplyHdr();
        }

        /// <summary>The subtitle position. While the full screen bar is showing, the subtitle is lifted to just above it (it
        /// used to stay behind the bar); when the bar goes away it returns to the position chosen in the settings.</summary>
        internal void ApplySubPos()
        {
            if (mpv == null) return;
            int pos = Settings.SubPos;
            if (full && overlay != null && overlay.Visible)
            {
                int h = Math.Max(1, Bounds.Height);
                int free = h - overlay.Height - Theme.S(14);            // the space above the bar, with a small gap
                int lift = (int)Math.Floor(100.0 * free / h);
                if (lift < pos) pos = Math.Max(0, lift);
            }
            string v = pos.ToString(Inv);
            if (v == lastSubPos) return;
            lastSubPos = v;
            mpv.SetPropertyAsync("sub-pos", v);
        }
        string lastSubPos;

        /// <summary>OSD outline in real pixels (the subtitle outline and shadow are the settings' own pixel values).</summary>
        const double OsdBorderPx = 1.5;

        /// <summary>The outline and shadow sizes are set in real screen pixels. The engine measures them in "scaled pixels" (as if
        /// the window were 720 pixels high) and multiplies them by window height / 720, so they are divided by that here, again
        /// whenever the window size changes.</summary>
        internal void ApplyPxLook()
        {
            if (mpv == null) return;
            double h = osdH > 0 ? osdH : host.ClientSize.Height;
            double f = h > 0 ? h / 720.0 : 1.0;
            string a = (Settings.SubBorderSize / f).ToString("0.0##", Inv);
            string b = (Settings.SubShadow / f).ToString("0.0##", Inv);
            string c = (OsdBorderPx / f).ToString("0.0##", Inv);
            string key = a + "|" + b + "|" + c;
            if (key == lastPx) return;      // nothing changed: do not touch the engine
            lastPx = key;
            mpv.SetProperty("sub-border-size", a);
            mpv.SetProperty("sub-shadow-offset", b);
            mpv.SetProperty("osd-border-size", c);
        }
        string lastPx;

        /// <summary>HDR to SDR: mpv tone-maps HDR video for an SDR screen by itself; the screen's peak brightness (nits) decides how bright the result is.
        /// A lower value gives a brighter picture (dark films), a higher one a darker picture (bright films). Off = automatic.
        /// mpv accepts 10 nits and up, so the 0 end of the slider is applied as 10.</summary>
        void ApplyHdr()
        {
            if (mpv == null) return;
            // asynchronous: changing the tone mapping makes the video pipeline rebuild, which must not block the window
            string peak = Settings.HdrOn ? Math.Max(10, Settings.HdrNits).ToString(Inv) : "auto";
            if (peak == lastPeak) return;   // the same value again still made the engine rebuild its video pipeline (a black flash)
            lastPeak = peak;
            mpv.SetPropertyAsync("target-peak", peak);
        }
        string lastPeak = "auto";           // the engine's own default

        /// <summary>Runs an action at once and then at most every <c>ms</c> milliseconds with the newest request: a slider dragged
        /// during playback would otherwise send mpv dozens of rebuild requests per second (stutter).</summary>
        sealed class Throttle
        {
            readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
            readonly Action run;
            bool pending;

            public Throttle(int ms, Action run)
            {
                this.run = run;
                timer.Interval = ms;
                timer.Tick += delegate
                {
                    if (pending) { pending = false; this.run(); }
                    else timer.Stop();
                };
            }

            public void Request()
            {
                if (!timer.Enabled) { run(); timer.Start(); }
                else pending = true;
            }
        }

        Throttle hdrThrottle, shaderThrottle;

        void QueueHdr()
        {
            if (hdrThrottle == null) hdrThrottle = new Throttle(180, delegate { ApplyHdr(); });
            hdrThrottle.Request();
        }

        void QueueShaders()
        {
            if (shaderThrottle == null) shaderThrottle = new Throttle(180, delegate { ApplyShaders(); });
            shaderThrottle.Request();
        }

        void SetHdrOn(bool on)
        {
            Settings.HdrOn = on;
            ApplyHdr();
            Osd(on ? L.F("Exposure: {0} nit", Settings.HdrNits) : L.T("Exposure: automatic"));
        }

        /// <summary>From the slider: no on-screen message (the pop-up shows the value) and the change is rate limited.</summary>
        void SetHdrNits(int nits)
        {
            Settings.HdrNits = Math.Max(0, Math.Min(400, nits));
            Settings.HdrOn = true;
            QueueHdr();
        }

        void ApplyShaders()
        {
            if (mpv == null) return;
            // one change for the whole list (several separate changes made the video pipeline rebuild several times); asynchronous
            List<string> list = new List<string>();
            if (sharpen) list.Add(Shaders.SharpenPath(Settings.SharpenAmount));
            if (flipH) list.Add(Shaders.PathOf(Shaders.FlipHFile));
            if (flipV) list.Add(Shaders.PathOf(Shaders.FlipVFile));
            if (list.Count == 0) mpv.CommandAsync("no-osd", "change-list", "glsl-shaders", "clr", "");
            else mpv.CommandAsync("no-osd", "change-list", "glsl-shaders", "set", string.Join(";", list.ToArray()));
        }

        void Osd(string text, int ms)
        {
            // "$" would start a property expansion in show-text
            if (mpv != null) mpv.CommandAsync("show-text", text.Replace("$", "$$"), ms.ToString(Inv));
        }

        void Osd(string text) { Osd(text, 1500); }

        // ================================================================ events from mpv

        bool dropHint;
        System.Diagnostics.Stopwatch loadSeq;   // for the log: what the engine reports, and when, after a new file was asked for

        void OnMpvEvent(MpvEvent e)
        {
            if (e.Id == MpvEventId.StartFile && music) FadeSilence();
            // a new file: a keyboard seek that was still waiting (or running) belongs to the OLD file and must not jump the new one
            if (e.Id == MpvEventId.StartFile || e.Id == MpvEventId.EndFile) { keyWanted = double.NaN; keyShown = double.NaN; keySeekInFlight = false; }
            if (loadSeq != null && (e.Id == MpvEventId.StartFile || e.Id == MpvEventId.FileLoaded || e.Id == MpvEventId.VideoReconfig || e.Id == MpvEventId.PlaybackRestart))
            {
                MpvPlayer.Log("load: " + e.Id + " after " + loadSeq.ElapsedMilliseconds + " ms");
                if (e.Id == MpvEventId.PlaybackRestart) loadSeq = null;
            }
            switch (e.Id)
            {
                case MpvEventId.PropertyChange: OnProperty(e); break;
                case MpvEventId.FileLoaded:
                    newFileLoaded = true;
                    statsLoadedAt = Environment.TickCount; stVoDrop = stDecDrop = stDelayed = stMistimed = 0;
                    UpdateMusicMode();
                    // the "drop a video here" text of the empty window (shown for ten minutes) must go once a video is loaded.
                    // ONLY then: an OSD change makes the engine redraw at once, and in the moment between two files it has no
                    // picture yet, so the redraw is black (a black flash at the start of a video opened while another one plays).
                    if (dropHint) { dropHint = false; mpv.CommandAsync("show-text", "", "1"); }
                    break;
                case MpvEventId.PlaybackRestart:
                    // a restart that still belongs to the OLD file (a seek, the old file stopping) must not end the cover: the engine's
                    // black moment between the two files would then be shown
                    if (!awaitFirstFrame || newFileLoaded) EndLoadCover();
                    else MpvPlayer.Log("cover: PlaybackRestart of the old file ignored");
                    if (seekInFlight && scrubbing)
                    {
                        int took = unchecked(Environment.TickCount - seekSentTick);
                        if (took > 100) MpvPlayer.Log("scrub seek: " + took + " ms until the picture");   // only the slow ones are logged
                    }
                    seekInFlight = false;
                    keySeekInFlight = false;
                    FlushKeySeek();    // arrow keys pressed while that seek ran: ONE more seek to the newest wanted position
                    if (!double.IsNaN(pendingSeek) && bar.IsSeeking)    // the pointer is still dragging: the newest position now
                    {
                        double t = pendingSeek;
                        pendingSeek = double.NaN;
                        SendSeekCommand(t);
                    }
                    else if (scrubbing && !bar.IsSeeking) EndScrub();    // the drag ended without a release (safety)
                    if (!bar.IsSeeking && !keySeekInFlight) seekHold = false;   // the seek is done: the bar follows the real position again
                    if (seekWatchOn && --restartsExpected <= 0)
                    {
                        seekWatchOn = false; seekWatch.Stop();
                        MpvPlayer.Log("seek: " + seekWatch.ElapsedMilliseconds + " ms until the final picture (previews still running at release: " + releaseRunning + ")");
                    }
                    break;
                case MpvEventId.EndFile:
                    if (e.Reason == 4)
                    {
                        EndLoadCover();
                        string t = mpv.GetString("path");
                        Osd(L.F("Cannot play {0}", string.IsNullOrEmpty(t) ? "" : Path.GetFileName(t)), 4000);
                    }
                    break;
            }
        }

        void OnProperty(MpvEvent e)
        {
            bool has = e.Format != MpvFormat.None;
            switch (e.Name)
            {
                case "time-pos":
                    if (bar.IsSeeking) break;
                    if (seekHold)
                    {
                        if (has && Math.Abs(e.Number - seekTarget) < 2.0) seekHold = false;
                        else if (unchecked(Environment.TickCount - seekHoldStart) > 1000) seekHold = false;
                        else break;
                    }
                    if (has && loadWatch != null)
                    {
                        MpvPlayer.Log("opened " + loadName + " in " + loadWatch.ElapsedMilliseconds + " ms");
                        loadWatch = null;
                    }
                    // the engine reports "no position" for a moment (seek, new file): the bar keeps the last one, no jump to 0:00
                    if (!has && bar.HasMedia) { durGoneTimer.Stop(); durGoneTimer.Start(); break; }
                    bar.UpdatePosition(has ? e.Number : 0);
                    break;
                case "duration":
                    // the same for the length: it stays on the bar (it used to disappear and come back)
                    if (!(has && e.Number > 0) && bar.HasMedia) { durGoneTimer.Stop(); durGoneTimer.Start(); break; }
                    durGoneTimer.Stop();
                    bar.Duration = has ? e.Number : 0;
                    bar.HasMedia = has && e.Number > 0;
                    UpdateMediaKeys();
                    bar.Invalidate();
                    break;
                case "pause":
                    if (scrubPaused || unchecked(scrubIgnorePauseUntil - Environment.TickCount) > 0) break;   // our own pause for scrubbing
                    bar.Paused = !has || e.Flag; bar.Invalidate(); break;
                case "volume":
                    if (has) { bar.Volume = Math.Min(PlayerBar.MaxVolume, (int)Math.Round(e.Number)); Settings.Volume = bar.Volume; bar.Invalidate(); }
                    break;
                case "mute":
                    bar.Muted = has && e.Flag; Settings.Mute = bar.Muted; bar.Invalidate();
                    break;
                case "sub-visibility": bar.SubsOn = !has || e.Flag; bar.Invalidate(); break;
                case "hwdec-current": MpvPlayer.Log("hwdec-current = " + (has ? e.Text : "(none)")); break;
                case "current-vo": MpvPlayer.Log("current-vo = " + (has ? e.Text : "(none)")); break;
                case "dwidth": coverW = has ? (int)e.Number : 0; coverTimer.Stop(); coverTimer.Start(); break;
                case "dheight": coverH = has ? (int)e.Number : 0; coverTimer.Stop(); coverTimer.Start(); break;
                case "osd-width": osdW = has ? (int)e.Number : 0; OnOsdSize(); break;
                case "osd-height": osdH = has ? (int)e.Number : 0; OnOsdSize(); pxTimer.Stop(); pxTimer.Start(); break;
                case "playlist-pos": playlistPos = has ? (int)e.Number : -1; UpdateNav(); FillMusicList(); break;
                case "playlist-count": playlistCount = has ? (int)e.Number : 0; UpdateNav(); FillMusicList(); break;
                case "media-title":
                    Text = has && !string.IsNullOrEmpty(e.Text) ? e.Text + " - " + Theme.AppName : Theme.AppName;
                    break;
            }
        }

        // The mouse's side buttons (M4 = back, M5 = forward): previous / next file. "fare-yan-tuslar=no" in mpv-ayar.txt turns it off.
        bool sideButtons = true;
        bool mediaKeysOn = true;    // "medya-tuslari" in mpv-ayar.txt: the play / pause / next / previous keys (headset button) control this player
        MediaKeys mediaKeys;
        void OnSideButton(bool forward)
        {
            if (!sideButtons || mpv == null) return;
            if (forward) Next(); else Prev();
        }

        void UpdateNav()
        {
            bar.CanPrev = playlistPos > 0;
            bar.CanNext = playlistPos >= 0 && playlistPos < playlistCount - 1;
            bar.Invalidate();
        }

        // ================================================================ bar

        System.Diagnostics.Stopwatch loadWatch;   // time from "open" to the first position report (written to app.log)
        string loadName;

        void OnBarCommand(string id)
        {
            if (mpv == null) return;
            switch (id)
            {
                case "play": if (!bar.HasMedia) OpenDialog(); else TogglePause(); break;
                case "prev": Prev(); break;
                case "shuffle": ToggleShuffle(); break;
                case "repeat": CycleRepeat(); break;
                case "next": Next(); break;
                case "back5": Seek(-5, false); break;
                case "fwd5": Seek(5, false); break;
                case "mute": ToggleMute(); break;
                case "subs":                                    // left click, like audio and sharpen: the menu with the tracks (the pop-ups give the focus back when they close)
                case "subs-menu": ShowSubsMenu(); return;      // right click: the same
                case "audio": ShowAudioMenu(); return;
                case "sharpen": ShowSharpenPanel(); return;
                case "fs": ToggleFull(); break;
                case "scale": CycleScale(); break;
            }
            FocusVideo();
        }

        // After a seek the engine keeps reporting the OLD position for a moment; the bar would jump back to it and forward again.
        // So the thumb stays on the target until the engine reports a position near it (or a second has passed).
        bool fastSeek = true;     // "hizli-sarma": nearest keyframe (instant) instead of the exact frame (decodes up to the target)
        bool seekHold;
        double seekTarget;
        int seekHoldStart;

        double lastSeekSent = double.NaN;

        // ---- dragging the seek bar (scrubbing)
        // Sending a seek every few milliseconds while dragging makes the engine restart again and again before it has
        // shown a picture, and playing audio / video between the seeks makes it start and stop the sound each time.
        // So, like other players do while scrubbing (e.g. ExoPlayer's "scrubbing mode"):
        //  - playback is paused while the pointer drags (and resumed on release, if it was playing): no sound restarts;
        //  - only ONE seek is in flight at a time; while it runs only the newest wanted position is kept, and it is
        //    sent as soon as the engine has shown the picture of the previous one.
        bool scrubPause = true;        // "surukleme-duraklat" in mpv-ayar.txt: playback is paused while dragging (the picture still follows)
        bool scrubPreview = true;      // "surukleme-onizleme" in mpv-ayar.txt: seek while dragging (the picture changes live, like MPC)
        bool scrubbing;                // the pointer is really dragging (not just a click)
        bool scrubPaused;              // we paused playback for it
        int scrubIgnorePauseUntil;     // the pause / play of scrubbing must not flip the play button for a moment
        int dragSeeks;                 // seek requests of this press (the first one is the press itself)
        bool seekInFlight;
        int seekSentTick;
        double pendingSeek = double.NaN;

        void SendSeekCommand(double seconds)
        {
            string[] a = { "no-osd", "seek", seconds.ToString("0.###", Inv), fastSeek ? "absolute+keyframes" : "absolute+exact" };
            mpv.CommandAsync(a);
            lastSeekSent = seconds;
            seekInFlight = true;
            seekSentTick = Environment.TickCount;
        }

        int scrubFastPx = 700;       // "surukleme-hiz": above this many rail pixels per second no live pictures are asked for (0 = always)
        long moveStamp; double moveSecs; bool fastMove;
        /// <summary>Speed of the pointer along the rail, measured from the events themselves (no timer, nothing is waited for).</summary>
        bool PointerTooFast(double seconds)
        {
            if (scrubFastPx <= 0) return false;
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (dragSeeks <= 1 || moveStamp == 0) { moveStamp = now; moveSecs = seconds; fastMove = false; return false; }   // the press itself always goes out
            double dt = (now - moveStamp) / (double)System.Diagnostics.Stopwatch.Frequency;
            if (dt >= 0.02)
            {
                double px = Math.Abs(seconds - moveSecs) / Math.Max(1.0, bar.Duration) * bar.SeekWidth;
                fastMove = px / dt > scrubFastPx;
                moveStamp = now; moveSecs = seconds;
            }
            return fastMove;
        }

        int scrubPx = 24;   // "surukleme-adim": a live picture at most every this many pixels of pointer movement
        double DragStep()
        {
            // MPC-HC's rule (min(5 s, duration / 30)), and never more often than once per scrubPx pixels of the rail
            double byPixels = bar.Duration * scrubPx / bar.SeekWidth;
            return Math.Max(0.05, Math.Max(Math.Min(5.0, bar.Duration / 30.0), byPixels));
        }

        void BeginScrub()
        {
            scrubbing = true;
            if (scrubPause && !bar.Paused)
            {
                scrubPaused = true;
                mpv.SetPropertyAsync("pause", "yes");
            }
        }

        void EndScrub()
        {
            scrubbing = false;
            dragSeeks = 0;
            moveStamp = 0; fastMove = false;
            pendingSeek = double.NaN;
            if (scrubPaused)
            {
                scrubPaused = false;
                scrubIgnorePauseUntil = Environment.TickCount + 700;
                mpv.SetPropertyAsync("pause", "no");   // after the final seek: playback goes on from the new position
            }
        }

        void OnBarSeek(double seconds, bool final)
        {
            if (mpv == null) return;
            seekHold = true;
            seekTarget = seconds;
            seekHoldStart = Environment.TickCount;

            if (!final)
            {
                if (!scrubPreview) return;      // option: only the release asks the video
                dragSeeks++;
                if (dragSeeks >= 2 && !scrubbing) BeginScrub();     // the pointer moved: it is a drag, not a click
                // MPC's "pointer rested" request always goes to the engine; a request from a fast sweep does not (the pictures would only
                // flash by and a seek still running at the release delays the final picture)
                if (!bar.SeekFromRest && PointerTooFast(seconds)) return;
                if (!double.IsNaN(lastSeekSent) && Math.Abs(lastSeekSent - seconds) < (bar.SeekFromRest ? 0.05 : DragStep())) return;
                // one seek in flight at a time: a seek sent before the previous one has shown its picture cancels it, and with the
                // pointer moving all the time no picture would ever appear. Only the newest wanted position is kept and it goes out the
                // moment the engine reports the picture of the running seek (an event, not a timer).
                if (seekInFlight && unchecked(Environment.TickCount - seekSentTick) < 400)
                {
                    pendingSeek = seconds;
                    return;
                }
                SendSeekCommand(seconds);
                return;
            }

            // One mode for dragging and for the release, so the picture shown while dragging is the very picture playback
            // continues from (a keyframe preview followed by an exact seek showed one frame and then jumped to another).
            // Fast mode: the nearest keyframe before the position, nothing is decoded and thrown away, like "seek to keyframe"
            // in Media Player Classic. Otherwise exact: decodes from the keyframe up to the position.
            // When the release is at the position already sent, it is not sent again.
            // MPC-HC: at the release the video is asked only if the position moved at least min(250 ms, duration / 100)
            bool same = !double.IsNaN(lastSeekSent) && Math.Abs(lastSeekSent - seconds) < Math.Min(0.25, bar.Duration / 100.0);
            if (same && !double.IsNaN(lastSeekSent)) seekTarget = lastSeekSent;   // the video is where the rest of the pointer put it
            bool sent = false;
            pendingSeek = double.NaN;
            int runningAtRelease = seekInFlight ? 1 : 0;
            if (!same)
            {
                SendSeekCommand(seconds);
                sent = true;
            }
            lastSeekSent = double.NaN;
            EndScrub();
            if (sent) { seekWatch.Reset(); seekWatch.Start(); seekWatchOn = true; restartsExpected = 1 + runningAtRelease; releaseRunning = runningAtRelease; }
            FocusVideo();
        }

        // timing of the last seek, written to app.log (how long from the release until the engine shows the picture again)
        readonly System.Diagnostics.Stopwatch seekWatch = new System.Diagnostics.Stopwatch();
        bool seekWatchOn;
        int restartsExpected, releaseRunning;   // a preview seek still running at the release restarts first; the log waits for the final one

        CoverForm cover;

        /// <summary>The window is hidden (cloaked) while its frame changes; a black window takes its place meanwhile.</summary>
        void BeginFrameChange(Rectangle area) { BeginFrameChange(area, null); }

        void BeginFrameChange(Rectangle area, Bitmap snap) { BeginFrameChange(area, snap, Rectangle.Empty); }

        void BeginFrameChange(Rectangle area, Bitmap snap, Rectangle pictureRect)
        {
            if (cover == null) cover = new CoverForm();
            cover.Cover(area, snap, pictureRect);
            Native.Cloak(Handle, true);
        }

        void EndFrameChange()
        {
            Native.Cloak(Handle, HoldCloak);   // (still hidden only while the first window is opening)
            Native.FlushDwm();                   // the window is on the screen again before the cover goes
            if (cover != null) cover.Uncover();
        }

        // ================================================================ view presets (keys 1 / 2 / 3, as in Media Player Classic)
        // Normal: title bar, picture, control bar. Compact: title bar, picture and only the seek slider with the time.
        // Minimal: nothing but the picture (no title bar, no bar; the window is moved by dragging the picture and resized
        // at its edges). The picture keeps its place and size on the screen: the window changes around it.
        enum ViewMode { Normal, Compact, Minimal }
        ViewMode viewMode = ViewMode.Normal;

        void ApplyMinimumSize()
        {
            int w, h;
            switch (viewMode)
            {
                case ViewMode.Minimal: w = 240; h = 140; break;
                case ViewMode.Compact: w = 360; h = 200; break;
                default: w = 340; h = music ? 520 : coverMode ? 260 : 240; if (music) w = 440; else if (listOpen) w += 260; break;   // the bar has a narrow layout (time, prev / play / next, mute) for such windows
            }
            MinimumSize = new Size(Theme.S(w), Theme.S(h));
        }

        bool SetViewMode(ViewMode m)
        {
            if (full || mpv == null || (music && m != ViewMode.Normal)) return false;           // full screen has its own bar
            if (m == viewMode) return true;
            bool keepPlace = WindowState == FormWindowState.Normal;

            switching = true;
            Bitmap oldWindow = CaptureRect(Bounds);
            HideChild(true);
            BeginFrameChange(Bounds, oldWindow);     // not shown while it changes (see ToggleFull)
            try
            {
                Rectangle hostRect = host.RectangleToScreen(host.ClientRectangle);   // where the picture is now
                viewMode = m;
                Native.SetCaption(Handle, m != ViewMode.Minimal);
                bar.Visible = m != ViewMode.Minimal;
                bar.Compact = m == ViewMode.Compact;
                bar.Height = bar.PreferredHeight;
                ApplyMinimumSize();
                if (keepPlace)
                {
                    ClientSize = new Size(hostRect.Width, hostRect.Height + (bar.Visible ? bar.Height : 0));
                    Point now = host.PointToScreen(Point.Empty);
                    Location = new Point(Left + hostRect.X - now.X, Top + hostRect.Y - now.Y);
                }
                PositionInput();
            }
            finally
            {
                switching = false;
                FixChild();
                Native.RedrawAll(Handle);
                EndFrameChange();
                ScheduleShowChild();
            }
            FocusVideo();
            return true;
        }

        // ================================================================ music with a cover picture
        // A music file shows its cover picture as the video. The window takes the picture's shape (so there are no black bars
        // above / below or at the sides) and keeps it while the person drags an edge. Real videos are not touched.
        bool coverMode;
        int coverW, coverH;
        int coverUserW;          // the picture width the person chose for a music window (by resizing it); 0 = not yet

        void ApplyCoverMode()
        {
            if (mpv == null || IsDisposed) return;
            bool cover = !music && coverW > 0 && coverH > 0 && mpv.GetFlag("current-tracks/video/albumart");
            if (cover != coverMode)
            {
                coverMode = cover;
                ApplyMinimumSize();                         // a window made for a picture may be lower than one made for a film
            }
            if (cover) FitToCover();
        }

        void FitToCover()
        {
            if (full || WindowState != FormWindowState.Normal || sizing || switching) return;
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            int ncW = Width - ClientSize.Width, ncH = Height - ClientSize.Height, barH = bar.Visible ? bar.Height : 0;
            int minHostW = MinimumSize.Width - ncW;
            int maxHostW = wa.Width - ncW;
            int maxHostH = (int)(wa.Height * 0.9) - ncH - barH;
            if (maxHostW < 100 || maxHostH < 100) return;
            // a small window: 420 pixels wide to begin with (not the picture's own size, that can be several thousand pixels),
            // later the width the person chose; the height follows the picture's shape
            int w = coverUserW > 0 ? coverUserW : Theme.S(420);
            w = Math.Max(minHostW, Math.Min(maxHostW, w));
            int h = (int)Math.Round((double)w * coverH / coverW);
            if (h > maxHostH)                               // a very tall picture: narrower, so that it fits the screen
            {
                h = maxHostH;
                w = Math.Max(minHostW, (int)Math.Round((double)h * coverW / coverH));
            }
            int newW = w + ncW, newH = h + barH + ncH;
            if (Math.Abs(newW - Width) < 3 && Math.Abs(newH - Height) < 3) return;   // already that shape

            // the window keeps its centre and stays inside the work area
            int cx = Left + Width / 2, cy = Top + Height / 2;
            int x = Math.Max(wa.Left, Math.Min(wa.Right - newW, cx - newW / 2));
            int y = Math.Max(wa.Top, Math.Min(wa.Bottom - newH, cy - newH / 2));
            HideChild(true);                                // the video window is hidden while the size changes (like maximise / restore)
            SetBounds(x, y, newW, newH);
            FixChild();
            ScheduleShowChild();
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct SizingRect { public int Left, Top, Right, Bottom; }

        /// <summary>WM_SIZING: while an edge is dragged the window keeps the picture's shape.</summary>
        void KeepCoverShape(ref Message m)
        {
            int edge = m.WParam.ToInt32();      // 1 left, 2 right, 3 top, 4 top-left, 5 top-right, 6 bottom, 7 bottom-left, 8 bottom-right
            SizingRect r = (SizingRect)System.Runtime.InteropServices.Marshal.PtrToStructure(m.LParam, typeof(SizingRect));
            int ncW = Width - ClientSize.Width, ncH = Height - ClientSize.Height, barH = bar.Visible ? bar.Height : 0;
            int cw = r.Right - r.Left - ncW;                 // the picture area the person asks for
            int ch = r.Bottom - r.Top - ncH - barH;
            if (edge == 3 || edge == 6) cw = (int)Math.Round((double)ch * coverW / coverH);   // top / bottom: the height decides
            else ch = (int)Math.Round((double)cw * coverH / coverW);                          // otherwise the width does
            int newW = cw + ncW, newH = ch + barH + ncH;
            if (edge == 1 || edge == 4 || edge == 7) r.Left = r.Right - newW; else r.Right = r.Left + newW;   // the opposite edge stays
            if (edge == 3 || edge == 4 || edge == 5) r.Top = r.Bottom - newH; else r.Bottom = r.Top + newH;
            System.Runtime.InteropServices.Marshal.StructureToPtr(r, m.LParam, false);
        }

        // ================================================================ playback actions (each shows a translated message)

        void TogglePause()
        {
            Cmd("cycle", "pause");
            Osd(mpv.GetFlag("pause") ? L.T("Paused") : L.T("Playing"), 900);
        }

        /// <summary>The play / pause, next and previous keys (headset button, keyboard media keys) are ours while something is loaded.</summary>
        void UpdateMediaKeys()
        {
            bool want = mediaKeysOn && mpv != null && bar.HasMedia;
            if (want && mediaKeys == null)
            {
                mediaKeys = new MediaKeys();
                mediaKeys.PlayPause += delegate { if (mpv != null && bar.HasMedia) TogglePause(); };
                mediaKeys.Next += delegate { if (mpv != null) Next(); };
                mediaKeys.Previous += delegate { if (mpv != null) Prev(); };
            }
            if (mediaKeys != null) mediaKeys.Active = want;
        }

        void Prev() { if (bar.CanPrev) { BeginLoadCover(); Cmd("playlist-prev"); } }
        void Next() { if (bar.CanNext) { BeginLoadCover(); Cmd("playlist-next"); } }

        void StepVolume(int step)
        {
            if (mpv == null) return;
            int v = Math.Max(0, Math.Min(PlayerBar.MaxVolume, (int)Math.Round(mpv.GetDouble("volume", bar.Volume)) + step));
            mpv.SetProperty("volume", v.ToString(Inv));
            if (step > 0 && mpv.GetFlag("mute")) mpv.SetProperty("mute", "no");
            Osd(L.F("Volume: {0}%", v));
        }

        void ToggleMute()
        {
            Cmd("cycle", "mute");
            Osd(mpv.GetFlag("mute") ? L.T("Muted") : L.F("Volume: {0}%", bar.Volume));
        }

        void ToggleSubs()
        {
            Cmd("cycle", "sub-visibility");
            Osd(mpv.GetFlag("sub-visibility") ? L.T("Subtitles: on") : L.T("Subtitles: off"));
        }

        // ---- keyboard seeks (arrow keys). Holding a key repeats ~30 times a second. Sending one "seek" per repeat made the engine
        // flush and restart again and again before it had shown a picture (forward jumps are the worst: the demuxer has to read new
        // data from the disk, backward ones are mostly still in the engine's back buffer), and every repeat also blocked this thread
        // with three synchronous calls. Now: the presses only add up to ONE wanted position; one seek is in flight at a time and
        // the newest wanted position goes out the moment the engine reports the picture of the running one.
        double keyWanted = double.NaN;     // position the key presses want (NaN = nothing waiting)
        bool keyWantedExact;
        bool keySeekInFlight;
        double keyShown = double.NaN;      // position the bar / the text show while the keys are being pressed

        void Seek(double delta, bool exact)
        {
            if (mpv == null || !bar.HasMedia) return;
            // the base is the position of the last key press while its seek is still running (the engine's own position is old by then)
            bool chained = keySeekInFlight || !double.IsNaN(keyWanted);
            double basePos = chained && !double.IsNaN(keyShown) ? keyShown : mpv.GetDouble("time-pos", bar.Position);
            double target = Math.Max(0, Math.Min(bar.Duration, basePos + delta));
            keyShown = target;
            keyWanted = target;
            keyWantedExact = exact;
            // the bar and the text follow the key at once
            seekHold = true; seekTarget = target; seekHoldStart = Environment.TickCount;
            bar.UpdatePosition(target);
            Osd(PlayerBar.FormatTime(target) + " / " + PlayerBar.FormatTime(bar.Duration), 1000);
            // one seek runs at a time: while it runs, the key only moves the wanted position and the engine's "restart" of the
            // running seek sends the newest one (no clock: nothing is resent, nothing is given up before the engine has answered)
            if (!keySeekInFlight) FlushKeySeek();
        }

        void FlushKeySeek()
        {
            if (mpv == null || double.IsNaN(keyWanted)) { if (!keySeekInFlight) keyShown = double.NaN; return; }
            double t = keyWanted;
            keyWanted = double.NaN;
            mpv.CommandAsync("no-osd", "seek", t.ToString("0.###", Inv), keyWantedExact ? "absolute+exact" : "absolute+keyframes");
            keySeekInFlight = true;
            seekHold = true; seekTarget = t; seekHoldStart = Environment.TickCount;
        }

        void SeekTo(double seconds)
        {
            if (mpv == null || !bar.HasMedia) return;
            Cmd("seek", seconds.ToString("0.###", Inv), "absolute");
            Osd(PlayerBar.FormatTime(seconds) + " / " + PlayerBar.FormatTime(bar.Duration), 1000);
        }

        string TrackLabel(string type)
        {
            foreach (Track t in Tracks(type)) if (t.Selected) return t.Label;
            return L.T("Off");
        }

        void CycleTrack(string type, bool down)
        {
            if (down) Cmd("cycle", type, "down"); else Cmd("cycle", type);
            Osd((type == "sub" ? L.T("Subtitle track") : L.T("Audio track")) + ": " + TrackLabel(type == "sub" ? "sub" : "audio"));
        }

        void AddSubDelay(double step)
        {
            double d = Math.Round((mpv.GetDouble("sub-delay", 0) + step) * 1000.0) / 1000.0;
            mpv.SetProperty("sub-delay", d.ToString("0.###", Inv));
            Osd(L.F("Subtitle delay: {0} ms", ((int)Math.Round(d * 1000)).ToString("+0;-0;0", Inv)));
        }

        void AddAudioDelay(double step)
        {
            double d = Math.Round((mpv.GetDouble("audio-delay", 0) + step) * 1000.0) / 1000.0;
            mpv.SetProperty("audio-delay", d.ToString("0.###", Inv));
            Osd(L.F("Audio delay: {0} ms", ((int)Math.Round(d * 1000)).ToString("+0;-0;0", Inv)));
        }

        void Zoom(double step)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            double z = Math.Max(-2.0, Math.Min(3.0, mpv.GetDouble("video-zoom", 0) + step));
            if (Math.Abs(z) < 0.0001) z = 0;
            long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
            mpv.SetPropertyAsync("video-zoom", z.ToString("0.####", Inv));      // does not wait for the engine
            double getMs = Ms(t1 - t0), setMs = Ms(System.Diagnostics.Stopwatch.GetTimestamp() - t1);
            if (getMs + setMs > 5) MpvPlayer.Log(string.Format(Inv, "zoom: reading the zoom took {0:0.0} ms, setting it {1:0.0} ms", getMs, setMs));
            Osd(L.F("Zoom: {0}%", ((int)Math.Round(100.0 * Math.Pow(2.0, z))).ToString(Inv)));
        }

        void ResetZoom()
        {
            mpv.SetProperty("video-zoom", "0");
            Osd(L.F("Zoom: {0}%", "100"));
        }

        void Rotate(int delta)
        {
            rotation = ((rotation + delta) % 360 + 360) % 360;
            mpv.SetProperty("video-rotate", rotation.ToString(Inv));
            Osd(L.F("Rotation: {0}°", rotation));
        }

        void ToggleSharpen() { SetSharpen(!sharpen); }

        void SetSharpen(bool on)
        {
            sharpen = on;
            Settings.Sharpen = sharpen;
            bar.SharpenOn = sharpen;
            bar.Invalidate();
            ApplyShaders();
            Osd(sharpen ? L.F("Sharpen: on ({0}%)", Settings.SharpenAmount) : L.T("Sharpen: off"));
        }

        void SetSharpenAmount(int percent)
        {
            Settings.SharpenAmount = Math.Max(1, Math.Min(200, percent));
            if (!sharpen)
            {
                sharpen = true;
                Settings.Sharpen = true;
                bar.SharpenOn = true;
                bar.Invalidate();
            }
            QueueShaders();        // rate limited, and no on-screen message: the pop-up shows the value
        }

        // ================================================================ pop-ups of the bar buttons

        int popupsOpen;   // while one is open the full screen bar stays visible

        void PopupClosed()
        {
            popupsOpen = Math.Max(0, popupsOpen - 1);
            lastMove = DateTime.UtcNow;
            FocusVideo();
        }

        // A button that opened a pop-up (subtitles, audio, sharpen) also closes it. The press on the button is NOT allowed to close the
        // pop-up (the "click outside" handling of Windows is cancelled for it); the button's own click, at the release, closes it. So the
        // pop-up is never closed and opened again by one click, whatever order Windows handles the messages in, and nothing is timed.
        readonly Dictionary<string, ToolStripDropDown> openPopups = new Dictionary<string, ToolStripDropDown>();

        void TrackPopup(string id, ToolStripDropDown dd)
        {
            openPopups[id] = dd;
            dd.Closing += delegate (object sender, ToolStripDropDownClosingEventArgs e)
            {
                if (e.CloseReason == ToolStripDropDownCloseReason.AppClicked && bar.ButtonScreenBounds(id).Contains(Cursor.Position)) e.Cancel = true;
            };
            dd.Closed += delegate
            {
                ToolStripDropDown cur;
                if (openPopups.TryGetValue(id, out cur) && cur == dd) openPopups.Remove(id);
            };
        }

        /// <summary>The button of an open pop-up was clicked: the pop-up is closed (true); false = none is open, so the button opens it.</summary>
        bool ClosePopup(string id)
        {
            ToolStripDropDown dd;
            if (!openPopups.TryGetValue(id, out dd) || dd.IsDisposed || !dd.Visible) return false;
            dd.Close();
            return true;
        }

        /// <summary>The subtitles button (left click): subtitles on / off. If no track is selected yet, the first one is selected.</summary>
        void ToggleSubsButton()
        {
            List<Track> tracks = Tracks("sub");
            if (tracks.Count == 0) { Osd(L.T("No subtitles in this video")); return; }
            bool any = false;
            foreach (Track t in tracks) if (t.Selected) any = true;
            if (!any)
            {
                mpv.SetProperty("sid", tracks[0].Id.ToString(Inv));
                mpv.SetProperty("sub-visibility", "yes");
                Osd(L.T("Subtitles: on"));
                return;
            }
            ToggleSubs();
        }

        /// <summary>The audio button: the audio tracks (the playing one ticked).</summary>
        void SetSurround(bool on)
        {
            if (mpv == null) return;
            Settings.Surround = on;
            mpv.SetPropertyAsync("audio-channels", on ? "auto-safe" : "stereo");   // the engine opens the sound output again
            Osd(L.F("Audio output: {0}", on ? L.T("5.1 surround") : L.T("Stereo")), 1500);
        }

        void ShowAudioMenu()
        {
            if (mpv == null) return;
            if (ClosePopup("audio")) return;
            ContextMenuStrip m = new ContextMenuStrip();
            StyleDropDown(m);
            List<Track> tracks = Tracks("audio");
            foreach (Track t in tracks)
            {
                int id = t.Id;
                string label = t.Label;
                Add(m.Items, label, "", delegate
                {
                    mpv.SetProperty("aid", id.ToString(Inv));
                    Osd(L.T("Audio track") + ": " + label);
                }, t.Selected);
            }
            if (tracks.Count == 0)
            {
                ToolStripMenuItem none = Add(m.Items, L.T("No audio tracks"), "", null, false);
                none.Enabled = false;
            }

            // the output: stereo (default) or the device's own layout (5.1 for a 5.1 track)
            Sep(m.Items);
            ToolStripMenuItem head = Add(m.Items, L.T("Audio output"), "", null, false);
            head.Enabled = false;
            Add(m.Items, L.T("Stereo"), "", delegate { SetSurround(false); }, !Settings.Surround);
            Add(m.Items, L.T("5.1 surround"), "", delegate { SetSurround(true); }, Settings.Surround);

            popupsOpen++;
            m.Closed += delegate { PopupClosed(); };
            TrackPopup("audio", m);
            Rectangle r = bar.ButtonScreenBounds("audio");
            m.Show(new Point(r.X, r.Y), ToolStripDropDownDirection.AboveRight);
        }

        /// <summary>The subtitles button (right click): the tracks (the selected one ticked), open a file, download from OpenSubtitles.</summary>
        void ShowSubsMenu()
        {
            if (mpv == null) return;
            if (ClosePopup("subs")) return;
            ContextMenuStrip m = new ContextMenuStrip();
            StyleDropDown(m);
            FillSubtitleItems(m.Items, false);
            popupsOpen++;
            m.Closed += delegate { PopupClosed(); };
            TrackPopup("subs", m);
            Rectangle r = bar.ButtonScreenBounds("subs");
            m.Show(new Point(r.X, r.Y), ToolStripDropDownDirection.AboveRight);
        }

        /// <summary>The sharpen button: sharpen on / off + strength, and below it the exposure (HDR to SDR brightness: on / off + nits).</summary>
        void ShowSharpenPanel()
        {
            if (mpv == null) return;
            if (ClosePopup("sharpen")) return;
            int pad = Theme.S(16);
            Panel p = new Panel();
            p.BackColor = Theme.MenuBack;
            p.Size = new Size(Theme.S(320), Theme.S(232));
            int full = p.Width - 2 * pad;

            // ---- sharpen
            DarkToggle t = new DarkToggle(L.T("Sharpen"));
            t.BackColor = Theme.MenuBack;
            t.Font = Theme.UI;
            t.SetBounds(pad, Theme.S(10), full, Theme.S(26));
            t.Checked = sharpen;
            p.Controls.Add(t);

            Label lbl = MakeLabel(L.T("Strength"), Theme.Fore);
            lbl.Location = new Point(pad, Theme.S(46));
            p.Controls.Add(lbl);

            Label val = MakeLabel("", Theme.Fore);
            val.AutoSize = false;
            val.TextAlign = ContentAlignment.MiddleRight;
            val.SetBounds(p.Width - pad - Theme.S(80), Theme.S(44), Theme.S(80), Theme.S(22));
            p.Controls.Add(val);

            // the slider has the whole width of the panel (own row) and moves in steps of 1, so fine adjustment is easy
            DarkSlider s = new DarkSlider();
            s.BackColor = Theme.MenuBack;
            s.Minimum = 5; s.Maximum = 200; s.Step = 1;
            s.Value = Math.Max(5, Settings.SharpenAmount);
            s.SetBounds(pad, Theme.S(66), full, Theme.S(28));
            p.Controls.Add(s);
            val.Text = L.F("{0}%", (int)s.Value);

            bool syncing = false;
            t.CheckedChanged += delegate { if (!syncing) SetSharpen(t.Checked); };
            s.ValueChanged += delegate
            {
                val.Text = L.F("{0}%", (int)s.Value);
                SetSharpenAmount((int)s.Value);
                syncing = true; t.Checked = sharpen; syncing = false;
            };

            // ---- HDR -> SDR brightness
            Panel line = new Panel();
            line.BackColor = Theme.MenuSep;
            line.SetBounds(pad, Theme.S(104), full, 1);
            p.Controls.Add(line);

            DarkToggle ht = new DarkToggle(L.T("Exposure"));
            ht.BackColor = Theme.MenuBack;
            ht.Font = Theme.UI;
            ht.SetBounds(pad, Theme.S(114), full, Theme.S(26));
            ht.Checked = Settings.HdrOn;
            p.Controls.Add(ht);

            Label hl = MakeLabel(L.T("Brightness"), Theme.Fore);
            hl.Location = new Point(pad, Theme.S(150));
            p.Controls.Add(hl);

            Label hv = MakeLabel("", Theme.Fore);
            hv.AutoSize = false;
            hv.TextAlign = ContentAlignment.MiddleRight;
            hv.SetBounds(p.Width - pad - Theme.S(80), Theme.S(148), Theme.S(80), Theme.S(22));
            p.Controls.Add(hv);

            DarkSlider hs = new DarkSlider();
            hs.BackColor = Theme.MenuBack;
            hs.Minimum = 0; hs.Maximum = 400; hs.Step = 1;
            hs.Value = Settings.HdrNits;
            hs.SetBounds(pad, Theme.S(170), full, Theme.S(28));
            p.Controls.Add(hs);
            hv.Text = L.F("{0} nit", (int)hs.Value);

            // faded "back to automatic" icon, bottom left
            ResetIconButton reset = new ResetIconButton();
            reset.BackColor = Theme.MenuBack;
            reset.Location = new Point(pad - Theme.S(4), Theme.S(200));
            p.Controls.Add(reset);
            try { new ToolTip().SetToolTip(reset, L.T("Reset to automatic")); } catch { }

            bool hdrSync = false;
            ht.CheckedChanged += delegate { if (!hdrSync) SetHdrOn(ht.Checked); };
            hs.ValueChanged += delegate
            {
                hv.Text = L.F("{0} nit", (int)hs.Value);
                if (hdrSync) return;
                SetHdrNits((int)hs.Value);
                hdrSync = true; ht.Checked = Settings.HdrOn; hdrSync = false;
            };
            reset.Click += delegate
            {
                hdrSync = true; hs.Value = 200; ht.Checked = false; hdrSync = false;
                hv.Text = L.F("{0} nit", 200);
                Settings.HdrNits = 200;
                SetHdrOn(false);
            };

            ToolStripControlHost host = new ToolStripControlHost(p);
            host.AutoSize = false;
            host.Size = p.Size;
            host.Margin = Padding.Empty;
            host.Padding = Padding.Empty;
            ToolStripDropDown dd = new ToolStripDropDown();
            dd.Padding = new Padding(1);
            dd.BackColor = Theme.MenuBack;
            dd.Items.Add(host);
            popupsOpen++;
            dd.Closed += delegate { PopupClosed(); };
            TrackPopup("sharpen", dd);
            Rectangle r = bar.ButtonScreenBounds("sharpen");
            dd.Show(new Point(r.X, r.Y), ToolStripDropDownDirection.AboveRight);
        }

        static Label MakeLabel(string text, Color fore)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.ForeColor = fore;
            l.BackColor = Theme.MenuBack;
            l.Font = Theme.UI;
            return l;
        }

        void ToggleFlip(bool horizontal)
        {
            if (horizontal) flipH = !flipH; else flipV = !flipV;
            ApplyShaders();
        }

        // the size button: fit -> fill -> center -> stretch -> fit; the OSD tells which one is on now
        void CycleScale()
        {
            string next = PlayerBar.NextScale(scaleMode);
            SetScaleMode(next);
            Osd(L.T("Video size") + ": " + PlayerBar.ScaleName(next));
        }

        void SetScaleMode(string mode)
        {
            scaleMode = mode;
            bar.ScaleMode = mode;
            mpv.SetProperty("panscan", mode == "fill" ? "1" : "0");
            mpv.SetProperty("video-unscaled", mode == "center" ? "yes" : "no");
            mpv.SetProperty("keepaspect", mode == "stretch" ? "no" : "yes");
            if (mode == "fit") mpv.SetProperty("video-zoom", "0");
        }

        void SetAspect(string value)
        {
            aspect = value;
            mpv.SetProperty("video-aspect-override", value);
        }

        void SetSpeed(double v)
        {
            // The sound's speed is the engine's own filter (scaletempo2); nothing is added to the sound chain (Rubber Band and the
            // classic scaletempo were tried: the engine's own one sounds the most natural).
            mpv.SetProperty("speed", v.ToString("0.##", Inv));
            Osd(L.F("Speed: {0}x", SpeedText(v)));
        }

        void FrameStep(bool back)
        {
            Cmd(back ? "frame-back-step" : "frame-step");
        }

        void ToggleTop()
        {
            Settings.AlwaysOnTop = !Settings.AlwaysOnTop;
            TopMost = Settings.AlwaysOnTop || full;
            Osd(Settings.AlwaysOnTop ? L.T("Always on top: on") : L.T("Always on top: off"));
        }

        void Screenshot()
        {
            Cmd("screenshot");
            Osd(L.T("Screenshot saved"));
        }

        void ShowInfo()
        {
            if (mpv == null) return;
            bool restart = false;
            using (InfoForm f = new InfoForm(mpv))
            {
                f.TopMost = TopMost;
                f.ShowDialog(this);
                restart = f.RestartRequested;
            }
            FocusVideo();
            if (restart) RestartApp();
        }

        /// <summary>Starts a new copy of the program (it waits for this one to end) with the same video, then closes this one.</summary>
        void RestartApp()
        {
            string p = mpv != null ? mpv.GetString("path") : null;
            try
            {
                string args = "/waitpid=" + System.Diagnostics.Process.GetCurrentProcess().Id.ToString(Inv);
                if (!string.IsNullOrEmpty(p) && File.Exists(p)) args += " \"" + p + "\"";
                System.Diagnostics.Process.Start(Application.ExecutablePath, args);
            }
            catch { return; }
            Close();
        }

        // ================================================================ opening files

        void OpenDialog()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                string vid = "", aud = "";
                foreach (string x in VideoExt) vid += (vid.Length > 0 ? ";" : "") + "*" + x;
                foreach (string x in AudioExt) aud += (aud.Length > 0 ? ";" : "") + "*" + x;
                d.Filter = L.T("Media files") + "|" + vid + ";" + aud + "|" + L.T("Video files") + "|" + vid + "|" + L.T("Audio files") + "|" + aud +
                           "|" + L.T("All files") + "|*.*";
                if (Settings.LastDir.Length > 0 && Directory.Exists(Settings.LastDir)) d.InitialDirectory = Settings.LastDir;
                if (d.ShowDialog(this) == DialogResult.OK) OpenPath(d.FileName);
            }
            FocusVideo();
        }

        void OpenSubtitleDialog()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                string all = "";
                foreach (string x in SubExt) all += (all.Length > 0 ? ";" : "") + "*" + x;
                d.Filter = L.T("Subtitle files") + "|" + all + "|" + L.T("All files") + "|*.*";
                if (d.ShowDialog(this) == DialogResult.OK) AddSubtitle(d.FileName);
            }
            FocusVideo();
        }

        internal void AddSubtitle(string path)
        {
            if (mpv == null) return;
            mpv.Command("sub-add", path, "select");
            mpv.SetProperty("sub-visibility", "yes");
            Osd(L.F("Subtitle loaded: {0}", Path.GetFileName(path)), 2500);
        }

        static bool IsVideo(string f) { return Array.IndexOf(VideoExt, Path.GetExtension(f).ToLowerInvariant()) >= 0; }
        static bool IsMedia(string f)
        {
            string x = Path.GetExtension(f).ToLowerInvariant();
            return Array.IndexOf(VideoExt, x) >= 0 || Array.IndexOf(AudioExt, x) >= 0;
        }
        static bool IsSub(string f) { return Array.IndexOf(SubExt, Path.GetExtension(f).ToLowerInvariant()) >= 0; }

        /// <summary>Plays a file and queues the other videos of its folder (in Explorer order) so Previous / Next work.</summary>
        internal void OpenPath(string path)
        {
            if (mpv == null || string.IsNullOrEmpty(path)) return;
            try { path = Path.GetFullPath(path); } catch { }

            if (Directory.Exists(path))
            {
                List<string> inDir = new List<string>();
                try { foreach (string f in Directory.GetFiles(path)) if (IsMedia(f)) inDir.Add(f); } catch { }
                if (inDir.Count == 0) return;
                inDir.Sort(delegate (string a, string b) { return Native.StrCmpLogicalW(Path.GetFileName(a), Path.GetFileName(b)); });
                path = inDir[0];
            }
            if (!File.Exists(path)) { Osd(L.F("Cannot play {0}", Path.GetFileName(path)), 3000); return; }

            if (IsSub(path)) { AddSubtitle(path); return; }

            string dir = Path.GetDirectoryName(path);
            Settings.LastDir = dir;
            // All asynchronous: the engine is busy opening the file for a second or two (4K, hardware decoder), and a command that
            // waits for its answer kept the window from drawing and responding for that time (the control bar was a white strip).
            loadWatch = System.Diagnostics.Stopwatch.StartNew();
            loadName = Path.GetFileName(path);
            BeginLoadCover();
            shufflePending = true;
            if (IsAudioFile(path)) FadeSilence(); else SetFade(false);
            mpv.CommandAsync("loadfile", path, "replace");

            List<string> files = new List<string>();
            try { foreach (string f in Directory.GetFiles(dir)) if (IsMedia(f)) files.Add(f); } catch { }
            files.Sort(delegate (string a, string b) { return Native.StrCmpLogicalW(Path.GetFileName(a), Path.GetFileName(b)); });
            int idx = files.FindIndex(delegate (string f) { return string.Equals(f, path, StringComparison.OrdinalIgnoreCase); });
            if (idx < 0 || files.Count < 2 || files.Count > 500) return;

            for (int i = 0; i < idx; i++) mpv.CommandAsync("loadfile", files[i], "insert-at", i.ToString(Inv));   // before the current one
            for (int i = idx + 1; i < files.Count; i++) mpv.CommandAsync("loadfile", files[i], "append");          // after it
        }

        /// <summary>Several dropped videos are played in the order given; a dropped subtitle is added to the playing video.</summary>
        void OpenDropped(string[] paths)
        {
            List<string> videos = new List<string>(), subs = new List<string>();
            foreach (string p in paths)
            {
                if (Directory.Exists(p)) { videos.Add(p); continue; }
                if (IsSub(p)) subs.Add(p); else videos.Add(p);
            }
            if (videos.Count == 1) OpenPath(videos[0]);
            else if (videos.Count > 1)
            {
                videos.Sort(delegate (string a, string b) { return Native.StrCmpLogicalW(Path.GetFileName(a), Path.GetFileName(b)); });
                BeginLoadCover();
                shufflePending = true;
                if (IsAudioFile(videos[0])) FadeSilence(); else SetFade(false);
                mpv.CommandAsync("loadfile", videos[0], "replace");
                for (int i = 1; i < videos.Count; i++) if (File.Exists(videos[i])) mpv.CommandAsync("loadfile", videos[i], "append");
                try { Settings.LastDir = Path.GetDirectoryName(videos[0]); } catch { }
            }
            foreach (string s in subs) AddSubtitle(s);
            FocusVideo();
        }

        void OnDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        void OnDragDrop(object sender, DragEventArgs e)
        {
            string[] dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (dropped == null || dropped.Length == 0) return;
            // let the drag source (Explorer) finish before we start loading
            BeginInvoke(new Action(delegate { Activate(); OpenDropped(dropped); }));
        }

        // ================================================================ menu

        class Track
        {
            public int Id;
            public string Label;
            public bool Selected;
        }

        List<Track> Tracks(string type)
        {
            List<Track> list = new List<Track>();
            int n = mpv.GetInt("track-list/count", 0);
            for (int i = 0; i < n; i++)
            {
                string pre = "track-list/" + i.ToString(Inv) + "/";
                if (mpv.GetString(pre + "type") != type) continue;
                Track t = new Track();
                t.Id = mpv.GetInt(pre + "id", 0);
                string lang = mpv.GetString(pre + "lang"), title = mpv.GetString(pre + "title"), codec = mpv.GetString(pre + "codec");
                string label = t.Id.ToString(Inv);
                if (!string.IsNullOrEmpty(lang)) label += "  " + lang.ToUpperInvariant();
                if (!string.IsNullOrEmpty(title)) label += "  " + title;
                if (!string.IsNullOrEmpty(codec)) label += "  (" + codec + ")";
                t.Label = label;
                t.Selected = mpv.GetFlag(pre + "selected");
                list.Add(t);
            }
            return list;
        }

        static ToolStripMenuItem Add(ToolStripItemCollection items, string text, string shortcut, Action click, bool isChecked, string icon)
        {
            // menu text without trailing dots ("Open file" not "Open file..."); the shortcut keys still work but are not listed
            ToolStripMenuItem mi = new ToolStripMenuItem(text.TrimEnd('.', '\u2026').Replace("&", "&&"));
            mi.Checked = isChecked;
            Image img = Icons.Menu(icon);
            if (img != null) mi.Image = img;
            if (Theme.Win11) mi.Padding = new Padding(Theme.S(14), Theme.S(3), Theme.S(12), Theme.S(3));
            else mi.Padding = new Padding(Theme.S(10), 0, Theme.S(10), 0);   // text closer to the left edge, arrows a little further in
            if (click != null) mi.Click += delegate { click(); };
            items.Add(mi);
            return mi;
        }

        static ToolStripMenuItem Add(ToolStripItemCollection items, string text, string shortcut, Action click, bool isChecked)
        {
            return Add(items, text, shortcut, click, isChecked, null);
        }

        static ToolStripMenuItem Sub(ToolStripItemCollection items, string text, string icon)
        {
            ToolStripMenuItem mi = Add(items, text, "", null, false, icon);
            StyleDropDown(mi.DropDown);
            return mi;
        }

        static void StyleDropDown(ToolStripDropDown dd)
        {
            dd.Font = Theme.UI;   // sub-menus do not inherit the font of the main menu
            ToolStripDropDownMenu dm = dd as ToolStripDropDownMenu;
            if (dm != null)
            {
                dm.ShowImageMargin = false;
                dm.ShowCheckMargin = false;
                dm.ImageScalingSize = new Size(Theme.S(16), Theme.S(16));
            }
            // The drop-down's own Padding is not applied evenly (the first item ended up touching the top edge), so the space at the
            // top and bottom is made of two thin disabled items that are put around the real ones every time the menu opens.
            dd.Padding = Padding.Empty;
            // rounded corners (Windows 11) must be asked for before the window is shown
            Action round = delegate
            {
                if (Theme.Win11 && dd.IsHandleCreated) Native.RoundRegion(dd.Handle, dd.Width, dd.Height, Theme.S(8));
            };
            dd.HandleCreated += delegate { Native.RoundCorners(dd.Handle, Theme.Win11); round(); };
            dd.SizeChanged += delegate { round(); };
            dd.VisibleChanged += delegate { round(); };
            dd.Opening += delegate
            {
                if (dm != null)
                {
                    // the menus have no icons: the left margin is only kept where there are check marks
                    bool anyChecked = false;
                    foreach (ToolStripItem ti in dd.Items)
                    {
                        ToolStripMenuItem tm = ti as ToolStripMenuItem;
                        if (tm != null && tm.Checked) anyChecked = true;
                    }
                    dm.ShowCheckMargin = anyChecked;
                }
                AddMenuPads(dd);
                AlignSubmenu(dd);
            };
            dd.Opened += delegate { AlignSubmenu(dd); };
        }

        // A sub-menu starts at the right edge of its parent menu (as in every Windows menu). Its width only becomes final when it
        // opens (check margin, pads), and WinForms had already put it too far to the right: a gap between the two menus.
        static void AlignSubmenu(ToolStripDropDown dd)
        {
            ToolStripItem owner = dd.OwnerItem;
            if (owner == null) return;
            ToolStripDropDown parent = owner.Owner as ToolStripDropDown;
            if (parent == null || !parent.Visible) return;
            int w = Math.Max(dd.Width, dd.GetPreferredSize(Size.Empty).Width);
            Rectangle pb = parent.Bounds;
            Rectangle area = Screen.FromPoint(new Point(pb.Right, pb.Top)).WorkingArea;
            int x = pb.Right - 1;
            if (x + w > area.Right) x = pb.Left - w + 1;      // no room at the right: to the left of the parent
            if (dd.Left != x) dd.Left = x;
        }

        /// <summary>1.05 1.10 1.15 1.20 keep two decimals; the others are written short (0.5, 1, 1.5).</summary>
        static string SpeedText(double v)
        {
            return (v > 1.0 && v < 1.3 ? v.ToString("0.00", Inv) : v.ToString("0.##", Inv));
        }

        static void AddMenuPads(ToolStripDropDown dd)
        {
            for (int i = dd.Items.Count - 1; i >= 0; i--)
                if ((dd.Items[i].Tag as string) == "pad") dd.Items.RemoveAt(i);
            if (dd.Items.Count == 0) return;
            dd.Items.Insert(0, MenuPad(true));
            dd.Items.Add(MenuPad(false));
        }

        static ToolStripItem MenuPad(bool top)
        {
            ToolStripMenuItem p = new ToolStripMenuItem();
            p.Tag = "pad";
            p.Enabled = false;
            p.AutoSize = false;
            p.Margin = Padding.Empty;
            p.Padding = Padding.Empty;
            p.Size = new Size(Theme.S(10), Theme.Win11 ? Theme.S(4) : Theme.S(2));
            return p;
        }

        static void Sep(ToolStripItemCollection items)
        {
            ToolStripSeparator s = new ToolStripSeparator();
            if (Theme.Win11) s.Margin = new Padding(0, Theme.S(2), 0, Theme.S(2));
            items.Add(s);
        }

        /// <summary>Subtitle tracks (the selected one ticked), "show subtitles", open a file and download from OpenSubtitles.</summary>
        void FillSubtitleItems(ToolStripItemCollection su, bool inMainMenu)
        {
            // the menu of the subtitle button (right click) only has the tracks and "Download subtitles": showing / hiding is the left click
            // of the button, and opening a subtitle file works by dropping it on the window; the main menu keeps all items
            if (inMainMenu)
            {
                Add(su, L.T("Show subtitles"), "V", delegate { ToggleSubs(); }, bar.SubsOn);
                Sep(su);
            }
            bool anySelected = false;
            List<Track> subTracks = Tracks("sub");
            foreach (Track t in subTracks) if (t.Selected) anySelected = true;
            if (inMainMenu)
                Add(su, L.T("Off"), "", delegate { mpv.SetProperty("sid", "no"); Osd(L.T("Subtitles: off")); }, !anySelected);
            foreach (Track t in subTracks)
            {
                int id = t.Id;
                string label = t.Label;
                Add(su, label, "", delegate
                {
                    mpv.SetProperty("sid", id.ToString(Inv));
                    mpv.SetProperty("sub-visibility", "yes");
                    Osd(L.T("Subtitle track") + ": " + label);
                }, t.Selected);
            }
            if (subTracks.Count == 0)
            {
                ToolStripMenuItem none = Add(su, L.T("No subtitles in this video"), "", null, false);
                none.Enabled = false;
            }
            Sep(su);
            if (inMainMenu)
            {
                Add(su, L.T("Open subtitle file..."), "", delegate { OpenSubtitleDialog(); }, false, "subfile");
                Add(su, L.T("Download subtitles"), "D", delegate { ShowSubtitleSearch(); }, false, "download");
            }
            else Add(su, L.T("Download subtitles"), "D", delegate { ShowSubtitleSearch(); }, false, "download");
        }

        internal ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            StyleDropDown(m);
            ToolStripItemCollection it = m.Items;

            // (open file, play / pause, previous / next, full screen, always on top, screenshot, media info and exit are not in
            // this menu: they have buttons in the control bar and keys)

            // ---- Video
            ToolStripMenuItem video = Sub(it, L.T("Video"), "video");
            ToolStripItemCollection v = video.DropDownItems;
            ToolStripMenuItem asp = Sub(v, L.T("Aspect ratio"), null);
            string[][] ratios = { new string[] { L.T("Default"), "-1" }, new string[] { "16:9", "16:9" }, new string[] { "4:3", "4:3" }, new string[] { "21:9", "21:9" },
                                  new string[] { "1:1", "1:1" }, new string[] { "2.35:1", "2.35:1" } };
            foreach (string[] r in ratios)
            {
                string val = r[1];
                Add(asp.DropDownItems, r[0], "", delegate { SetAspect(val); }, aspect == val && scaleMode != "stretch");
            }
            Sep(v);
            Add(v, L.T("Fit to window"), "", delegate { SetScaleMode("fit"); }, scaleMode == "fit");
            Add(v, L.T("Fill window"), "", delegate { SetScaleMode("fill"); }, scaleMode == "fill");
            Add(v, L.T("Center (original size)"), "", delegate { SetScaleMode("center"); }, scaleMode == "center");
            Add(v, L.T("Stretch"), "", delegate { SetScaleMode("stretch"); }, scaleMode == "stretch");
            Sep(v);
            Add(v, L.T("Zoom in"), L.Turkish ? "Ü  +" : "+", delegate { Zoom(0.1); }, false, "zoomin");
            Add(v, L.T("Zoom out"), L.Turkish ? "Ğ  -" : "-", delegate { Zoom(-0.1); }, false, "zoomout");
            Add(v, L.T("Reset zoom"), "Ctrl+0", delegate { ResetZoom(); }, false);
            Sep(v);
            Add(v, L.T("Rotate right"), "R", delegate { Rotate(90); }, false, "rotate");
            Add(v, L.T("Rotate left"), "Shift+R", delegate { Rotate(-90); }, false);
            Add(v, L.T("Flip horizontally"), "", delegate { ToggleFlip(true); }, flipH);
            Add(v, L.T("Flip vertically"), "", delegate { ToggleFlip(false); }, flipV);
            Sep(v);
            Add(v, L.T("Sharpen"), "S", delegate { ToggleSharpen(); }, sharpen, "sharpen");

            // ---- Audio
            ToolStripMenuItem audio = Sub(it, L.T("Audio"), "audio");
            ToolStripItemCollection au = audio.DropDownItems;
            foreach (Track t in Tracks("audio"))
            {
                int id = t.Id;
                Add(au, t.Label, "", delegate { mpv.SetProperty("aid", id.ToString(Inv)); }, t.Selected);
            }
            if (au.Count > 0) Sep(au);
            Add(au, L.T("Mute"), "M", delegate { ToggleMute(); }, bar.Muted, "mute");
            Add(au, L.T("Audio delay -50 ms"), "Ctrl+↓", delegate { AddAudioDelay(-0.05); }, false);
            Add(au, L.T("Audio delay +50 ms"), "Ctrl+↑", delegate { AddAudioDelay(0.05); }, false);

            // ---- Subtitles
            ToolStripMenuItem subs = Sub(it, L.T("Subtitles"), "subs");
            ToolStripItemCollection su = subs.DropDownItems;
            FillSubtitleItems(su, true);
            Sep(su);
            Add(su, L.T("Subtitle delay -250 ms"), "F2", delegate { AddSubDelay(-0.25); }, false);
            Add(su, L.T("Subtitle delay +250 ms"), "F3", delegate { AddSubDelay(0.25); }, false);
            Add(su, L.T("Reset subtitle delay"), "", delegate { mpv.SetProperty("sub-delay", "0"); Osd(L.F("Subtitle delay: {0} ms", "0")); }, false);
            Sep(su);
            Add(su, L.T("Customize subtitles..."), "F4", delegate { ShowSubtitleSettings(); }, false, "settings");

            // ---- Speed
            ToolStripMenuItem speed = Sub(it, L.T("Speed"), "speed");
            double cur = mpv.GetDouble("speed", 1.0);
            foreach (double sp in new double[] { 0.25, 0.5, 0.75, 1.0, 1.05, 1.1, 1.15, 1.2, 1.25, 1.5 })
            {
                double s2 = sp;
                Add(speed.DropDownItems, SpeedText(sp) + "x", "", delegate { SetSpeed(s2); }, Math.Abs(cur - sp) < 0.01);
            }
            Sep(it);

            if (!music && !full) Add(it, L.T("Playlist"), "", delegate { TogglePlaylist(); }, listOpen);
            Add(it, L.T("Media info"), "I", delegate { ShowInfo(); }, false, "info");
            Add(it, L.T("Settings"), "F4", delegate { ShowSubtitleSettings(); }, false, "settings");

            m.Closed += delegate { FocusVideo(); };
            return m;
        }

        void ShowMenu()
        {
            if (mpv == null) return;
            MenusShown++;
            ContextMenuStrip m = BuildMenu();
            popupsOpen++;
            m.Closed += delegate { popupsOpen = Math.Max(0, popupsOpen - 1); lastMove = DateTime.UtcNow; };
            m.Show(Cursor.Position);
        }

        void ShowSubtitleSettings()
        {
            int style = 0;
            using (SubtitleForm f = new SubtitleForm(delegate { ApplyLook(); }))
            {
                f.TopMost = TopMost;
                f.ShowDialog(this);
                style = f.StyleChoice;
            }
            if (style != 0 && (style == 2) != Theme.Win11) SetStyle(style);   // the style picked on the Appearance tab
            FocusVideo();
        }

        void ShowSubtitleSearch()
        {
            if (mpv == null) return;
            string path = mpv.GetString("path");
            if (string.IsNullOrEmpty(path) || !bar.HasMedia) { Osd(L.T("Open a video first")); return; }
            using (SubtitleSearchForm f = new SubtitleSearchForm(path, mpv.GetString("media-title"), VideoFps(), AddSubtitle))
            {
                f.TopMost = TopMost;
                f.ShowDialog(this);
            }
            FocusVideo();
        }

        // frame rate of the playing video (the container's, else the one the engine measured), 0 = not known
        double VideoFps()
        {
            double f = mpv.GetDouble("container-fps", 0);
            if (f <= 0) f = mpv.GetDouble("estimated-vf-fps", 0);
            return f > 0 ? f : 0;
        }

        void SetStyle(int choice)
        {
            Settings.Style = choice;
            Theme.Init(choice);
            RestyleAll();
        }

        void RestyleAll()
        {
            bar.RestyleBar();
            bar.Height = bar.PreferredHeight;
            BackColor = Native.Diag ? Color.Red : Color.Black;
            Native.RoundCorners(Handle, Theme.Win11 && !full);
            if (overlay != null)
            {
                overlay.BackColor = Theme.BarBack;
                if (full) overlay.Attach(bar, Screen.FromControl(this).Bounds);
                overlay.Invalidate(true);
            }
            ApplyLook();
        }

        // the user can change the accent colour or theme while the player is open
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0112)          // WM_SYSCOMMAND: maximise / restore (button, title bar double click, Win+Up)
            {
                int sc = m.WParam.ToInt32() & 0xFFF0;
                if ((sc == 0xF030 || sc == 0xF120) && !sizing && !switching) HideChild(true);   // hidden BEFORE the size changes
            }
            else if (m.Msg == 0x0014)     // WM_ERASEBKGND: newly exposed parts of the window are black at once (children are clipped out)
            {
                if (Native.Diag ? Native.EraseColor(Handle, m.WParam, 255, 0, 0) : Native.EraseBlack(Handle, m.WParam)) { m.Result = (IntPtr)1; return; }
            }
            else if (m.Msg == 0x0086)     // WM_NCACTIVATE (logged, to see what changes the title bar)
            {
                MpvPlayer.Log("title bar " + (m.WParam != IntPtr.Zero ? "active" : "inactive"));
            }
            else if (m.Msg == 0x0214 && coverMode && coverW > 0 && coverH > 0 && !full && WindowState == FormWindowState.Normal)   // WM_SIZING
            {
                KeepCoverShape(ref m);
            }
            else if (m.Msg == 0x0231)     // WM_ENTERSIZEMOVE
            {
                // the nearly invisible mouse layer over the video follows the window with a delay: it is hidden (see
                // HideInputWhileSizing) once the window really moves or changes size
                sizing = true;
                frozenSize = host.ClientSize;
                showTimer.Stop();
                ProbeStart();
            }
            else if (m.Msg == 0x0232)     // WM_EXITSIZEMOVE
            {
                sizing = false;
                ProbeEnd();
                if (coverMode && !full && WindowState == FormWindowState.Normal) coverUserW = host.ClientSize.Width;   // kept for the next songs
                if (inputHiddenBySizing)
                {
                    inputHiddenBySizing = false;
                    if (input != null && !input.IsDisposed && !full) { PositionInput(); input.Show(); }
                }
                // moving the window by its title bar also ends here: only act if the size really changed
                if (childHidden)
                {
                    HideChild();
                    FixChild();
                    ScheduleShowChild();
                }
                else if (host.ClientSize != frozenSize)
                {
                    // the video window is just brought to the new size (no hiding: the picture used to blink here)
                    FixChild();
                    if (mpv != null) mpv.SetPropertyAsync("video-pan-x", "0");   // makes the engine draw the current frame again (also while paused)
                }
            }
            base.WndProc(ref m);
            if (m.Msg == 0x02E0 /* WM_DPICHANGED */)
            {
                SizingRect sr = (SizingRect)System.Runtime.InteropServices.Marshal.PtrToStructure(m.LParam, typeof(SizingRect));
                ApplyDpi(m.WParam.ToInt32() & 0xFFFF, Rectangle.FromLTRB(sr.Left, sr.Top, sr.Right, sr.Bottom));
            }
            if (m.Msg == 0x0320 /* WM_DWMCOLORIZATIONCOLORCHANGED */ || m.Msg == 0x031A /* WM_THEMECHANGED */)
            {
                Theme.RefreshAccent();
                if (Settings.Style == 0) Theme.Init(0);
                if (bar != null && mpv != null) RestyleAll();
            }
        }

        // ================================================================ full screen

        void ToggleFull()
        {
            if (musicPanel != null) musicPanel.Visible = false;
            if (music) MinimumSize = Size.Empty;
            if (!full && viewMode != ViewMode.Normal) SetViewMode(ViewMode.Normal);   // full screen is always made from the normal view
            // Direct and nothing in between: no cover window, no hiding of the video window, no kept picture. The steps (border,
            // size, bar) run in one go; the video window follows at once and stays visible, the engine redraws at the new size.
            fsWatch = System.Diagnostics.Stopwatch.StartNew();
            // The engine's window changes size at once but draws at the new size a few frames later: until then its old picture
            // was stretched to the new shape (squeezed / pulled in height, then it settled). The picture layer holds the last
            // picture with its own shape (scaled, with black bars if the shape differs) until the engine has drawn again.
            // With the blt swap chain (d3d11-flip=no) the old picture is no longer stretched, so no picture of the old window is laid
            // over the video any more (it showed up as a second image on top of the live one).
            bool layered = false;
            switching = true;
            Native.Transitions(Handle, false);       // no zoom animation for this change
            try { ToggleFullSteps(); }
            finally
            {
                switching = false;
                FixChild();
                Native.RedrawAll(Handle);
                Native.Transitions(Handle, true);
                if (full && overlay != null) { overlay.Show(); ApplySubPos(); }
                if (layered)
                {
                    fsFreeze = true;                 // released shortly after the engine reports the new size (OnOsdSize)
                    unfreezeTimer.Stop(); unfreezeTimer.Interval = 450; unfreezeTimer.Start();   // (at the latest)
                }
                if (mpv != null) mpv.SetPropertyAsync("video-pan-x", "0");   // draw the current frame at the new size (also while paused)
                MpvPlayer.Log("timing: full screen took " + fsWatch.ElapsedMilliseconds + " ms");
                fsEngineWatch.Reset(); fsEngineWatch.Start();   // how long until the engine reports the new size (diagnosis only)
                fsWatch = null;
            }
            FocusVideo();
        }

        void ToggleFullSteps()
        {
            // Same order as MPC-HC's ToggleFullscreen: everything that is not visible yet is done first, then the window changes in
            // one block and the video window follows IMMEDIATELY (MPC: SetWindowPos, then MoveVideoWindow). Before, the video window
            // was only resized at the very end, 20-50 ms after the frame had changed, and showed its old picture in the top-left
            // corner (with the old size) all that time because the engine did not even know the new size yet.
            if (!full)
            {
                prevState = WindowState;
                prevBorder = FormBorderStyle;
                prevBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                full = true;
                Rectangle screen = Screen.FromControl(this).Bounds;

                // before: nothing of this is painted until the end, so nothing is seen
                Controls.Remove(bar);
                if (overlay == null) overlay = new BarOverlay(input != null ? (Form)input : this);
                overlay.Attach(bar, screen);          // shown at the end of ToggleFull, not while the window changes
                Native.RoundCorners(Handle, false);   // a full screen picture must keep square corners
                TopMost = true;

                // the change: frame, state and size, then the video window
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Normal;
                Bounds = screen;
                switching = false;
                FixChild();

                // after
                PositionInput();
                ApplySubPos();
                lastMove = DateTime.UtcNow;
                lastCursor = Cursor.Position;
                hideTimer.Start();
            }
            else
            {
                full = false;
                hideTimer.Stop();

                // before
                if (overlay != null) overlay.Detach(bar);
                bar.Dock = DockStyle.Bottom;
                bar.Height = bar.PreferredHeight;
                Controls.Add(bar);

                // the change
                FormBorderStyle = prevBorder;
                WindowState = prevState;
                if (prevState == FormWindowState.Normal) Bounds = prevBounds;
                switching = false;
                FixChild();

                // after
                Native.RoundCorners(Handle, Theme.Win11);
                TopMost = Settings.AlwaysOnTop;
                if (input != null) input.HideCursor(false);
                ApplySubPos();
            }
            if (input != null) { input.TopMost = full || Settings.AlwaysOnTop; PositionInput(); }
            bar.IsFull = full;
            if (musicPanel != null) { musicPanel.Visible = (music || listOpen) && !full; PositionInput(); }
            if (music) ApplyMinimumSize();
            bar.Invalidate();
        }

        void OnMouseMoved()
        {
            Point p = Cursor.Position;
            if (p == lastCursor) return;      // not a real movement (see InputOverlay.OnMouseMove)
            lastCursor = p;
            lastMove = DateTime.UtcNow;
            if (input != null) input.HideCursor(false);
            if (full && overlay != null && !overlay.Visible) { overlay.Show(); ApplySubPos(); }
        }

        void HideOverlayWhenIdle()
        {
            if (!full || overlay == null || !overlay.Visible) return;
            if ((DateTime.UtcNow - lastMove).TotalMilliseconds < 1500) return;   // the bar goes 1.5 s after the last movement
            Point p = Cursor.Position;
            if (overlay.Bounds.Contains(p) || bar.IsSeeking) { lastMove = DateTime.UtcNow; return; }
            if (DialogOpen() || popupsOpen > 0) return;
            lastCursor = p;
            overlay.Hide();
            ApplySubPos();
            if (input != null) input.HideCursor(true);
        }

        static bool DialogOpen()
        {
            foreach (Form f in Application.OpenForms) if (f.Modal && f.Visible) return true;
            return false;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (mpv != null) StepVolume(e.Delta > 0 ? 5 : -5);
        }

        // ================================================================ keyboard

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (mpv != null && HandleKey(keyData)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Keys that are not characters: arrows, function keys, Space, Enter, and anything with Ctrl or Alt.</summary>
        internal bool HandleKey(Keys k)
        {
            string id = Keymap.Find(Keymap.FromKeyData(k));
            return id != null && RunAction(id);
        }

        /// <summary>Printable keys, by the character typed, so they work on every keyboard layout (Turkish ğ and ü included).</summary>
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (mpv == null || e.Handled) return;
            if (HandleChar(e.KeyChar)) e.Handled = true;
        }

        internal bool HandleChar(char c)
        {
            string id = Keymap.Find(Keymap.FromChar(c));
            return id != null && RunAction(id);
        }

        // ---- what each shortcut does (the keys are in Keymap.cs and can be changed in the settings)

        Dictionary<string, Func<bool>> actions;

        bool RunAction(string id)
        {
            if (actions == null) BuildActions();
            Func<bool> f;
            return actions.TryGetValue(id, out f) && f();
        }

        void BuildActions()
        {
            actions = new Dictionary<string, Func<bool>>();
            actions["play"] = delegate { TogglePause(); return true; };
            actions["prev"] = delegate { Prev(); return true; };
            actions["next"] = delegate { Next(); return true; };
            actions["open"] = delegate { OpenDialog(); return true; };
            actions["full"] = delegate { ToggleFull(); return true; };
            actions["viewminimal"] = delegate { return SetViewMode(ViewMode.Minimal); };
            actions["viewcompact"] = delegate { return SetViewMode(ViewMode.Compact); };
            actions["viewnormal"] = delegate { return SetViewMode(ViewMode.Normal); };
            actions["exitfull"] = delegate { if (full) { ToggleFull(); return true; } return false; };
            actions["top"] = delegate { ToggleTop(); return true; };
            actions["screenshot"] = delegate { Screenshot(); return true; };
            actions["info"] = delegate { ShowInfo(); return true; };
            actions["seekb5"] = delegate { Seek(-5, false); return true; };
            actions["seekf5"] = delegate { Seek(5, false); return true; };
            actions["seekb1"] = delegate { Seek(-1, true); return true; };
            actions["seekf1"] = delegate { Seek(1, true); return true; };
            actions["seekb30"] = delegate { Seek(-30, false); return true; };
            actions["seekf30"] = delegate { Seek(30, false); return true; };
            actions["home"] = delegate { SeekTo(0); return true; };
            actions["framenext"] = delegate { FrameStep(false); return true; };
            actions["frameprev"] = delegate { FrameStep(true); return true; };
            actions["volup"] = delegate { StepVolume(5); return true; };
            actions["voldown"] = delegate { StepVolume(-5); return true; };
            actions["mute"] = delegate { ToggleMute(); return true; };
            actions["adelayminus"] = delegate { AddAudioDelay(-0.05); return true; };
            actions["adelayplus"] = delegate { AddAudioDelay(0.05); return true; };
            actions["sdelayminus"] = delegate { AddSubDelay(-0.25); return true; };
            actions["sdelayplus"] = delegate { AddSubDelay(0.25); return true; };
            actions["subs"] = delegate { ToggleSubs(); return true; };
            actions["subnext"] = delegate { CycleTrack("sub", false); return true; };
            actions["subprev"] = delegate { CycleTrack("sub", true); return true; };
            actions["audionext"] = delegate { CycleTrack("audio", false); return true; };
            actions["subsearch"] = delegate { ShowSubtitleSearch(); return true; };
            actions["settings"] = delegate { ShowSubtitleSettings(); return true; };
            actions["speeddown"] = delegate { SetSpeed(Math.Max(0.1, mpv.GetDouble("speed", 1.0) * 0.9091)); return true; };
            actions["speedup"] = delegate { SetSpeed(Math.Min(8.0, mpv.GetDouble("speed", 1.0) * 1.1)); return true; };
            actions["speedreset"] = delegate { SetSpeed(1.0); return true; };
            actions["sharpen"] = delegate { ToggleSharpen(); return true; };
            actions["rotater"] = delegate { Rotate(90); return true; };
            actions["rotatel"] = delegate { Rotate(-90); return true; };
            actions["zoomin"] = delegate { Zoom(0.1); return true; };
            actions["zoomout"] = delegate { Zoom(-0.1); return true; };
            actions["zoomreset"] = delegate { ResetZoom(); return true; };
        }

        // ================================================================ window

        void ApplyPlacement()
        {
            bool ok = Settings.W >= 300 && Settings.H >= 200;
            Rectangle r = new Rectangle(Settings.X, Settings.Y, Settings.W, Settings.H);
            if (ok)
            {
                ok = false;
                foreach (Screen sc in Screen.AllScreens)
                {
                    Rectangle inter = Rectangle.Intersect(sc.WorkingArea, r);
                    if (inter.Width >= 100 && inter.Height >= 50) ok = true;
                }
            }
            if (ok) { StartPosition = FormStartPosition.Manual; Bounds = r; }
            else StartPosition = FormStartPosition.CenterScreen;
            if (Settings.Maximized) WindowState = FormWindowState.Maximized;
            TopMost = Settings.AlwaysOnTop;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel) return;
            // the window disappears at once; closing the engine below takes a moment and would flash white
            revealTimer.Stop();
            if (input != null && !input.IsDisposed) input.Hide();
            if (overlay != null) overlay.Hide();
            Native.Cloak(Handle, true);
            hideTimer.Stop();
            Rectangle b = full ? prevBounds : (WindowState == FormWindowState.Normal ? Bounds : RestoreBounds);
            Settings.X = b.X; Settings.Y = b.Y; Settings.W = b.Width; Settings.H = b.Height;
            Settings.Maximized = full ? prevState == FormWindowState.Maximized : WindowState == FormWindowState.Maximized;
            Settings.Save();
            childTimer.Stop();
            durGoneTimer.Stop();
            if (mediaKeys != null) { mediaKeys.Dispose(); mediaKeys = null; }
            loadGuard.Stop();
            unfreezeTimer.Stop();
            freezeTimer.Stop();
            pxTimer.Stop();
            showTimer.Stop();
            if (overlay != null) { overlay.Hide(); }
            if (input != null) { input.Close(); input = null; }
            if (mpv != null) { mpv.Dispose(); mpv = null; }
        }
    }
}
