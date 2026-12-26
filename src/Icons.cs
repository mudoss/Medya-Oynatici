using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace VideoPlayerDark
{
    /// <summary>
    /// Icons in two clearly different looks:
    ///  Windows 10 - the thin line glyphs of "Segoe MDL2 Assets" (vector look-alikes when the font is missing);
    ///  Windows 11 - solid, rounded Fluent shapes drawn as vectors (so they look the same on every machine),
    ///               and "Segoe Fluent Icons" glyphs in the menus.
    /// </summary>
    internal static class Icons
    {
        // ------------------------------------------------------------ icon fonts

        static string mdl2, fluent;
        static bool fontsChecked;

        static void CheckFonts()
        {
            if (fontsChecked) return;
            fontsChecked = true;
            try
            {
                using (InstalledFontCollection fc = new InstalledFontCollection())
                    foreach (FontFamily ff in fc.Families)
                    {
                        if (string.Equals(ff.Name, "Segoe MDL2 Assets", StringComparison.OrdinalIgnoreCase)) mdl2 = ff.Name;
                        if (string.Equals(ff.Name, "Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase)) fluent = ff.Name;
                    }
            }
            catch { }
        }

        /// <summary>Icon font for the active style, or null.</summary>
        static string IconFamily
        {
            get
            {
                CheckFonts();
                if (Theme.Win11) return fluent ?? mdl2;
                return mdl2 ?? fluent;
            }
        }

        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        static Font GlyphFont(string family, float px)
        {
            string key = family + "|" + px.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            Font f;
            if (!fonts.TryGetValue(key, out f))
            {
                f = new Font(family, px, FontStyle.Regular, GraphicsUnit.Pixel);
                fonts[key] = f;
            }
            return f;
        }

        public static void DrawGlyph(Graphics g, string glyph, RectangleF r, Color c, float px)
        {
            string fam = IconFamily;
            if (fam == null) return;
            using (SolidBrush b = new SolidBrush(c))
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                TextRenderingHint old = g.TextRenderingHint;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.DrawString(glyph, GlyphFont(fam, px), b, r, sf);
                g.TextRenderingHint = old;
            }
        }

        // codepoints shared by Segoe MDL2 Assets and Segoe Fluent Icons
        static string Code(string id)
        {
            switch (id)
            {
                case "play": return "";
                case "pause": return "";
                case "prev": return "";
                case "next": return "";
                case "vol0": return "";
                case "vol1": return "";
                case "vol2": return "";
                case "vol3": return "";
                case "mute": return "";
                case "subs": return "";
                case "info": return "";
                case "open": return "";
                case "folder": return "";
                case "subfile": return "";
                case "video": return "";
                case "audio": return "";
                case "speed": return "";
                case "fullscreen": return "";
                case "ontop": return "";
                case "screenshot": return "";
                case "settings": return "";
                case "style": return "";
                case "exit": return "";
                case "download": return "";
                case "zoomin": return "";
                case "zoomout": return "";
                case "rotate": return "";
                case "search": return "";
            }
            return null;
        }

        // ------------------------------------------------------------ bar icons

        /// <summary>Draws a control bar icon centred in r. "on" = the toggle is active (subtitles, sharpen).</summary>
        public static void DrawBar(Graphics g, string id, Rectangle r, Color c, Color back, bool on)
        {
            SmoothingMode oldSm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            if (id == "back5" || id == "fwd5") SkipIcon(g, id == "fwd5", r, c, Theme.Win11);   // the same drawn shape in both styles
            else if (id == "fs" || id == "fsexit" || id.StartsWith("scale-")) ViewIcon(g, id, r, c);   // the same drawn shapes in both styles
            else if (Theme.Win11) DrawFluent(g, id, r, c, back, on);
            else DrawMdl2(g, id, r, c);
            g.SmoothingMode = oldSm;
            g.PixelOffsetMode = PixelOffsetMode.Default;
        }

        // ---- full screen button and the four video size buttons (fit / fill / center / stretch): drawn shapes
        static void ViewIcon(Graphics g, string id, Rectangle r, Color c)
        {
            float u = Theme.Scale, cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            bool round = Theme.Win11;
            float line = 1.7f * u;
            if (id == "fs" || id == "fsexit")
            {
                // four corners: pointing out = enter full screen, pointing in = leave it
                float w = 17 * u, h = 13 * u, a = 4.6f * u;
                float x0 = cx - w / 2, y0 = cy - h / 2, x1 = cx + w / 2, y1 = cy + h / 2;
                using (Pen p = new Pen(c, line))
                {
                    p.StartCap = round ? LineCap.Round : LineCap.Flat; p.EndCap = p.StartCap;
                    p.LineJoin = round ? LineJoin.Round : LineJoin.Miter;
                    if (id == "fs")
                    {
                        // the corners of the frame: the corner points out
                        g.DrawLines(p, new PointF[] { new PointF(x0, y0 + a), new PointF(x0, y0), new PointF(x0 + a, y0) });
                        g.DrawLines(p, new PointF[] { new PointF(x1 - a, y0), new PointF(x1, y0), new PointF(x1, y0 + a) });
                        g.DrawLines(p, new PointF[] { new PointF(x0, y1 - a), new PointF(x0, y1), new PointF(x0 + a, y1) });
                        g.DrawLines(p, new PointF[] { new PointF(x1, y1 - a), new PointF(x1, y1), new PointF(x1 - a, y1) });
                    }
                    else
                    {
                        // leave: the corners turned to the middle
                        g.DrawLines(p, new PointF[] { new PointF(x0, y0 + a), new PointF(x0 + a, y0 + a), new PointF(x0 + a, y0) });
                        g.DrawLines(p, new PointF[] { new PointF(x1 - a, y0), new PointF(x1 - a, y0 + a), new PointF(x1, y0 + a) });
                        g.DrawLines(p, new PointF[] { new PointF(x0, y1 - a), new PointF(x0 + a, y1 - a), new PointF(x0 + a, y1) });
                        g.DrawLines(p, new PointF[] { new PointF(x1, y1 - a), new PointF(x1 - a, y1 - a), new PointF(x1 - a, y1) });
                    }
                }
                return;
            }

            // video size: the window as a frame, the picture inside it
            float fw = 18 * u, fh = 13 * u;
            RectangleF frame = new RectangleF(cx - fw / 2, cy - fh / 2, fw, fh);
            RectangleF inner = RectangleF.Inflate(frame, -line / 2, -line / 2);
            using (Pen p = new Pen(c, line))
            {
                p.LineJoin = round ? LineJoin.Round : LineJoin.Miter;
                if (round) { using (GraphicsPath gp = Theme.RoundRect(inner, 2.2f * u)) g.DrawPath(p, gp); }
                else g.DrawRectangle(p, inner.X, inner.Y, inner.Width, inner.Height);
            }
            using (SolidBrush b = new SolidBrush(c))
            {
                switch (id)
                {
                    case "scale-fit":       // the picture keeps its shape: bars at the left and right
                        g.FillRectangle(b, frame.X + 4.8f * u, frame.Y + 3 * u, frame.Width - 9.6f * u, frame.Height - 6 * u);
                        break;
                    case "scale-fill":      // the picture fills the window (the edges are cut)
                        g.FillRectangle(b, frame.X + 3 * u, frame.Y + 3 * u, frame.Width - 6 * u, frame.Height - 6 * u);
                        break;
                    case "scale-center":    // original size: a small picture in the middle
                        g.FillRectangle(b, cx - 3.2f * u, cy - 2.4f * u, 6.4f * u, 4.8f * u);
                        break;
                    case "scale-stretch":   // pulled to the window in both directions
                        using (Pen p = new Pen(c, 1.5f * u))
                        {
                            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                            float ax = 4.2f * u, ay = 3.2f * u, hh = 1.9f * u;
                            g.DrawLine(p, cx - ax - 1.6f * u, cy, cx + ax + 1.6f * u, cy);
                            g.DrawLine(p, cx - ax - 1.6f * u, cy, cx - ax - 1.6f * u + hh, cy - hh);
                            g.DrawLine(p, cx - ax - 1.6f * u, cy, cx - ax - 1.6f * u + hh, cy + hh);
                            g.DrawLine(p, cx + ax + 1.6f * u, cy, cx + ax + 1.6f * u - hh, cy - hh);
                            g.DrawLine(p, cx + ax + 1.6f * u, cy, cx + ax + 1.6f * u - hh, cy + hh);
                            g.DrawLine(p, cx, cy - ay - 0.6f * u, cx, cy + ay + 0.6f * u);
                            g.DrawLine(p, cx, cy - ay - 0.6f * u, cx - hh, cy - ay - 0.6f * u + hh);
                            g.DrawLine(p, cx, cy - ay - 0.6f * u, cx + hh, cy - ay - 0.6f * u + hh);
                            g.DrawLine(p, cx, cy + ay + 0.6f * u, cx - hh, cy + ay + 0.6f * u - hh);
                            g.DrawLine(p, cx, cy + ay + 0.6f * u, cx + hh, cy + ay + 0.6f * u - hh);
                        }
                        break;
                }
            }
        }

        // ---- Windows 10: MDL2 glyphs (thin lines)

        // ---- Windows 10: play / pause / previous / next as solid shapes (the font's glyphs are thin outlines)
        static void SolidMedia(Graphics g, string id, Rectangle r, Color col)
        {
            float u = Theme.Scale;
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            using (SolidBrush b = new SolidBrush(col))
            {
                switch (id)
                {
                    case "play":
                        g.FillPolygon(b, new PointF[] { new PointF(cx - 5.5f * u, cy - 8 * u), new PointF(cx - 5.5f * u, cy + 8 * u), new PointF(cx + 8 * u, cy) });
                        break;
                    case "pause":
                        g.FillRectangle(b, cx - 6 * u, cy - 8 * u, 4.5f * u, 16 * u);
                        g.FillRectangle(b, cx + 1.5f * u, cy - 8 * u, 4.5f * u, 16 * u);
                        break;
                    case "prev":
                        g.FillRectangle(b, cx - 7 * u, cy - 7 * u, 2 * u, 14 * u);
                        g.FillPolygon(b, new PointF[] { new PointF(cx + 6.5f * u, cy - 7 * u), new PointF(cx + 6.5f * u, cy + 7 * u), new PointF(cx - 4.5f * u, cy) });
                        break;
                    case "next":
                        g.FillRectangle(b, cx + 5 * u, cy - 7 * u, 2 * u, 14 * u);
                        g.FillPolygon(b, new PointF[] { new PointF(cx - 6.5f * u, cy - 7 * u), new PointF(cx - 6.5f * u, cy + 7 * u), new PointF(cx + 4.5f * u, cy) });
                        break;
                }
            }
        }

        // ---- 5 second skip buttons: an open circle with an arrow head (counter-clockwise = back, clockwise = forward) and a "5"
        static void SkipIcon(Graphics g, bool forward, Rectangle r, Color c, bool w11)
        {
            float u = Theme.Scale;
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f + 0.6f * u;
            float R = 9f * u;
            float startAngle = forward ? -60f : -120f, sweep = forward ? 300f : -300f, endAngle = forward ? -120f : -60f;
            using (Pen p = new Pen(c, (w11 ? 1.8f : 1.3f) * u))
            using (SolidBrush b = new SolidBrush(c))
            {
                if (w11) p.StartCap = LineCap.Round;
                g.DrawArc(p, cx - R, cy - R, 2 * R, 2 * R, startAngle, sweep);

                // the arrow head at the end of the arc, pointing along the travel direction
                double a = endAngle * Math.PI / 180.0;
                float ex = cx + R * (float)Math.Cos(a), ey = cy + R * (float)Math.Sin(a);
                float dx = forward ? -(float)Math.Sin(a) : (float)Math.Sin(a);
                float dy = forward ? (float)Math.Cos(a) : -(float)Math.Cos(a);
                float nx = -dy, ny = dx, h = 4f * u, hw = 2.7f * u;
                g.FillPolygon(b, new PointF[] { new PointF(ex + nx * hw, ey + ny * hw), new PointF(ex - nx * hw, ey - ny * hw), new PointF(ex + dx * h, ey + dy * h) });

                // the "5" is drawn as a shape (filled and outlined a little): its real outline is measured, then it is scaled to a
                // fixed height and centred in the circle, so it is bold and sharp and never touches the ring, whatever the font's metrics
                using (GraphicsPath gp = new GraphicsPath())
                {
                    FontFamily ff;
                    try { ff = new FontFamily("Segoe UI"); } catch (ArgumentException) { ff = FontFamily.GenericSansSerif; }
                    try { gp.AddString("5", ff, (int)FontStyle.Bold, 20f * u, new PointF(0, 0), StringFormat.GenericTypographic); }
                    finally { ff.Dispose(); }
                    RectangleF bb = gp.GetBounds();
                    if (bb.Height > 0.01f)
                    {
                        float sc = 6.4f * u / bb.Height;
                        using (Matrix m = new Matrix())
                        {
                            m.Translate(-(bb.X + bb.Width / 2f), -(bb.Y + bb.Height / 2f));
                            m.Scale(sc, sc, MatrixOrder.Append);
                            m.Translate(cx, cy, MatrixOrder.Append);
                            gp.Transform(m);
                        }
                        g.FillPath(b, gp);
                        using (Pen tp = new Pen(c, 0.5f * u)) { tp.LineJoin = LineJoin.Round; g.DrawPath(tp, gp); }
                    }
                }
            }
        }

        static void DrawMdl2(Graphics g, string id, Rectangle r, Color c)
        {
            if (id == "play" || id == "pause" || id == "prev" || id == "next") { SolidMedia(g, id, r, c); return; }
            float px = Theme.S(id == "play" || id == "pause" ? 20 : 16);
            bool font = IconFamily != null;
            if (id == "sharpen") { SharpenIcon(g, r, c, false, false); return; }
            if (id == "audio") { AudioIcon(g, r, c); return; }
            if (id == "subs") { SubsIcon(g, r, c, c, false, false); return; }   // square corners in the Windows 10 style
            if (id == "mute")
            {
                // speaker in the normal colour, the cross next to it in soft red
                if (font) DrawGlyph(g, Code("vol0"), r, c, px);
                else Win10Vector(g, "vol0", r, c);
                float u = Theme.Scale, cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
                using (Pen p = new Pen(Theme.MutedRed, 1.3f * u))
                {
                    p.StartCap = LineCap.Flat; p.EndCap = LineCap.Flat;
                    g.DrawLine(p, cx + 1.5f * u, cy - 3.5f * u, cx + 8.5f * u, cy + 3.5f * u);
                    g.DrawLine(p, cx + 1.5f * u, cy + 3.5f * u, cx + 8.5f * u, cy - 3.5f * u);
                }
                return;
            }
            if (font) DrawGlyph(g, Code(id), r, c, px);
            else Win10Vector(g, id, r, c);
        }

        // ---- subtitles button: a box with two rows of dashes (short + long, long + short). Square corners in the Windows 10
        // style, rounded corners (and round dash ends) in the Windows 11 one; in the "on" state of Windows 11 the box is filled.
        static void SubsIcon(Graphics g, Rectangle r, Color c, Color back, bool on, bool rounded)
        {
            float u = Theme.Scale, cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            float w = 17 * u, h = 13.5f * u, x0 = cx - w / 2, y0 = cy - h / 2;
            float frame = 1.8f * u, dash = 1.5f * u;
            RectangleF outer = new RectangleF(x0, y0, w, h);
            RectangleF inset = RectangleF.Inflate(outer, -frame / 2, -frame / 2);   // the frame is stroked around this line

            if (rounded)
            {
                if (on)
                {
                    using (GraphicsPath gp = Theme.RoundRect(outer, 2.5f * u))
                    using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, gp);
                }
                else using (GraphicsPath gp = Theme.RoundRect(inset, 2f * u))
                using (Pen p = new Pen(c, frame)) g.DrawPath(p, gp);
            }
            else using (Pen p = new Pen(c, frame))
            {
                p.LineJoin = LineJoin.Miter;
                g.DrawRectangle(p, inset.X, inset.Y, inset.Width, inset.Height);
            }

            Color line = rounded && on ? back : c;
            float o = rounded ? dash / 2 : 0;           // round ends reach half a thickness further: the lines are shortened
            using (Pen p = new Pen(line, dash))
            {
                p.StartCap = rounded ? LineCap.Round : LineCap.Flat;
                p.EndCap = p.StartCap;
                float y1 = y0 + 0.50f * h, y2 = y0 + 0.727f * h;
                g.DrawLine(p, x0 + 0.179f * w + o, y1, x0 + 0.357f * w - o, y1);   // top row: short, long
                g.DrawLine(p, x0 + 0.464f * w + o, y1, x0 + 0.821f * w - o, y1);
                g.DrawLine(p, x0 + 0.179f * w + o, y2, x0 + 0.536f * w - o, y2);   // bottom row: long, short
                g.DrawLine(p, x0 + 0.643f * w + o, y2, x0 + 0.821f * w - o, y2);
            }
        }

        // ---- audio button: a speaking head with sound waves (the same drawing for both styles)
        static readonly float[] SpeakHead = { 0.5156f, 0.0396f, 0.4813f, 0.0250f, 0.4500f, 0.0146f, 0.4094f, 0.0052f, 0.3802f, 0.0010f, 0.3115f, 0.0000f, 0.2708f, 0.0052f, 0.2354f, 0.0135f, 0.1990f, 0.0260f, 0.1594f, 0.0448f, 0.1417f, 0.0552f, 0.1062f, 0.0802f, 0.0823f, 0.1010f, 0.0521f, 0.1333f, 0.0302f, 0.1625f, 0.0156f, 0.1896f, 0.0063f, 0.2167f, 0.0000f, 0.2521f, 0.0010f, 0.3010f, 0.0073f, 0.3365f, 0.0125f, 0.3563f, 0.0323f, 0.4104f, 0.0521f, 0.4521f, 0.0823f, 0.5062f, 0.1271f, 0.5802f, 0.1479f, 0.6344f, 0.1552f, 0.6667f, 0.1542f, 0.6865f, 0.1062f, 0.8979f, 0.5042f, 0.8979f, 0.5073f, 0.8885f, 0.5208f, 0.7927f, 0.5240f, 0.7812f, 0.5708f, 0.7865f, 0.6562f, 0.7906f, 0.6646f, 0.7885f, 0.6729f, 0.7833f, 0.6802f, 0.7719f, 0.6844f, 0.7552f, 0.6865f, 0.7135f, 0.6896f, 0.6969f, 0.6438f, 0.6927f, 0.6177f, 0.6865f, 0.6042f, 0.6813f, 0.5802f, 0.6667f, 0.5635f, 0.6500f, 0.5521f, 0.6333f, 0.5542f, 0.6323f, 0.5708f, 0.6406f, 0.5948f, 0.6448f, 0.6417f, 0.6448f, 0.6813f, 0.6406f, 0.6854f, 0.6385f, 0.6875f, 0.6354f, 0.6885f, 0.6271f, 0.6865f, 0.6177f, 0.6781f, 0.6010f, 0.6792f, 0.5906f, 0.6854f, 0.5802f, 0.6969f, 0.5677f, 0.7188f, 0.5500f, 0.7385f, 0.5385f, 0.7427f, 0.5344f, 0.7427f, 0.5240f, 0.7333f, 0.5010f, 0.6844f, 0.4188f, 0.6740f, 0.3969f, 0.6677f, 0.3771f, 0.6677f, 0.3646f, 0.6708f, 0.3573f, 0.6729f, 0.3438f, 0.6729f, 0.3146f, 0.6708f, 0.2917f, 0.6656f, 0.2594f, 0.6573f, 0.2229f, 0.6490f, 0.1969f, 0.6406f, 0.1802f, 0.6531f, 0.1688f, 0.6552f, 0.1646f, 0.6562f, 0.1510f, 0.6542f, 0.1437f, 0.6448f, 0.1281f, 0.6385f, 0.1208f, 0.6156f, 0.1000f, 0.5813f, 0.0760f };
        static readonly float[] SpeakWaveInner = { 0.8083f, 0.3802f, 0.7688f, 0.4198f, 0.7865f, 0.4385f, 0.8073f, 0.4677f, 0.8240f, 0.4990f, 0.8323f, 0.5198f, 0.8406f, 0.5490f, 0.8458f, 0.5813f, 0.8458f, 0.6354f, 0.8385f, 0.6760f, 0.8240f, 0.7177f, 0.8104f, 0.7438f, 0.7969f, 0.7646f, 0.7688f, 0.7969f, 0.8094f, 0.8365f, 0.8344f, 0.8083f, 0.8542f, 0.7802f, 0.8656f, 0.7604f, 0.8802f, 0.7292f, 0.8896f, 0.7021f, 0.8979f, 0.6677f, 0.9021f, 0.6375f, 0.9031f, 0.5958f, 0.9010f, 0.5687f, 0.8958f, 0.5385f, 0.8896f, 0.5146f, 0.8771f, 0.4802f, 0.8604f, 0.4469f, 0.8438f, 0.4208f, 0.8250f, 0.3969f };
        static readonly float[] SpeakWaveOuter = { 0.8771f, 0.3156f, 0.8375f, 0.3552f, 0.8375f, 0.3573f, 0.8594f, 0.3812f, 0.8740f, 0.4000f, 0.8948f, 0.4323f, 0.9083f, 0.4583f, 0.9187f, 0.4833f, 0.9302f, 0.5198f, 0.9375f, 0.5563f, 0.9406f, 0.5875f, 0.9406f, 0.6292f, 0.9375f, 0.6604f, 0.9302f, 0.6969f, 0.9187f, 0.7333f, 0.9000f, 0.7750f, 0.8812f, 0.8063f, 0.8635f, 0.8302f, 0.8375f, 0.8594f, 0.8375f, 0.8615f, 0.8781f, 0.9010f, 0.9062f, 0.8708f, 0.9323f, 0.8354f, 0.9552f, 0.7958f, 0.9719f, 0.7583f, 0.9844f, 0.7208f, 0.9948f, 0.6719f, 0.9990f, 0.6333f, 0.9990f, 0.5833f, 0.9969f, 0.5594f, 0.9896f, 0.5167f, 0.9812f, 0.4854f, 0.9646f, 0.4406f, 0.9469f, 0.4052f, 0.9281f, 0.3750f, 0.9010f, 0.3396f };
        const float SpeakW = 1.0000f, SpeakH = 0.9021f;   // size of the drawing in units of its longer side


        static GraphicsPath SpeakPath(float[] pts, float ox, float oy, float size)
        {
            PointF[] p = new PointF[pts.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new PointF(ox + pts[2 * i] * size, oy + pts[2 * i + 1] * size);
            GraphicsPath gp = new GraphicsPath();
            gp.AddPolygon(p);
            return gp;
        }

        static void AudioIcon(Graphics g, Rectangle r, Color c)
        {
            float u = Theme.Scale;
            float size = 18.5f * u;                                   // length of the longer side
            float ox = r.X + r.Width / 2f - SpeakW * size / 2f;
            float oy = r.Y + r.Height / 2f - SpeakH * size / 2f;
            using (SolidBrush b = new SolidBrush(c))
            {
                foreach (float[] shape in new float[][] { SpeakHead, SpeakWaveInner, SpeakWaveOuter })
                    using (GraphicsPath gp = SpeakPath(shape, ox, oy, size)) g.FillPath(b, gp);
            }
        }

        /// <summary>Sharpen = two four-pointed sparkles: a big one and a small one at the top right.</summary>
        static void SharpenIcon(Graphics g, Rectangle r, Color c, bool w11, bool on)
        {
            float u = Theme.Scale, cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            using (SolidBrush b = new SolidBrush(c))
            {
                using (GraphicsPath big = Sparkle(cx - 1.6f * u, cy + 1.6f * u, 8.2f * u)) g.FillPath(b, big);
                using (GraphicsPath small = Sparkle(cx + 6.2f * u, cy - 6.2f * u, 3.6f * u)) g.FillPath(b, small);
            }
        }

        /// <summary>A four-pointed star whose sides curve inwards (outer radius o).</summary>
        static GraphicsPath Sparkle(float cx, float cy, float o)
        {
            float k = o * 0.2f;
            GraphicsPath gp = new GraphicsPath();
            gp.AddBezier(cx, cy - o, cx + k, cy - k, cx + k, cy - k, cx + o, cy);
            gp.AddBezier(cx + o, cy, cx + k, cy + k, cx + k, cy + k, cx, cy + o);
            gp.AddBezier(cx, cy + o, cx - k, cy + k, cx - k, cy + k, cx - o, cy);
            gp.AddBezier(cx - o, cy, cx - k, cy - k, cx - k, cy - k, cx, cy - o);
            gp.CloseFigure();
            return gp;
        }

        // line drawings used when the MDL2 font is not installed
        static void Win10Vector(Graphics g, string id, Rectangle r, Color col)
        {
            float u = Theme.Scale;
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            using (Pen p = new Pen(col, 1f * u))
            using (SolidBrush b = new SolidBrush(col))
            {
                switch (id)
                {
                    case "play":
                        g.DrawPolygon(p, new PointF[] { new PointF(cx - 5 * u, cy - 8 * u), new PointF(cx - 5 * u, cy + 8 * u), new PointF(cx + 8 * u, cy) });
                        break;
                    case "pause":
                        g.DrawRectangle(p, cx - 6 * u, cy - 8 * u, 4 * u, 16 * u); g.DrawRectangle(p, cx + 2 * u, cy - 8 * u, 4 * u, 16 * u);
                        break;
                    case "prev":
                        g.DrawPolygon(p, new PointF[] { new PointF(cx + 6 * u, cy - 7 * u), new PointF(cx + 6 * u, cy + 7 * u), new PointF(cx - 4 * u, cy) });
                        g.DrawLine(p, cx - 6 * u, cy - 7 * u, cx - 6 * u, cy + 7 * u);
                        break;
                    case "next":
                        g.DrawPolygon(p, new PointF[] { new PointF(cx - 6 * u, cy - 7 * u), new PointF(cx - 6 * u, cy + 7 * u), new PointF(cx + 4 * u, cy) });
                        g.DrawLine(p, cx + 6 * u, cy - 7 * u, cx + 6 * u, cy + 7 * u);
                        break;
                    case "vol0": case "vol1": case "vol2": case "vol3":
                        g.DrawPolygon(p, new PointF[] { new PointF(cx - 8 * u, cy - 3 * u), new PointF(cx - 4 * u, cy - 3 * u), new PointF(cx + 1 * u, cy - 8 * u), new PointF(cx + 1 * u, cy + 8 * u), new PointF(cx - 4 * u, cy + 3 * u), new PointF(cx - 8 * u, cy + 3 * u) });
                        if (id != "vol0") g.DrawArc(p, cx - 3 * u, cy - 4 * u, 8 * u, 8 * u, -55, 110);
                        if (id == "vol2" || id == "vol3") g.DrawArc(p, cx - 4 * u, cy - 7 * u, 14 * u, 14 * u, -55, 110);
                        if (id == "vol3") g.DrawArc(p, cx - 5 * u, cy - 10 * u, 20 * u, 20 * u, -55, 110);
                        break;
                    case "subs":
                        g.DrawRectangle(p, cx - 9 * u, cy - 6 * u, 18 * u, 12 * u);
                        g.DrawLine(p, cx - 5 * u, cy + 1 * u, cx - 1 * u, cy + 1 * u);
                        g.DrawLine(p, cx + 1 * u, cy + 1 * u, cx + 5 * u, cy + 1 * u);
                        break;
                    case "info":
                        g.DrawEllipse(p, cx - 8 * u, cy - 8 * u, 16 * u, 16 * u);
                        g.DrawLine(p, cx, cy - 1 * u, cx, cy + 4.5f * u);
                        g.FillRectangle(b, cx - 0.6f * u, cy - 4.5f * u, 1.2f * u, 1.4f * u);
                        break;
                }
            }
        }

        // ---- Windows 11: solid rounded Fluent shapes

        static void FillRounded(Graphics g, Color c, float w, params PointF[] pts)
        {
            // a filled polygon whose corners are rounded by stroking it with a round-joined pen of the same colour
            using (GraphicsPath gp = new GraphicsPath())
            using (SolidBrush b = new SolidBrush(c))
            using (Pen p = new Pen(c, w))
            {
                p.LineJoin = LineJoin.Round;
                gp.AddPolygon(pts);
                g.FillPath(b, gp);
                g.DrawPath(p, gp);
            }
        }

        static void DrawFluent(Graphics g, string id, Rectangle r, Color c, Color back, bool on)
        {
            float u = Theme.Scale;
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            switch (id)
            {
                case "audio": AudioIcon(g, r, c); break;
                case "play":
                    FillRounded(g, c, 2.6f * u, new PointF(cx - 4 * u, cy - 6.5f * u), new PointF(cx - 4 * u, cy + 6.5f * u), new PointF(cx + 6.8f * u, cy));
                    break;
                case "pause":
                    using (SolidBrush b = new SolidBrush(c))
                    {
                        using (GraphicsPath gp = Theme.RoundRect(new RectangleF(cx - 6 * u, cy - 7.5f * u, 4.6f * u, 15 * u), 1.6f * u)) g.FillPath(b, gp);
                        using (GraphicsPath gp = Theme.RoundRect(new RectangleF(cx + 1.4f * u, cy - 7.5f * u, 4.6f * u, 15 * u), 1.6f * u)) g.FillPath(b, gp);
                    }
                    break;
                case "prev":
                case "next":
                    {
                        float s = id == "prev" ? 1 : -1;
                        using (SolidBrush b = new SolidBrush(c))
                        using (GraphicsPath gp = Theme.RoundRect(new RectangleF(id == "prev" ? cx - 7.5f * u : cx + 5 * u, cy - 6.5f * u, 2.5f * u, 13 * u), 1.25f * u))
                            g.FillPath(b, gp);
                        FillRounded(g, c, 2.2f * u, new PointF(cx + s * 6.5f * u, cy - 5.8f * u), new PointF(cx + s * 6.5f * u, cy + 5.8f * u), new PointF(cx - s * 2.8f * u, cy));
                    }
                    break;
                case "vol0": case "vol1": case "vol2": case "vol3": case "mute":
                    float w = u * 0.84f;   // the speaker with its waves was clearly bigger than the other buttons
                    FillRounded(g, c, 1.8f * w,
                        new PointF(cx - 8.5f * w, cy - 3.2f * w), new PointF(cx - 5 * w, cy - 3.2f * w), new PointF(cx - 0.5f * w, cy - 7.2f * w),
                        new PointF(cx - 0.5f * w, cy + 7.2f * w), new PointF(cx - 5 * w, cy + 3.2f * w), new PointF(cx - 8.5f * w, cy + 3.2f * w));
                    if (id == "mute")
                    {
                        using (Pen p = new Pen(Theme.MutedRed, 1.9f * w))
                        {
                            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                            g.DrawLine(p, cx + 3 * w, cy - 3.5f * w, cx + 9.5f * w, cy + 3.5f * w);
                            g.DrawLine(p, cx + 3 * w, cy + 3.5f * w, cx + 9.5f * w, cy - 3.5f * w);
                        }
                    }
                    else using (Pen p = new Pen(c, 1.8f * w))
                    {
                        p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                        if (id != "vol0") g.DrawArc(p, cx - 2.5f * w, cy - 4 * w, 8 * w, 8 * w, -50, 100);
                        if (id == "vol2" || id == "vol3") g.DrawArc(p, cx - 4 * w, cy - 7.5f * w, 15 * w, 15 * w, -50, 100);
                        if (id == "vol3") g.DrawArc(p, cx - 5.5f * w, cy - 11 * w, 22 * w, 22 * w, -45, 90);
                    }
                    break;
                case "subs": SubsIcon(g, r, c, back, on, true); break;   // rounded corners in the Windows 11 style
                case "sharpen":
                    SharpenIcon(g, r, c, true, on);
                    break;
                case "info":
                    {
                        RectangleF circ = new RectangleF(cx - 8.5f * u, cy - 8.5f * u, 17 * u, 17 * u);
                        using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, circ);
                        using (SolidBrush b = new SolidBrush(back)) g.FillEllipse(b, cx - 1.25f * u, cy - 5.3f * u, 2.5f * u, 2.5f * u);
                        using (Pen p = new Pen(back, 2.2f * u))
                        {
                            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                            g.DrawLine(p, cx, cy - 0.8f * u, cx, cy + 4.6f * u);
                        }
                    }
                    break;
            }
        }

        // ------------------------------------------------------------ menu icons (Windows 11 only)

        static readonly Dictionary<string, Bitmap> menuCache = new Dictionary<string, Bitmap>();

        public static void ClearCache()
        {
            foreach (Bitmap b in menuCache.Values) if (b != null) b.Dispose();
            menuCache.Clear();
        }

        /// <summary>A small white icon for a menu item. Windows 10 menus have no icons, so this returns null there.</summary>
        public static Image Menu(string id)
        {
            if (!Theme.Win11 || string.IsNullOrEmpty(id)) return null;
            Bitmap bmp;
            if (menuCache.TryGetValue(id, out bmp)) return bmp;
            int s = Theme.S(16);
            bmp = new Bitmap(s, s);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, s, s);
                string code = Code(id);
                if (code != null && IconFamily != null) DrawGlyph(g, code, new RectangleF(0, 0.5f, s, s), Color.FromArgb(235, 235, 235), s);
                else if (id == "sharpen")
                {
                    using (Matrix m = new Matrix())
                    {
                        // the bar icon is drawn for a ~20 px box: shrink it into the 16 px menu cell
                        m.Translate(s / 2f, s / 2f); m.Scale(0.78f, 0.78f); m.Translate(-s / 2f, -s / 2f);
                        g.Transform = m;
                        DrawFluent(g, "sharpen", r, Color.FromArgb(235, 235, 235), Theme.MenuBack, false);
                        g.ResetTransform();
                    }
                }
                else
                {
                    bmp.Dispose();
                    menuCache[id] = null;
                    return null;
                }
            }
            menuCache[id] = bmp;
            return bmp;
        }
    }

    /// <summary>Sliders in the native look of each Windows version.</summary>
    internal static class SliderPaint
    {
        /// <summary>Horizontal space the thumb needs on each side of the track.</summary>
        public static int Inset { get { return Theme.Win11 ? Theme.S(9) : Theme.S(5); } }

        /// <param name="area">full slider area (the track is centred vertically, thumbs may use the full height)</param>
        public static void Draw(Graphics g, Rectangle area, double fraction, bool hot, bool pressed, bool thumb, Color fill)
        {
            fraction = Math.Max(0.0, Math.Min(1.0, fraction));
            SmoothingMode old = g.SmoothingMode;
            int inset = Inset;
            int x0 = area.X + inset, w = Math.Max(1, area.Width - 2 * inset);
            float cy = area.Y + area.Height / 2f;
            float fx = x0 + (float)(w * fraction);

            if (Theme.Win11)
            {
                // Windows 11: 4 px rounded rail, round thumb = dark ring with an accent dot that grows on hover
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float th = Theme.S(4);
                RectangleF rail = new RectangleF(x0, cy - th / 2f, w, th);
                using (GraphicsPath gp = Theme.RoundRect(rail, th / 2f))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(139, 255, 255, 255))) g.FillPath(b, gp);
                if (fx - x0 > 0.5f)
                    using (GraphicsPath gp = Theme.RoundRect(new RectangleF(x0, rail.Y, Math.Max(fx - x0, th), th), th / 2f))
                    using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, gp);
                if (thumb)
                {
                    float d = Math.Min(Theme.S(18), area.Height - 2);
                    RectangleF ring = new RectangleF(fx - d / 2f, cy - d / 2f, d, d);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(69, 69, 69))) g.FillEllipse(b, ring);
                    using (Pen p = new Pen(Color.FromArgb(40, 255, 255, 255))) g.DrawEllipse(p, ring);
                    float di = d * (pressed ? 0.42f : hot ? 0.66f : 0.55f);
                    using (SolidBrush b = new SolidBrush(fill)) g.FillEllipse(b, fx - di / 2f, cy - di / 2f, di, di);
                }
            }
            else
            {
                // Windows 10: 3 px flat rail, upright rectangular thumb (accent; light grey on hover; dark grey while pressed)
                g.SmoothingMode = SmoothingMode.None;
                int th = Math.Max(3, Theme.S(3));
                int ty = (int)Math.Round(cy - th / 2f);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(102, 255, 255, 255))) g.FillRectangle(b, x0, ty, w, th);
                int fw = (int)Math.Round(fx - x0);
                if (fw > 0) using (SolidBrush b = new SolidBrush(fill)) g.FillRectangle(b, x0, ty, fw, th);
                if (thumb)
                {
                    int tw = Theme.S(10), tht = Math.Min(Theme.S(24), area.Height - 2);
                    RectangleF t = new RectangleF((float)Math.Round(fx) - tw / 2f, (float)Math.Round(cy) - tht / 2f, tw, tht);
                    Color tc = pressed ? Color.FromArgb(118, 118, 118) : hot ? Color.FromArgb(242, 242, 242) : fill;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (GraphicsPath gp = Theme.RoundRect(t, tw / 2f))
                    using (SolidBrush b = new SolidBrush(tc)) g.FillPath(b, gp);
                }
            }
            g.SmoothingMode = old;
        }

        public static double FractionAt(Rectangle area, int x)
        {
            int inset = Inset;
            double f = (x - area.X - inset) / (double)Math.Max(1, area.Width - 2 * inset);
            return Math.Max(0.0, Math.Min(1.0, f));
        }
    }
}
