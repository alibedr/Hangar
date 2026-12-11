using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace Hangar
{
    /// <summary>
    /// Uygulama listesinde bir uygulamanın kartı (G4.1, G5.3): simge, ad, tür, açıklama, durum rozeti ve tek düğme
    /// (yüklü değilse "Yükle", yüklenirken "İptal", kapalıysa "Aç", açıksa "Öne getir"). Karta çift tıklamak da düğmeye
    /// basmakla aynıdır; ne yapılacağına MainForm karar verir.
    /// </summary>
    public sealed class AppCard : Control
    {
        public const int CardWidth = 300;
        public const int CardHeight = 200;

        private readonly AppEntry _app;
        private Image _icon;
        private string _version;
        /// <summary>Açıklamanın kaydırma konumu (piksel) ve tam yüksekliği (G4.9).</summary>
        private int _descOffset;
        private int _descFull;
        private readonly FlatButton _action;
        private AppState _state;
        private bool _hover;
        private bool _installing;
        private int _percent;

        /// <summary>Ana düğmeye (ya da karta çift) tıklandı.</summary>
        public event EventHandler ActivateRequested;

        public AppCard(AppEntry app, Image icon)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            _app = app;
            _icon = icon;
            Size = new Size(CardWidth, CardHeight);
            Margin = new Padding(0, 0, 16, 16);
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = app.Name;

            _action = new FlatButton("Aç", ButtonKind.Primary, IconKind.None) { Height = 36 };
            _action.Click += (s, e) => RaiseActivate();
            Controls.Add(_action);
            _state = new AppState { App = app };
            UpdateButton();
        }

        public AppEntry App { get { return _app; } }

        /// <summary>Kartın simgesi (arka planda exe'den çekilince atanır; null: baş harfler).</summary>
        public Image AppIcon
        {
            get { return _icon; }
            set { if (_icon == value) return; _icon = value; Invalidate(); }
        }

        /// <summary>Exe'den okunan sürüm (ör. "1.13"); null: gösterilmez.</summary>
        public string VersionText
        {
            get { return _version; }
            set { if (_version == value) return; _version = value; Invalidate(); }
        }

        /// <summary>Ortak klasörde daha yeni sürüm (G8.1); kartta "güncelleme var" yazılır. null: güncel.</summary>
        public AppUpdateInfo PendingUpdate
        {
            get { return _update; }
            set { _update = value; Invalidate(); }
        }
        private AppUpdateInfo _update;

        private Rectangle DescRect { get { return new Rectangle(18, 74, Width - 36, 42); } }

        private string Desc { get { return string.IsNullOrEmpty(_app.Description) ? "Açıklama yok" : _app.Description; } }

        private const TextFormatFlags DescFlags = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak |
                                                  TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;

        /// <summary>
        /// Fare tekerleği açıklamanın üzerindeyse ve açıklama kutuya sığmıyorsa kaydırır (G4.9). Kaydırıldıysa true;
        /// açıklama sığıyorsa ya da başına / sonuna gelindiyse false (o zaman liste kayar). MainForm'un ileti süzgeci çağırır.
        /// </summary>
        public bool HandleWheel(int delta, Point client)
        {
            Rectangle r = DescRect;
            if (!r.Contains(client)) return false;
            int max = _descFull - r.Height;
            if (max <= 0) return false;
            int line = Theme.Body.Height;
            int steps = Math.Max(1, Math.Abs(delta) / 120);
            int next = Math.Max(0, Math.Min(max, _descOffset - Math.Sign(delta) * steps * line));
            if (next == _descOffset) return false;
            _descOffset = next;
            Invalidate(r);
            return true;
        }

        /// <summary>Uygulamanın anlık durumu; değişince kart yeniden çizilir.</summary>
        public AppState State
        {
            get { return _state; }
            set
            {
                bool changed = _state == null || value == null || _state.Instances.Count != value.Instances.Count ||
                               _state.Installed != value.Installed || _state.InBackground != value.InBackground;
                _state = value;
                if (changed) { UpdateButton(); Invalidate(); }
            }
        }

        /// <summary>Yükleme sürüyor mu (kartta ilerleme çubuğu ve İptal düğmesi).</summary>
        public bool Installing
        {
            get { return _installing; }
            set { if (_installing == value) return; _installing = value; _percent = 0; UpdateButton(); Invalidate(); }
        }

        /// <summary>Yükleme yüzdesi (0–100).</summary>
        public int Percent
        {
            get { return _percent; }
            set { int v = Math.Max(0, Math.Min(100, value)); if (v == _percent) return; _percent = v; Invalidate(); }
        }

        private bool Installed { get { return _state == null || _state.Installed; } }

        private void UpdateButton()
        {
            bool open = _state != null && _state.IsOpen;
            if (_installing) { _action.Text = "İptal"; _action.Kind = ButtonKind.Secondary; }
            else if (!Installed) { _action.Text = "Yükle"; _action.Kind = ButtonKind.Primary; }
            else
            {
                _action.Text = _app.Kind == AppKind.Web ? "Aç" : (open ? "Öne getir" : "Aç");
                _action.Kind = open ? ButtonKind.Secondary : ButtonKind.Primary;
            }
            _action.AccessibleName = _action.Text + ": " + _app.Name;
            _action.SizeToContent();
            PerformLayout();
        }

        private void RaiseActivate()
        {
            var h = ActivateRequested;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (_action != null) _action.Location = new Point(Width - 18 - _action.Width, Height - 18 - _action.Height);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left) RaiseActivate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            bool open = _state != null && _state.IsOpen;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRounded(g, Theme.Card, r, 14);
            Color border = open ? Theme.Mix(Theme.Line, Theme.On, 0.35f) : Theme.Line;
            if (_hover) border = Theme.LineStrong;
            Theme.DrawRounded(g, border, r, 14, 1f);

            // Simge (yoksa renkli zemin üzerinde baş harfler)
            var tile = new RectangleF(18, 18, 44, 44);
            Color tint = AppIcons.TintFor(_app.Id);
            if (_icon != null)
            {
                Theme.FillRounded(g, Theme.Card2, tile, 12);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_icon, new RectangleF(tile.X + 5, tile.Y + 5, 34, 34));
            }
            else
            {
                Theme.FillRounded(g, Theme.Mix(Theme.Card, tint, 0.18f), tile, 12);
                TextRenderer.DrawText(g, _app.Monogram, Theme.Monogram, Rectangle.Round(tile), tint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            int tx = 74, tw = Width - tx - 16;
            TextRenderer.DrawText(g, _app.Name, Theme.CardTitle, new Rectangle(tx, 18, tw, 24), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            string kind = _app.KindText + (string.IsNullOrEmpty(_version) ? "" : "  ·  v" + _version);
            TextRenderer.DrawText(g, kind, Theme.Small, new Rectangle(tx, 42, tw, 18), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (_update != null)
            {
                int kw = TextRenderer.MeasureText(g, kind, Theme.Small, new Size(tw, 18), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
                string up = "  ·  güncelleme var" + (_update.ByDate || _update.RemoteVersion == null ? "" : " (v" + _update.RemoteVersion + ")");
                if (kw + 40 < tw)
                    TextRenderer.DrawText(g, up, Theme.Small, new Rectangle(tx + kw, 42, tw - kw, 18), Theme.Accent,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }

            // Açıklama: sığmıyorsa fare tekerleğiyle kaydırılır; sağda ince kaydırma göstergesi (G4.9)
            Rectangle dr = DescRect;
            string desc = Desc;
            int full = TextRenderer.MeasureText(g, desc, Theme.Body, new Size(dr.Width, 100000), DescFlags).Height;
            bool overflow = full > dr.Height;
            int textW = overflow ? dr.Width - 10 : dr.Width;
            if (overflow) full = TextRenderer.MeasureText(g, desc, Theme.Body, new Size(textW, 100000), DescFlags).Height;
            _descFull = full;
            _descOffset = Math.Max(0, Math.Min(_descOffset, Math.Max(0, full - dr.Height)));
            var oldClip = g.Clip;
            g.SetClip(dr);
            TextRenderer.DrawText(g, desc, Theme.Body, new Rectangle(dr.X, dr.Y - _descOffset, textW, full + 4), Theme.Muted,
                DescFlags | TextFormatFlags.PreserveGraphicsClipping);
            g.Clip = oldClip;
            if (overflow)
            {
                var track = new RectangleF(dr.Right - 4, dr.Y + 1, 3, dr.Height - 2);
                Theme.FillRounded(g, Theme.Card2, track, 1.5f);
                float h = Math.Max(10f, track.Height * dr.Height / full);
                float y = track.Y + (track.Height - h) * _descOffset / Math.Max(1, full - dr.Height);
                Theme.FillRounded(g, Theme.LineStrong, new RectangleF(track.X, y, track.Width, h), 1.5f);
            }

            int divY = Height - 72;
            using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, 18, divY, Width - 18, divY);
            if (_installing)
            {
                var bar = new RectangleF(18, divY - 2, Width - 36, 4);
                Theme.FillRounded(g, Theme.Card2, bar, 2);
                if (_percent > 0) Theme.FillRounded(g, Theme.Accent, new RectangleF(bar.X, bar.Y, bar.Width * _percent / 100f, bar.Height), 2);
            }

            // Durum rozeti
            string chip;
            Color chipFg, chipBg;
            if (_app.Kind == AppKind.Web) { chip = "Tarayıcıda"; chipFg = Theme.Off; chipBg = Theme.OffBg; }
            else if (_installing) { chip = "Yükleniyor %" + _percent; chipFg = Theme.Accent; chipBg = Theme.AccentBg; }
            else if (!Installed) { chip = "Yüklü değil"; chipFg = Theme.Off; chipBg = Theme.OffBg; }
            else if (open)
            {
                int n = _state.Instances.Count;
                chip = _state.InBackground ? "Açık · arka planda" : (n > 1 ? "Açık · " + n + " pencere" : "Açık");
                chipFg = Theme.On; chipBg = Theme.OnBg;
            }
            else { chip = "Kapalı"; chipFg = Theme.Off; chipBg = Theme.OffBg; }
            Size cs = TextRenderer.MeasureText(chip, Theme.SmallBold);
            var chipRect = new RectangleF(18, Height - 18 - 36 + 5, cs.Width + 30, 26);
            Theme.FillRounded(g, chipBg, chipRect, 13);
            using (var b = new SolidBrush(chipFg)) g.FillEllipse(b, chipRect.X + 10, chipRect.Y + 9.5f, 7, 7);
            TextRenderer.DrawText(g, chip, Theme.SmallBold, new Rectangle((int)chipRect.X + 21, (int)chipRect.Y, cs.Width + 6, 26), chipFg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
