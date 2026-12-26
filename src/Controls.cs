using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    /// <summary>Horizontal slider in the native look of the active style (see SliderPaint).</summary>
    internal class DarkSlider : Control
    {
        double min, max = 100, val, step = 1;
        bool drag, hot;
        public event EventHandler ValueChanged;

        public DarkSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = true;
            Height = Theme.S(28);
        }

        public double Minimum { get { return min; } set { min = value; Invalidate(); } }
        public double Maximum { get { return max; } set { max = value; Invalidate(); } }
        public double Step { get { return step; } set { step = value; } }
        public double Value
        {
            get { return val; }
            set
            {
                double v = Math.Round(Math.Max(min, Math.Min(max, value)) / step) * step;
                if (v == val) return;
                val = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        double ValueAt(int x) { return min + SliderPaint.FractionAt(ClientRectangle, x) * (max - min); }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); drag = true; Value = ValueAt(e.X); Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!hot) { hot = true; Invalidate(); }
            if (drag) Value = ValueAt(e.X);
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = false; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Value = val + (e.Delta > 0 ? step : -step); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left) Value = val - step;
            else if (e.KeyCode == Keys.Right) Value = val + step;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            double f = max > min ? (val - min) / (max - min) : 0;
            SliderPaint.Draw(g, ClientRectangle, f, hot || Focused, drag, true, Theme.Accent);
        }
    }

    /// <summary>Small round-arrow ("reset") icon button: faded, a little stronger on hover.</summary>
    internal class ResetIconButton : Control
    {
        bool hot;

        public ResetIconButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            TabStop = false;
            Size = new Size(Theme.S(24), Theme.S(24));
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float u = Theme.S(1);
            float d = Math.Min(Width, Height) * 0.54f;
            RectangleF r = new RectangleF((Width - d) / 2f, (Height - d) / 2f, d, d);
            Color c = Theme.Alpha(Theme.Fore, hot ? 230 : 110);       // faded
            using (Pen p = new Pen(c, 1.6f * u))
            {
                p.StartCap = LineCap.Round;
                p.CustomEndCap = new AdjustableArrowCap(3.2f, 3.2f, true);
                g.DrawArc(p, r, -50f, 285f);                         // open circle with an arrow head at the end
            }
        }
    }

    /// <summary>Push button: Windows 10 = flat square with a 2 px border on hover; Windows 11 = rounded with a subtle edge.</summary>
    internal class DarkButton : Button
    {
        public bool Primary;
        bool hot, pressed;

        public DarkButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            Font = Theme.UI;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs pe)
        {
            Graphics g = pe.Graphics;
            Color parent = Parent != null ? Parent.BackColor : Theme.Back;
            g.Clear(parent);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fore = Enabled ? Theme.Fore : Theme.Dim;

            if (Theme.Win11)
            {
                Color bg, edge;
                if (Primary && Enabled)
                {
                    bg = pressed ? Theme.Blend(Theme.Accent, Color.Black, 0.18f) : hot ? Theme.Blend(Theme.Accent, Color.Black, 0.08f) : Theme.Accent;
                    edge = Theme.Blend(bg, Color.White, 0.12f);
                    fore = Theme.AccentFore;
                }
                else
                {
                    bg = pressed ? Color.FromArgb(39, 39, 39) : hot ? Color.FromArgb(50, 50, 50) : Color.FromArgb(45, 45, 45);
                    edge = Color.FromArgb(56, 56, 56);
                }
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath gp = Theme.RoundRect(r, Theme.S(4)))
                {
                    using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, gp);
                    using (Pen p = new Pen(edge)) g.DrawPath(p, gp);
                }
            }
            else
            {
                Color bg = Primary && Enabled ? (pressed ? Theme.Blend(Theme.Accent, Color.Black, 0.2f) : Theme.Accent)
                                              : (pressed ? Color.FromArgb(102, 102, 102) : Color.FromArgb(51, 51, 51));
                if (Primary && Enabled) fore = Theme.AccentFore;
                using (SolidBrush b = new SolidBrush(bg)) g.FillRectangle(b, r.X, r.Y, r.Width + 1, r.Height + 1);
                if ((hot || Focused) && Enabled)
                    using (Pen p = new Pen(Primary ? Theme.Blend(Theme.Accent, Color.White, 0.4f) : Color.FromArgb(118, 118, 118), 2f))
                        g.DrawRectangle(p, 1, 1, Width - 2, Height - 2);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>A row of colour choices plus a "more" button that opens the system colour dialog.</summary>
    internal class ColorSwatches : Control
    {
        static readonly string[] Presets = { "#FFFFFF", "#FFE100", "#00E5FF", "#7CFC00", "#FF9F1C", "#FF6FB5", "#B0B0B0", "#000000" };
        string value = "#FFFFFF";
        int hot = -1;
        public event EventHandler Changed;

        public ColorSwatches()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            Height = Theme.S(28);
        }

        public string Value
        {
            get { return value; }
            set { this.value = Normalize(value); Invalidate(); }
        }

        public static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "#FFFFFF";
            s = s.Trim();
            if (!s.StartsWith("#")) s = "#" + s;
            return s.ToUpperInvariant();
        }

        public static Color ToColor(string hex)
        {
            try
            {
                string h = Normalize(hex).Substring(1);
                if (h.Length == 8) h = h.Substring(2);   // #AARRGGBB
                if (h.Length == 6) return Color.FromArgb(255, int.Parse(h.Substring(0, 2), NumberStyles.HexNumber), int.Parse(h.Substring(2, 2), NumberStyles.HexNumber), int.Parse(h.Substring(4, 2), NumberStyles.HexNumber));
            }
            catch { }
            return Color.White;
        }

        public static string ToHex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

        Rectangle Cell(int i)
        {
            int d = Theme.S(22), gap = Theme.S(6);
            return new Rectangle(i * (d + gap) + Theme.S(3), (Height - d) / 2, d, d);
        }

        int Hit(Point p)
        {
            for (int i = 0; i <= Presets.Length; i++) if (Cell(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int h = Hit(e.Location); if (h != hot) { hot = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = -1; Invalidate(); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int h = Hit(e.Location);
            if (h < 0) return;
            if (h < Presets.Length) { value = Presets[h]; }
            else
            {
                using (ColorDialog dlg = new ColorDialog())
                {
                    dlg.Color = ToColor(value);
                    dlg.FullOpen = true;
                    if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                    value = ToHex(dlg.Color);
                }
            }
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool w11 = Theme.Win11;
            for (int i = 0; i <= Presets.Length; i++)
            {
                Rectangle c = Cell(i);
                bool more = i == Presets.Length;
                bool custom = more && Array.FindIndex(Presets, delegate (string s) { return string.Equals(s, value, StringComparison.OrdinalIgnoreCase); }) < 0;
                bool sel = more ? custom : string.Equals(value, Presets[i], StringComparison.OrdinalIgnoreCase);
                Color fill = more ? (custom ? ToColor(value) : Color.FromArgb(60, 255, 255, 255)) : ToColor(Presets[i]);
                Color edge = sel ? Theme.AccentText : Color.FromArgb(hot == i ? 200 : 90, 255, 255, 255);
                using (SolidBrush b = new SolidBrush(fill))
                {
                    if (w11) g.FillEllipse(b, c); else g.FillRectangle(b, c);
                }
                using (Pen p = new Pen(edge, sel ? 2f : 1f))
                {
                    Rectangle o = Rectangle.Inflate(c, sel ? 3 : 0, sel ? 3 : 0);
                    if (w11) g.DrawEllipse(p, o); else g.DrawRectangle(p, o);
                }
                if (more)
                    TextRenderer.DrawText(g, "…", Font, c, custom && Theme.Luma(fill) > 0.5f ? Color.Black : Theme.Fore,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>Check box with dark rendering (square on Windows 10, rounded on Windows 11).</summary>
    internal class DarkToggle : Control
    {
        bool isChecked;
        public event EventHandler CheckedChanged;

        public DarkToggle(string text)
        {
            Text = text;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = true;
            Height = Theme.S(26);
        }

        public bool Checked
        {
            get { return isChecked; }
            set { if (isChecked == value) return; isChecked = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); Focus(); Checked = !isChecked; }
        protected override void OnKeyUp(KeyEventArgs e) { base.OnKeyUp(e); if (e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = Theme.Win11 ? SmoothingMode.AntiAlias : SmoothingMode.None;
            int box = Math.Min(Theme.S(20), Height - Theme.S(6));
            Rectangle br = new Rectangle(1, (Height - box) / 2, box - 1, box - 1);
            Color edge = isChecked ? Theme.Accent : (Theme.Win11 ? Color.FromArgb(150, 150, 150) : Color.FromArgb(200, 200, 200));
            using (GraphicsPath gp = Theme.RoundRect(br, Theme.Win11 ? Theme.S(4) : 0))
            {
                using (SolidBrush b = new SolidBrush(isChecked ? Theme.Accent : (Theme.Win11 ? Color.FromArgb(30, 30, 30) : BackColor))) g.FillPath(b, gp);
                using (Pen p = new Pen(edge, Theme.Win11 ? 1f : 2f)) g.DrawPath(p, gp);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (isChecked)
                using (Pen p = new Pen(Theme.AccentFore, Theme.Win11 ? 1.6f : 2f))
                {
                    if (Theme.Win11) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; }
                    // centred on the middle of the drawn box (the old drawing was measured from its corner with the wrong size, so
                    // the tick sat about half a pixel right and low); the V's weight is at the bottom, so it is raised a little
                    float sz = br.Width, mx = br.Left + br.Width / 2f, my = br.Top + br.Height / 2f - 0.025f * sz;
                    g.DrawLines(p, new PointF[] { new PointF(mx + (0.24f - 0.5f) * sz, my + 0.02f * sz), new PointF(mx + (0.42f - 0.5f) * sz, my + 0.20f * sz), new PointF(mx + (0.76f - 0.5f) * sz, my - 0.20f * sz) });
                }
            if (Focused && !Theme.Win11)
                using (Pen p = new Pen(Color.FromArgb(120, 255, 255, 255)) { DashStyle = DashStyle.Dot })
                    g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(box + Theme.S(10), 0, Width - box - Theme.S(10), Height), Theme.Fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Dark, owner-drawn list (scrolls with the mouse wheel like any list box).</summary>
    internal class DarkList : ListBox
    {
        int hotIndex = -1;
        /// <summary>When set, the list is a list of choices to tick: this tells which items are ticked (a check mark is drawn)</summary>
        public Predicate<int> CheckedAt;

        public DarkList()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.MenuBack;
            ForeColor = Theme.Fore;
            Font = Theme.UI;
            ItemHeight = Theme.S(Theme.Win11 ? 30 : 24);
            IntegralHeight = false;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkScrollbars(Handle);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = IndexFromPoint(e.Location);
            if (i != hotIndex)
            {
                int old = hotIndex;
                hotIndex = i;
                if (old >= 0 && old < Items.Count) Invalidate(GetItemRectangle(old));
                if (i >= 0) Invalidate(GetItemRectangle(i));
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hotIndex >= 0 && hotIndex < Items.Count) Invalidate(GetItemRectangle(hotIndex));
            hotIndex = -1;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            Graphics g = e.Graphics;
            Rectangle r = e.Bounds;
            using (SolidBrush b = new SolidBrush(BackColor)) g.FillRectangle(b, r);
            bool sel = (e.State & DrawItemState.Selected) != 0;
            bool hot = e.Index == hotIndex;
            if (sel || hot)
            {
                Color c = sel ? (Theme.Win11 ? Color.FromArgb(62, 62, 62) : Theme.Alpha(Theme.Accent, 160)) : Theme.MenuHover;
                if (Theme.Win11)
                {
                    Rectangle hr = new Rectangle(r.X + Theme.S(4), r.Y + Theme.S(1), r.Width - Theme.S(8), r.Height - Theme.S(2));
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (GraphicsPath gp = Theme.RoundRect(hr, Theme.S(4))) using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, gp);
                    if (sel)
                    {
                        // the Windows 11 selection pill
                        Rectangle pill = new Rectangle(hr.X, hr.Y + hr.Height / 2 - Theme.S(8), Theme.S(3), Theme.S(16));
                        using (GraphicsPath gp = Theme.RoundRect(pill, Theme.S(2))) using (SolidBrush b = new SolidBrush(Theme.AccentText)) g.FillPath(b, gp);
                    }
                }
                else using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, r);
            }
            string text = GetItemText(Items[e.Index]);
            int textLeft = Theme.S(14);
            if (CheckedAt != null)
            {
                textLeft = Theme.S(38);
                if (CheckedAt(e.Index))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float u = Theme.Scale, cx = r.X + Theme.S(20), cy = r.Y + r.Height / 2f;
                    using (Pen p = new Pen(Theme.Win11 ? Theme.AccentText : Theme.Fore, 1.6f * u))
                    {
                        p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                        g.DrawLines(p, new PointF[] { new PointF(cx - 4.5f * u, cy + 0.2f * u), new PointF(cx - 1.5f * u, cy + 3.2f * u), new PointF(cx + 4.5f * u, cy - 3.5f * u) });
                    }
                    g.SmoothingMode = SmoothingMode.Default;
                }
            }
            TextRenderer.DrawText(g, text, Font, new Rectangle(r.X + textLeft, r.Y, r.Width - textLeft - Theme.S(4), r.Height), Theme.Fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Button that opens a dark, scrollable drop-down list (replaces the light ComboBox).</summary>
    internal class DarkDropdown : Control
    {
        readonly List<string> items = new List<string>();
        int sel = -1;
        bool hot;
        ToolStripDropDown popup;
        DateTime closedAt = DateTime.MinValue;
        public event EventHandler SelectedIndexChanged;

        public DarkDropdown()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Font = Theme.UI;
            Cursor = Cursors.Hand;
        }

        public List<string> Items { get { return items; } }

        public int SelectedIndex
        {
            get { return sel; }
            set { sel = value; Text = (sel >= 0 && sel < items.Count) ? items[sel] : ""; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            if ((DateTime.UtcNow - closedAt).TotalMilliseconds < 200) return;   // the click that closed the list must not reopen it
            OpenList();
        }

        protected override bool IsInputKey(Keys k) { return k == Keys.Down || k == Keys.Up || base.IsInputKey(k); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Down && e.Alt || e.KeyCode == Keys.F4 || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { OpenList(); e.Handled = true; }
            else if (e.KeyCode == Keys.Down && sel < items.Count - 1) Choose(sel + 1);
            else if (e.KeyCode == Keys.Up && sel > 0) Choose(sel - 1);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            // scrolling over the closed box steps through the choices, like the native combo box
            base.OnMouseWheel(e);
            if (!Focused) return;
            if (e.Delta < 0 && sel < items.Count - 1) Choose(sel + 1);
            else if (e.Delta > 0 && sel > 0) Choose(sel - 1);
        }

        void Choose(int i)
        {
            SelectedIndex = i;
            if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }

        void OpenList()
        {
            if (items.Count == 0) return;
            DarkList list = new DarkList();
            list.Font = Font;
            foreach (string s in items) list.Items.Add(s);
            int rows = Math.Min(items.Count, 14);
            list.Size = new Size(Math.Max(Width, Theme.S(220)), rows * list.ItemHeight + Theme.S(2));
            if (sel >= 0) { list.SelectedIndex = sel; list.TopIndex = Math.Max(0, sel - rows / 2); }

            ToolStripControlHost host = new ToolStripControlHost(list);
            host.Margin = Padding.Empty;
            host.Padding = Padding.Empty;
            host.AutoSize = false;
            host.Size = list.Size;

            popup = new ToolStripDropDown();
            popup.Padding = new Padding(1);
            popup.Items.Add(host);
            popup.BackColor = Theme.MenuBack;
            popup.Closed += delegate { closedAt = DateTime.UtcNow; Invalidate(); };

            list.MouseClick += delegate (object s, MouseEventArgs me)
            {
                int i = list.IndexFromPoint(me.Location);
                if (i >= 0) { popup.Close(); Choose(i); }
            };
            list.KeyDown += delegate (object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Enter && list.SelectedIndex >= 0) { int i = list.SelectedIndex; popup.Close(); Choose(i); }
                else if (ke.KeyCode == Keys.Escape) popup.Close();
            };

            popup.Show(this, new Point(0, Height));
            list.Focus();   // so the mouse wheel scrolls the list
        }

        protected override void OnPaint(PaintEventArgs pe)
        {
            Graphics g = pe.Graphics;
            Color parent = Parent != null ? Parent.BackColor : Theme.Back;
            g.Clear(parent);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            bool open = popup != null && popup.Visible;
            if (Theme.Win11)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath gp = Theme.RoundRect(r, Theme.S(4)))
                {
                    using (SolidBrush b = new SolidBrush(hot || open ? Color.FromArgb(50, 50, 50) : Color.FromArgb(45, 45, 45))) g.FillPath(b, gp);
                    using (Pen p = new Pen(Color.FromArgb(58, 58, 58))) g.DrawPath(p, gp);
                }
            }
            else
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(25, 25, 25))) g.FillRectangle(b, r);
                using (Pen p = new Pen(hot || open || Focused ? Color.FromArgb(200, 200, 200) : Color.FromArgb(118, 118, 118), 2f))
                    g.DrawRectangle(p, 1, 1, Width - 2, Height - 2);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Theme.S(10), 0, Width - Theme.S(36), Height), Theme.Fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            float u = Theme.Scale, cx = Width - Theme.S(16), cy = Height / 2f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(Theme.Fore, Theme.Win11 ? 1.2f * u : 1f * u))
            {
                if (Theme.Win11) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; }
                g.DrawLines(p, new PointF[] { new PointF(cx - 4 * u, cy - 2 * u), new PointF(cx, cy + 2 * u), new PointF(cx + 4 * u, cy - 2 * u) });
            }
        }
    }
}
