using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VideoPlayerDark
{
    internal enum UiStyle { Win10, Win11 }

    internal static class Theme
    {
        public const string AppName = "Medya Oynatıcı";

        public static readonly Color Canvas = Color.FromArgb(22, 22, 22);
        public static readonly Color Fore   = Color.FromArgb(255, 255, 255);
        public static readonly Color Dim    = Color.FromArgb(150, 150, 150);

        /// <summary>Soft red used for "muted": readable but easy on the eyes.</summary>
        public static readonly Color MutedRed = Color.FromArgb(214, 108, 108);

        // window / dialog colours differ a little between the two styles
        public static Color Back   { get { return Win11 ? Color.FromArgb(32, 32, 32) : Color.FromArgb(31, 31, 31); } }
        public static Color Panel  { get { return Win11 ? Color.FromArgb(39, 39, 39) : Color.FromArgb(43, 43, 43); } }
        public static Color Field  { get { return Win11 ? Color.FromArgb(45, 45, 45) : Color.FromArgb(25, 25, 25); } }
        public static Color Hover  { get { return Win11 ? Color.FromArgb(55, 55, 55) : Color.FromArgb(66, 66, 66); } }
        public static Color Border { get { return Win11 ? Color.FromArgb(60, 60, 60) : Color.FromArgb(118, 118, 118); } }

        // ------------------------------------------------------------ fonts

        static Font ui10, ui11, ui11Small, ui10Small;
        static Font prevUI, prevUISmall;       // the fonts before the last DPI change (controls still holding them are given the new ones)

        static bool HasFont(string name)
        {
            try { using (FontFamily f = new FontFamily(name)) return true; }
            catch (ArgumentException) { return false; }
        }

        /// <summary>UI font: Windows 11 uses "Segoe UI Variable" (when installed), Windows 10 "Segoe UI".</summary>
        public static Font UI
        {
            get
            {
                if (Win11)
                {
                    if (ui11 == null) ui11 = new Font(HasFont("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI", 12f * Scale, GraphicsUnit.Pixel);
                    return ui11;
                }
                if (ui10 == null) ui10 = new Font("Segoe UI", 12f * Scale, GraphicsUnit.Pixel);
                return ui10;
            }
        }

        public static Font UISmall
        {
            get
            {
                if (Win11)
                {
                    if (ui11Small == null) ui11Small = new Font(UI.FontFamily, 11f * Scale, GraphicsUnit.Pixel);
                    return ui11Small;
                }
                if (ui10Small == null) ui10Small = new Font("Segoe UI", 11f * Scale, GraphicsUnit.Pixel);
                return ui10Small;
            }
        }

        // ------------------------------------------------------------ style

        public static UiStyle Style = UiStyle.Win10;
        public static bool Win11 { get { return Style == UiStyle.Win11; } }

        /// <param name="choice">0 = match the OS (Windows 11 build 22000+ gets the Windows 11 look), 1 = Windows 10, 2 = Windows 11</param>
        public static void Init(int choice)
        {
            if (choice == 1) Style = UiStyle.Win10;
            else if (choice == 2) Style = UiStyle.Win11;
            else Style = Environment.OSVersion.Version.Build >= 22000 ? UiStyle.Win11 : UiStyle.Win10;
            RefreshAccent();
            Icons.ClearCache();
        }

        public static Color MenuBack   { get { return Win11 ? Color.FromArgb(44, 44, 44) : Color.FromArgb(43, 43, 43); } }
        public static Color MenuBorder { get { return Win11 ? Color.FromArgb(64, 64, 64) : Color.FromArgb(128, 128, 128); } }
        public static Color MenuSep    { get { return Win11 ? Color.FromArgb(61, 61, 61) : Color.FromArgb(128, 128, 128); } }
        public static Color MenuHover  { get { return Win11 ? Color.FromArgb(59, 59, 59) : Color.FromArgb(65, 65, 65); } }
        public static Color BarBack    { get { return Win11 ? Color.FromArgb(28, 28, 28) : Color.FromArgb(31, 31, 31); } }

        // ----------------------------------------------------------- accent

        static Color accentBase = Color.FromArgb(0, 120, 215);
        static Color accentLight = Color.FromArgb(76, 194, 255);

        /// <summary>Fill colour for accented controls: Windows 11 uses "Accent Light 2" in dark mode, Windows 10 the base accent.</summary>
        public static Color Accent { get { return Win11 ? accentLight : Visible(accentBase); } }
        /// <summary>Readable accent for icons and text on a dark surface.</summary>
        public static Color AccentText { get { return accentLight; } }
        public static Color AccentFore { get { return Luma(Accent) > 0.5f ? Color.Black : Color.White; } }
        public static Color AccentHover { get { return Blend(Accent, Color.White, 0.14f); } }

        public static float Luma(Color c) { return (0.2126f * c.R + 0.7152f * c.G + 0.0722f * c.B) / 255f; }

        public static Color Blend(Color a, Color b, float t)
        {
            return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static Color Alpha(Color c, int a) { return Color.FromArgb(a, c.R, c.G, c.B); }

        static Color Visible(Color c)
        {
            // a nearly black accent would vanish on a dark UI
            return Luma(c) < 0.16f ? Blend(c, Color.White, 0.30f) : c;
        }

        /// <summary>Reads the accent colour the user picked in Windows (Settings > Personalization > Colors).</summary>
        public static void RefreshAccent()
        {
            Color b = Color.FromArgb(0, 120, 215);
            Color l = Blend(b, Color.White, 0.35f);
            try
            {
                bool found = false;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
                {
                    if (k != null)
                    {
                        // 8 swatches of R,G,B,A: [1] = Light 2, [3] = the accent itself
                        byte[] pal = k.GetValue("AccentPalette") as byte[];
                        if (pal != null && pal.Length >= 16)
                        {
                            l = Color.FromArgb(pal[4], pal[5], pal[6]);
                            b = Color.FromArgb(pal[12], pal[13], pal[14]);
                            found = true;
                        }
                        else if (k.GetValue("AccentColorMenu") is int)
                        {
                            b = FromAbgr((int)k.GetValue("AccentColorMenu"));
                            l = Blend(b, Color.White, 0.35f);
                            found = true;
                        }
                    }
                }
                if (!found)
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                    {
                        if (k != null && k.GetValue("AccentColor") is int)
                        {
                            b = FromAbgr((int)k.GetValue("AccentColor"));
                            l = Blend(b, Color.White, 0.35f);
                        }
                    }
                }
            }
            catch { }
            accentBase = b;
            accentLight = l;
        }

        static Color FromAbgr(int v)
        {
            uint u = unchecked((uint)v);
            return Color.FromArgb(255, (int)(u & 0xFF), (int)((u >> 8) & 0xFF), (int)((u >> 16) & 0xFF));
        }

        // ------------------------------------------------------------ helpers

        // The scale follows the monitor the player window is on (the app is per-monitor DPI aware): the window calls SetDpi when
        // it opens on, or is moved to, a monitor with another scale. Fonts are in pixels (9 pt = 12 px at 100 %), so they follow it.
        static int dpiValue;
        public static int Dpi
        {
            get
            {
                if (dpiValue == 0)
                {
                    using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) dpiValue = Math.Max(48, (int)Math.Round(g.DpiX));
                }
                return dpiValue;
            }
        }
        public static float Scale { get { return Dpi / 96f; } }

        /// <summary>Changes the scale; false if it is the same. Controls must then get their fonts again (ReFont) and be laid out again.</summary>
        public static bool SetDpi(int dpi)
        {
            if (dpi < 48 || dpi == Dpi) return false;
            prevUI = UI; prevUISmall = UISmall;
            dpiValue = dpi;
            ui10 = ui11 = ui11Small = ui10Small = null;
            Icons.ClearCache();
            return true;
        }

        /// <summary>After SetDpi: every control under root that still has the old UI font gets the new one.</summary>
        public static void ReFont(Control root)
        {
            if (root == null || prevUI == null) return;
            if (root.Font == prevUI) root.Font = UI; else if (root.Font == prevUISmall) root.Font = UISmall;
            foreach (Control c in root.Controls) ReFont(c);
        }

        public static int S(int v) { return (int)Math.Round(v * Scale); }

        public static GraphicsPath RoundRect(Rectangle r, int radius) { return RoundRect(new RectangleF(r.X, r.Y, r.Width, r.Height), radius); }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static Icon icon;
        public static Icon AppIcon()
        {
            if (icon == null)
            {
                try { icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            }
            return icon;
        }

        /// <summary>Button height used everywhere.</summary>
        public static int BtnH { get { return S(30); } }

        /// <summary>Width that fits the text with a comfortable margin (buttons are no wider than they need to be).</summary>
        public static int BtnW(string text)
        {
            return Math.Max(S(72), TextRenderer.MeasureText(text ?? "", UI).Width + S(30));
        }

        /// <summary>A button sized to its text; x / y is its top-left corner.</summary>
        public static DarkButton Btn(string text, int x, int y, bool primary)
        {
            DarkButton b = new DarkButton();
            b.Text = text;
            b.Primary = primary;
            b.SetBounds(x, y, BtnW(text), BtnH);
            return b;
        }

        public static Button Btn(string text, int x, int y, int w, int h, bool primary)
        {
            DarkButton b = new DarkButton();
            b.Text = text;
            b.Primary = primary;
            b.SetBounds(x, y, w, h);
            return b;
        }

        public static TextBox Box()
        {
            TextBox t = new TextBox();
            t.BorderStyle = BorderStyle.FixedSingle;
            t.BackColor = Field;
            t.ForeColor = Fore;
            t.Font = UI;
            return t;
        }
    }

    // ------------------------------------------------------------------ menus

    internal class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.MenuBack; } }
        public override Color MenuBorder { get { return Theme.MenuBorder; } }
        public override Color MenuItemBorder { get { return Theme.MenuHover; } }
        public override Color ImageMarginGradientBegin { get { return Theme.MenuBack; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.MenuBack; } }
        public override Color ImageMarginGradientEnd { get { return Theme.MenuBack; } }
        public override Color SeparatorDark { get { return Theme.MenuSep; } }
        public override Color SeparatorLight { get { return Theme.MenuSep; } }
        public override Color CheckBackground { get { return Theme.MenuBack; } }
        public override Color CheckSelectedBackground { get { return Theme.MenuHover; } }
        public override Color CheckPressedBackground { get { return Theme.MenuHover; } }
    }

    /// <summary>
    /// Renders menus in the active style.
    /// Windows 10: square, compact, no icons, triangle sub-menu arrows, plain check marks.
    /// Windows 11: rounded popup (DWM), roomy rounded highlight, Fluent icons, chevron arrows, accent check marks.
    /// </summary>
    internal class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }

        static void Fill(Graphics g, Rectangle r, int radius, Color c)
        {
            using (SolidBrush b = new SolidBrush(c))
            {
                if (radius <= 0) { g.FillRectangle(b, r); return; }
                SmoothingMode old = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath gp = Theme.RoundRect(r, radius)) g.FillPath(b, gp);
                g.SmoothingMode = old;
            }
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            ToolStripDropDown dd = e.ToolStrip as ToolStripDropDown;
            Color c = dd != null ? Theme.MenuBack : e.ToolStrip.BackColor;
            using (SolidBrush b = new SolidBrush(c)) e.Graphics.FillRectangle(b, e.AffectedBounds);

            if (dd != null)
            {
                // Windows 11 rounds popup windows through DWM; Windows 10 keeps square corners
                string tag = Theme.Win11 ? "rc11" : "rc10";
                if (!(dd.Tag is string) || (string)dd.Tag != tag)
                {
                    Native.RoundCorners(dd.Handle, Theme.Win11);
                    dd.Tag = tag;
                }
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is ToolStripDropDown)
            {
                if (Theme.Win11)
                {
                    // follows the rounded corners of the popup window
                    SmoothingMode old = e.Graphics.SmoothingMode;
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (Pen p = new Pen(Theme.MenuBorder))
                    using (GraphicsPath gp = Theme.RoundRect(new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1), Theme.S(8)))
                        e.Graphics.DrawPath(p, gp);
                    e.Graphics.SmoothingMode = old;
                }
                else
                {
                    using (Pen p = new Pen(Theme.MenuBorder))
                        e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
                }
            }
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            ToolStripItem item = e.Item;
            if (!item.Enabled || !(item.Selected || item.Pressed)) return;
            Rectangle r;
            if (Theme.Win11)
            {
                // The highlight keeps the same gap on both sides of the menu. The gap is measured from the visible width of the menu,
                // not from the item: an item can be wider than the room it gets (long track names, a check margin that appears
                // when the menu opens), which used to push the right end of the highlight against the menu edge.
                int inset = Theme.S(5);
                int right = item.Width - inset;
                if (item.Owner != null)
                {
                    int visible = item.Owner.ClientSize.Width - 2 * item.Bounds.X - inset;   // mirrors the gap on the left
                    if (visible < right) right = visible;
                }
                r = new Rectangle(inset, Theme.S(1), Math.Max(1, right - inset), item.Height - Theme.S(2));
            }
            else r = new Rectangle(0, 0, item.Width, item.Height);
            Fill(e.Graphics, r, Theme.Win11 ? Theme.S(4) : 0, Theme.MenuHover);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int inset = Theme.S(Theme.Win11 ? 9 : 5);
            // the item's reported height is larger than the room it gets in the menu, so its middle is not the middle of that room
            int y = Theme.Win11 ? Theme.S(2) : e.Item.Height / 2;
            using (Pen p = new Pen(Theme.MenuSep)) e.Graphics.DrawLine(p, inset, y, e.Item.Width - inset, y);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Fore : Theme.Dim;
            if (Theme.Win11 && e.Item is ToolStripMenuItem)
            {
                // the layout puts the text a few pixels above the middle of the row; centre it in the whole row, like the highlight
                Rectangle tr = e.TextRectangle;
                e.TextRectangle = new Rectangle(tr.X, 0, tr.Width, e.Item.Height);
                e.TextFormat = (e.TextFormat & ~(TextFormatFlags.Top | TextFormatFlags.Bottom)) | TextFormatFlags.VerticalCenter;
            }
            if (e.Item is ToolStripMenuItem && e.Text != e.Item.Text)
                e.TextColor = e.Item.Enabled ? Color.FromArgb(160, 160, 160) : Color.FromArgb(100, 100, 100);   // shortcut column
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            Color c = e.Item.Enabled ? Theme.Fore : Theme.Dim;
            Rectangle r = e.ArrowRectangle;
            int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Theme.Win11)
            {
                float u = Theme.Scale;
                using (Pen p = new Pen(c, 1.2f * u))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, new PointF[] { new PointF(cx - 1.5f * u, cy - 4 * u), new PointF(cx + 2.5f * u, cy), new PointF(cx - 1.5f * u, cy + 4 * u) });
                }
            }
            else
            {
                int s = Theme.S(4);
                using (SolidBrush b = new SolidBrush(c))
                    g.FillPolygon(b, new Point[] { new Point(cx - s / 2, cy - s), new Point(cx + s / 2 + 1, cy), new Point(cx - s / 2, cy + s) });
            }
            g.SmoothingMode = old;
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = e.ImageRectangle;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float u = Theme.Scale;
            float cx = r.Left + r.Width / 2f, cy = r.Top + r.Height / 2f;
            if (Theme.Win11)
            {
                using (Pen p = new Pen(Theme.AccentText, 1.6f * u))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, new PointF[] { new PointF(cx - 4.5f * u, cy + 0.2f * u), new PointF(cx - 1.5f * u, cy + 3.2f * u), new PointF(cx + 4.5f * u, cy - 3.3f * u) });
                }
            }
            else
            {
                using (Pen p = new Pen(Theme.Fore, 1.3f * u))
                    g.DrawLines(p, new PointF[] { new PointF(cx - 4 * u, cy), new PointF(cx - 1 * u, cy + 3 * u), new PointF(cx + 4 * u, cy - 4 * u) });
            }
            g.SmoothingMode = SmoothingMode.Default;
        }

        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            if (e.Image == null) return;
            ToolStripMenuItem mi = e.Item as ToolStripMenuItem;
            if (mi != null && mi.Checked) return;      // the check mark takes the icon's place
            Rectangle r = e.ImageRectangle;
            int s = Theme.S(16);
            e.Graphics.DrawImage(e.Image, new Rectangle(r.X + (r.Width - s) / 2, r.Y + (r.Height - s) / 2, s, s));
        }
    }

    // ------------------------------------------------------------------ forms

    internal class DarkForm : Form
    {
        public DarkForm()
        {
            Font = Theme.UI;
            BackColor = Theme.Back;
            ForeColor = Theme.Fore;
            Icon ic = Theme.AppIcon();
            if (ic != null) Icon = ic;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkTitleBar(Handle);
            Native.RoundCorners(Handle, Theme.Win11);
        }
    }

    internal static class DarkMsg
    {
        /// <summary>Dark message box; returns the index of the pressed button.</summary>
        public static int Show(IWin32Window owner, string text, string title, int cancelIndex, params string[] buttons)
        {
            using (MsgForm f = new MsgForm(text, title, cancelIndex, buttons))
            {
                Form o = owner as Form;
                if (o != null && o.TopMost) f.TopMost = true;
                f.ShowDialog(owner);
                return f.Result;
            }
        }
    }

    internal class MsgForm : DarkForm
    {
        public int Result;

        public MsgForm(string text, string title, int cancelIndex, string[] buttons)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = title;
            Result = cancelIndex;

            int pad = Theme.S(22);
            Size ts = TextRenderer.MeasureText(text, Font, new Size(Theme.S(380), 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int bh = Theme.BtnH, gap = Theme.S(8), vpad = Theme.S(14);
            int btnsW = (buttons.Length - 1) * gap;
            foreach (string t in buttons) btnsW += Theme.BtnW(t);
            int contentW = Math.Max(Math.Max(ts.Width, btnsW), Theme.S(240));
            int footerH = bh + 2 * vpad;

            Label lbl = new Label();
            lbl.Text = text;
            lbl.UseMnemonic = false;
            lbl.AutoSize = false;
            lbl.ForeColor = Theme.Fore;
            lbl.BackColor = Color.Transparent;
            lbl.SetBounds(pad, pad, contentW, ts.Height + Theme.S(4));

            ClientSize = new Size(contentW + 2 * pad, pad + lbl.Height + pad + footerH);

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = footerH;
            footer.BackColor = Theme.Panel;
            Controls.Add(lbl);
            Controls.Add(footer);

            int x = ClientSize.Width - pad - btnsW;
            Button first = null, cancel = null;
            for (int i = 0; i < buttons.Length; i++)
            {
                int idx = i;
                Button b = Theme.Btn(buttons[i], x, vpad, i == 0);
                x += b.Width + gap;
                b.Click += delegate { Result = idx; Close(); };
                footer.Controls.Add(b);
                if (i == 0) first = b;
                if (i == cancelIndex) cancel = b;
            }
            AcceptButton = first;
            CancelButton = cancel;
        }
    }
}
