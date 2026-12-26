using System;
using System.Drawing;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    /// <summary>The "Shortcuts" tab of the settings window: a list of actions with their keys, and buttons to change them.</summary>
    internal class ShortcutPanel : Panel
    {
        readonly Label hint, note;
        readonly ListView list;
        readonly Button changeBtn, addBtn, clearBtn, defaultBtn, resetAllBtn;
        string captureId;
        bool captureAdd, capturing;

        public bool Capturing { get { return capturing; } }

        public ShortcutPanel()
        {
            BackColor = Theme.Back;
            ForeColor = Theme.Fore;
            Font = Theme.UI;

            hint = new Label();
            hint.AutoSize = false;
            hint.ForeColor = Theme.Dim;
            hint.BackColor = Color.Transparent;
            hint.UseMnemonic = false;
            Controls.Add(hint);

            list = new ListView();
            list.View = View.Details;
            list.FullRowSelect = true;
            list.MultiSelect = false;
            list.HideSelection = false;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.BorderStyle = BorderStyle.FixedSingle;
            list.BackColor = Theme.Win11 ? Color.FromArgb(39, 39, 39) : Color.FromArgb(25, 25, 25);
            list.ForeColor = Theme.Fore;
            list.Font = Theme.UI;
            list.OwnerDraw = true;
            list.Columns.Add(L.T("Action"), Theme.S(250));
            list.Columns.Add(L.T("Shortcut"), Theme.S(200));
            list.DrawColumnHeader += DrawHeader;
            list.DrawSubItem += DrawSubItem;
            list.DrawItem += delegate (object s, DrawListViewItemEventArgs e) { e.DrawDefault = false; };
            list.SelectedIndexChanged += delegate { CancelCapture(); UpdateButtons(); };
            list.DoubleClick += delegate { StartCapture(false); };
            list.HandleCreated += delegate { Native.DarkScrollbars(list.Handle); };
            list.ClientSizeChanged += delegate { FitColumns(); };
            Controls.Add(list);

            changeBtn = Theme.Btn(L.T("Change"), 0, 0, false);
            addBtn = Theme.Btn(L.T("Add"), 0, 0, false);
            clearBtn = Theme.Btn(L.T("Clear"), 0, 0, false);
            defaultBtn = Theme.Btn(L.T("Default"), 0, 0, false);
            resetAllBtn = Theme.Btn(L.T("Reset all"), 0, 0, false);
            changeBtn.Click += delegate { StartCapture(false); };
            addBtn.Click += delegate { StartCapture(true); };
            clearBtn.Click += delegate
            {
                string id = Selected;
                if (id == null) return;
                CancelCapture();
                Keymap.Clear(id);
                note.Text = "";
                RefreshRow(id);
            };
            defaultBtn.Click += delegate
            {
                string id = Selected;
                if (id == null) return;
                CancelCapture();
                Keymap.ResetAction(id);
                note.Text = "";
                RefreshAll();
            };
            resetAllBtn.Click += delegate { ResetAll(); };
            Controls.Add(changeBtn); Controls.Add(addBtn); Controls.Add(clearBtn); Controls.Add(defaultBtn); Controls.Add(resetAllBtn);

            note = new Label();
            note.AutoSize = false;
            note.AutoEllipsis = true;
            note.ForeColor = Theme.Dim;
            note.BackColor = Color.Transparent;
            note.TextAlign = ContentAlignment.MiddleLeft;
            note.UseMnemonic = false;
            Controls.Add(note);

            Fill();
            ShowHint();
            UpdateButtons();
        }

        string Selected
        {
            get { return list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as string : null; }
        }

        /// <summary>Places everything for the size the panel has now (call after SetBounds).</summary>
        public void Relayout()
        {
            int w = Width, h = Height, lx = Theme.S(22), gap = Theme.S(10);
            hint.SetBounds(lx, Theme.S(18), w - 2 * lx, Theme.S(38));
            int bottom = Theme.BtnH * 2 + gap + Theme.S(24);
            list.SetBounds(lx, Theme.S(64), w - 2 * lx, h - Theme.S(64) - bottom);
            int y1 = list.Bottom + Theme.S(14);
            int y2 = y1 + Theme.BtnH + gap;
            int x = lx;
            foreach (Button b in new Button[] { changeBtn, addBtn, clearBtn, defaultBtn })
            {
                b.Location = new Point(x, y1);
                x += b.Width + gap;
            }
            resetAllBtn.Location = new Point(lx, y2);
            note.SetBounds(resetAllBtn.Right + Theme.S(14), y2, w - lx - resetAllBtn.Right - Theme.S(14), Theme.BtnH);
            FitColumns();
        }

        void FitColumns()
        {
            if (list.Columns.Count < 2) return;
            int w = list.ClientSize.Width - list.Columns[0].Width;
            if (w > Theme.S(60)) list.Columns[1].Width = w;
        }

        // ------------------------------------------------------------------ list

        void Fill()
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (KeyActionDef a in Keymap.All)
            {
                ListViewItem it = new ListViewItem(a.Label);
                it.SubItems.Add(Keymap.DisplayList(a.Id));
                it.Tag = a.Id;
                list.Items.Add(it);
            }
            list.EndUpdate();
        }

        ListViewItem RowOf(string id)
        {
            foreach (ListViewItem it in list.Items) if ((it.Tag as string) == id) return it;
            return null;
        }

        void RefreshRow(string id)
        {
            ListViewItem it = RowOf(id);
            if (it != null) it.SubItems[1].Text = Keymap.DisplayList(id);
            list.Invalidate();
        }

        void RefreshAll()
        {
            foreach (ListViewItem it in list.Items) it.SubItems[1].Text = Keymap.DisplayList(it.Tag as string);
            list.Invalidate();
        }

        void UpdateButtons()
        {
            bool has = Selected != null;
            changeBtn.Enabled = addBtn.Enabled = clearBtn.Enabled = defaultBtn.Enabled = has;
        }

        void ShowHint()
        {
            hint.ForeColor = capturing ? Theme.AccentText : Theme.Dim;
            hint.Text = capturing
                ? L.T("Press the new key now... (Esc cancels)")
                : L.T("Select a shortcut, press Change, then press the new key. Esc cancels.");
        }

        void ResetAll()
        {
            CancelCapture();
            int r = DarkMsg.Show(FindForm(), L.T("Reset all shortcuts to their defaults?"), L.T("Shortcuts"), 1, L.T("Reset all"), L.T("Cancel"));
            if (r != 0) return;
            Keymap.ResetAll();
            note.Text = "";
            RefreshAll();
        }

        // ------------------------------------------------------------------ capturing a key

        void StartCapture(bool add)
        {
            string id = Selected;
            if (id == null) return;
            CancelCapture();
            capturing = true;
            captureId = id;
            captureAdd = add;
            note.Text = "";
            ListViewItem it = RowOf(id);
            if (it != null) it.SubItems[1].Text = "...";
            list.Invalidate();
            ShowHint();
        }

        public void CancelCapture()
        {
            if (!capturing) return;
            capturing = false;
            RefreshRow(captureId);
            ShowHint();
        }

        /// <summary>Called by the window for every command key while capturing; true when the key was used.</summary>
        public bool CaptureKeyData(Keys keyData)
        {
            if (!capturing) return false;
            if (keyData == Keys.Escape) { CancelCapture(); return true; }
            string token = Keymap.FromKeyData(keyData);
            if (token == null) return false;      // a printable key: it arrives as a character
            Apply(token);
            return true;
        }

        /// <summary>Called by the window for every typed character while capturing; true when it was used.</summary>
        public bool CaptureChar(char c)
        {
            if (!capturing) return false;
            string token = Keymap.FromChar(c);
            if (token == null) return false;
            Apply(token);
            return true;
        }

        void Apply(string token)
        {
            string id = captureId;
            capturing = false;
            string stolen = Keymap.Assign(id, token, captureAdd);
            note.Text = stolen != null ? L.F("{0} was taken from \"{1}\".", Keymap.Display(token), stolen) : "";
            RefreshAll();
            ShowHint();
        }

        // ------------------------------------------------------------------ drawing (same look as the subtitle search list)

        void DrawHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            Color bg = Theme.Win11 ? Color.FromArgb(44, 44, 44) : Color.FromArgb(43, 43, 43);
            using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.Bounds);
            using (Pen p = new Pen(Color.FromArgb(70, 70, 70)))
            {
                e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(p, e.Bounds.Right - 1, e.Bounds.Top + 4, e.Bounds.Right - 1, e.Bounds.Bottom - 5);
            }
            Rectangle r = new Rectangle(e.Bounds.X + Theme.S(8), e.Bounds.Y, e.Bounds.Width - Theme.S(16), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, list.Font, r, Theme.Dim, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        void DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            bool sel = e.Item.Selected;
            Color bg = sel ? (Theme.Win11 ? Color.FromArgb(62, 62, 62) : Theme.Alpha(Theme.Accent, 150)) : list.BackColor;
            using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.Bounds);
            if (sel && Theme.Win11 && e.ColumnIndex == 0)
                using (SolidBrush b = new SolidBrush(Theme.AccentText))
                    e.Graphics.FillRectangle(b, e.Bounds.X + 1, e.Bounds.Y + e.Bounds.Height / 2 - Theme.S(7), Theme.S(3), Theme.S(14));
            Color fc = e.ColumnIndex == 0 ? Theme.Fore : Color.FromArgb(205, 205, 205);
            if (capturing && sel && e.ColumnIndex == 1) fc = Theme.AccentText;
            Rectangle tr = new Rectangle(e.Bounds.X + Theme.S(8), e.Bounds.Y, e.Bounds.Width - Theme.S(16), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, list.Font, tr, fc, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>A row of text tabs with a coloured line under the open one.</summary>
    internal class DarkTabs : Control
    {
        readonly string[] items;
        int selected;
        public event Action SelectedChanged;

        public DarkTabs(params string[] items)
        {
            this.items = items;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Font = Theme.UI;
            Cursor = Cursors.Hand;
        }

        public int Selected
        {
            get { return selected; }
            set
            {
                if (value < 0 || value >= items.Length || value == selected) return;
                selected = value;
                Invalidate();
                if (SelectedChanged != null) SelectedChanged();
            }
        }

        int TabWidth(int i)
        {
            return TextRenderer.MeasureText(items[i], Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + Theme.S(30);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush b = new SolidBrush(Theme.Back)) g.FillRectangle(b, ClientRectangle);
            int x = Theme.S(30);
            for (int i = 0; i < items.Length; i++)
            {
                int w = TabWidth(i);
                Rectangle r = new Rectangle(x, 0, w, Height - Theme.S(3));
                TextRenderer.DrawText(g, items[i], Font, r, i == selected ? Theme.Fore : Theme.Dim,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                x += w;
            }
            using (Pen p = new Pen(Color.FromArgb(70, 70, 70))) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
            int sx = Theme.S(30);
            for (int i = 0; i < selected; i++) sx += TabWidth(i);
            using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, sx, Height - Theme.S(3), TabWidth(selected), Theme.S(3));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int x = Theme.S(30);
            for (int i = 0; i < items.Length; i++)
            {
                int w = TabWidth(i);
                if (e.X >= x && e.X < x + w) { Selected = i; return; }
                x += w;
            }
        }
    }
}
