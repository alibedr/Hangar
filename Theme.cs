using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Hangar
{
    /// <summary>
    /// Uygulamanın teması (koyu / açık): renkler ve yazı tipleri. Renkler Şalter'in temasıyla aynıdır, böylece Hangar'dan
    /// açılan uygulamalar aynı ailenin parçası gibi görünür. Arayüz renkleri her zaman Theme.X üzerinden okunur;
    /// tema değişince Changed olayı tetiklenir ve denetimler yeniden çizilir. Kodda sabit renk yazılmaz.
    /// </summary>
    public static class Theme
    {
        private sealed class Palette
        {
            public Color Bg, Panel, Card, Card2, Line, LineStrong, Text, Muted, Accent, AccentInk, AccentBg, On, OnBg, Off, OffBg,
                         Warn, WarnBg, Bad, BadBg, Input, Hover;
        }

        private static readonly Palette DarkPalette = new Palette
        {
            Bg = Hex("0E1014"), Panel = Hex("14171D"), Card = Hex("1A1E26"), Card2 = Hex("222731"), Line = Hex("2B313C"),
            LineStrong = Hex("3A4250"), Text = Hex("E9ECF1"), Muted = Hex("A0A9B8"), Accent = Hex("3BC9DB"), AccentInk = Hex("062A30"),
            AccentBg = Hex("17343A"), On = Hex("4CC764"), OnBg = Hex("1B3323"), Off = Hex("A0A9B8"), OffBg = Hex("262A31"),
            Warn = Hex("F0B429"), WarnBg = Hex("3A3018"), Bad = Hex("FF7A7D"), BadBg = Hex("3A1E22"), Input = Hex("0E1014"),
            Hover = Hex("2A303B"),
        };

        private static readonly Palette LightPalette = new Palette
        {
            Bg = Hex("F1F3F6"), Panel = Hex("FFFFFF"), Card = Hex("FFFFFF"), Card2 = Hex("F4F6F9"), Line = Hex("DFE3EA"),
            LineStrong = Hex("C5CCD7"), Text = Hex("12151A"), Muted = Hex("555E6E"), Accent = Hex("0B7285"), AccentInk = Hex("FFFFFF"),
            AccentBg = Hex("E3F1F3"), On = Hex("1A7F37"), OnBg = Hex("E3F3E7"), Off = Hex("555E6E"), OffBg = Hex("ECEEF2"),
            Warn = Hex("8A5300"), WarnBg = Hex("FFF2D1"), Bad = Hex("C3262E"), BadBg = Hex("FDE8E8"), Input = Hex("FFFFFF"),
            Hover = Hex("E9ECF1"),
        };

        private static Palette _p = DarkPalette;

        public static ThemeMode Mode { get; private set; }

        /// <summary>Tema değişince (açık / koyu) tetiklenir.</summary>
        public static event EventHandler Changed;

        public static void Initialize(ThemeMode mode)
        {
            Mode = mode;
            _p = mode == ThemeMode.Light ? LightPalette : DarkPalette;
        }

        public static void Set(ThemeMode mode)
        {
            if (mode == Mode) return;
            Initialize(mode);
            RefreshScrollBars();
            var h = Changed;
            if (h != null) h(null, EventArgs.Empty);
        }

        public static Color Bg { get { return _p.Bg; } }
        public static Color Panel { get { return _p.Panel; } }
        public static Color Card { get { return _p.Card; } }
        public static Color Card2 { get { return _p.Card2; } }
        public static Color Line { get { return _p.Line; } }
        public static Color LineStrong { get { return _p.LineStrong; } }
        public static Color Text { get { return _p.Text; } }
        public static Color Muted { get { return _p.Muted; } }
        public static Color Accent { get { return _p.Accent; } }
        public static Color AccentInk { get { return _p.AccentInk; } }
        public static Color AccentBg { get { return _p.AccentBg; } }
        public static Color On { get { return _p.On; } }
        public static Color OnBg { get { return _p.OnBg; } }
        public static Color Off { get { return _p.Off; } }
        public static Color OffBg { get { return _p.OffBg; } }
        public static Color Warn { get { return _p.Warn; } }
        public static Color WarnBg { get { return _p.WarnBg; } }
        public static Color Bad { get { return _p.Bad; } }
        public static Color BadBg { get { return _p.BadBg; } }
        public static Color Input { get { return _p.Input; } }
        public static Color Hover { get { return _p.Hover; } }

        // ---------- Yazı tipleri ----------

        public static readonly Font Body = new Font("Segoe UI", 9.75f);
        public static readonly Font BodyBold = new Font("Segoe UI Semibold", 9.75f);
        public static readonly Font Small = new Font("Segoe UI", 8.25f);
        public static readonly Font SmallBold = new Font("Segoe UI Semibold", 8.25f);
        public static readonly Font CardTitle = new Font("Segoe UI Semibold", 12f);
        public static readonly Font Monogram = new Font("Segoe UI", 12f, FontStyle.Bold);
        public static readonly Font Title = new Font("Segoe UI", 18f, FontStyle.Bold);
        public static readonly Font AppName = new Font("Segoe UI", 12f, FontStyle.Bold);
        public static readonly Font Mono = new Font("Consolas", 8.25f);

        // ---------- Çizim yardımcıları ----------

        /// <summary>Yuvarlak köşeli dikdörtgen yolu.</summary>
        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRounded(Graphics g, Color fill, RectangleF r, float radius)
        {
            using (var path = Rounded(r, radius))
            using (var b = new SolidBrush(fill)) g.FillPath(b, path);
        }

        public static void DrawRounded(Graphics g, Color line, RectangleF r, float radius, float width)
        {
            using (var path = Rounded(r, radius))
            using (var pen = new Pen(line, width)) g.DrawPath(pen, path);
        }

        /// <summary>İki rengin karışımı (t=0 → a, t=1 → b).</summary>
        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        // ---------- Pencere çerçevesi (başlık çubuğu) ----------

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        // ---------- Kaydırma çubukları ----------

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        private static readonly System.Collections.Generic.List<WeakReference> ScrollBarOwners = new System.Collections.Generic.List<WeakReference>();

        private static void ApplyScrollTheme(Control c)
        {
            try { SetWindowTheme(c.Handle, Mode == ThemeMode.Dark ? "DarkMode_Explorer" : "Explorer", null); c.Invalidate(); } catch { }
        }

        /// <summary>
        /// Kaydırma çubuklarını temaya uydurur (Vision'daki gibi; Windows 10 1809+): koyu temada koyu, açık temada açık.
        /// Tema değişince kendiliğinden güncellenir. Desteklenmiyorsa sessizce geçer.
        /// </summary>
        public static void ApplyScrollBars(Control c)
        {
            try
            {
                lock (ScrollBarOwners) ScrollBarOwners.Add(new WeakReference(c));
                if (c.IsHandleCreated) ApplyScrollTheme(c);
                c.HandleCreated += (s, e) => ApplyScrollTheme(c);
            }
            catch { }
        }

        private static void RefreshScrollBars()
        {
            lock (ScrollBarOwners)
            {
                ScrollBarOwners.RemoveAll(w => { var c = w.Target as Control; return c == null || c.IsDisposed; });
                foreach (WeakReference w in ScrollBarOwners)
                {
                    var c = w.Target as Control;
                    if (c != null && c.IsHandleCreated) ApplyScrollTheme(c);
                }
            }
        }

        /// <summary>
        /// Başlık çubuğunu temaya uydurur (Vision'daki ApplyDarkTitleBar gibi): koyu temada koyu çerçeve (Windows 10 1809+,
        /// öznitelik 20; eski yapılarda 19). Windows 11'de ayrıca başlık rengi üst çubukla aynı yapılır. Desteklenmiyorsa
        /// sessizce geçer. Pencerenin tutamacı oluştuktan sonra ve her tema değişiminde çağrılır.
        /// </summary>
        public static void ApplyTitleBar(Form form)
        {
            if (form == null || !form.IsHandleCreated) return;
            try
            {
                int on = Mode == ThemeMode.Dark ? 1 : 0;
                if (DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int)) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref on, sizeof(int));
                int caption = ColorRef(Panel);
                DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));   // DWMWA_CAPTION_COLOR (Windows 11)
                int text = ColorRef(Text);
                DwmSetWindowAttribute(form.Handle, 36, ref text, sizeof(int));      // DWMWA_TEXT_COLOR (Windows 11)
                int border = ColorRef(Line);
                DwmSetWindowAttribute(form.Handle, 34, ref border, sizeof(int));    // DWMWA_BORDER_COLOR (Windows 11)
            }
            catch { }
        }

        /// <summary>Windows COLORREF (0x00BBGGRR).</summary>
        private static int ColorRef(Color c)
        {
            return c.R | (c.G << 8) | (c.B << 16);
        }

        private static Color Hex(string rgb)
        {
            return Color.FromArgb(Convert.ToInt32(rgb.Substring(0, 2), 16), Convert.ToInt32(rgb.Substring(2, 2), 16), Convert.ToInt32(rgb.Substring(4, 2), 16));
        }
    }
}
