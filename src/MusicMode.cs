// Müzik modu: ses dosyasında küçük pencere (üstte gömülü kapak), playlist ve Karışık / Tekrarla tuşları. Videoda hiçbiri yok.
using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VideoPlayerDark
{
    internal partial class PlayerForm
    {
        bool music, shuffle, shufflePending;
        int repeat;                 // 0 = kapalı, 1 = tümü, 2 = tek parça
        Panel musicPanel;
        ListBox musicList;
        Rectangle videoBounds;

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hWnd, string app, string ids);

        void CreateMusicPanel()
        {
            musicList = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Theme.Back, ForeColor = Color.White,
                Font = Theme.UI, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = Theme.S(26), IntegralHeight = false };
            musicList.HandleCreated += delegate { SetWindowTheme(musicList.Handle, "DarkMode_Explorer", null); };
            musicList.DrawItem += delegate (object s, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool now = e.Index == playlistPos;
                using (Brush b = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Theme.MenuBack : Theme.Back)) e.Graphics.FillRectangle(b, e.Bounds);
                Rectangle r = e.Bounds; r.Inflate(-Theme.S(10), 0);
                TextRenderer.DrawText(e.Graphics, (string)musicList.Items[e.Index], Theme.UI, r, now ? Theme.AccentText : Color.White,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
            musicList.DoubleClick += delegate { if (musicList.SelectedIndex >= 0) mpv.CommandAsync("playlist-play-index", musicList.SelectedIndex.ToString(Inv)); FocusVideo(); };

            musicPanel = new Panel { Dock = DockStyle.Bottom, Height = Theme.S(213), Visible = false, BackColor = Theme.Back,
                Padding = new Padding(0, Theme.S(13), 0, 0) };      // kapak ile liste arasında boşluk ve ayraç çizgisi
            musicPanel.Paint += delegate (object s, PaintEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(64, 64, 64)))
                {
                    int line = Math.Max(1, Theme.S(1));
                    if (musicPanel.Dock == DockStyle.Right) e.Graphics.FillRectangle(b, 0, 0, line, musicPanel.Height);
                    else
                    {
                        using (SolidBrush thick = new SolidBrush(Color.FromArgb(105, 105, 105)))       // kenardan kenara, belirgin
                            e.Graphics.FillRectangle(thick, 0, Theme.S(5), musicPanel.Width, Math.Max(2, Theme.S(3)));
                    }
                }
            };
            musicPanel.Resize += delegate { musicPanel.Invalidate(); };
            musicPanel.Controls.Add(musicList);
            Controls.Add(musicPanel);
            Controls.SetChildIndex(musicPanel, Controls.GetChildIndex(bar));    // çubuk en altta, panel onun üstünde
        }

        bool listOpen;              // video modunda sağ tık menüsünden açılan liste

        // müzikte altta, videoda (istenirse) sağda
        void LayoutPlaylist()
        {
            if (musicPanel == null) CreateMusicPanel();
            musicPanel.Visible = false;
            musicPanel.Dock = music ? DockStyle.Bottom : DockStyle.Right;
            if (music) musicPanel.Height = Theme.S(213); else musicPanel.Width = Theme.S(260);
            musicPanel.Padding = music ? new Padding(0, Theme.S(13), 0, 0) : new Padding(Theme.S(5), Theme.S(4), 0, 0);
            musicPanel.Visible = !full && (music || listOpen);
            musicPanel.Invalidate();
            PositionInput();
        }

        void TogglePlaylist()
        {
            listOpen = !listOpen;
            LayoutPlaylist();
            ApplyMinimumSize();
            FillMusicList();
            PositionInput();
        }

        // Müzik modunda 1 saniyelik yumuşak geçiş: parça sonunda ses kısılır, yenisi sessizden açılır (baştaki "çıt" da duyulmaz).
        // "volume-gain" (dB) kullanılır: ses çubuğu ve kayıtlı ses düzeyi değişmez.
        const double FadeSeconds = 1.0;
        Timer musicFadeTimer;

        string lastFadeGain;    // the last "volume-gain" the fade timer sent: it sends a value only when it changes (it used to send one 50 times a second for the whole song)

        void FadeSilence() { lastFadeGain = null; if (mpv != null) mpv.SetProperty("volume-gain", "-96"); }

        void FadeTick()
        {
            if (mpv == null || !music) return;
            double pos = mpv.GetDouble("time-pos", -1), dur = mpv.GetDouble("duration", 0);
            double g = Math.Min(1, pos / FadeSeconds);
            if (dur > 3 * FadeSeconds) g = Math.Min(g, (dur - pos - 0.05) / FadeSeconds);
            double db = g <= 0 ? -96 : Math.Max(-96, 20 * Math.Log10(g));
            string gain = db.ToString("0.##", Inv);
            if (gain == lastFadeGain) return;
            lastFadeGain = gain;
            mpv.SetProperty("volume-gain", gain);
        }

        void SetFade(bool on)
        {
            if (musicFadeTimer == null)
            {
                musicFadeTimer = new Timer { Interval = 20 };
                musicFadeTimer.Tick += delegate { FadeTick(); };
                FormClosing += delegate { musicFadeTimer.Stop(); };
            }
            if (on) musicFadeTimer.Start();
            else { musicFadeTimer.Stop(); lastFadeGain = null; mpv.SetProperty("volume-gain", "0"); }
        }

        static bool IsAudioFile(string path)
        {
            int dot = path.LastIndexOf('.');
            return dot >= 0 && Array.IndexOf(AudioExt, path.Substring(dot).ToLowerInvariant()) >= 0;
        }

        void CycleRepeat()
        {
            repeat = (repeat + 1) % 3;
            ApplyRepeat();
            bar.Repeat = repeat; bar.Invalidate();
            Osd(L.T("Repeat") + ": " + L.T(repeat == 0 ? "Off" : repeat == 1 ? "All" : "One"));
        }

        void ApplyRepeat()
        {
            mpv.SetProperty("loop-playlist", music && repeat == 1 ? "inf" : "no");
            mpv.SetProperty("loop-file", music && repeat == 2 ? "inf" : "no");
        }

        void ToggleShuffle()
        {
            shuffle = !shuffle;
            bar.Shuffle = shuffle; bar.Invalidate();
            if (shuffle) ShuffleNow(); else mpv.Command("playlist-unshuffle");
            FillMusicList();
            Osd(L.T("Shuffle") + ": " + L.T(shuffle ? "On" : "Off"));
        }

        void ShuffleNow()
        {
            mpv.Command("playlist-shuffle");
            int pos = (int)mpv.GetDouble("playlist-pos", 0);
            if (pos > 0) mpv.Command("playlist-move", pos.ToString(Inv), "0");     // çalan parça başa: hepsi sırayla dinlenir
        }

        // her dosya yüklendiğinde: ses dosyasıysa müzik modu açılır, video ise kapanır
        void UpdateMusicMode()
        {
            string path = mpv.GetString("path") ?? "";
            bool audio = IsAudioFile(path);
            if (audio != music) SetMusicMode(audio);
            SetFade(audio);
            if (music && shuffle && shufflePending) ShuffleNow();
            shufflePending = false;
            FillMusicList();
        }

        void SetMusicMode(bool on)
        {
            if (musicPanel == null) CreateMusicPanel();
            music = on;
            bool resize = !full && WindowState == FormWindowState.Normal;
            if (on)
            {
                videoBounds = resize ? Bounds : Rectangle.Empty;
                coverMode = false;
                if (viewMode != ViewMode.Normal) SetViewMode(ViewMode.Normal);
            }
            LayoutPlaylist();
            bar.Music = on; bar.Shuffle = shuffle; bar.Repeat = repeat;
            bar.Invalidate();
            ApplyRepeat();
            ApplyMinimumSize();
            PositionInput();
            if (!resize) return;
            if (on)
            {
                Rectangle wa = Screen.FromControl(this).WorkingArea;
                int side = Theme.S(460), rest = musicPanel.Height + bar.Height;
                ClientSize = new Size(side, Math.Min(side + rest, wa.Height - (Height - ClientSize.Height)));
                Location = new Point(Math.Max(wa.Left, Math.Min(Left, wa.Right - Width)), Math.Max(wa.Top, Math.Min(Top, wa.Bottom - Height)));
            }
            else if (!videoBounds.IsEmpty) Bounds = videoBounds;
            PositionInput();
        }

        void FillMusicList()
        {
            if (musicList == null || !(music || listOpen)) return;
            int n = (int)mpv.GetDouble("playlist-count", 0);
            musicList.BeginUpdate();
            musicList.Items.Clear();
            for (int i = 0; i < n; i++)
                musicList.Items.Add(Path.GetFileNameWithoutExtension(mpv.GetString("playlist/" + i.ToString(Inv) + "/filename") ?? ""));
            musicList.EndUpdate();
            if (playlistPos >= 0 && playlistPos < n) musicList.SelectedIndex = playlistPos;
        }
    }
}
