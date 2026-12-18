using System;
using System.Drawing;
using System.Windows.Forms;

namespace Hangar
{
    /// <summary>
    /// Temaya uyan soru / bilgi penceresi (G4.6): Windows'un beyaz MessageBox'ı yerine Hangar'ın renkleriyle, başlık
    /// çubuğu da temalı. Soru pencerelerinde odak güvenli seçenektedir (Vazgeç); Esc vazgeçer.
    /// </summary>
    public sealed class ThemedDialog : Form
    {
        private const int Pad = 24;
        private const int TextWidth = 440;

        private readonly FlatButton _yes;
        private readonly FlatButton _no;
        private bool _answer;

        private ThemedDialog(string title, string heading, string message, string yesText, string noText, bool danger)
        {
            Text = title;
            Font = Theme.Body;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            AutoScaleMode = AutoScaleMode.Font;

            var head = new Label
            {
                Text = heading,
                Font = Theme.CardTitle,
                ForeColor = Theme.Text,
                AutoSize = false,
                Location = new Point(Pad, Pad),
                UseMnemonic = false,
            };
            Size hs = TextRenderer.MeasureText(heading, Theme.CardTitle, new Size(TextWidth, 1000), TextFormatFlags.WordBreak);
            head.Size = new Size(TextWidth, hs.Height + 2);

            var body = new Label
            {
                Text = message ?? "",
                Font = Theme.Body,
                ForeColor = Theme.Muted,
                AutoSize = false,
                Location = new Point(Pad, head.Bottom + 10),
                UseMnemonic = false,
            };
            Size bs = TextRenderer.MeasureText(body.Text, Theme.Body, new Size(TextWidth, 4000), TextFormatFlags.WordBreak);
            body.Size = new Size(TextWidth, string.IsNullOrEmpty(message) ? 0 : bs.Height + 4);

            int buttonsTop = body.Bottom + 24;
            _yes = new FlatButton(yesText, danger ? ButtonKind.Danger : ButtonKind.Primary, IconKind.None) { Height = 38 };
            _yes.SizeToContent();
            _yes.Click += (s, e) => { _answer = true; Close(); };
            Controls.Add(head);
            Controls.Add(body);

            int right = Pad + TextWidth;
            if (noText != null)
            {
                _no = new FlatButton(noText, ButtonKind.Secondary, IconKind.None) { Height = 38 };
                _no.SizeToContent();
                _no.Click += (s, e) => { _answer = false; Close(); };
                _no.Location = new Point(right - _no.Width, buttonsTop);
                _yes.Location = new Point(_no.Left - 10 - _yes.Width, buttonsTop);
                Controls.Add(_yes);
                Controls.Add(_no);
                _no.TabIndex = 0;
                _yes.TabIndex = 1;
            }
            else
            {
                _yes.Location = new Point(right - _yes.Width, buttonsTop);
                Controls.Add(_yes);
            }
            ClientSize = new Size(Pad + TextWidth + Pad, buttonsTop + 38 + Pad);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBar(this);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // Güvenli seçenek odakta: yanlışlıkla Enter'a basmak bir şey silmesin
            if (_no != null) _no.Focus();
            else _yes.Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { _answer = false; Close(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            // Düğmelerin üstünde ince ayraç
            int y = _yes.Top - 14;
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, Pad, y, ClientSize.Width - Pad, y);
        }

        /// <summary>Evet / hayır sorusu; "evet"e basıldıysa true. danger: evet düğmesi kırmızı (silme, kapatma).</summary>
        public static bool Confirm(IWin32Window owner, string heading, string message, string yesText, string noText, bool danger)
        {
            using (var d = new ThemedDialog(AppInfo.Name, heading, message, yesText, noText ?? "Vazgeç", danger))
            {
                Prepare(d, owner);
                d.ShowDialog(owner);
                return d._answer;
            }
        }

        /// <summary>Yalnız bilgi veren pencere (Tamam).</summary>
        public static void Info(IWin32Window owner, string title, string heading, string message)
        {
            using (var d = new ThemedDialog(title ?? AppInfo.Name, heading, message, "Tamam", null, false))
            {
                Prepare(d, owner);
                d.ShowDialog(owner);
            }
        }

        /// <summary>Sahibi olmayan pencere (ör. açılıştaki kurulum sorusu): ekranın ortasında, görev çubuğunda ve önde.</summary>
        private static void Prepare(ThemedDialog d, IWin32Window owner)
        {
            if (owner != null) return;
            d.StartPosition = FormStartPosition.CenterScreen;
            d.ShowInTaskbar = true;
            d.TopMost = true;
        }
    }
}
