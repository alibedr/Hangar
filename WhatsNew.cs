using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Hangar
{
    /// <summary>
    /// Sürüm notları (G6.4; Vision'daki gibi): exe'ye gömülü <c>release/SurumNotlari.md</c>'nin "Bu sürümde yeni" bölümü
    /// okunur. Pencere yalnız <b>bu sürümün</b> kullanıcıya yansıyan değişikliklerini gösterir, üç standart başlık altında:
    /// Eklenenler, Değişenler ve Düzeltilenler. Her madde tek kısa cümledir. Arayüzden bağımsız, test edilebilir.
    /// </summary>
    public sealed class ReleaseNotes
    {
        public const string FileName = "SurumNotlari.md";
        public const string ResourceName = "Hangar.SurumNotlari.md";
        public const string SectionTitle = "Bu sürümde yeni";

        /// <summary>Standart başlıklar, gösterim sırasıyla (Added / Changed / Fixed).</summary>
        public static readonly string[] CategoryTitles = { "Eklenenler", "Değişenler", "Düzeltilenler" };

        public sealed class Category
        {
            public string Title;
            public readonly List<string> Items = new List<string>();
        }

        public string AppName;     // "Hangar", "Logger"
        /// <summary>Dosyanın tamamı (biçime uymayan notlar düz metin gösterilir).</summary>
        public string Raw;
        public string Version;     // "1.0"
        public string Date;        // "10.12.2026" (yoksa null)

        /// <summary>Dolu başlıklar, standart sırayla (boş başlık yok).</summary>
        public readonly List<Category> Categories = new List<Category>();

        /// <summary>Bölümde tanınmayan başlık ya da başlıksız madde (biçim hatası; testler yakalar).</summary>
        public readonly List<string> Problems = new List<string>();

        /// <summary>"# Hangar 1.1 — Sürüm notları", "# Logger 2.4 — Sürüm notları" (uygulama adı ve sürüm).</summary>
        private static readonly Regex Title = new Regex(@"^#\s+(.+?)\s+v?([0-9]+(?:\.[0-9]+)*)\.?(?:\s|$)", RegexOptions.Compiled);
        private static readonly Regex DateLine = new Regex(@"\*\*Yayın tarihi:\*\*\s*([0-9][0-9.]*)", RegexOptions.Compiled);

        /// <summary>Gömülü sürüm notlarını okur (yoksa null).</summary>
        public static ReleaseNotes LoadEmbedded()
        {
            using (Stream st = typeof(ReleaseNotes).Assembly.GetManifestResourceStream(ResourceName))
            {
                if (st == null) return null;
                using (var reader = new StreamReader(st, Encoding.UTF8)) return Parse(reader.ReadToEnd());
            }
        }

        public static ReleaseNotes Parse(string md)
        {
            var r = new ReleaseNotes { Raw = md ?? "" };
            var byTitle = new Dictionary<string, Category>(StringComparer.OrdinalIgnoreCase);
            string section = null;
            Category current = null;
            foreach (string raw in (md ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.TrimEnd();
                Match m;
                if (r.Version == null && (m = Title.Match(line)).Success)
                {
                    r.AppName = m.Groups[1].Value.Trim();
                    r.Version = m.Groups[2].Value;
                    continue;
                }
                if (r.Date == null && (m = DateLine.Match(line)).Success) { r.Date = m.Groups[1].Value.TrimEnd('.'); continue; }
                if (line.StartsWith("## ")) { section = line.Substring(3).Trim(); current = null; continue; }
                if (section != SectionTitle || line.Trim().Length == 0) continue;
                if (line.StartsWith("### "))
                {
                    string t = line.Substring(4).Trim();
                    if (!CategoryTitles.Contains(t, StringComparer.OrdinalIgnoreCase)) { r.Problems.Add("tanınmayan başlık: " + t); current = null; continue; }
                    if (!byTitle.TryGetValue(t, out current))
                    {
                        current = new Category { Title = CategoryTitles.First(c => string.Equals(c, t, StringComparison.OrdinalIgnoreCase)) };
                        byTitle[t] = current;
                    }
                    continue;
                }
                if (line.StartsWith("- ") || line.StartsWith("* "))
                {
                    if (current == null) { r.Problems.Add("başlıksız madde: " + line); continue; }
                    current.Items.Add(line.Substring(2).Trim());
                }
                else if (current != null && current.Items.Count > 0 && raw.StartsWith("  "))
                    current.Items[current.Items.Count - 1] += " " + line.Trim();   // alt satıra kaymış madde
                else r.Problems.Add("beklenmeyen satır: " + line);
            }
            foreach (string t in CategoryTitles)
            {
                Category c;
                if (byTitle.TryGetValue(t, out c) && c.Items.Count > 0) r.Categories.Add(c);
            }
            return r;
        }

        public static Version ParseVersion(string s)
        {
            Version v;
            if (string.IsNullOrWhiteSpace(s)) return null;
            string t = s.Trim();
            if (!t.Contains(".")) t += ".0";
            return System.Version.TryParse(t, out v) ? v : null;
        }

        public int ItemCount { get { return Categories.Sum(c => c.Items.Count); } }

        /// <summary>
        /// Açılışta gösterilmeli mi: son gösterilen sürüm bu sürümden eskiyse. Hiç kaydı yoksa (bu pencereden önceki bir
        /// sürümden güncellendi ya da yeni kurulum) yalnız Hangar daha önce kullanıldıysa (ayar dosyası varsa) gösterilir.
        /// </summary>
        public static bool ShouldShow(string lastSeen, string current, bool usedBefore)
        {
            Version cur = ParseVersion(current);
            if (cur == null) return false;
            if (string.IsNullOrEmpty(lastSeen)) return usedBefore;
            Version last = ParseVersion(lastSeen);
            return last == null || last < cur;
        }

        /// <summary>Maddedeki markdown işaretleri (**kalın**, `kod`) düz yazıya çevrilir.</summary>
        public static string Plain(string item)
        {
            return (item ?? "").Replace("**", "").Replace("`", "");
        }
    }

    /// <summary>
    /// Uygulamaların sürüm notları (G8.4): exe'nin yanındaki <c>SurumNotlari.md</c> (ya da apps.json'daki "notlar").
    /// Yerel kopyadaki yüklü sürümün, ortak klasördeki yeni sürümün notlarıdır (klasörle birlikte kopyalanır).
    /// </summary>
    public static class AppNotes
    {
        /// <summary>Yüklü sürümün notları dosyası (yoksa null).</summary>
        public static string LocalPath(AppEntry app)
        {
            return Existing(app == null ? null : app.InstallFolder, app);
        }

        /// <summary>Ortak klasördeki (yeni) sürümün notları dosyası (yoksa ya da ulaşılamıyorsa null). Ağa çıkar.</summary>
        public static string RemotePath(AppEntry app)
        {
            return Existing(app == null ? null : app.SourceFolder, app);
        }

        private static string Existing(string folder, AppEntry app)
        {
            if (string.IsNullOrEmpty(folder) || app == null || !app.IsManaged || string.IsNullOrEmpty(app.NotesRelative)) return null;
            try
            {
                string p = Path.Combine(folder, app.NotesRelative);
                return File.Exists(p) ? p : null;
            }
            catch { return null; }
        }

        /// <summary>
        /// Notları okur; başlıktaki sürüm exe'nin sürümüyle tutmuyorsa (eski notlar yeni sürümle gitmiş olabilir)
        /// hatalar.log'a not düşer, notlar yine gösterilir. Okunamazsa null.
        /// </summary>
        public static ReleaseNotes Load(AppEntry app, string path, string exeVersion)
        {
            if (path == null) return null;
            try
            {
                ReleaseNotes n = ReleaseNotes.Parse(File.ReadAllText(path, Encoding.UTF8));
                if (!VersionMatches(n.Version, exeVersion))
                    ErrorText.LogDetail("sürüm notları: " + app.Name + " notlarındaki sürüm (" + (n.Version ?? "yok") +
                                        ") exe'ninkiyle (" + exeVersion + ") tutmuyor: " + path, null);
                return n;
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("sürüm notları okunamadı: " + path, ex);
                return null;
            }
        }

        /// <summary>Notlardaki sürüm exe'ninkiyle aynı mı (1.14 = 1.14.0.0). Biri yoksa denetlenmez (true).</summary>
        public static bool VersionMatches(string notesVersion, string exeVersion)
        {
            Version a = AppUpdater.ParseVersion(notesVersion), b = AppUpdater.ParseVersion(exeVersion);
            return a == null || b == null || a == b;
        }
    }

    /// <summary>
    /// "Bu sürümde neler yeni" penceresi (G6.4): güncellemeden sonraki ilk açılışta bir kez, ya da Menü → Sürüm notları;
    /// güncelleme penceresindeki "Neler yeni" ile de yeni sürümün notları. Üstte sürüm ve tarih, ortada başlık başlık
    /// maddeler, sağ altta Kapat. Temaya uyar.
    /// </summary>
    public sealed class WhatsNewDialog : Form
    {
        /// <summary>AfterUpdate: güncellemeden sonra. Menu: menüden. Preview: güncellemeden önce yeni sürümün notları.</summary>
        public enum Mode { AfterUpdate, Menu, Preview }

        /// <summary>Hangar'ın kendi notları.</summary>
        public WhatsNewDialog(ReleaseNotes notes, Version previous, Mode mode)
            : this(AppInfo.Name, notes, notes != null && notes.Version != null ? notes.Version : AppInfo.Version,
                   previous != null ? AppUpdater.Short(AppUpdater.Normalize(previous)) : null, mode,
                   mode == Mode.AfterUpdate ? "Yüklü uygulamalarınız ve ayarlarınız olduğu gibi duruyor" : null,
                   "Bu notlara sonra Menü → Sürüm notları ile de ulaşabilirsiniz.")
        {
        }

        /// <summary>
        /// Herhangi bir uygulamanın notları (G8.4). version: gösterilecek sürüm (notlarda yoksa exe'ninki); previous:
        /// güncellemeden önceki sürüm (yoksa null); note: alt satırdaki ek bilgi; hint: güncellemeden sonra alt bantta.
        /// </summary>
        public WhatsNewDialog(string appName, ReleaseNotes notes, string version, string previous, Mode mode, string note, string footerHint)
        {
            string ver = version ?? (notes != null ? notes.Version : null);
            string who = appName + (string.IsNullOrEmpty(ver) ? "" : " " + ver);
            Text = (mode == Mode.AfterUpdate ? "Bu sürümde neler yeni" : "Sürüm notları") + "  —  " + appName;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(640, 560);
            MinimumSize = new Size(480, 380);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };

            // Üst bant: başlık, tarih / önceki sürüm
            var header = new Panel { Dock = DockStyle.Top, Height = 84, BackColor = Theme.Panel };
            string heading = mode == Mode.AfterUpdate ? who + " sürümüne güncellendi"
                           : mode == Mode.Preview ? who + " ile gelenler"
                           : who + " — Sürüm notları";
            var title = new Label { Text = heading, Font = Theme.CardTitle, ForeColor = Theme.Text, AutoSize = true, UseMnemonic = false, Location = new Point(24, 18) };
            var parts = new List<string>();
            if (notes != null && notes.Date != null) parts.Add("Yayın tarihi: " + notes.Date);
            if (previous != null) parts.Add("Önceki sürümünüz: " + previous);
            if (note != null) parts.Add(note);
            var sub = new Label { Text = string.Join("   ·   ", parts), Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = true, UseMnemonic = false, Location = new Point(25, 50) };
            header.Controls.Add(title);
            header.Controls.Add(sub);
            header.Paint += (s, e) => { using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, header.Height - 1, header.Width, header.Height - 1); };

            // Alt bant: Kapat
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = Theme.Panel };
            var close = new FlatButton("Kapat", ButtonKind.Primary, IconKind.None) { Height = 38 };
            close.SizeToContent();
            close.Width = Math.Max(close.Width, 110);
            close.Click += (s, e) => Close();
            footer.Controls.Add(close);
            var hint = new Label
            {
                Text = footerHint ?? "",
                Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = true, UseMnemonic = false,
                Visible = mode == Mode.AfterUpdate && footerHint != null,
            };
            footer.Controls.Add(hint);
            footer.Resize += (s, e) =>
            {
                close.Location = new Point(footer.Width - close.Width - 24, (footer.Height - close.Height) / 2);
                hint.Location = new Point(24, (footer.Height - hint.Height) / 2);
            };
            footer.Paint += (s, e) => { using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, 0, footer.Width, 0); };

            if (notes != null && notes.ItemCount == 0 && notes.Raw.Trim().Length > 0)
            {
                // Biçime uymayan notlar (ör. CHANGELOG.txt): düz metin, salt okunur
                var text = new TextBox
                {
                    Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
                    Dock = DockStyle.Fill, BackColor = Theme.Bg, ForeColor = Theme.Text, Font = Theme.Body,
                    Text = notes.Raw.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
                };
                Theme.ApplyScrollBars(text);
                var pad = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(24, 16, 12, 12) };
                pad.Controls.Add(text);
                Controls.Add(pad);
                Controls.Add(footer);
                Controls.Add(header);
                Shown += (s, e) => { text.SelectionLength = 0; close.Focus(); };
                return;
            }
            var body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg, Padding = new Padding(24, 8, 24, 16) };
            Theme.ApplyScrollBars(body);
            var view = new NotesView(notes) { Location = new Point(24, 8) };
            body.Controls.Add(view);
            body.Resize += (s, e) => view.FitWidth(body.ClientSize.Width - 48);
            Controls.Add(body);
            Controls.Add(footer);
            Controls.Add(header);
            Shown += (s, e) => { view.FitWidth(body.ClientSize.Width - 48); close.Focus(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBar(this);
        }

        /// <summary>
        /// Notların görünümü: her başlık (Eklenenler / Değişenler / Düzeltilenler) renkli bir işaret ve madde sayısıyla,
        /// altında soluna başlığın rengiyle çizgi çekilmiş kısa maddeler. Yalnız dolu başlıklar gösterilir.
        /// </summary>
        internal sealed class NotesView : Control
        {
            private readonly ReleaseNotes _notes;

            public NotesView(ReleaseNotes notes)
            {
                _notes = notes;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                Width = 400;
            }

            internal static Color ColorFor(string title)
            {
                if (title == ReleaseNotes.CategoryTitles[0]) return Theme.On;
                if (title == ReleaseNotes.CategoryTitles[2]) return Theme.Warn;
                return Theme.Accent;
            }

            public void FitWidth(int width)
            {
                if (width < 100) return;
                Width = width;
                Height = Arrange(null);
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Arrange(e.Graphics);
            }

            /// <summary>Ölçer (g null) ya da çizer; toplam yüksekliği döndürür.</summary>
            private int Arrange(Graphics g)
            {
                int y = 8;
                const TextFormatFlags wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left;
                if (_notes == null || _notes.ItemCount == 0)
                {
                    if (g != null) TextRenderer.DrawText(g, "Bu sürüm için not bulunamadı.", Theme.Body, new Rectangle(0, y, Width, 40), Theme.Muted, wrap);
                    return 60;
                }
                foreach (ReleaseNotes.Category c in _notes.Categories)
                {
                    Color col = ColorFor(c.Title);
                    y += 10;
                    if (g != null)
                    {
                        using (var b = new SolidBrush(col)) g.FillEllipse(b, 0, y + 7, 10, 10);
                        Size ts = TextRenderer.MeasureText(c.Title, Theme.AppName);
                        TextRenderer.DrawText(g, c.Title, Theme.AppName, new Point(18, y), Theme.Text, TextFormatFlags.NoPrefix);
                        TextRenderer.DrawText(g, c.Items.Count.ToString(), Theme.Body, new Point(18 + ts.Width + 4, y + 3), Theme.Muted, TextFormatFlags.NoPrefix);
                    }
                    y += 34;
                    foreach (string item in c.Items)
                    {
                        string text = ReleaseNotes.Plain(item);
                        int textWidth = Math.Max(50, Width - 32);
                        Size s = TextRenderer.MeasureText(text, Theme.Body, new Size(textWidth, 2000), wrap);
                        int h = s.Height + 18;
                        if (g != null)
                        {
                            var box = new RectangleF(0.5f, y + 0.5f, Width - 1.5f, h - 1);
                            Theme.FillRounded(g, Theme.Card, box, 6);
                            Theme.DrawRounded(g, Theme.Line, box, 6, 1f);
                            using (var b = new SolidBrush(col)) g.FillRectangle(b, 1, y + 3, 3, h - 6);
                            TextRenderer.DrawText(g, text, Theme.Body, new Rectangle(16, y + 9, textWidth, s.Height + 2), Theme.Text, wrap);
                        }
                        y += h + 6;
                    }
                    y += 12;
                }
                return y;
            }
        }
    }
}
