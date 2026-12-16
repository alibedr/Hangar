using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Hangar
{
    public enum ButtonKind { Primary, Secondary, Ghost, Danger }

    /// <summary>
    /// Temaya uyan, yuvarlak köşeli düğme (simgeli ya da yazılı). Klavyeyle de kullanılır: Tab ile odaklanır, Enter / Boşluk
    /// ile basılır; odakta vurgu çerçevesi çizilir.
    /// </summary>
    public sealed class FlatButton : Control
    {
        private bool _hover, _pressed;
        private ButtonKind _kind;
        private IconKind _icon;

        public FlatButton(string text, ButtonKind kind, IconKind icon)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Text = text ?? "";
            _kind = kind;
            _icon = icon;
            Font = Theme.BodyBold;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = Text;
            Height = 34;
            SizeToContent();
        }

        public ButtonKind Kind
        {
            get { return _kind; }
            set { _kind = value; Invalidate(); }
        }

        /// <summary>Sağ üstte küçük bildirim noktası (ör. yeni Hangar sürümü var).</summary>
        public bool Badge
        {
            get { return _badge; }
            set { _badge = value; Invalidate(); }
        }
        private bool _badge;

        public IconKind Icon
        {
            get { return _icon; }
            set { _icon = value; Invalidate(); }
        }

        /// <summary>Yazısız simge düğmesinde ekran okuyucunun ve ipucunun söyleyeceği ad.</summary>
        public string Label
        {
            get { return AccessibleName; }
            set { AccessibleName = value; }
        }

        /// <summary>Genişliği yazıya göre ayarlar (yazısız simge düğmesi kare kalır).</summary>
        public void SizeToContent()
        {
            if (Text.Length == 0) { Width = Height; return; }
            int w = TextRenderer.MeasureText(Text, Font).Width + 28;
            if (_icon != IconKind.None) w += 22;
            Width = Math.Max(w, 64);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            if (!string.IsNullOrEmpty(Text)) AccessibleName = Text;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Focus(); Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill, fore, line;
            switch (_kind)
            {
                case ButtonKind.Primary:
                    fill = Enabled ? Theme.Accent : Theme.Card2; fore = Enabled ? Theme.AccentInk : Theme.Muted; line = fill;
                    if (_hover && Enabled) fill = Theme.Mix(fill, Color.White, 0.12f);
                    break;
                case ButtonKind.Danger:
                    fill = Color.Transparent; fore = Theme.Bad; line = Theme.Line;
                    if (_hover) fill = Theme.BadBg;
                    break;
                case ButtonKind.Ghost:
                    fill = Color.Transparent; fore = Enabled ? Theme.Muted : Theme.Line; line = Theme.Line;
                    if (_hover && Enabled) { fill = Theme.Hover; fore = Theme.Text; }
                    break;
                default:
                    fill = Theme.Card2; fore = Enabled ? Theme.Text : Theme.Muted; line = Theme.Line;
                    if (_hover && Enabled) fill = Theme.Hover;
                    break;
            }
            if (_pressed) fill = Theme.Mix(fill.A == 0 ? Theme.Hover : fill, Color.Black, 0.12f);
            if (fill.A > 0) Theme.FillRounded(g, fill, r, 8);
            Theme.DrawRounded(g, line, r, 8, 1f);
            if (Focused && ShowFocusCues) Theme.DrawRounded(g, Theme.Accent, new RectangleF(1.5f, 1.5f, Width - 3.5f, Height - 3.5f), 7, 2f);

            if (_badge)
            {
                using (var b = new SolidBrush(Theme.Warn)) g.FillEllipse(b, Width - 12, 3, 9, 9);
            }
            if (Text.Length == 0)
            {
                float s = Math.Min(Width, Height) * 0.5f;
                Icons.Draw(g, _icon, new RectangleF((Width - s) / 2, (Height - s) / 2, s, s), fore);
                return;
            }
            Size ts = TextRenderer.MeasureText(Text, Font);
            int total = ts.Width + (_icon != IconKind.None ? 20 : 0);
            int x = (Width - total) / 2;
            if (_icon != IconKind.None)
            {
                Icons.Draw(g, _icon, new RectangleF(x, (Height - 16) / 2f, 16, 16), fore);
                x += 20;
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, ts.Width + 2, Height), fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>"Tümü / Açık / Kapalı" gibi sekme seçici. Sol / sağ ok tuşlarıyla da değişir.</summary>
    public sealed class SegmentFilter : Control
    {
        private readonly string[] _items;
        private int _selected;
        private int _hover = -1;

        public event EventHandler SelectedIndexChanged;

        public SegmentFilter(params string[] items)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            _items = items;
            Font = Theme.Body;
            Height = 38;
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PageTabList;
            AccessibleName = "Süzgeç";
            int w = 8;
            foreach (string s in items) w += TextRenderer.MeasureText(s, Font).Width + 28 + 4;
            Width = w;
        }

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                int v = Math.Max(0, Math.Min(_items.Length - 1, value));
                if (v == _selected) return;
                _selected = v;
                Invalidate();
                var h = SelectedIndexChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        private Rectangle SegmentRect(int i)
        {
            int x = 4;
            for (int k = 0; k < i; k++) x += TextRenderer.MeasureText(_items[k], Font).Width + 28 + 4;
            int w = TextRenderer.MeasureText(_items[i], Font).Width + 28;
            return new Rectangle(x, 4, w, Height - 8);
        }

        private int HitTest(Point p)
        {
            for (int i = 0; i < _items.Length; i++) if (SegmentRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e) { int h = HitTest(e.Location); if (h != _hover) { _hover = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { int h = HitTest(e.Location); if (h >= 0) { Focus(); SelectedIndex = h; } base.OnMouseDown(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Left || keyData == Keys.Right || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) SelectedIndex = _selected - 1;
            else if (e.KeyCode == Keys.Right) SelectedIndex = _selected + 1;
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            var outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRounded(g, Theme.Panel, outer, 10);
            Theme.DrawRounded(g, Focused && ShowFocusCues ? Theme.Accent : Theme.Line, outer, 10, 1f);
            for (int i = 0; i < _items.Length; i++)
            {
                Rectangle r = SegmentRect(i);
                if (i == _selected) Theme.FillRounded(g, Theme.Card2, r, 7);
                else if (i == _hover) Theme.FillRounded(g, Theme.Hover, r, 7);
                TextRenderer.DrawText(g, _items[i], i == _selected ? Theme.BodyBold : Font, r, i == _selected ? Theme.Text : Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    /// <summary>
    /// Ana ekranın başlık sekmeleri (G9): "Uygulamalar  5" · "Tarayıcı  2". Seçili sekme koyu yazı ve altında vurgu
    /// çizgisi; diğerleri soluk. Tıklama, ← → ve Ctrl+Tab (MainForm) ile değişir.
    /// </summary>
    public sealed class TabStrip : Control
    {
        private readonly string[] _items;
        private readonly int[] _counts;
        private int _selected;
        private int _hover = -1;
        private const int Gap = 28;

        public event EventHandler SelectedIndexChanged;

        public TabStrip(params string[] items)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            _items = items;
            _counts = new int[items.Length];
            for (int i = 0; i < _counts.Length; i++) _counts[i] = -1;
            Font = Theme.Title;
            Height = 46;
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PageTabList;
            AccessibleName = "Sekmeler";
            Fit();
        }

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                int v = Math.Max(0, Math.Min(_items.Length - 1, value));
                if (v == _selected) return;
                _selected = v;
                Invalidate();
                var h = SelectedIndexChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        /// <summary>Sekme adının yanındaki sayı (-1: gösterilmez).</summary>
        public void SetCount(int index, int count)
        {
            if (_counts[index] == count) return;
            _counts[index] = count;
            Fit();
            Invalidate();
        }

        private string CountText(int i) { return _counts[i] >= 0 ? _counts[i].ToString() : ""; }

        private int ItemWidth(int i)
        {
            int w = TextRenderer.MeasureText(_items[i], Font, Size.Empty, TextFormatFlags.NoPadding).Width;
            string c = CountText(i);
            if (c.Length > 0) w += 8 + TextRenderer.MeasureText(c, Theme.Body, Size.Empty, TextFormatFlags.NoPadding).Width + 14;
            return w;
        }

        private Rectangle ItemRect(int i)
        {
            int x = 0;
            for (int k = 0; k < i; k++) x += ItemWidth(k) + Gap;
            return new Rectangle(x, 0, ItemWidth(i), Height);
        }

        private void Fit()
        {
            int w = 0;
            for (int i = 0; i < _items.Length; i++) w += ItemWidth(i) + (i > 0 ? Gap : 0);
            Width = w + 4;
        }

        private int HitTest(Point p)
        {
            for (int i = 0; i < _items.Length; i++) if (ItemRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e) { int h = HitTest(e.Location); if (h != _hover) { _hover = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { int h = HitTest(e.Location); if (h >= 0) SelectedIndex = h; base.OnMouseDown(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Left || keyData == Keys.Right || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) SelectedIndex = _selected - 1;
            else if (e.KeyCode == Keys.Right) SelectedIndex = _selected + 1;
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            for (int i = 0; i < _items.Length; i++)
            {
                Rectangle r = ItemRect(i);
                bool sel = i == _selected;
                Color fg = sel ? Theme.Text : (i == _hover ? Theme.Mix(Theme.Muted, Theme.Text, 0.5f) : Theme.Muted);
                int tw = TextRenderer.MeasureText(_items[i], Font, Size.Empty, TextFormatFlags.NoPadding).Width;
                TextRenderer.DrawText(g, _items[i], Font, new Rectangle(r.X, 0, tw + 2, Height - 8), fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                string c = CountText(i);
                if (c.Length > 0)
                {
                    int cw = TextRenderer.MeasureText(c, Theme.Body, Size.Empty, TextFormatFlags.NoPadding).Width + 14;
                    var pill = new RectangleF(r.X + tw + 8, (Height - 8) / 2f - 11, cw, 22);
                    Theme.FillRounded(g, sel ? Theme.AccentBg : Theme.Card2, pill, 11);
                    TextRenderer.DrawText(g, c, Theme.Body, Rectangle.Round(pill), sel ? Theme.Accent : Theme.Muted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                if (sel) Theme.FillRounded(g, Theme.Accent, new RectangleF(r.X, Height - 4, r.Width, 3), 1.5f);
                if (sel && Focused && ShowFocusCues)
                    using (var pen = new Pen(Theme.Accent) { DashStyle = DashStyle.Dot }) g.DrawRectangle(pen, r.X, 0, r.Width - 1, Height - 6);
            }
        }
    }

    /// <summary>Sağ altta beliren, kendiliğinden kaybolan kısa bildirim (arayüzü kilitlemez).</summary>
    public sealed class Toast : Control
    {
        private readonly Timer _timer = new Timer();
        private bool _error;

        public Toast()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Theme.Body;
            Visible = false;
            AccessibleRole = AccessibleRole.Alert;
            _timer.Tick += (s, e) => { _timer.Stop(); Visible = false; };
        }

        /// <summary>Mesajı gösterir; hata mesajı biraz daha uzun kalır.</summary>
        public void ShowMessage(string text, bool error)
        {
            Text = text;
            AccessibleName = text;
            _error = error;
            Size ts = TextRenderer.MeasureText(text, Font);
            Size = new Size(Math.Min(ts.Width + 52, 560), 44);
            if (Parent != null) Location = new Point(Parent.ClientSize.Width - Width - 24, Parent.ClientSize.Height - Height - 48);
            Visible = true;
            BringToFront();
            Invalidate();
            _timer.Stop();
            _timer.Interval = error ? 6000 : 2600;
            _timer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRounded(g, Theme.Card2, r, 10);
            Theme.DrawRounded(g, Theme.Line, r, 10, 1f);
            using (var b = new SolidBrush(_error ? Theme.Bad : Theme.On)) g.FillEllipse(b, 16, Height / 2f - 4, 8, 8);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(34, 0, Width - 44, Height), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Simgeli arama kutusu: yuvarlak çerçeve içinde bir TextBox.</summary>
    public sealed class SearchBox : Control
    {
        public readonly TextBox Box = new TextBox();

        public SearchBox(string placeholder)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 38;
            Box.BorderStyle = BorderStyle.None;
            Box.Font = Theme.Body;
            Box.AccessibleName = placeholder;
            SetCue(Box, placeholder);
            Box.GotFocus += (s, e) => Invalidate();
            Box.LostFocus += (s, e) => Invalidate();
            Controls.Add(Box);
            ApplyTheme();
        }

        public void ApplyTheme()
        {
            Box.BackColor = Theme.Input;
            Box.ForeColor = Theme.Text;
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            Box.SetBounds(38, (Height - Box.PreferredHeight) / 2, Math.Max(20, Width - 50), Box.PreferredHeight);
        }

        protected override void OnMouseDown(MouseEventArgs e) { Box.Focus(); base.OnMouseDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Panel);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRounded(g, Theme.Input, r, 8);
            Theme.DrawRounded(g, Box.Focused ? Theme.Accent : Theme.Line, r, 8, Box.Focused ? 1.5f : 1f);
            Icons.Draw(g, IconKind.Search, new RectangleF(12, (Height - 16) / 2f, 16, 16), Theme.Muted);
        }

        // Boş kutuda gri ipucu yazısı (Windows'un kendi "cue banner"ı)
        private const int EM_SETCUEBANNER = 0x1501;
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private static void SetCue(TextBox box, string text)
        {
            box.HandleCreated += (s, e) => SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, text);
        }
    }

    /// <summary>Sağ tık ve "⋯" menülerinin tema renkleriyle çizilmesi.</summary>
    public sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        public ThemedMenuRenderer() : base(new ThemedColors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Muted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.Muted;
            base.OnRenderArrow(e);
        }

        private sealed class ThemedColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
            public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
            public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
            public override Color MenuBorder { get { return Theme.Line; } }
            public override Color MenuItemBorder { get { return Theme.Hover; } }
            public override Color MenuItemSelected { get { return Theme.Hover; } }
            public override Color MenuItemSelectedGradientBegin { get { return Theme.Hover; } }
            public override Color MenuItemSelectedGradientEnd { get { return Theme.Hover; } }
            public override Color SeparatorDark { get { return Theme.Line; } }
            public override Color SeparatorLight { get { return Theme.Line; } }
        }
    }
}
