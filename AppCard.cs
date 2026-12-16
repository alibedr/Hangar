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
        public const int CardHeight = 222;
        /// <summary>Tarayıcı sekmesindeki web kartı (G9.2): düğmesiz, daha kısa; karta tıklanınca adres açılır.</summary>
        public const int WebCardHeight = 168;

        private readonly AppEntry _app;
        private Image _icon;
        private string _version;
        /// <summary>Açıklamanın kaydırma konumu (piksel) ve tam yüksekliği (G4.9).</summary>
        private int _descOffset;
        private int _descFull;
        private readonly FlatButton _action;
        /// <summary>Ortak klasörde yeni sürüm varken "Aç"ın yanında, bildirim noktalı (G8.2).</summary>
        private readonly FlatButton _updateButton;
        private bool _hasNotes;
        private bool _notesHover;
        private AppState _state;
        private bool _hover;
        private bool _installing;
        private int _percent;

        /// <summary>Ana düğmeye (ya da karta çift) tıklandı.</summary>
        public event EventHandler ActivateRequested;
        /// <summary>"Güncelle" düğmesine tıklandı.</summary>
        public event EventHandler UpdateRequested;
        /// <summary>"Sürüm notları"na tıklandı (yüklü sürümün notları).</summary>
        public event EventHandler NotesRequested;

        public AppCard(AppEntry app, Image icon)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            _app = app;
            _icon = icon;
            Size = new Size(CardWidth, app.Kind == AppKind.Web ? WebCardHeight : CardHeight);
            Margin = new Padding(0, 0, 16, 16);
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = app.Name;

            _action = new FlatButton("Aç", ButtonKind.Primary, IconKind.None) { Height = 36 };
            _action.Click += (s, e) => RaiseActivate();
            Controls.Add(_action);
            _updateButton = new FlatButton("Güncelle", ButtonKind.Secondary, IconKind.None) { Height = 36, Visible = false, Badge = true };
            _updateButton.SizeToContent();
            _updateButton.Width += 8;   // bildirim noktasına yer
            _updateButton.Click += (s, e) => { var h = UpdateRequested; if (h != null) h(this, EventArgs.Empty); };
            Controls.Add(_updateButton);
            _state = new AppState { App = app };
            if (IsWeb)
            {
                // Bütün kart tıklanır; klavyeyle Tab ile gelinip Enter / boşlukla açılır
                _action.Visible = false;
                SetStyle(ControlStyles.Selectable, true);
                TabStop = true;
                Cursor = Cursors.Hand;
                AccessibleRole = AccessibleRole.Link;
                AccessibleName = app.Name + ": tarayıcıda aç";
            }
            UpdateButton();
        }

        private bool IsWeb { get { return _app.Kind == AppKind.Web; } }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override bool IsInputKey(Keys keyData)
        {
            return (IsWeb && (keyData == Keys.Enter || keyData == Keys.Space)) || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (IsWeb && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)) { e.Handled = true; RaiseActivate(); }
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
            set { _update = value; UpdateButton(); Invalidate(); }
        }
        private AppUpdateInfo _update;

        /// <summary>Yüklü sürümün notları var (kartta "Sürüm notları" bağlantısı, G8.4).</summary>
        public bool HasNotes
        {
            get { return _hasNotes; }
            set { if (_hasNotes == value) return; _hasNotes = value; Invalidate(); }
        }

        /// <summary>"Sürüm notları" bağlantısının yeri (açıklamanın altı).</summary>
        private Rectangle NotesRect
        {
            get
            {
                Size sz = TextRenderer.MeasureText(NotesText, Theme.Small, Size.Empty, TextFormatFlags.NoPadding);
                return new Rectangle(18, 122, sz.Width + 20, 18);
            }
        }

        private const string NotesText = "Sürüm notları";

        /// <summary>"http://18.210.6.81:8080/" → "18.210.6.81:8080" (kartta kısa adres).</summary>
        internal static string ShortUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return "";
            string u = url.Trim();
            int p = u.IndexOf("://", StringComparison.Ordinal);
            if (p >= 0) u = u.Substring(p + 3);
            return u.TrimEnd('/');
        }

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
            if (_updateButton != null)
            {
                _updateButton.Visible = _update != null && !_installing && Installed && _app.Kind == AppKind.Desktop;
                _updateButton.AccessibleName = "Güncelle: " + _app.Name + (_update != null ? " (" + _update.Text + ")" : "");
            }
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
            if (_action != null && _updateButton != null) _updateButton.Location = new Point(_action.Left - 8 - _updateButton.Width, _action.Top);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; SetNotesHover(false); Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            SetNotesHover(_hasNotes && NotesRect.Contains(e.Location));
        }

        private void SetNotesHover(bool on)
        {
            if (_notesHover == on) return;
            _notesHover = on;
            Cursor = on ? Cursors.Hand : Cursors.Default;
            Invalidate(NotesRect);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            if (_hasNotes && NotesRect.Contains(e.Location))
            {
                var h = NotesRequested;
                if (h != null) h(this, EventArgs.Empty);
            }
            else if (IsWeb) RaiseActivate();   // web kartı: tek tıklama tarayıcıda açar (G9.2)
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && !IsWeb) RaiseActivate();   // web kartı tek tıklamayla açılır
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
            if (_hover) border = IsWeb ? Theme.Accent : Theme.LineStrong;
            if (IsWeb && Focused && ShowFocusCues) border = Theme.Accent;
            Theme.DrawRounded(g, border, r, 14, IsWeb && (_hover || Focused) ? 1.5f : 1f);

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

            if (_hasNotes)
            {
                Rectangle nr = NotesRect;
                using (var pen = new Pen(Theme.Accent, 1.3f))
                {
                    // küçük belge simgesi
                    g.DrawRectangle(pen, nr.X + 1, nr.Y + 3, 9, 12);
                    g.DrawLine(pen, nr.X + 3, nr.Y + 7, nr.X + 8, nr.Y + 7);
                    g.DrawLine(pen, nr.X + 3, nr.Y + 10, nr.X + 8, nr.Y + 10);
                }
                Font f = _notesHover ? new Font(Theme.Small, FontStyle.Underline) : Theme.Small;
                TextRenderer.DrawText(g, NotesText, f, new Rectangle(nr.X + 18, nr.Y, nr.Width, nr.Height), Theme.Accent,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                if (_notesHover) f.Dispose();
            }

            if (IsWeb)
            {
                // Altta adres ve "Tarayıcıda aç ↗"
                int wy = Height - 48;
                using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, 18, wy, Width - 18, wy);
                const string go = "Tarayıcıda aç  ↗";
                Size gs = TextRenderer.MeasureText(go, Theme.SmallBold, Size.Empty, TextFormatFlags.NoPadding);
                var goRect = new Rectangle(Width - 18 - gs.Width, wy + 10, gs.Width + 2, 22);
                TextRenderer.DrawText(g, go, Theme.SmallBold, goRect, _hover || Focused ? Theme.Accent : Theme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, ShortUrl(_app.Url), Theme.Small, new Rectangle(18, wy + 10, goRect.X - 30, 22), Theme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                return;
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
                if (_updateButton.Visible) chip = "Açık";   // Güncelle düğmesine yer
                chipFg = Theme.On; chipBg = Theme.OnBg;
            }
            else { chip = "Kapalı"; chipFg = Theme.Off; chipBg = Theme.OffBg; }
            Size cs = TextRenderer.MeasureText(chip, Theme.SmallBold);
            var chipRect = new RectangleF(18, Height - 18 - 36 + 5, cs.Width + 30, 26);
            int limit = (_updateButton.Visible ? _updateButton.Left : _action.Left) - 8;
            if (chipRect.Right > limit)
            {
                // Sığmıyorsa yalnız renkli nokta (durum, kartın kenar rengi ve düğmeden de anlaşılır)
                var dot = new RectangleF(18, chipRect.Y, 26, 26);
                Theme.FillRounded(g, chipBg, dot, 13);
                using (var b = new SolidBrush(chipFg)) g.FillEllipse(b, dot.X + 9.5f, dot.Y + 9.5f, 7, 7);
                return;
            }
            Theme.FillRounded(g, chipBg, chipRect, 13);
            using (var b = new SolidBrush(chipFg)) g.FillEllipse(b, chipRect.X + 10, chipRect.Y + 9.5f, 7, 7);
            TextRenderer.DrawText(g, chip, Theme.SmallBold, new Rectangle((int)chipRect.X + 21, (int)chipRect.Y, cs.Width + 6, 26), chipFg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
