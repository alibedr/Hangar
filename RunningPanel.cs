using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Hangar
{
    /// <summary>Açık uygulamalar listesindeki bir satırın verisi.</summary>
    public sealed class RunningItem
    {
        public AppEntry App;
        public RunningInstance Instance;
        public Image Icon;
        /// <summary>Aynı uygulamanın birden fazla penceresi varsa sıra numarası (1'den), yoksa 0.</summary>
        public int Number;
    }

    public sealed class RunningEventArgs : EventArgs
    {
        public readonly AppEntry App;
        public readonly int ProcessId;
        public RunningEventArgs(AppEntry app, int processId) { App = app; ProcessId = processId; }
    }

    /// <summary>
    /// Sağdaki "Açık uygulamalar" paneli (G4.3): her açık uygulama için ad, ne zamandan beri açık olduğu, Hangar dışından
    /// açıldıysa bu bilgi; "Öne getir" ve "Kapat" düğmeleri.
    /// </summary>
    public sealed class RunningPanel : Control
    {
        private const int Pad = 18;
        private const int RowHeight = 56;
        private const int RowGap = 8;
        private const int HeaderHeight = 40;

        private readonly List<Row> _rows = new List<Row>();
        private string _key = "";
        private readonly string _note =
            "Hangar, kendi dışında (ör. masaüstü kısayolundan) açılmış uygulamaları da bulur; ikinci kopya açmaz, mevcut " +
            "pencereyi öne getirir. Hangar kapanınca açık uygulamalar çalışmaya devam eder.";

        public event EventHandler<RunningEventArgs> FrontRequested;
        public event EventHandler<RunningEventArgs> CloseRequested;

        public RunningPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            AccessibleRole = AccessibleRole.List;
            AccessibleName = "Açık uygulamalar";
        }

        /// <summary>Listeyi günceller. Uygulama kümesi değişmediyse satırlar yeniden oluşturulmaz, yalnız metinler yenilenir.</summary>
        public void SetItems(IList<RunningItem> items)
        {
            string key = string.Join("|", items.Select(i => i.App.Id + ":" + i.Instance.ProcessId));
            if (key == _key)
            {
                for (int i = 0; i < items.Count && i < _rows.Count; i++) _rows[i].Item = items[i];
                Invalidate(true);
                return;
            }
            _key = key;
            SuspendLayout();
            foreach (Row r in _rows) { Controls.Remove(r); r.Dispose(); }
            _rows.Clear();
            foreach (RunningItem it in items)
            {
                var row = new Row(it);
                row.Front.Click += (s, e) => Raise(FrontRequested, row.Item);
                row.Close.Click += (s, e) => Raise(CloseRequested, row.Item);
                _rows.Add(row);
                Controls.Add(row);
            }
            ResumeLayout(true);
            Invalidate();
        }

        public int Count { get { return _rows.Count; } }

        private void Raise(EventHandler<RunningEventArgs> h, RunningItem item)
        {
            if (h != null) h(this, new RunningEventArgs(item.App, item.Instance.ProcessId));
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int y = Pad + HeaderHeight;
            foreach (Row r in _rows)
            {
                r.SetBounds(Pad, y, Width - 2 * Pad, RowHeight);
                y += RowHeight + RowGap;
            }
        }

        private int NoteTop
        {
            get
            {
                int y = Pad + HeaderHeight + (_rows.Count == 0 ? 56 : _rows.Count * (RowHeight + RowGap));
                return y + 6;
            }
        }

        /// <summary>İçeriğin sığdığı yükseklik (dış panel kaydırma için kullanır).</summary>
        public int PreferredContentHeight
        {
            get { return NoteTop + NoteHeight(Width) + Pad; }
        }

        private static int NoteHeight(int width)
        {
            Size s = TextRenderer.MeasureText("Hangar, kendi dışında (ör. masaüstü kısayolundan) açılmış uygulamaları da bulur; ikinci kopya açmaz, mevcut pencereyi öne getirir. Hangar kapanınca açık uygulamalar çalışmaya devam eder.",
                Theme.Small, new Size(Math.Max(60, width - 2 * Pad - 24), 1000), TextFormatFlags.WordBreak);
            return s.Height + 24;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRounded(g, Theme.Panel, r, 14);
            Theme.DrawRounded(g, Theme.Line, r, 14, 1f);

            TextRenderer.DrawText(g, "Açık uygulamalar", Theme.BodyBold, new Rectangle(Pad, Pad, Width - 2 * Pad, 24), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, _rows.Count + " uygulama", Theme.Small, new Rectangle(Pad, Pad, Width - 2 * Pad, 24), Theme.Muted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            if (_rows.Count == 0)
                TextRenderer.DrawText(g, "Şu an açık uygulama yok.", Theme.Body, new Rectangle(Pad, Pad + HeaderHeight, Width - 2 * Pad, 48), Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            int noteH = NoteHeight(Width);
            var note = new RectangleF(Pad, NoteTop, Width - 2 * Pad, noteH);
            Theme.FillRounded(g, Theme.AccentBg, note, 10);
            TextRenderer.DrawText(g, _note, Theme.Small, Rectangle.Round(new RectangleF(note.X + 12, note.Y + 12, note.Width - 24, note.Height - 24)),
                Theme.Muted, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak);
        }

        /// <summary>Tek satır: simge, ad, süre bilgisi, iki düğme.</summary>
        private sealed class Row : Control
        {
            public readonly FlatButton Front = new FlatButton("", ButtonKind.Ghost, IconKind.Front) { Size = new Size(34, 34) };
            public readonly FlatButton Close = new FlatButton("", ButtonKind.Danger, IconKind.Close) { Size = new Size(34, 34) };
            private RunningItem _item;

            public Row(RunningItem item)
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw, true);
                Controls.Add(Front);
                Controls.Add(Close);
                Item = item;
            }

            public RunningItem Item
            {
                get { return _item; }
                set
                {
                    _item = value;
                    AccessibleName = Title;
                    Front.Label = "Öne getir: " + Title;
                    Close.Label = "Kapat: " + Title;
                    Invalidate();
                }
            }

            private string Title
            {
                get { return _item.Number > 0 ? _item.App.Name + " (" + _item.Number + ")" : _item.App.Name; }
            }

            private string Meta
            {
                get
                {
                    string since = _item.Instance.StartTime == DateTime.MinValue ? "açık" : _item.Instance.StartTime.ToString("HH:mm") + "'den beri";
                    return since + (_item.Instance.InBackground ? " · arka planda" : "") + (_item.Instance.FromHangar ? "" : " · Hangar dışında açıldı");
                }
            }

            protected override void OnLayout(LayoutEventArgs e)
            {
                base.OnLayout(e);
                Close.Location = new Point(Width - 11 - Close.Width, (Height - Close.Height) / 2);
                Front.Location = new Point(Close.Left - 6 - Front.Width, (Height - Front.Height) / 2);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Theme.Panel);
                var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                Theme.FillRounded(g, Theme.Card, r, 10);
                Theme.DrawRounded(g, Theme.Line, r, 10, 1f);
                var tile = new RectangleF(11, (Height - 34) / 2f, 34, 34);
                if (_item.Icon != null)
                {
                    Theme.FillRounded(g, Theme.Card2, tile, 9);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(_item.Icon, new RectangleF(tile.X + 5, tile.Y + 5, 24, 24));
                }
                else
                {
                    Color tint = AppIcons.TintFor(_item.App.Id);
                    Theme.FillRounded(g, Theme.Mix(Theme.Card, tint, 0.18f), tile, 9);
                    TextRenderer.DrawText(g, _item.App.Monogram, Theme.SmallBold, Rectangle.Round(tile), tint,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                int tx = 55, tw = Front.Left - tx - 6;
                TextRenderer.DrawText(g, Title, Theme.BodyBold, new Rectangle(tx, 9, tw, 20), Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, Meta, Theme.Small, new Rectangle(tx, 29, tw, 18), Theme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
