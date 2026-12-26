using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    /// <summary>
    /// The settings window. Tab 1: subtitle and on-screen-display look (every change is applied to the playing video
    /// immediately). Tab 2: keyboard shortcuts.
    /// </summary>
    internal class SubtitleForm : DarkForm
    {
        readonly Action apply;
        readonly Panel preview;
        readonly DarkTabs tabs;
        readonly Panel host;
        readonly ShortcutPanel keys;
        Panel look;
        /// <summary>The style picked on the Appearance tab (2 = Windows 11, 1 = Windows 10), 0 when it was not changed. The player applies it when this window is closed.</summary>
        public int StyleChoice;
        Button closeBtn;
        DarkDropdown font;
        DarkSlider size, outline, shadow, pos, osd;
        ColorSwatches color, border;
        DarkToggle bold, over;
        readonly Dictionary<Control, Label> valueLabels = new Dictionary<Control, Label>();
        bool loading;

        public SubtitleForm(Action apply)
        {
            this.apply = apply;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = L.T("Settings");
            ClientSize = new Size(Theme.S(540), Theme.S(640));
            KeyPreview = true;

            int headerH = Theme.S(46);
            tabs = new DarkTabs(L.T("Subtitle and OSD"), L.T("Shortcuts"), L.T("Appearance"));
            tabs.SetBounds(0, 0, ClientSize.Width, headerH);
            tabs.SelectedChanged += delegate { ShowTab(); };
            Controls.Add(tabs);
            host = new Panel();
            host.BackColor = Theme.Back;
            host.SetBounds(0, headerH, ClientSize.Width, ClientSize.Height - headerH);
            Controls.Add(host);
            keys = new ShortcutPanel();
            keys.Visible = false;
            Controls.Add(keys);

            int lx = Theme.S(22), cx = Theme.S(190), cw = Theme.S(250), rowH = Theme.S(38);
            int y = Theme.S(20);

            AddLabel(L.T("Font"), lx, y);
            font = new DarkDropdown();
            font.SetBounds(cx, y - Theme.S(5), cw + Theme.S(60), Theme.S(32));
            try
            {
                using (System.Drawing.Text.InstalledFontCollection fc = new System.Drawing.Text.InstalledFontCollection())
                    foreach (FontFamily ff in fc.Families) font.Items.Add(ff.Name);
            }
            catch { }
            int fi = font.Items.FindIndex(delegate (string s) { return string.Equals(s, Settings.SubFont, StringComparison.OrdinalIgnoreCase); });
            if (fi < 0) { font.Items.Insert(0, Settings.SubFont); fi = 0; }
            font.SelectedIndex = fi;
            font.SelectedIndexChanged += delegate { Settings.SubFont = font.Items[font.SelectedIndex]; Changed(); };
            host.Controls.Add(font);
            y += rowH;

            size = Slider(L.T("Size"), 20, 100, 1, Settings.SubSize, lx, cx, cw, ref y, rowH, delegate (double v) { Settings.SubSize = (int)v; }, "0");
            color = Swatches(L.T("Text color"), Settings.SubColor, lx, cx, ref y, rowH, delegate (string v) { Settings.SubColor = v; });
            border = Swatches(L.T("Outline color"), Settings.SubBorderColor, lx, cx, ref y, rowH, delegate (string v) { Settings.SubBorderColor = v; });
            outline = Slider(L.T("Outline size"), 0, 6, 0.1, Settings.SubBorderSize, lx, cx, cw, ref y, rowH, delegate (double v) { Settings.SubBorderSize = Math.Round(v, 1); }, "0.0' px'");
            shadow = Slider(L.T("Shadow"), 0, 6, 0.1, Settings.SubShadow, lx, cx, cw, ref y, rowH, delegate (double v) { Settings.SubShadow = Math.Round(v, 1); }, "0.0' px'");
            pos = Slider(L.T("Position"), 0, 100, 1, Settings.SubPos, lx, cx, cw, ref y, rowH, delegate (double v) { Settings.SubPos = (int)v; }, "0");

            bold = new DarkToggle(L.T("Bold"));
            bold.SetBounds(cx, y, cw, Theme.S(26));
            bold.Checked = Settings.SubBold;
            bold.CheckedChanged += delegate { Settings.SubBold = bold.Checked; Changed(); };
            host.Controls.Add(bold);
            y += Theme.S(32);

            over = new DarkToggle(L.T("Override styled subtitles"));
            over.SetBounds(cx, y, cw + Theme.S(60), Theme.S(26));
            over.Checked = Settings.SubOverride;
            over.CheckedChanged += delegate { Settings.SubOverride = over.Checked; Changed(); };
            host.Controls.Add(over);
            y += Theme.S(46);

            osd = Slider(L.T("OSD size"), 16, 70, 1, Settings.OsdSize, lx, cx, cw, ref y, rowH, delegate (double v) { Settings.OsdSize = (int)v; }, "0");
            y += Theme.S(6);

            preview = new Panel();
            preview.SetBounds(lx, y, ClientSize.Width - 2 * lx, Theme.S(92));
            preview.Paint += PaintPreview;
            host.Controls.Add(preview);
            y += Theme.S(92) + Theme.S(18);

            Button reset = Theme.Btn(L.T("Reset"), lx, y, false);
            Button close = Theme.Btn(L.T("Close"), 0, y, true);
            close.Left = ClientSize.Width - lx - close.Width;
            reset.Click += delegate { ResetDefaults(); };
            close.Click += delegate { Close(); };
            host.Controls.Add(reset);
            host.Controls.Add(close);
            closeBtn = close;
            AcceptButton = close;
            CancelButton = close;
            int contentH = y + Theme.BtnH + Theme.S(20);
            host.Height = contentH;
            keys.SetBounds(0, headerH, ClientSize.Width, contentH);
            keys.Relayout();
            BuildLook(headerH, contentH, lx, cx);
            ClientSize = new Size(ClientSize.Width, headerH + contentH);
        }

        // the Appearance tab: the style of the player (Windows 11 / Windows 10), it was a menu item before
        void BuildLook(int headerH, int contentH, int lx, int cx)
        {
            look = new Panel();
            look.BackColor = Theme.Back;
            look.Visible = false;
            look.SetBounds(0, headerH, ClientSize.Width, contentH);
            Controls.Add(look);

            int y = Theme.S(20);
            Label l = new Label();
            l.Text = L.T("Style");
            l.AutoSize = true;
            l.Location = new Point(lx, y);
            l.ForeColor = Theme.Fore;
            l.BackColor = Color.Transparent;
            l.UseMnemonic = false;
            look.Controls.Add(l);

            DarkDropdown style = new DarkDropdown();
            style.SetBounds(cx, y - Theme.S(5), Theme.S(200), Theme.S(32));
            style.Items.Add("Windows 11");
            style.Items.Add("Windows 10");
            style.SelectedIndex = Theme.Win11 ? 0 : 1;
            style.SelectedIndexChanged += delegate { StyleChoice = style.SelectedIndex == 0 ? 2 : 1; };
            look.Controls.Add(style);

            Label note = new Label();
            note.Text = L.T("Applied when this window is closed.");
            note.AutoSize = true;
            note.Location = new Point(cx, y + Theme.S(34));
            note.ForeColor = Color.FromArgb(150, 150, 150);
            note.BackColor = Color.Transparent;
            note.UseMnemonic = false;
            look.Controls.Add(note);

            Button close = Theme.Btn(L.T("Close"), 0, contentH - Theme.BtnH - Theme.S(20), true);
            close.Left = ClientSize.Width - lx - close.Width;
            close.Click += delegate { Close(); };
            look.Controls.Add(close);
        }

        void ShowTab()
        {
            keys.CancelCapture();
            host.Visible = tabs.Selected == 0;
            keys.Visible = tabs.Selected == 1;
            if (look != null) look.Visible = tabs.Selected == 2;
            AcceptButton = tabs.Selected == 0 ? closeBtn : null;     // Enter must not close the window while the list is used
        }

        // while a key is being captured on the shortcuts tab, every key goes to the list
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keys != null && keys.Visible && keys.Capturing && keys.CaptureKeyData(keyData)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (keys != null && keys.Visible && keys.Capturing && keys.CaptureChar(e.KeyChar)) e.Handled = true;
        }

        Label AddLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Location = new Point(x, y);
            l.ForeColor = Theme.Fore;
            l.BackColor = Color.Transparent;
            l.UseMnemonic = false;
            host.Controls.Add(l);
            return l;
        }

        readonly Dictionary<DarkSlider, string> sliderFormats = new Dictionary<DarkSlider, string>();

        DarkSlider Slider(string label, double min, double max, double step, double value, int lx, int cx, int cw, ref int y, int rowH, Action<double> set, string fmt)
        {
            AddLabel(label, lx, y + Theme.S(2));
            DarkSlider s = new DarkSlider();
            s.Minimum = min; s.Maximum = max; s.Step = step; s.Value = value;
            s.SetBounds(cx, y - Theme.S(2), cw, Theme.S(26));
            Label v = AddLabel("", cx + cw + Theme.S(12), y + Theme.S(2));
            v.Width = Theme.S(50);
            valueLabels[s] = v;
            sliderFormats[s] = fmt;
            v.Text = value.ToString(fmt, CultureInfo.InvariantCulture);
            s.ValueChanged += delegate
            {
                if (loading) return;
                set(s.Value);
                valueLabels[s].Text = s.Value.ToString(fmt, CultureInfo.InvariantCulture);
                Changed();
            };
            host.Controls.Add(s);
            y += rowH;
            return s;
        }

        ColorSwatches Swatches(string label, string value, int lx, int cx, ref int y, int rowH, Action<string> set)
        {
            AddLabel(label, lx, y + Theme.S(2));
            ColorSwatches c = new ColorSwatches();
            c.SetBounds(cx, y - Theme.S(4), Theme.S(300), Theme.S(30));
            c.Value = value;
            c.Changed += delegate { set(c.Value); Changed(); };
            host.Controls.Add(c);
            y += rowH;
            return c;
        }

        void Changed()
        {
            if (loading) return;
            preview.Invalidate();
            if (apply != null) apply();
        }

        void ResetDefaults()
        {
            loading = true;
            Settings.ResetSubtitleDefaults();
            int fi = font.Items.FindIndex(delegate (string s) { return string.Equals(s, Settings.SubFont, StringComparison.OrdinalIgnoreCase); });
            if (fi < 0) { font.Items.Insert(0, Settings.SubFont); fi = 0; }
            font.SelectedIndex = fi;
            size.Value = Settings.SubSize; color.Value = Settings.SubColor; border.Value = Settings.SubBorderColor;
            outline.Value = Settings.SubBorderSize; shadow.Value = Settings.SubShadow; pos.Value = Settings.SubPos;
            bold.Checked = Settings.SubBold; over.Checked = Settings.SubOverride; osd.Value = Settings.OsdSize;
            foreach (KeyValuePair<Control, Label> kv in valueLabels)
            {
                DarkSlider s = (DarkSlider)kv.Key;
                kv.Value.Text = s.Value.ToString(sliderFormats[s], CultureInfo.InvariantCulture);
            }
            loading = false;
            Changed();
        }

        // a small preview so the look can be judged even when nothing is playing
        void PaintPreview(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = preview.ClientRectangle;
            using (LinearGradientBrush b = new LinearGradientBrush(r, Color.FromArgb(70, 90, 120), Color.FromArgb(25, 28, 40), 90f)) g.FillRectangle(b, r);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            string text = L.T("Sample subtitle text");
            float px = Math.Max(10f, Settings.SubSize * 0.55f * Theme.S(100) / 100f);
            FontStyle fs = Settings.SubBold ? FontStyle.Bold : FontStyle.Regular;
            using (FontFamily ff = SafeFamily(Settings.SubFont))
            using (GraphicsPath gp = new GraphicsPath())
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                gp.AddString(text, ff, (int)fs, px, new RectangleF(r.X, r.Y, r.Width, r.Height), sf);
                float bs = (float)Settings.SubBorderSize * 0.6f * Theme.Scale;   // the preview text is smaller than the real subtitle: the outline is scaled with it
                if (Settings.SubShadow > 0)
                {
                    GraphicsPath sh = (GraphicsPath)gp.Clone();
                    using (Matrix m = new Matrix()) { m.Translate((float)Settings.SubShadow * 0.9f * Theme.Scale, (float)Settings.SubShadow * 0.9f * Theme.Scale); sh.Transform(m); }
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) g.FillPath(sb, sh);
                    sh.Dispose();
                }
                if (bs > 0)
                    using (Pen p = new Pen(ColorSwatches.ToColor(Settings.SubBorderColor), bs * 2f) { LineJoin = LineJoin.Round })
                        g.DrawPath(p, gp);
                using (SolidBrush fb = new SolidBrush(ColorSwatches.ToColor(Settings.SubColor))) g.FillPath(fb, gp);
            }
        }

        static FontFamily SafeFamily(string name)
        {
            try { return new FontFamily(name); }
            catch (ArgumentException) { return new FontFamily("Segoe UI"); }
        }
    }
}
