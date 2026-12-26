using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    /// <summary>Media information: file, resolution, frame rate, codecs and the audio channel layout (stereo / 5.1 / 7.1 ...).</summary>
    internal class InfoForm : DarkForm
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly List<string[]> rows = new List<string[]>();   // { label, value } or { heading }

        /// <summary>The About window asked for a restart (a new engine was downloaded).</summary>
        public bool RestartRequested;

        public InfoForm(MpvPlayer mpv)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = L.T("Media info");

            Collect(mpv);

            int pad = Theme.S(22), lw = Theme.S(150), vw = Theme.S(320), rh = Theme.S(24), y = Theme.S(16);
            foreach (string[] r in rows)
            {
                if (r.Length == 1)
                {
                    y += Theme.S(6);
                    Label h = MakeLabel(r[0], pad, y, lw + vw, Theme.AccentText);
                    h.Font = new Font(Theme.UI, FontStyle.Bold);
                    y += rh;
                    continue;
                }
                MakeLabel(r[0], pad, y, lw, Theme.Dim);
                MakeLabel(r[1], pad + lw, y, vw, r.Length > 2 ? Color.FromArgb(255, 214, 10) : Theme.Fore);   // yellow: resolution, frame rate, video bit rate
                y += rh;
            }
            y += Theme.S(14);

            Button copy = Theme.Btn(L.T("Copy"), pad, y, false);
            Button about = Theme.Btn(L.T("About"), copy.Right + Theme.S(8), y, false);
            Button close = Theme.Btn(L.T("Close"), 0, y, true);
            close.Left = pad + lw + vw - close.Width;
            about.Click += delegate
            {
                using (AboutForm a = new AboutForm(mpv))
                {
                    a.TopMost = TopMost;
                    a.ShowDialog(this);
                    if (a.RestartRequested) { RestartRequested = true; Close(); }
                }
            };
            copy.Click += delegate
            {
                try { Clipboard.SetText(AsText()); copy.Text = L.T("Copied"); } catch { }
            };
            close.Click += delegate { Close(); };
            Controls.Add(copy);
            Controls.Add(about);
            Controls.Add(close);
            AcceptButton = close;
            CancelButton = close;
            ClientSize = new Size(pad * 2 + lw + vw, y + Theme.BtnH + Theme.S(18));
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

        string AsText()
        {
            StringBuilder sb = new StringBuilder();
            foreach (string[] r in rows)
            {
                if (r.Length == 1) sb.Append("\r\n[").Append(r[0]).Append("]\r\n");
                else sb.Append(r[0]).Append(": ").Append(r[1]).Append("\r\n");
            }
            return sb.ToString().Trim();
        }

        void Row(string label, string value) { Row(label, value, false); }

        void Row(string label, string value, bool yellow)
        {
            if (string.IsNullOrEmpty(value)) return;
            rows.Add(yellow ? new string[] { label, value, "y" } : new string[] { label, value });
        }

        void Heading(string text) { rows.Add(new string[] { text }); }

        public static string Channels(int count, string layout)
        {
            switch (count)
            {
                case 1: return L.T("Mono") + " (1.0)";
                case 2: return L.T("Stereo") + " (2.0)";
                case 3: return "2.1";
                case 4: return "4.0";
                case 5: return "4.1 / 5.0";
                case 6: return "5.1";
                case 7: return "6.1";
                case 8: return "7.1";
            }
            if (count > 0) return L.F("{0} channels", count);
            return layout;
        }

        static string SizeText(double bytes)
        {
            if (bytes <= 0) return null;
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (bytes >= 1024 && i < u.Length - 1) { bytes /= 1024; i++; }
            return bytes.ToString(i >= 2 ? "0.00" : "0", CultureInfo.CurrentCulture) + " " + u[i];
        }

        static string Rate(double bps)
        {
            if (bps <= 0) return null;
            if (bps >= 1000000) return (bps / 1000000).ToString("0.0", CultureInfo.CurrentCulture) + " Mb/s";
            return Math.Round(bps / 1000).ToString(Inv) + " kb/s";
        }

        static string ResolutionName(int w, int h)
        {
            if (w >= 7600) return "8K";
            if (w >= 3800 || h >= 2100) return "4K UHD";
            if (w >= 2500 || h >= 1400) return "1440p QHD";
            if (w >= 1900 || h >= 1060) return "1080p Full HD";
            if (w >= 1260 || h >= 700) return "720p HD";
            return "SD";
        }

        void Collect(MpvPlayer mpv)
        {
            string path = mpv.GetString("path") ?? "";
            Heading(L.T("File"));
            if (path.Length == 0) { Row(L.T("Name"), L.T("Nothing is playing")); return; }
            Row(L.T("Name"), Path.GetFileName(path));
            string ext = Path.GetExtension(path);
            string fmt = mpv.GetString("file-format");
            Row(L.T("Format"), (ext.Length > 0 ? ext.TrimStart('.').ToUpperInvariant() : "") + (string.IsNullOrEmpty(fmt) ? "" : "  (" + fmt + ")"));
            Row(L.T("Size"), SizeText(mpv.GetDouble("file-size", 0)));
            double dur = mpv.GetDouble("duration", 0);
            if (dur > 0) Row(L.T("Duration"), PlayerBar.FormatTime(dur));

            // ---- video
            int w = mpv.GetInt("video-params/w", 0), h = mpv.GetInt("video-params/h", 0);
            if (w <= 0) { w = mpv.GetInt("width", 0); h = mpv.GetInt("height", 0); }
            string vcodec = mpv.GetString("video-format");
            if (w > 0 || !string.IsNullOrEmpty(vcodec))
            {
                Heading(L.T("Video"));
                if (w > 0) Row(L.T("Resolution"), w.ToString(Inv) + " × " + h.ToString(Inv) + "   (" + ResolutionName(w, h) + ")", true);
                double fps = mpv.GetDouble("container-fps", 0);
                if (fps <= 0) fps = mpv.GetDouble("estimated-vf-fps", 0);
                if (fps > 0) Row(L.T("Frame rate"), fps.ToString("0.###", Inv) + " fps", true);
                string vlong = mpv.GetString("video-codec");
                Row(L.T("Codec"), string.IsNullOrEmpty(vcodec) ? vlong : vcodec.ToUpperInvariant() + (string.IsNullOrEmpty(vlong) || vlong.ToLowerInvariant() == vcodec.ToLowerInvariant() ? "" : "  -  " + vlong));
                string pix = mpv.GetString("video-params/pixelformat");
                string gamma = mpv.GetString("video-params/gamma");
                string hdr = gamma == "pq" ? "HDR10 (PQ)" : gamma == "hlg" ? "HDR (HLG)" : "SDR";
                Row(L.T("Color"), (string.IsNullOrEmpty(pix) ? "" : pix + "  ·  ") + hdr);
                Row(L.T("Bit rate"), Rate(mpv.GetDouble("video-bitrate", 0)), true);
                string hw = mpv.GetString("hwdec-current");
                Row(L.T("Hardware decoding"), string.IsNullOrEmpty(hw) || hw == "no" ? L.T("Off") : hw);
            }

            // ---- audio
            int ch = mpv.GetInt("audio-params/channel-count", 0);
            string acodec = mpv.GetString("audio-codec-name");
            if (ch > 0 || !string.IsNullOrEmpty(acodec))
            {
                Heading(L.T("Audio"));
                Row(L.T("Channels"), Channels(ch, mpv.GetString("audio-params/hr-channels")));
                string along = mpv.GetString("audio-codec");
                Row(L.T("Codec"), string.IsNullOrEmpty(acodec) ? along : acodec.ToUpperInvariant() + (string.IsNullOrEmpty(along) ? "" : "  -  " + along));
                int sr = mpv.GetInt("audio-params/samplerate", 0);
                if (sr > 0) Row(L.T("Sample rate"), (sr / 1000.0).ToString("0.#", Inv) + " kHz");
                Row(L.T("Bit rate"), Rate(mpv.GetDouble("audio-bitrate", 0)));
                int tracks = 0;
                int n = mpv.GetInt("track-list/count", 0);
                for (int i = 0; i < n; i++) if (mpv.GetString("track-list/" + i.ToString(Inv) + "/type") == "audio") tracks++;
                if (tracks > 1) Row(L.T("Audio tracks"), tracks.ToString(Inv));
            }

            // ---- subtitles
            string sl = mpv.GetString("current-tracks/sub/lang");
            string st = mpv.GetString("current-tracks/sub/title");
            string sc = mpv.GetString("current-tracks/sub/codec");
            if (!string.IsNullOrEmpty(sc))
            {
                Heading(L.T("Subtitles"));
                Row(L.T("Active"), ((sl ?? "").ToUpperInvariant() + " " + (st ?? "")).Trim() + "  (" + sc + ")");
            }
        }
    }
}
