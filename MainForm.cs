using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Hangar
{
    /// <summary>
    /// Ana pencere (G4): üst çubuk (logo, arama, tema, menü), uygulama kartları, sağda açık uygulamalar, altta durum satırı.
    /// Arayüzde iş mantığı yoktur: açma / öne getirme AppLauncher'da, liste okuma AppCatalogStore'da, süzme AppFilter'da.
    /// </summary>
    public sealed class MainForm : Form
    {
        /// <summary>Açık uygulamaların yoklanma aralığı (ms).</summary>
        internal const int PollIntervalMs = 2000;

        private readonly AppLauncher _launcher;
        private readonly AppSettings _settings;
        private readonly string _settingsPath;

        private readonly HeaderBar _header;
        private readonly SearchBox _search;
        private readonly FlatButton _themeButton;
        private readonly FlatButton _menuButton;
        private readonly ContextMenuStrip _menu = new ContextMenuStrip();
        private readonly ContextMenuStrip _cardMenu = new ContextMenuStrip();
        private readonly Panel _body = new Panel();
        private readonly Panel _main = new Panel();
        private readonly Panel _titleArea = new Panel();
        private readonly Label _title = new Label();
        private readonly Label _subtitle = new Label();
        private readonly SegmentFilter _filter = new SegmentFilter("Tümü", "Açık", "Kapalı");
        private readonly Label _banner = new Label();
        private readonly FlowLayoutPanel _cards = new FlowLayoutPanel();
        private readonly Label _empty = new Label();
        private readonly Panel _side = new Panel();
        private readonly RunningPanel _running = new RunningPanel();
        private readonly FooterBar _status = new FooterBar();
        private readonly Toast _toast = new Toast();
        private readonly ToolTip _tips = new ToolTip();
        private readonly Timer _poll = new Timer();

        private CatalogLoadResult _catalog = new CatalogLoadResult();
        private List<AppEntry> _apps = new List<AppEntry>();
        private readonly Dictionary<string, AppCard> _cardById = new Dictionary<string, AppCard>();
        private IList<AppState> _states = new List<AppState>();
        private AppCard _menuCard;

        public MainForm(AppLauncher launcher, AppSettings settings, string settingsPath)
        {
            _launcher = launcher;
            _settings = settings;
            _settingsPath = settingsPath;

            Text = AppInfo.Name + " — " + AppInfo.Tagline;
            Font = Theme.Body;
            KeyPreview = true;
            MinimumSize = new Size(AppSettings.MinWidth, AppSettings.MinHeight);
            StartPosition = FormStartPosition.Manual;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            ApplySavedBounds();

            // ---------- Üst çubuk ----------
            _header = new HeaderBar { Dock = DockStyle.Top, Height = 68 };
            _search = new SearchBox("Uygulama ara (Ctrl+F)") { Width = 380 };
            _search.Box.TextChanged += (s, e) => ApplyFilter();
            _search.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { _search.Box.Clear(); e.SuppressKeyPress = true; } };
            _themeButton = new FlatButton("", ButtonKind.Ghost, IconKind.Moon) { Size = new Size(38, 38) };
            _themeButton.Click += (s, e) => ToggleTheme();
            _menuButton = new FlatButton("", ButtonKind.Ghost, IconKind.More) { Size = new Size(38, 38), Label = "Menü" };
            _menuButton.Click += (s, e) => _menu.Show(_menuButton, new Point(_menuButton.Width - _menu.Width, _menuButton.Height + 4));
            _tips.SetToolTip(_menuButton, "Menü");
            _header.Controls.Add(_search);
            _header.Controls.Add(_themeButton);
            _header.Controls.Add(_menuButton);
            _header.Layout += (s, e) => LayoutHeader();
            BuildMenus();

            // ---------- Gövde ----------
            _body.Dock = DockStyle.Fill;
            _body.Padding = new Padding(24, 24, 24, 16);

            _side.Dock = DockStyle.Right;
            _side.Width = 340;
            _side.Padding = new Padding(20, 0, 0, 0);
            _side.AutoScroll = true;
            _running.Location = new Point(20, 0);
            _running.FrontRequested += (s, e) => ShowResult(_launcher.BringToFront(e.App, e.ProcessId));
            _running.CloseRequested += (s, e) => CloseApp(e.App, e.ProcessId);
            _side.Controls.Add(_running);
            _side.Resize += (s, e) => LayoutSide();

            _title.Text = "Uygulamalar";
            _title.Font = Theme.Title;
            _title.AutoSize = true;
            _title.Location = new Point(0, 0);
            _subtitle.Text = "Kapalı bir uygulamayı açın, açık olanı öne getirin. Her uygulama tek pencerede çalışır.";
            _subtitle.AutoSize = true;
            _subtitle.Location = new Point(2, 40);
            _filter.SelectedIndexChanged += (s, e) => ApplyFilter();
            _titleArea.Dock = DockStyle.Top;
            _titleArea.Height = 84;
            _titleArea.Controls.Add(_title);
            _titleArea.Controls.Add(_subtitle);
            _titleArea.Controls.Add(_filter);
            _titleArea.Resize += (s, e) => _filter.Location = new Point(Math.Max(0, _titleArea.Width - _filter.Width - 16), 14);

            _banner.Dock = DockStyle.Top;
            _banner.AutoSize = false;
            _banner.Height = 0;
            _banner.Padding = new Padding(12, 8, 12, 8);
            _banner.Cursor = Cursors.Hand;
            _banner.Click += (s, e) => ShowProblems();

            _cards.Dock = DockStyle.Fill;
            _cards.AutoScroll = true;
            _cards.WrapContents = true;
            _cards.FlowDirection = FlowDirection.LeftToRight;
            _cards.Padding = new Padding(0, 8, 0, 0);
            _empty.AutoSize = false;
            _empty.Size = new Size(600, 80);
            _empty.TextAlign = ContentAlignment.MiddleLeft;
            _empty.Visible = false;

            // Dock sırası: önce Fill, sonra üsttekiler (WinForms son ekleneni önce yerleştirir)
            _main.Dock = DockStyle.Fill;
            _main.Controls.Add(_cards);
            _main.Controls.Add(_banner);
            _main.Controls.Add(_titleArea);

            _body.Controls.Add(_main);
            _body.Controls.Add(_side);

            _status.Dock = DockStyle.Bottom;
            _status.Height = 32;

            Controls.Add(_body);
            Controls.Add(_status);
            Controls.Add(_header);
            Controls.Add(_toast);

            _poll.Interval = PollIntervalMs;
            _poll.Tick += (s, e) => { if (WindowState != FormWindowState.Minimized) RefreshState(); };

            Theme.Changed += OnThemeChanged;
            ApplyTheme();
        }

        // ---------- Açılış / kapanış ----------

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LoadCatalog(true);
            _poll.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _poll.Stop();
            SaveBounds();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Theme.Changed -= OnThemeChanged;
                _poll.Dispose();
                _menu.Dispose();
                _cardMenu.Dispose();
                _tips.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F)) { _search.Box.Focus(); _search.Box.SelectAll(); return true; }
            if (keyData == Keys.F5) { LoadCatalog(false); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void ApplySavedBounds()
        {
            Size = new Size(_settings.WindowWidth, _settings.WindowHeight);
            var wanted = new Rectangle(_settings.WindowX, _settings.WindowY, _settings.WindowWidth, _settings.WindowHeight);
            bool visible = _settings.WindowX >= 0 && Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(wanted));
            if (visible) Location = new Point(_settings.WindowX, _settings.WindowY);
            else
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                Location = new Point(wa.X + Math.Max(0, (wa.Width - Width) / 2), wa.Y + Math.Max(0, (wa.Height - Height) / 2));
            }
            if (_settings.Maximized) WindowState = FormWindowState.Maximized;
        }

        private void SaveBounds()
        {
            Rectangle b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            _settings.WindowX = b.X;
            _settings.WindowY = b.Y;
            _settings.WindowWidth = b.Width;
            _settings.WindowHeight = b.Height;
            _settings.Maximized = WindowState == FormWindowState.Maximized;
            SaveSettings();
        }

        private void SaveSettings()
        {
            try { SettingsStore.Save(_settings, _settingsPath); }
            catch (Exception ex) { ErrorText.LogTechnical("ayarlar kaydedilemedi (" + _settingsPath + ")", ex); }
        }

        // ---------- Uygulama listesi ----------

        /// <summary>apps.json'u (yeniden) okur ve kartları kurar. İlk açılışta dosya yoksa örnek liste yazılır (G2.2).</summary>
        private void LoadCatalog(bool firstLoad)
        {
            string path = AppCatalogStore.ResolvePath();
            bool created = false;
            try { created = AppCatalogStore.EnsureExample(path); }
            catch (Exception ex) { ErrorText.LogTechnical("örnek apps.json yazılamadı (" + path + ")", ex); }

            _catalog = AppCatalogStore.Load(path);
            _apps = _catalog.Apps;
            AppIcons.Clear();
            BuildCards();
            UpdateBanner();
            RefreshState();
            _status.InfoText = _apps.Count + " uygulama · " + path;
            _status.Invalidate();

            if (created) _toast.ShowMessage("Örnek uygulama listesi oluşturuldu. Menü → Uygulama listesini düzenle", false);
            else if (!firstLoad) _toast.ShowMessage(_catalog.Error == null ? "Uygulama listesi yenilendi (" + _apps.Count + " uygulama)" : "Uygulama listesi okunamadı", _catalog.Error != null);
        }

        private void BuildCards()
        {
            _cards.SuspendLayout();
            foreach (AppCard c in _cardById.Values) { _cards.Controls.Remove(c); c.Dispose(); }
            _cardById.Clear();
            _cards.Controls.Remove(_empty);
            foreach (AppEntry app in _apps)
            {
                var card = new AppCard(app, AppIcons.Load(app));
                card.ActivateRequested += (s, e) => Activate(((AppCard)s).App);
                card.ContextMenuStrip = _cardMenu;
                _tips.SetToolTip(card, app.Kind == AppKind.Web ? app.Url : app.Path);
                _cardById[app.Id] = card;
                _cards.Controls.Add(card);
            }
            _cards.Controls.Add(_empty);
            _cards.ResumeLayout(true);
        }

        private void UpdateBanner()
        {
            if (_catalog.Error != null)
            {
                _banner.Text = _catalog.Error + "   Düzeltmek için Menü → Uygulama listesini düzenle; sonra F5.";
                _banner.ForeColor = Theme.Bad;
                _banner.BackColor = Theme.BadBg;
                _banner.Height = 40;
            }
            else if (_catalog.Problems.Count > 0)
            {
                _banner.Text = "Uygulama listesinde " + _catalog.Problems.Count + " uyarı var (ayrıntı için tıklayın).";
                _banner.ForeColor = Theme.Warn;
                _banner.BackColor = Theme.WarnBg;
                _banner.Height = 40;
            }
            else
            {
                _banner.Text = "";
                _banner.Height = 0;
            }
        }

        private void ShowProblems()
        {
            if (_catalog.Error == null && _catalog.Problems.Count == 0) return;
            string text = _catalog.Error ?? string.Join(Environment.NewLine, _catalog.Problems.Select(p => "• " + p));
            MessageBox.Show(this, text + Environment.NewLine + Environment.NewLine + "Dosya: " + _catalog.Path,
                AppInfo.Name + " — uygulama listesi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ---------- Durum ----------

        /// <summary>Açık uygulamaları yoklar; kartları, süzgeci ve sağdaki listeyi günceller.</summary>
        private void RefreshState()
        {
            try { _states = _launcher.Snapshot(_apps); }
            catch (Exception ex) { ErrorText.LogTechnical("durum yenilenemedi", ex); return; }
            foreach (AppState s in _states)
            {
                AppCard card;
                if (_cardById.TryGetValue(s.App.Id, out card)) card.State = s;
            }
            ApplyFilter();

            var items = new List<RunningItem>();
            foreach (AppState s in _states)
            {
                int n = s.Instances.Count;
                for (int i = 0; i < n; i++)
                {
                    items.Add(new RunningItem { App = s.App, Instance = s.Instances[i], Icon = AppIcons.Load(s.App), Number = n > 1 ? n - i : 0 });
                }
            }
            _running.SetItems(items);
            LayoutSide();
        }

        private void ApplyFilter()
        {
            IList<AppState> visible = AppFilter.Apply(_states, _search.Box.Text, (AppFilterKind)_filter.SelectedIndex);
            var ids = new HashSet<string>(visible.Select(s => s.App.Id));
            _cards.SuspendLayout();
            foreach (KeyValuePair<string, AppCard> kv in _cardById) kv.Value.Visible = ids.Contains(kv.Key);
            if (_apps.Count == 0) _empty.Text = _catalog.Error != null ? "Uygulama listesi okunamadı." : "Uygulama listesi boş. Menü → Uygulama listesini düzenle.";
            else _empty.Text = _search.Box.Text.Trim().Length > 0 ? "Aramaya uyan uygulama yok." : (_filter.SelectedIndex == 1 ? "Şu an açık uygulama yok." : "Kapalı uygulama yok.");
            _empty.Visible = ids.Count == 0;
            _cards.ResumeLayout(true);
        }

        // ---------- İşlemler ----------

        private void Activate(AppEntry app)
        {
            ShowResult(_launcher.Activate(app));
        }

        private void ShowResult(LaunchResult r)
        {
            _toast.ShowMessage(r.Message, r.IsError);
            RefreshState();
        }

        private void CloseApp(AppEntry app, int processId)
        {
            var answer = MessageBox.Show(this,
                app.Name + " kapatılsın mı?" + Environment.NewLine + Environment.NewLine +
                "Uygulamaya \"kapat\" isteği gönderilir; kaydedilmemiş bir iş varsa uygulama size soracaktır.",
                AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return;
            ShowResult(_launcher.RequestClose(app, processId));
        }

        private void BuildMenus()
        {
            _menu.Renderer = new ThemedMenuRenderer();
            _menu.Items.Add("Uygulama listesini yenile (F5)", null, (s, e) => LoadCatalog(false));
            _menu.Items.Add("Uygulama listesini düzenle (apps.json)", null, (s, e) => EditCatalog());
            _menu.Items.Add("Uygulama listesinin klasörünü aç", null, (s, e) => OpenFolder(Path.GetDirectoryName(AppCatalogStore.ResolvePath()), null));
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("Kayıt klasörünü aç (logs)", null, (s, e) => OpenFolder(ErrorText.LogFolder, null));
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("Hakkında", null, (s, e) => ShowAbout());

            _cardMenu.Renderer = new ThemedMenuRenderer();
            var open = new ToolStripMenuItem("Aç / öne getir", null, (s, e) => { if (_menuCard != null) Activate(_menuCard.App); });
            var newWin = new ToolStripMenuItem("Yeni pencere aç", null, (s, e) => { if (_menuCard != null) ShowResult(_launcher.StartNew(_menuCard.App)); });
            var location = new ToolStripMenuItem("Dosya konumunu aç", null, (s, e) => { if (_menuCard != null) OpenFolder(Path.GetDirectoryName(_menuCard.App.Path), _menuCard.App.Path); });
            var copyUrl = new ToolStripMenuItem("Adresi kopyala", null, (s, e) => { if (_menuCard != null) { Clipboard.SetText(_menuCard.App.Url); _toast.ShowMessage("Adres kopyalandı", false); } });
            _cardMenu.Items.AddRange(new ToolStripItem[] { open, newWin, location, copyUrl });
            _cardMenu.Opening += (s, e) =>
            {
                _menuCard = _cardMenu.SourceControl as AppCard;
                if (_menuCard == null) { e.Cancel = true; return; }
                AppEntry a = _menuCard.App;
                bool desktop = a.Kind == AppKind.Desktop;
                newWin.Visible = desktop && a.MaxInstances > 1;
                AppState st = _menuCard.State;
                newWin.Enabled = st == null || st.CanOpenAnother;
                location.Visible = desktop;
                copyUrl.Visible = !desktop;
            };
        }

        private void EditCatalog()
        {
            string path = AppCatalogStore.ResolvePath();
            try
            {
                AppCatalogStore.EnsureExample(path);
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + path + "\"") { UseShellExecute = true });
                _toast.ShowMessage("Kaydettikten sonra F5 ile listeyi yenileyin", false);
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("apps.json düzenlemeye açılamadı (" + path + ")", ex);
                _toast.ShowMessage("Uygulama listesi açılamadı: " + path, true);
            }
        }

        private void OpenFolder(string folder, string selectFile)
        {
            try
            {
                if (!string.IsNullOrEmpty(selectFile) && File.Exists(selectFile))
                    Process.Start("explorer.exe", "/select,\"" + selectFile + "\"");
                else
                {
                    Directory.CreateDirectory(folder);
                    Process.Start("explorer.exe", "\"" + folder + "\"");
                }
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("klasör açılamadı (" + folder + ")", ex);
                _toast.ShowMessage("Klasör açılamadı: " + folder, true);
            }
        }

        private void ShowAbout()
        {
            MessageBox.Show(this, AppInfo.Name + " v" + AppInfo.Version + " — " + AppInfo.Tagline + Environment.NewLine +
                "Şirket içi uygulamaları tek yerden açar." + Environment.NewLine + Environment.NewLine +
                "Uygulama listesi: " + AppCatalogStore.ResolvePath() + Environment.NewLine +
                "Ayarlar: " + _settingsPath + Environment.NewLine +
                "Kayıtlar: " + ErrorText.LogFolder + Environment.NewLine + Environment.NewLine + AppInfo.Copyright,
                "Hakkında", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ---------- Tema ve yerleşim ----------

        private void ToggleTheme()
        {
            _settings.Theme = Theme.Mode == ThemeMode.Dark ? ThemeMode.Light : ThemeMode.Dark;
            Theme.Set(_settings.Theme);
            SaveSettings();
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            ApplyTheme();
        }

        private void ApplyTheme()
        {
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            _body.BackColor = Theme.Bg;
            _main.BackColor = Theme.Bg;
            _titleArea.BackColor = Theme.Bg;
            _cards.BackColor = Theme.Bg;
            _side.BackColor = Theme.Bg;
            _title.ForeColor = Theme.Text;
            _subtitle.ForeColor = Theme.Muted;
            _empty.ForeColor = Theme.Muted;
            _header.BackColor = Theme.Panel;
            _search.ApplyTheme();
            bool dark = Theme.Mode == ThemeMode.Dark;
            _themeButton.Icon = dark ? IconKind.Sun : IconKind.Moon;
            _themeButton.Label = dark ? "Açık temaya geç" : "Koyu temaya geç";
            _tips.SetToolTip(_themeButton, _themeButton.Label);
            UpdateBanner();
            InvalidateAll(this);
        }

        private static void InvalidateAll(Control c)
        {
            c.Invalidate();
            foreach (Control child in c.Controls) InvalidateAll(child);
        }

        private void LayoutHeader()
        {
            int y = (_header.Height - 38) / 2;
            _menuButton.Location = new Point(_header.Width - 24 - _menuButton.Width, y);
            _themeButton.Location = new Point(_menuButton.Left - 8 - _themeButton.Width, y);
            int maxSearch = Math.Max(200, _themeButton.Left - 24 - 260);
            _search.Width = Math.Min(420, maxSearch);
            _search.Location = new Point(Math.Max(260, (_header.Width - _search.Width) / 2), (_header.Height - _search.Height) / 2);
        }

        private void LayoutSide()
        {
            int w = _side.ClientSize.Width - _side.Padding.Left;
            if (w < 50) return;
            _running.Width = w;
            _running.Height = Math.Max(_running.PreferredContentHeight, 160);
        }

        /// <summary>Üst çubuk: logo ve uygulama adı çizilir, arama / tema / menü düğmeleri üzerinde durur.</summary>
        private sealed class HeaderBar : Panel
        {
            private static Image _logo;

            public HeaderBar()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw, true);
                if (_logo == null) _logo = LoadLogo();
            }

            private static Image LoadLogo()
            {
                try
                {
                    using (Stream s = typeof(MainForm).Assembly.GetManifestResourceStream("Hangar.simge.png"))
                        if (s != null) using (Image src = Image.FromStream(s)) return new Bitmap(src);
                }
                catch (Exception ex) { ErrorText.LogTechnical("logo yüklenemedi", ex); }
                return null;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Theme.Panel);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                int y = (Height - 42) / 2;
                if (_logo != null) g.DrawImage(_logo, new Rectangle(24, y, 42, 42));
                TextRenderer.DrawText(g, AppInfo.Name, Theme.AppName, new Rectangle(76, y, 180, 22), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, AppInfo.Tagline, Theme.Small, new Rectangle(77, y + 22, 180, 18), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            }
        }

        /// <summary>Alt durum satırı: solda liste bilgisi, sağda sürüm ve geliştirici.</summary>
        private sealed class FooterBar : Control
        {
            /// <summary>Soldaki bilgi metni (uygulama sayısı ve liste dosyası).</summary>
            public string InfoText = "";

            public FooterBar()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Theme.Panel);
                using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, 0, 0, Width, 0);
                Size sig = TextRenderer.MeasureText(AppInfo.Signature, Theme.Small);
                TextRenderer.DrawText(g, InfoText, Theme.Small, new Rectangle(24, 0, Width - sig.Width - 72, Height), Theme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.PathEllipsis);
                TextRenderer.DrawText(g, AppInfo.Signature, Theme.Small, new Rectangle(Width - sig.Width - 24, 0, sig.Width + 4, Height), Theme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            }
        }
    }
}
