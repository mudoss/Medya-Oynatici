using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    /// <summary>About window: program and player engine versions, and a button that checks for (and downloads) a newer engine.</summary>
    internal class AboutForm : DarkForm
    {
        readonly Label status, pendingValue;
        readonly Button check, restart;
        bool busy;

        /// <summary>The user chose to restart the program to start using the downloaded engine.</summary>
        public bool RestartRequested;

        public AboutForm(MpvPlayer mpv)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = L.T("About");

            int pad = Theme.S(22), lw = Theme.S(150), vw = Theme.S(320), rh = Theme.S(24), y = Theme.S(16);

            Label head = MakeLabel(Theme.AppName, pad, y, lw + vw, Theme.AccentText);
            head.Font = new Font(Theme.UI, FontStyle.Bold);
            y += rh + Theme.S(6);

            y = Row(L.T("Version"), Program.Version, pad, y, lw, vw, rh);
            string mv = mpv != null ? mpv.GetString("mpv-version") : null;
            if (!string.IsNullOrEmpty(mv)) y = Row(L.T("Player engine"), mv, pad, y, lw, vw, rh);
            string ff = mpv != null ? mpv.GetString("ffmpeg-version") : null;
            if (!string.IsNullOrEmpty(ff)) y = Row("FFmpeg", ff, pad, y, lw, vw, rh);
            string tag = EngineUpdater.RunningTag;
            y = Row(L.T("Engine build"), tag.Length > 0 ? tag : L.T("unknown"), pad, y, lw, vw, rh);

            MakeLabel(L.T("Downloaded engine"), pad, y, lw, Theme.Dim);
            pendingValue = MakeLabel("", pad + lw, y, vw, Theme.Fore);
            ShowPending();
            y += rh;

            y += Theme.S(10);
            status = new Label();
            status.AutoSize = false;
            status.SetBounds(pad, y, lw + vw, Theme.S(46));
            status.ForeColor = Theme.Fore;
            status.BackColor = Color.Transparent;
            status.UseMnemonic = false;
            Controls.Add(status);
            y += Theme.S(46) + Theme.S(8);

            check = Theme.Btn(L.T("Check for updates"), pad, y, true);
            restart = Theme.Btn(L.T("Restart now"), check.Right + Theme.S(8), y, false);
            restart.Visible = false;
            Button close = Theme.Btn(L.T("Close"), 0, y, false);
            close.Left = pad + lw + vw - close.Width;
            check.Click += delegate { StartCheck(); };
            restart.Click += delegate { RestartRequested = true; Close(); };
            close.Click += delegate { Close(); };
            Controls.Add(check);
            Controls.Add(restart);
            Controls.Add(close);
            CancelButton = close;
            ClientSize = new Size(pad * 2 + lw + vw, y + Theme.BtnH + Theme.S(18));

            if (EngineUpdater.PendingTag.Length > 0) restart.Visible = true;
        }

        Label MakeLabel(string text, int x, int y, int w, Color c)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = false;
            l.AutoEllipsis = true;
            l.SetBounds(x, y, w, Theme.S(22));
            l.ForeColor = c;
            l.BackColor = Color.Transparent;
            l.UseMnemonic = false;
            Controls.Add(l);
            return l;
        }

        int Row(string label, string value, int pad, int y, int lw, int vw, int rh)
        {
            MakeLabel(label, pad, y, lw, Theme.Dim);
            MakeLabel(value, pad + lw, y, vw, Theme.Fore);
            return y + rh;
        }

        void ShowPending()
        {
            string p = EngineUpdater.PendingTag;
            pendingValue.Text = p.Length > 0 ? p + "  (" + L.T("waits for restart") + ")" : "-";
        }

        void SetStatus(string text) { status.Text = text; }

        void RunOnUi(Action a)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); }
            catch { }
        }

        void StartCheck()
        {
            if (busy) return;
            busy = true;
            check.Enabled = false;
            SetStatus(L.T("Checking..."));
            Thread t = new Thread(delegate ()
            {
                string tag;
                EngineUpdater.CheckResult r = EngineUpdater.CheckNow(delegate (string found)
                {
                    RunOnUi(delegate { SetStatus(L.F("A new engine version ({0}) was found. Downloading...", found)); });
                }, out tag);
                RunOnUi(delegate { Finish(r, tag); });
            });
            t.IsBackground = true;
            t.Start();
        }

        void Finish(EngineUpdater.CheckResult r, string tag)
        {
            busy = false;
            check.Enabled = true;
            switch (r)
            {
                case EngineUpdater.CheckResult.UpToDate:
                    SetStatus(L.T("You have the latest version."));
                    break;
                case EngineUpdater.CheckResult.Downloaded:
                    SetStatus(L.F("The new engine ({0}) was downloaded. Restart the player to start using it.", tag));
                    ShowPending();
                    restart.Visible = true;
                    break;
                case EngineUpdater.CheckResult.BadVersion:
                    SetStatus(L.F("The newest version ({0}) did not start on this computer earlier; the current engine stays.", tag));
                    break;
                default:
                    SetStatus(L.T("Could not check for updates. Check your internet connection."));
                    break;
            }
        }
    }
}
