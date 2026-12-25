using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Hangar
{
    /// <summary>
    /// Kurulumlar sekmesinde bir kurulumun kartı (G12): simge / baş harfler, ad, tür ve boyut, açıklama; altta durum
    /// (Bilgisayarınızda yok / Bilgisayarınızda / Alınıyor %n) ve tek düğme: "Bilgisayara al" ya da "Kurulumu başlat";
    /// alınırken "İptal". Sağ tık menüsü MainForm'da.
    /// </summary>
    internal sealed class SetupCard : Control
    {
        public const int CardHeight = 190;

        private readonly SetupItem _item;
        private readonly FlatButton _action;
        private readonly ToolTip _tips = new ToolTip();
        private bool _downloaded;
        private bool _busy;
        private int _percent;
        private bool _hover;
        private Image _icon;

        public event EventHandler ActionRequested;

        public SetupCard(SetupItem item)
        {
            _item = item;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(AppCard.CardWidth, CardHeight);
            Margin = new Padding(0, 0, 16, 16);
            _action = new FlatButton("Bilgisayara al", ButtonKind.Secondary, IconKind.None) { Height = 36 };
            _action.Click += (s, e) => { var h = ActionRequested; if (h != null) h(this, EventArgs.Empty); };
            Controls.Add(_action);
            _tips.SetToolTip(this, item.SourcePath);
            AccessibleName = item.Name;
            UpdateButton();
        }

        public SetupItem Item { get { return _item; } }

        public bool Downloaded
        {
            get { return _downloaded; }
            set { _downloaded = value; UpdateButton(); Invalidate(); }
        }

        public bool Busy
        {
            get { return _busy; }
            set { _busy = value; if (!value) _percent = 0; UpdateButton(); Invalidate(); }
        }

        public int Percent
        {
            set { _percent = Math.Max(0, Math.Min(100, value)); Invalidate(); }
        }

        /// <summary>Exe / msi dosyasının simgesi (arka planda çekilir); yoksa baş harfler.</summary>
        public Image Icon
        {
            set { _icon = value; Invalidate(); }
        }

        /// <summary>Boyut hesaplanınca kart yenilenir.</summary>
        public void SizeKnown() { Invalidate(); }

        private void UpdateButton()
        {
            if (_busy) { _action.Text = "İptal"; _action.Kind = ButtonKind.Secondary; }
            else if (_downloaded) { _action.Text = "Kurulumu başlat"; _action.Kind = ButtonKind.Primary; }
            else { _action.Text = "Bilgisayara al"; _action.Kind = ButtonKind.Secondary; }
            _action.AccessibleName = _action.Text + ": " + _item.Name;
            _action.SizeToContent();
            PerformLayout();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_action != null) _action.Location = new Point(Width - 18 - _action.Width, Height - 18 - _action.Height);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRounded(g, Theme.Card, r, 14);
            Color border = _downloaded ? Theme.Mix(Theme.Line, Theme.On, 0.35f) : Theme.Line;
            if (_hover) border = Theme.LineStrong;
            Theme.DrawRounded(g, border, r, 14, 1f);

            var tile = new RectangleF(18, 18, 44, 44);
            Color tint = AppIcons.TintFor(_item.Category);
            if (_icon != null)
            {
                Theme.FillRounded(g, Theme.Card2, tile, 12);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_icon, new RectangleF(tile.X + 5, tile.Y + 5, 34, 34));
            }
            else
            {
                Theme.FillRounded(g, Theme.Mix(Theme.Card, tint, 0.18f), tile, 12);
                TextRenderer.DrawText(g, _item.Monogram, Theme.Monogram, Rectangle.Round(tile), tint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            int tx = 74, tw = Width - tx - 16;
            TextRenderer.DrawText(g, _item.Name, Theme.CardTitle, new Rectangle(tx, 18, tw, 24), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            string meta = _item.KindText + "  ·  " + (_item.Size >= 0 ? AppPackage.FormatSize(_item.Size) : "boyut hesaplanıyor…");
            TextRenderer.DrawText(g, meta, Theme.Small, new Rectangle(tx, 42, tw, 18), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            string desc = _item.Description ?? (_item.IsFolder ? "Klasör: " + _item.Name : _item.Name);
            TextRenderer.DrawText(g, desc, Theme.Body, new Rectangle(18, 74, Width - 36, Height - 74 - 70), _item.Description != null ? Theme.Text : Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            int divY = Height - 64;
            using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, 18, divY, Width - 18, divY);

            int left = 18, right = _action.Left - 10;
            var row = new Rectangle(left, Height - 18 - 36, Math.Max(10, right - left), 36);
            if (_busy)
            {
                var bar = new RectangleF(left, row.Y + 25, row.Width, 5);
                Theme.FillRounded(g, Theme.Card2, bar, 2.5f);
                float w = bar.Width * _percent / 100f;
                if (w > 5) Theme.FillRounded(g, Theme.Accent, new RectangleF(bar.X, bar.Y, w, bar.Height), 2.5f);
                TextRenderer.DrawText(g, "Alınıyor  %" + _percent, Theme.SmallBold, new Rectangle(left, row.Y, row.Width, 22), Theme.Accent,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                return;
            }
            string status = _downloaded ? "Bilgisayarınızda" : "Bilgisayarınızda yok";
            Color fg = _downloaded ? Theme.On : Theme.Muted;
            using (var b = new SolidBrush(fg)) g.FillEllipse(b, left, row.Y + 15, 7, 7);
            TextRenderer.DrawText(g, status, Theme.Small, new Rectangle(left + 14, row.Y, row.Width - 14, 36), fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _tips.Dispose(); if (_icon != null) _icon.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
