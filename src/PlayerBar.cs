using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    /// <summary>
    /// The control bar, laid out like MPC-HC: the seek bar spans the whole width on the first row; on the second row
    /// subtitles / sharpen / info and the time on the left, previous / play / next in the middle, mute + volume on the right.
    /// The bar always fills the full width of the window. Drawn in the Windows 10 or Windows 11 style with the accent colour.
    /// </summary>
    internal class PlayerBar : Control
    {
        class Btn
        {
            public string Id;
            public Rectangle Rect;
        }

        // ---- state shown by the bar (set by the player)
        public double Position, Duration;
        public bool Paused = true, Muted, HasMedia, CanPrev, CanNext, SubsOn, SharpenOn;
        public int Volume = 80;
        bool music;
        public bool Music { get { return music; } set { if (music != value) { music = value; btns.Clear(); Invalidate(); } } }   // yerleşim yeniden hesaplanır
        public bool Shuffle;                      // müzik modu: Karışık / Tekrarla tuşları
        public int Repeat;                               // 0 = kapalı, 1 = tümü, 2 = tek
        public bool IsFull;                              // full screen: the button shows "leave"
        string scaleMode = "fit";
        /// <summary>Video size mode: "fit", "fill", "center" or "stretch" (the icon of the size button)</summary>
        public string ScaleMode { get { return scaleMode; } set { if (scaleMode != value) { scaleMode = value; Invalidate(); } } }

        // ---- notifications
        public event Action<string> Command;            // "play", "prev", "next", "mute", "subs" (left click: on / off), "subs-menu" (right click), "audio", "sharpen", "info"
        public event Action<double, bool> SeekRequested; // seconds, final (button released)
        public event Action<int> VolumeRequested;        // 0..100

        public const int MaxVolume = 100;

        readonly List<Btn> btns = new List<Btn>();
        Rectangle seekRect, volRect, timeRect;
        int cw = -1, ch = -1;
        UiStyle cstyle;

        int hot = -1, down = -1, rightDown = -1;
        bool seekHot, seekDrag, volHot, volDrag;
        double dragTime;
        int hoverX;
        DateTime lastSeekSent = DateTime.MinValue;
        // Dragging the seek slider: the thumb follows the pointer and the picture follows it live (a request for every pointer move,
        // the form decides how many of them really go to the engine). Like Media Player Classic (PlayerSeekBar.cpp) the video is
        // also asked when the pointer rests for 100 ms (hover timer, restarted by every movement) and at the release.
        const int HoverRestMs = 100;
        readonly Timer hoverTimer = new Timer();
        double hoverPos = double.NaN;   // the position of the last request made because the pointer rested
        int lastLive;                   // TickCount of the last live request
        /// <summary>True while a request comes from the pointer resting (not from a movement)</summary>
        public bool SeekFromRest;

        public PlayerBar()
        {
            // No ControlStyles.OptimizedDoubleBuffer: Windows Forms allocates that buffer outside OnPaint, and an error there
            // (low memory / GDI handles, a size of 0) cannot be caught: it leaves the red cross over the bar for good.
            // The bar buffers itself in OnPaint instead, inside the try / catch.
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, false);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            BackColor = Theme.BarBack;
            ForeColor = Theme.Fore;
            Font = Theme.UI;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // The bar paints itself and does not erase its background, so until its first paint it showed the window class's
            // default white (a white strip under the picture while the window opens). It shows its own colour now.
            Native.ClassBrush(Handle, Theme.BarBack);
        }

        protected override void WndProc(ref Message m)
        {
            // WM_ERASEBKGND: only BEFORE the first paint the bar's own colour is filled (with AllPaintingInWmPaint nothing was
            // drawn here, so the strip showed white until the first paint: a white flash when the app starts). After that
            // nothing is erased: the bar redraws itself in one piece, and an erase on every repaint made the bar flicker.
            if (m.Msg == 0x0014)
            {
                if (!everPainted)
                {
                    Color c = Theme.BarBack;
                    Native.EraseColor(Handle, m.WParam, c.R, c.G, c.B);
                }
                m.Result = (IntPtr)1;
                return;
            }
            base.WndProc(ref m);
        }

        public bool IsSeeking { get { return seekDrag; } }
        /// <summary>Width in pixels of the seek rail (used to turn pointer distance into preview steps).</summary>
        public int SeekWidth { get { return Math.Max(1, seekRect.Width - 2 * SliderPaint.Inset); } }

        /// <summary>Repaints only the seek slider and the time tip under it (not the buttons): while dragging or hovering the
        /// slider the whole bar used to be redrawn for every mouse movement.</summary>
        void InvalidateSeekBand()
        {
            Invalidate(new Rectangle(0, 0, Width, Math.Min(Height, seekRect.Bottom + Theme.S(34))));
        }

        double paintedThumbX = -1;   // where the seek thumb was last drawn (pixels from the start of the rail)

        double ThumbX(double pos)
        {
            int w = Math.Max(1, seekRect.Width - 2 * SliderPaint.Inset);
            return Duration > 0 ? w * Math.Max(0.0, Math.Min(1.0, pos / Duration)) : 0;
        }

        /// <summary>
        /// Playback position from the engine (about 12 times a second). Repaints only the seek slider, and only once the thumb
        /// has moved at least half a pixel, and the time text, and only when the shown second changes. Repainting the whole bar
        /// (all icons, anti-aliased) for every tick made playback hitch.
        /// </summary>
        public void UpdatePosition(double pos)
        {
            if (double.IsNaN(pos) || pos < 0) pos = 0;
            ComputeLayout();
            bool secChanged = (int)Position != (int)pos;
            Position = pos;
            if (!IsHandleCreated || !Visible) return;
            if (paintedThumbX < 0 || Math.Abs(ThumbX(pos) - paintedThumbX) >= 0.5)
                Invalidate(Rectangle.Inflate(seekRect, 2, 2));
            if (secChanged && timeRect.Width > 0) Invalidate(timeRect);
        }

        bool compact;
        /// <summary>Compact view: only the seek slider and the time (no buttons, no volume).</summary>
        public bool Compact
        {
            get { return compact; }
            set { if (compact == value) return; compact = value; cw = -1; Invalidate(); }
        }

        public int PreferredHeight { get { return compact ? Theme.S(34) : Theme.S(82); } }

        public void RestyleBar()
        {
            cw = -1;
            BackColor = Theme.BarBack;
            Font = Theme.UI;
            Invalidate();
        }

        // -------------------------------------------------------------- layout

        void ComputeLayout()
        {
            if (btns.Count > 0 && cw == Width && ch == Height && cstyle == Theme.Style) return;
            cw = Width; ch = Height; cstyle = Theme.Style;
            btns.Clear();

            bool w11 = Theme.Win11;
            int pad = Theme.S(10);

            if (compact)
            {
                int tw = Theme.S(118);                       // the time, right of the slider
                seekRect = new Rectangle(pad, Theme.S(5), Math.Max(Theme.S(40), Width - 3 * pad - tw), Theme.S(24));
                timeRect = new Rectangle(seekRect.Right + pad, 0, Math.Max(0, Width - seekRect.Right - 2 * pad), Height);
                volRect = Rectangle.Empty;
                return;
            }

            // row 1: the seek bar over the whole width
            seekRect = new Rectangle(pad, Theme.S(6), Width - 2 * pad, Theme.S(24));

            // row 2
            int y2 = seekRect.Bottom + Theme.S(4);
            int bh = Height - y2 - Theme.S(8);
            int bw = Theme.S(42);

            // a narrow window (a small music window): the time at the left, prev / play / next in the middle and mute at the
            // right; the subtitle, audio and sharpen buttons and the volume slider need the room of a normal window
            bool narrow = Width < Theme.S(600);

            int x = pad;
            if (!narrow)
            {
                Add("subs", x, y2, bw, bh); x += bw;
                Add("audio", x, y2, bw, bh); x += bw;
                Add("sharpen", x, y2, bw, bh); x += bw;
            }
            timeRect = new Rectangle(x + (narrow ? 0 : Theme.S(10)), y2, Theme.S(150), bh);

            int pw = Theme.S(54);
            // 5 seconds back / forward at the two sides of previous / next, only in a window wide enough to leave the time its room
            bool skip = !narrow && Width >= Theme.S(760);
            int side = skip ? bw : 0;
            int x0 = (Width - (2 * bw + pw + 2 * side)) / 2 + side;
            if (skip) Add("back5", x0 - bw, y2, bw, bh);
            Add("prev", x0, y2, bw, bh);
            Add("play", x0 + bw, y2, pw, bh);
            Add("next", x0 + bw + pw, y2, bw, bh);
            if (skip) Add("fwd5", x0 + 2 * bw + pw, y2, bw, bh);

            if (Music)
            {
                Add("shuffle", x0 - bw - side, y2, bw, bh);
                Add("repeat", x0 + 2 * bw + pw + side, y2, bw, bh);
            }

            if (narrow)
            {
                volRect = Rectangle.Empty;
                Add("mute", Width - pad - bw, y2, bw, bh);
            }
            else
            {
                int vw = Theme.S(112);
                int right = Width - pad;
                if (Width >= Theme.S(700))
                {
                    // right of the volume slider: the video size button, then full screen (at the very right)
                    Add("scale", right - 2 * bw, y2, bw, bh);
                    Add("fs", right - bw, y2, bw, bh);
                    right -= 2 * bw + Theme.S(16);
                }
                volRect = new Rectangle(right - vw, y2, vw, bh);
                Add("mute", volRect.X - bw, y2, bw, bh);
            }

            // very narrow window: keep the time from running into the middle buttons
            int stop = x0 - side - Theme.S(4) - (Music ? bw : 0);
            if (timeRect.Right > stop) timeRect.Width = Math.Max(0, stop - timeRect.X);
        }

        void Add(string id, int x, int y, int w, int h)
        {
            Btn b = new Btn();
            b.Id = id;
            b.Rect = new Rectangle(x, y, w, h);
            btns.Add(b);
        }

        /// <summary>Where a button is, in screen coordinates (to open its pop-up above it).</summary>
        public Rectangle ButtonScreenBounds(string id)
        {
            ComputeLayout();
            foreach (Btn b in btns) if (b.Id == id) return RectangleToScreen(b.Rect);
            return RectangleToScreen(ClientRectangle);
        }

        int HitButton(Point p)
        {
            ComputeLayout();
            for (int i = 0; i < btns.Count; i++) if (btns[i].Rect.Contains(p)) return i;
            return -1;
        }

        bool EnabledBtn(string id)
        {
            switch (id)
            {
                case "prev": return CanPrev;
                case "next": return CanNext;
                case "subs": return HasMedia;
                case "audio": return HasMedia;
                case "back5": return HasMedia;
                case "fwd5": return HasMedia;
                case "info": return true;      // the About window is reachable without a video
                default: return true;      // play (opens a file when idle), mute, sharpen
            }
        }

        // --------------------------------------------------------------- mouse

        double TimeAt(int x) { return SliderPaint.FractionAt(seekRect, x) * Duration; }

        int VolumeAt(int x) { return (int)Math.Round(SliderPaint.FractionAt(volRect, x) * MaxVolume); }

        /// <summary>The mouse's side buttons (M4 = back, M5 = forward): false = back, true = forward.</summary>
        public event Action<bool> SideButton;

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.XButton1 || e.Button == MouseButtons.XButton2)
            {
                if (SideButton != null) SideButton(e.Button == MouseButtons.XButton2);
                return;
            }
            if (e.Button == MouseButtons.Right)
            {
                ComputeLayout();
                int rb = HitButton(e.Location);
                if (rb >= 0 && btns[rb].Id == "subs" && EnabledBtn("subs")) { rightDown = rb; Invalidate(); }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            ComputeLayout();
            if (HasMedia && Duration > 0 && seekRect.Contains(e.Location))
            {
                seekDrag = true;
                Capture = true;
                hoverPos = double.NaN;
                dragTime = TimeAt(e.X);
                Position = dragTime;
                RaiseLive(true);              // a click shows its picture at once
                RestartHoverTimer();
                InvalidateSeekBand();
                return;
            }
            if (volRect.Contains(e.Location))
            {
                volDrag = true;
                Capture = true;
                Volume = VolumeAt(e.X);
                if (VolumeRequested != null) VolumeRequested(Volume);
                Invalidate();
                return;
            }
            int b = HitButton(e.Location);
            if (b >= 0 && EnabledBtn(btns[b].Id)) { down = b; Invalidate(); }
        }

        void RestartHoverTimer()
        {
            if (hoverTimer.Interval != HoverRestMs) { hoverTimer.Interval = HoverRestMs; hoverTimer.Tick += OnHoverRest; }
            hoverTimer.Stop();
            hoverTimer.Start();
        }

        void RaiseLive(bool force)
        {
            int now = Environment.TickCount;
            if (!force && unchecked(now - lastLive) < 15) return;     // not more often than every 15 ms
            lastLive = now;
            SeekFromRest = false;
            if (SeekRequested != null) SeekRequested(dragTime, false);
        }

        // the pointer rested for 100 ms with the button down (MPC: TIMER_HOVER_CAPTURED -> SyncVideoToThumb): this position is asked
        // even when the pointer was too fast for live pictures before
        void OnHoverRest(object sender, EventArgs e)
        {
            hoverTimer.Stop();
            if (!seekDrag || SeekRequested == null) return;
            if (double.IsNaN(hoverPos) || hoverPos != dragTime)
            {
                hoverPos = dragTime;
                SeekFromRest = true;
                SeekRequested(dragTime, false);
                SeekFromRest = false;
            }
        }

        void FinishSeekDrag()
        {
            hoverTimer.Stop();
            SeekFromRest = false;
            if (SeekRequested != null) SeekRequested(dragTime, true);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            ComputeLayout();
            hoverX = e.X;
            if (seekDrag)
            {
                dragTime = TimeAt(e.X);
                Position = dragTime;
                RaiseLive(false);
                RestartHoverTimer();
                InvalidateSeekBand();
                return;
            }
            if (volDrag)
            {
                Volume = VolumeAt(e.X);
                if (VolumeRequested != null) VolumeRequested(Volume);
                Invalidate();
                return;
            }
            int b = HitButton(e.Location);
            bool sh = HasMedia && Duration > 0 && seekRect.Contains(e.Location);
            bool vh = volRect.Contains(e.Location);
            if (b != hot || sh != seekHot || vh != volHot || sh || vh)
            {
                bool onlySeek = sh && seekHot && b == hot && !vh && !volHot;   // just moving along the seek slider
                hot = b; seekHot = sh; volHot = vh;
                if (onlySeek) InvalidateSeekBand(); else Invalidate();
            }
            Cursor = (b >= 0 && EnabledBtn(btns[b].Id)) || sh || vh ? Cursors.Hand : Cursors.Default;
        }

        // the pointer was taken away in the middle of a drag (another window, Alt+Tab): end it as if it were released
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (seekDrag && !Capture)
            {
                seekDrag = false;
                FinishSeekDrag();
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right)
            {
                int rd = rightDown;
                rightDown = -1;
                Invalidate();
                if (rd >= 0 && HitButton(e.Location) == rd && Command != null) Command("subs-menu");
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            if (seekDrag)
            {
                seekDrag = false;
                Capture = false;
                Position = dragTime;      // stays where the last movement left it (no jump back to the old position)
                FinishSeekDrag();
                Invalidate();
                return;
            }
            if (volDrag) { volDrag = false; Capture = false; Invalidate(); return; }
            if (down >= 0)
            {
                int b = HitButton(e.Location), d = down;
                down = -1;
                Invalidate();
                if (clickLogged++ < 20) MpvPlayer.Log("bar click: " + btns[d].Id + (b == d ? "" : " (released elsewhere)") + (Command == null ? " (no handler)" : ""));
                if (b == d && Command != null) Command(btns[d].Id);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hot != -1 || seekHot || volHot) { hot = -1; seekHot = false; volHot = false; Invalidate(); }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int v = Math.Max(0, Math.Min(MaxVolume, Volume + (e.Delta > 0 ? 5 : -5)));
            Volume = v;
            if (VolumeRequested != null) VolumeRequested(v);
            Invalidate();
        }

        // --------------------------------------------------------------- paint

        public static string FormatTime(double s)
        {
            if (double.IsNaN(s) || s < 0) s = 0;
            int t = (int)s;
            int h = t / 3600, m = (t / 60) % 60, sec = t % 60;
            return h > 0 ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", h, m, sec)
                         : string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", m, sec);
        }

        // the background is painted in OnPaint (AllPaintingInWmPaint); an error in the default background painting would
        // also leave the red cross, so there is none
        protected override void OnPaintBackground(PaintEventArgs e) { }

        bool everPainted;

        // paint time of the bar (measured, see the resize summary in app.log)
        public static int PaintCount; public static long PaintTicks, PaintMaxTicks;

        protected override void OnPaint(PaintEventArgs e)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            PaintBar(e);
            long dt = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            PaintCount++; PaintTicks += dt; if (dt > PaintMaxTicks) PaintMaxTicks = dt;
        }

        void PaintBar(PaintEventArgs e)
        {
            everPainted = true;
            // An error while painting makes Windows Forms draw a red cross over the control for good. The bar is drawn at
            // moments when it may have no size yet (while the window changes to / from full screen): nothing to draw then,
            // and any error is written to app.log (and the next paint tries again) instead of leaving the cross. The bar is
            // drawn into a bitmap first and copied to the screen in one piece (no flicker).
            try
            {
                if (Width < 8 || Height < 8) return;
                Rectangle clip = Rectangle.Intersect(e.ClipRectangle, ClientRectangle);
                if (clip.Width <= 0 || clip.Height <= 0) return;
                try
                {
                    // The whole bar is drawn into a buffer of its own size (no shifted drawing origin) and only the repainted
                    // part is copied out. Text is drawn with TextRenderer, which does not follow a shifted origin: with the old
                    // clip-sized bitmap the time was drawn outside of it at every partial repaint (the time disappeared and
                    // came back) and the button hint text showed up a second time next to the time.
                    if (backBuf == null || backBuf.Width != Width || backBuf.Height != Height)
                    {
                        if (backBuf != null) backBuf.Dispose();
                        backBuf = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                    }
                    using (Graphics g = Graphics.FromImage(backBuf))
                    {
                        g.SetClip(clip);
                        PaintBar(g);
                    }
                    e.Graphics.DrawImage(backBuf, clip, clip, GraphicsUnit.Pixel);
                }
                catch (Exception)
                {
                    // no buffer (or the buffered drawing failed): draw straight to the screen
                    e.Graphics.ResetTransform();
                    PaintBar(e.Graphics);
                }
            }
            catch (Exception ex)
            {
                // never paint again from here: re-invalidating after an error made the bar flicker and vanish
                LogOnce("paint", ex);
            }
        }

        Bitmap backBuf;

        protected override void Dispose(bool disposing)
        {
            if (disposing && backBuf != null) { backBuf.Dispose(); backBuf = null; }
            base.Dispose(disposing);
        }

        int clickLogged;

        readonly HashSet<string> loggedParts = new HashSet<string>();

        void LogOnce(string part, Exception ex)
        {
            try
            {
                if (loggedParts.Add(part))
                    MpvPlayer.Log("bar paint error in " + part + " (" + Width + "x" + Height + ", compact=" + compact + "): " + ex);
            }
            catch { }
        }

        /// <summary>Runs one part of the drawing on its own: an error in one part (the tip, an icon) is logged once and does
        /// not take the rest of the bar down with it.</summary>
        void Part(string name, Action draw)
        {
            try { draw(); }
            catch (Exception ex) { LogOnce(name, ex); }
        }

        void PaintBar(Graphics g)
        {
            Part("layout", delegate { ComputeLayout(); });
            g.Clear(Theme.BarBack);
            Part("top line", delegate
            {
                using (Pen p = new Pen(Theme.Win11 ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(51, 51, 51)))
                    g.DrawLine(p, 0, 0, Width, 0);
            });

            Part("seek slider", delegate
            {
                paintedThumbX = ThumbX(Position);
                SliderPaint.Draw(g, seekRect, Duration > 0 ? Position / Duration : 0, seekHot, seekDrag, HasMedia && Duration > 0, Theme.Accent);
            });
            if (!compact) Part("buttons", delegate { DrawButtons(g); });
            Part("time", delegate { DrawTime(g); });
            if (compact) return;                           // no volume, no tips: the time is shown at the right of the slider
            if (volRect.Width > 0)
                Part("volume slider", delegate
                {
                    SliderPaint.Draw(g, volRect, Volume / (double)MaxVolume, volHot, volDrag, true, Muted ? Theme.MutedRed : Theme.Accent);
                });
            Part("tip", delegate { DrawTips(g); });
        }

        void DrawTime(Graphics g)
        {
            if (timeRect.Width <= 0) return;
            string text = HasMedia ? FormatTime(Position) + " / " + FormatTime(Duration) : "";
            if (text.Length == 0) return;
            if (timeRect.Width < Theme.S(118)) text = FormatTime(Position);   // little room: only the position
            TextRenderer.DrawText(g, text, Font, timeRect, Color.FromArgb(Theme.Win11 ? 205 : 190, 255, 255, 255),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        string IconId(string id)
        {
            switch (id)
            {
                case "play": return Paused ? "play" : "pause";
                case "fs": return IsFull ? "fsexit" : "fs";
                case "scale": return "scale-" + scaleMode;
                case "mute":
                    if (Muted) return "mute";
                    return Volume == 0 ? "vol0" : Volume < 34 ? "vol1" : Volume < 67 ? "vol2" : "vol3";
            }
            return id;
        }

        bool IsOn(string id) { return (id == "subs" && SubsOn && HasMedia) || (id == "sharpen" && SharpenOn); }

        void DrawButtons(Graphics g)
        {
            bool w11 = Theme.Win11;
            Color dimIcon = Color.FromArgb(95, 255, 255, 255);
            Btn[] list = btns.ToArray();
            for (int i = 0; i < list.Length; i++)
            {
                try { DrawButton(g, list, i, w11, dimIcon); }
                catch (Exception ex) { LogOnce("button " + list[i].Id, ex); }
            }
        }

        void DrawButton(Graphics g, Btn[] list, int i, bool w11, Color dimIcon)
        {
            {
                Btn b = list[i];
                bool en = EnabledBtn(b.Id);
                bool isHot = en && (i == hot || i == down);
                bool on = b.Id == "shuffle" ? Shuffle : b.Id == "repeat" ? Repeat > 0 : IsOn(b.Id);

                if (w11 && b.Id == "play")
                {
                    // Windows 11: round accent play button
                    int d = Math.Min(Theme.S(40), b.Rect.Height);
                    Rectangle c = new Rectangle(b.Rect.X + (b.Rect.Width - d) / 2, b.Rect.Y + (b.Rect.Height - d) / 2, d, d);
                    Color fill = i == down ? Theme.Blend(Theme.AccentText, Color.Black, 0.12f) : isHot ? Theme.Blend(Theme.AccentText, Color.White, 0.15f) : Theme.AccentText;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (SolidBrush br = new SolidBrush(fill)) g.FillEllipse(br, c);
                    Color ic = Theme.Luma(fill) > 0.5f ? Color.FromArgb(20, 20, 20) : Color.White;
                    Icons.DrawBar(g, IconId(b.Id), c, ic, fill, false);
                    return;
                }

                if (w11)
                {
                    Rectangle hr = Rectangle.Inflate(b.Rect, -Theme.S(3), -Theme.S(4));
                    Color bg = Color.Empty;
                    if (on) bg = Theme.Alpha(Theme.AccentText, isHot ? 54 : 38);
                    else if (isHot) bg = Color.FromArgb(i == down ? 10 : 18, 255, 255, 255);
                    if (bg != Color.Empty)
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using (SolidBrush br = new SolidBrush(bg))
                        using (GraphicsPath gp = Theme.RoundRect(hr, Theme.S(5))) g.FillPath(br, gp);
                    }
                }
                else if (isHot)
                {
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(i == down ? 40 : 26, 255, 255, 255))) g.FillRectangle(br, b.Rect);
                }

                Color col = !en ? dimIcon : on ? Theme.AccentText : Theme.Fore;
                if (b.Id == "shuffle" || b.Id == "repeat")
                    Icons.DrawGlyph(g, b.Id == "shuffle" ? "\uE8B1" : Repeat == 2 ? "\uE8ED" : "\uE8EE", b.Rect, col, Theme.S(16));
                else
                    Icons.DrawBar(g, IconId(b.Id), b.Rect, col, Theme.BarBack, on);

                if (!w11 && on)
                {
                    // Windows 10 toggle: a flat accent line under the active button
                    using (SolidBrush br = new SolidBrush(Theme.Accent))
                        g.FillRectangle(br, b.Rect.X + Theme.S(8), b.Rect.Bottom - Theme.S(3), b.Rect.Width - Theme.S(16), Theme.S(2));
                }
            }
        }

        public static string NextScale(string m)
        {
            return m == "fit" ? "fill" : m == "fill" ? "center" : m == "center" ? "stretch" : "fit";
        }

        public static string ScaleName(string m)
        {
            return m == "fill" ? L.T("Fill window") : m == "center" ? L.T("Center (original size)") : m == "stretch" ? L.T("Stretch") : L.T("Fit to window");
        }

        void DrawTips(Graphics g)
        {
            string text = null;
            Rectangle anchor = Rectangle.Empty;
            if (seekDrag || (seekHot && HasMedia && Duration > 0))
            {
                text = FormatTime(seekDrag ? dragTime : TimeAt(hoverX));
                int x = Math.Max(seekRect.X, Math.Min(seekRect.Right, hoverX));
                anchor = new Rectangle(x - 1, seekRect.Y + Theme.S(4), 2, seekRect.Height);
            }
            else if (volHot || volDrag)
            {
                text = (Muted ? L.T("Muted") + " - " : "") + L.F("Volume: {0}%", Volume);
                anchor = new Rectangle(Math.Max(volRect.X, Math.Min(volRect.Right, hoverX)) - 1, volRect.Y, 2, volRect.Height);
            }
            if (string.IsNullOrEmpty(text)) return;

            Font f = Theme.UISmall;
            Size ts;
            try { ts = TextRenderer.MeasureText(g, text, f, Size.Empty, TextFormatFlags.NoPrefix); }
            catch (Exception) { SizeF sf = g.MeasureString(text, f); ts = new Size((int)Math.Ceiling(sf.Width), (int)Math.Ceiling(sf.Height)); }
            Rectangle r = new Rectangle(0, 0, ts.Width + Theme.S(16), ts.Height + Theme.S(8));
            r.X = Math.Max(2, Math.Min(Width - r.Width - 2, anchor.X + anchor.Width / 2 - r.Width / 2));
            r.Y = Math.Max(1, anchor.Y - r.Height - Theme.S(2));
            if (seekDrag || seekHot) r.Y = seekRect.Bottom + Theme.S(1);   // nothing fits above the seek bar: show the time below it
            if (Theme.Win11)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush br = new SolidBrush(Color.FromArgb(250, 44, 44, 44)))
                using (Pen p = new Pen(Color.FromArgb(60, 255, 255, 255)))
                using (GraphicsPath gp = Theme.RoundRect(r, Theme.S(4))) { g.FillPath(br, gp); g.DrawPath(p, gp); }
            }
            else
            {
                g.SmoothingMode = SmoothingMode.None;
                using (SolidBrush br = new SolidBrush(Color.FromArgb(43, 43, 43)))
                using (Pen p = new Pen(Color.FromArgb(118, 118, 118)))
                { g.FillRectangle(br, r); g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1); }
            }
            try
            {
                TextRenderer.DrawText(g, text, f, r, Theme.Fore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            catch (Exception)
            {
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                using (SolidBrush tb = new SolidBrush(Theme.Fore)) g.DrawString(text, f, tb, r, sf);
            }
        }
    }
}
