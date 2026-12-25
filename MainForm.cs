using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Hangar
{
    /// <summary>
    /// Ana pencere (G4): üst çubuk (logo, arama, tema, menü), uygulama kartları, sağda açık uygulamalar, altta durum satırı.
    /// Arayüzde iş mantığı yoktur: açma / öne getirme AppLauncher'da, liste okuma AppCatalogStore'da, süzme AppFilter'da.
    /// </summary>
    public sealed class MainForm : Form, IMessageFilter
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
        /// <summary>Ana ekran sekmeleri (G9): masaüstü uygulamaları / tarayıcıda açılanlar.</summary>
        private readonly TabStrip _tabs = new TabStrip("Uygulamalar", "Tarayıcı", "Kurulumlar");
        private readonly Label _subtitle = new Label();
        private readonly SegmentFilter _filter = new SegmentFilter("Tümü", "Yüklü", "Açık");
        private readonly Label _banner = new Label();
        private readonly FlowLayoutPanel _cards = new FlowLayoutPanel();
        private readonly Label _empty = new Label();
        private readonly Panel _side = new Panel();
        private readonly RunningPanel _running = new RunningPanel();
        private readonly FooterBar _status = new FooterBar();
        private readonly Toast _toast = new Toast();
        private readonly ToolTip _tips = new ToolTip();
        private readonly System.Windows.Forms.Timer _poll = new System.Windows.Forms.Timer();

        private CatalogLoadResult _catalog = new CatalogLoadResult();
        private List<AppEntry> _apps = new List<AppEntry>();
        private readonly Dictionary<string, AppCard> _cardById = new Dictionary<string, AppCard>();
        private IList<AppState> _states = new List<AppState>();
        private AppCard _menuCard;
        private bool _loading;
        /// <summary>Simge / sürüm yüklemesinin kuşağı: liste yenilenince eski yükleme sonuçları atılır.</summary>
        private volatile int _metaGeneration;
        /// <summary>Süren yüklemeler: uygulama kimliği → iptal anahtarı.</summary>
        private readonly Dictionary<string, CancellationTokenSource> _installs = new Dictionary<string, CancellationTokenSource>();
        /// <summary>Hangar'ın yeni sürüm denetimi (G6).</summary>
        private UpdateWatcher _updates;
        private readonly ToolStripMenuItem _updateItem = new ToolStripMenuItem();
        private readonly ToolStripSeparator _updateSep = new ToolStripSeparator();

        /// <summary>Bildirim alanı simgesi (G7): X'e basınca Hangar buraya iner, çalışmaya devam eder.</summary>
        private readonly NotifyIcon _tray = new NotifyIcon();
        private readonly ContextMenuStrip _trayMenu = new ContextMenuStrip();
        /// <summary>Gerçek çıkış (simge menüsü / Menü → Hangar'dan çık / güncelleme); false iken X yalnız gizler.</summary>
        private bool _exiting;
        /// <summary>Balona tıklanınca ne yapılacağı (Hangar güncellemesi ya da uygulama güncellemeleri).</summary>
        private Action _balloonAction;

        /// <summary>Uygulama güncellemeleri (G8): son denetimin sonucu, "Sonra" denenler ve günlük denetim.</summary>
        private List<AppUpdateInfo> _appUpdates = new List<AppUpdateInfo>();
        private readonly Dictionary<string, DateTime> _snoozedUtc = new Dictionary<string, DateTime>();
        private List<AppUpdateInfo> _pendingNotice;
        private DateTime _lastAppCheckUtc = DateTime.MinValue;
        private bool _checkingApps;
        /// <summary>Kurulumlar sekmesi (G12): kartlar, kategori başlıkları, klasör, süren almalar.</summary>
        private readonly List<SetupCard> _setupCards = new List<SetupCard>();
        private readonly List<Label> _setupHeaders = new List<Label>();
        private readonly Dictionary<string, CancellationTokenSource> _setupCopies = new Dictionary<string, CancellationTokenSource>();
        private readonly ContextMenuStrip _setupMenu = new ContextMenuStrip();
        private SetupCard _setupMenuCard;
        private string _setupRoot;
        private string _setupError;
        private bool _setupScanning;
        private volatile int _setupGeneration;

        /// <summary>Taşınabilir paket (G10): sorulmayı bekleyen paket ve elle mi seçildiği.</summary>
        private string _pendingPackage;
        private bool _pendingPackageManual;
        private readonly System.Windows.Forms.Timer _daily = new System.Windows.Forms.Timer { Interval = 10 * 60 * 1000 };

        /// <summary>İkinci kez açılan Hangar'ın, açık olana "pencereni göster" iletisi (G7.4).</summary>
        public static readonly int ShowRequestMessage = RegisterWindowMessage("Hangar-pencereyi-goster");
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int RegisterWindowMessage(string name);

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
            _search = new SearchBox("Ara (Ctrl+F)") { Width = 380 };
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
            Theme.ApplyScrollBars(_side);
            _running.Location = new Point(20, 0);
            _running.FrontRequested += (s, e) => ShowResult(_launcher.BringToFront(e.App, e.ProcessId));
            _running.CloseRequested += (s, e) => CloseApp(e.App, e.ProcessId);
            _side.Controls.Add(_running);
            _side.Resize += (s, e) => LayoutSide();

            _tabs.Location = new Point(0, 0);
            _tabs.SelectedIndex = _settings.SelectedTab;
            _tabs.SelectedIndexChanged += (s, e) =>
            {
                _settings.SelectedTab = _tabs.SelectedIndex;
                UpdateTabTexts();
                ApplyFilter();
                _cards.AutoScrollPosition = Point.Empty;
            };
            _subtitle.AutoSize = true;
            _subtitle.Location = new Point(2, 50);
            _filter.SelectedIndexChanged += (s, e) => ApplyFilter();
            _titleArea.Dock = DockStyle.Top;
            _titleArea.Height = 92;
            _titleArea.Controls.Add(_tabs);
            _titleArea.Controls.Add(_subtitle);
            _titleArea.Controls.Add(_filter);
            _titleArea.Resize += (s, e) => _filter.Location = new Point(Math.Max(0, _titleArea.Width - _filter.Width - 16), 8);
            UpdateTabTexts();

            _banner.Dock = DockStyle.Top;
            _banner.AutoSize = false;
            _banner.Height = 0;
            _banner.Padding = new Padding(12, 8, 12, 8);
            _banner.Cursor = Cursors.Hand;
            _banner.Click += (s, e) => ShowProblems();

            _cards.Dock = DockStyle.Fill;
            _cards.AutoScroll = true;
            Theme.ApplyScrollBars(_cards);   // kaydırma çubuğu temaya uyar (beyaz kalmaz)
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
            _poll.Tick += (s, e) =>
            {
                if (_pendingNotice != null) TryShowAppNotice();
                if (_pendingPackage != null) TryOfferPackage();
                if (Visible && WindowState != FormWindowState.Minimized) RefreshState();
            };
            _daily.Tick += (s, e) => { if (DateTime.UtcNow - _lastAppCheckUtc >= UpdateWatcher.Interval) LoadCatalog(true); };
            BuildTray();
            BuildSetupMenu();
            _cards.Resize += (s, e) =>
            {
                foreach (Label h in _setupHeaders) h.Width = Math.Max(200, _cards.ClientSize.Width - 40);
            };

            Theme.Changed += OnThemeChanged;
            ApplyTheme();
        }

        // ---------- Açılış / kapanış ----------

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Application.AddMessageFilter(this);
            Theme.ApplyTitleBar(this);   // en üstteki pencere çerçevesi de temaya uysun (G4.6)
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LoadCatalog(true);
            _poll.Start();
            _daily.Start();
            StartUpdates();
        }

        // ---------- Bildirim alanı (G7) ----------

        private void BuildTray()
        {
            _tray.Icon = Icon ?? SystemIcons.Application;
            _tray.Text = AppInfo.Name;
            _trayMenu.Renderer = new ThemedMenuRenderer();
            var open = new ToolStripMenuItem("Hangar'ı aç", null, (s, e) => ShowFromTray());
            open.Font = new Font(_trayMenu.Font, FontStyle.Bold);
            _trayMenu.Items.Add(open);
            _trayMenu.Items.Add("Güncellemeleri denetle", null, (s, e) => { ShowFromTray(); CheckAllUpdates(); });
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add("Hangar'dan çık", null, (s, e) => ExitHangar());
            _tray.ContextMenuStrip = _trayMenu;
            _tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };
            _tray.BalloonTipClicked += (s, e) =>
            {
                Action a = _balloonAction;
                _balloonAction = null;
                ShowFromTray();
                if (a != null) a();
            };
            _tray.BalloonTipClosed += (s, e) => _balloonAction = null;
            _tray.Visible = true;
        }

        /// <summary>X: Hangar kapanmaz, bildirim alanına iner; açık uygulamaları ve güncellemeleri izlemeyi sürdürür.</summary>
        private void HideToTray()
        {
            SaveBounds();
            Hide();
            if (!_settings.TrayHintShown)
            {
                _settings.TrayHintShown = true;
                SaveSettings();
                ShowBalloon("Hangar arka planda çalışıyor",
                    "Açmak için simgeye tıklayın; tamamen kapatmak için simgeye sağ tıklayıp \"Hangar'dan çık\"ı seçin.", false, null);
            }
        }

        /// <summary>Pencereyi bildirim alanından (ya da küçültülmüşse) geri getirip öne alır.</summary>
        private void ShowFromTray()
        {
            if (IsDisposed) return;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = _settings.Maximized ? FormWindowState.Maximized : FormWindowState.Normal;
            base.Activate();
            BringToFront();
            RefreshState();
        }

        private void ShowBalloon(string title, string text, bool warning, Action onClick)
        {
            _balloonAction = onClick;
            _tray.BalloonTipTitle = title;
            _tray.BalloonTipText = text;
            _tray.BalloonTipIcon = warning ? ToolTipIcon.Warning : ToolTipIcon.Info;
            _tray.ShowBalloonTip(10000);
        }

        /// <summary>Hangar'ı tamamen kapatır (yükleme sürüyorsa sorar; vazgeçilirse açık kalır).</summary>
        private void ExitHangar()
        {
            if (!Visible && (_installs.Count > 0 || _setupCopies.Count > 0)) ShowFromTray();
            _exiting = true;
            Close();
            if (!IsDisposed && Visible) _exiting = false;   // kullanıcı vazgeçti
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == ShowRequestMessage && ShowRequestMessage != 0)
            {
                ShowFromTray();
                return;
            }
            base.WndProc(ref m);
        }

        /// <summary>Menü → Güncellemeleri denetle: önce Hangar, sonra yüklü uygulamalar (sonuç her durumda söylenir).</summary>
        private async void CheckAllUpdates()
        {
            if (_updates != null) await _updates.CheckAsync(false, true);
            if (IsDisposed || AppUpdater.RestartAfterExit) return;
            CheckAppUpdates(true);
        }

        // ---------- Kurulumlar (G12) ----------

        private void BuildSetupMenu()
        {
            _setupMenu.Renderer = new ThemedMenuRenderer();
            var take = new ToolStripMenuItem("Bilgisayara al", null, (s, e) => { if (_setupMenuCard != null) DownloadSetup(_setupMenuCard); });
            var start = new ToolStripMenuItem("Kurulumu başlat", null, (s, e) => { if (_setupMenuCard != null) StartSetup(_setupMenuCard); });
            var local = new ToolStripMenuItem("Bilgisayardaki yerini aç", null, (s, e) => { if (_setupMenuCard != null) OpenInExplorer(SetupStore.LocalPath(_setupMenuCard.Item, SetupStore.RootFor(_settings))); });
            var source = new ToolStripMenuItem("Ortak klasördeki yerini aç", null, (s, e) => { if (_setupMenuCard != null) OpenInExplorer(_setupMenuCard.Item.SourcePath); });
            var copy = new ToolStripMenuItem("Ortak klasördeki yolu kopyala", null, (s, e) =>
            {
                if (_setupMenuCard == null) return;
                try { Clipboard.SetText(_setupMenuCard.Item.SourcePath); _toast.ShowMessage("Yol kopyalandı", false); } catch { }
            });
            var sep = new ToolStripSeparator();
            var delete = new ToolStripMenuItem("Bilgisayardaki kopyayı sil", null, (s, e) => { if (_setupMenuCard != null) DeleteSetup(_setupMenuCard); });
            _setupMenu.Items.AddRange(new ToolStripItem[] { take, start, local, source, copy, sep, delete });
            _setupMenu.Opening += (s, e) =>
            {
                _setupMenuCard = _setupMenu.SourceControl as SetupCard;
                if (_setupMenuCard == null) { e.Cancel = true; return; }
                bool have = _setupMenuCard.Downloaded, busy = _setupMenuCard.Busy;
                take.Text = have ? "Yeniden al" : "Bilgisayara al";
                take.Enabled = !busy;
                start.Visible = have;
                start.Enabled = !busy;
                local.Visible = have;
                sep.Visible = delete.Visible = have;
                delete.Enabled = !busy;
            };
        }

        private static void OpenInExplorer(string path)
        {
            try
            {
                if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception ex) { ErrorText.LogTechnical("klasör açılamadı: " + path, ex); }
        }

        /// <summary>
        /// Kurulumlar klasörünü arka planda tarar ve kartları kurar (liste her okunduğunda). Kurulum alınırken kartlar
        /// yenilenmez (ilerleme kaybolmasın). Sonra boyutlar ve exe / msi simgeleri arka planda doldurulur.
        /// </summary>
        private async void ScanSetupsAsync()
        {
            if (_setupScanning || _setupCopies.Count > 0) return;
            _setupScanning = true;
            int gen = ++_setupGeneration;
            string root = SetupCatalog.FolderFor(_catalog.SetupFolder, _settings.CatalogPath);
            List<SetupItem> items = null;
            string error = null;
            try
            {
                await Task.Run(() =>
                {
                    if (root == null) { error = "Kurulumlar klasörü ayarlanmamış (apps.json'da \"kurulumKlasoru\")."; return; }
                    string host = AppUpdater.UncHost(root);
                    if (host != null && !AppUpdateCheck.Reachable(host)) { error = "Kurulumlar klasörüne ulaşılamadı (" + root + ")."; return; }
                    try
                    {
                        if (!Directory.Exists(root)) { error = "Kurulumlar klasörü yok ya da açılamıyor (" + root + ")."; return; }
                        items = SetupCatalog.Scan(root);
                    }
                    catch (Exception ex)
                    {
                        ErrorText.LogTechnical("kurulumlar okunamadı: " + root, ex);
                        error = "Kurulumlar okunamadı (" + root + "); ayrıntı hatalar.log'da.";
                    }
                });
            }
            finally { _setupScanning = false; }
            if (IsDisposed || gen != _setupGeneration) return;
            _setupRoot = root;
            _setupError = error;
            RebuildSetupCards(items ?? new List<SetupItem>());
            if (items != null && items.Count > 0) LoadSetupMetaAsync(gen);
        }

        private void RebuildSetupCards(List<SetupItem> items)
        {
            string localRoot = SetupStore.RootFor(_settings);
            _cards.SuspendLayout();
            foreach (SetupCard c in _setupCards) { _cards.Controls.Remove(c); c.Dispose(); }
            foreach (Label h in _setupHeaders) { _cards.Controls.Remove(h); h.Dispose(); }
            _setupCards.Clear();
            _setupHeaders.Clear();
            string category = null;
            foreach (SetupItem item in items)
            {
                if (item.Category != category)
                {
                    category = item.Category;
                    var h = new Label
                    {
                        Text = category, Font = Theme.CardTitle, ForeColor = Theme.Muted, AutoSize = false, Height = 34,
                        TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(2, 4, 0, 8), UseMnemonic = false, Tag = category,
                        Width = Math.Max(200, _cards.ClientSize.Width - 40),
                    };
                    _setupHeaders.Add(h);
                    _cards.Controls.Add(h);
                    _cards.SetFlowBreak(h, true);
                }
                var card = new SetupCard(item) { ContextMenuStrip = _setupMenu };
                card.Downloaded = SetupStore.IsDownloaded(item, localRoot);
                card.ActionRequested += (s, e) => OnSetupAction((SetupCard)s);
                _setupCards.Add(card);
                _cards.Controls.Add(card);
            }
            ReorderSetupControls();
            _cards.ResumeLayout(true);
            UpdateTabTexts();
            UpdateStatusText();
            ApplyFilter();
        }

        /// <summary>Kurulum kartları ve başlıkları uygulama kartlarından sonra, kendi sıralarında durur.</summary>
        private void ReorderSetupControls()
        {
            int i = _cards.Controls.Count - (_setupCards.Count + _setupHeaders.Count);
            int k = 0;
            string category = null;
            foreach (SetupCard c in _setupCards)
            {
                if (c.Item.Category != category)
                {
                    category = c.Item.Category;
                    Label h = _setupHeaders.FirstOrDefault(x => (string)x.Tag == category);
                    if (h != null) _cards.Controls.SetChildIndex(h, i + k++);
                }
                _cards.Controls.SetChildIndex(c, i + k++);
            }
        }

        /// <summary>Boyutlar (ağdan, kurulum klasörlerinin tamamı) ve tek dosyalı exe / msi kurulumların simgeleri.</summary>
        private void LoadSetupMetaAsync(int gen)
        {
            List<SetupCard> cards = _setupCards.ToList();
            Task.Run(() =>
            {
                foreach (SetupCard card in cards)
                {
                    if (gen != _setupGeneration) return;
                    SetupItem item = card.Item;
                    item.Size = SetupStore.SourceSize(item);
                    Image icon = null;
                    string ext = Path.GetExtension(item.SourcePath).ToLowerInvariant();
                    if (!item.IsFolder && ext == ".exe") icon = AppIcons.FromExe(item.SourcePath, 48);
                    try
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (card.IsDisposed) { if (icon != null) icon.Dispose(); return; }
                            card.SizeKnown();
                            if (icon != null) card.Icon = icon;
                        }));
                    }
                    catch (InvalidOperationException) { return; }   // pencere kapandı
                }
            });
        }

        private void ApplySetupFilter()
        {
            foreach (AppCard c in _cardById.Values) c.Visible = false;
            string q = TextFold.Fold(_search.Box.Text.Trim());
            var visibleCategories = new HashSet<string>();
            _cards.SuspendLayout();
            foreach (SetupCard c in _setupCards)
            {
                SetupItem it = c.Item;
                bool show = q.Length == 0 || TextFold.Fold(it.Name).Contains(q) || TextFold.Fold(it.Category).Contains(q) ||
                            (it.Description != null && TextFold.Fold(it.Description).Contains(q));
                c.Visible = show;
                if (show) visibleCategories.Add(it.Category);
            }
            foreach (Label h in _setupHeaders)
            {
                h.Visible = visibleCategories.Contains((string)h.Tag);
                h.Width = Math.Max(200, _cards.ClientSize.Width - 40);
            }
            if (_setupError != null) _empty.Text = _setupError;
            else if (_setupCards.Count == 0)
                _empty.Text = _setupScanning ? "Kurulumlar okunuyor…" : "Kurulumlar klasöründe kurulum yok (" + (_setupRoot ?? "?") + "). Kategori klasörlerinin içine kurulum klasörleri ya da dosyaları konur.";
            else _empty.Text = "Aramaya uyan kurulum yok.";
            _empty.Visible = visibleCategories.Count == 0;
            _cards.ResumeLayout(true);
        }

        private void OnSetupAction(SetupCard card)
        {
            CancellationTokenSource cts;
            if (_setupCopies.TryGetValue(card.Item.Id, out cts)) { cts.Cancel(); return; }
            if (card.Downloaded) StartSetup(card);
            else DownloadSetup(card);
        }

        private async void DownloadSetup(SetupCard card)
        {
            SetupItem item = card.Item;
            if (_setupCopies.ContainsKey(item.Id)) return;
            string root = SetupStore.RootFor(_settings);
            var cts = new CancellationTokenSource();
            _setupCopies[item.Id] = cts;
            card.Busy = true;
            int last = -1;
            var progress = new Progress<int>(p => { if (!card.IsDisposed) card.Percent = p; });
            InstallResult r;
            try
            {
                r = await Task.Run(() => SetupStore.Download(item, root, p =>
                {
                    if (p.Percent == last) return;
                    last = p.Percent;
                    ((IProgress<int>)progress).Report(p.Percent);
                }, cts.Token));
            }
            finally
            {
                _setupCopies.Remove(item.Id);
                cts.Dispose();
            }
            if (IsDisposed || card.IsDisposed) return;
            card.Busy = false;
            card.Downloaded = SetupStore.IsDownloaded(item, root);
            _toast.ShowMessage(r.Message + (r.Ok ? " · " + SetupStore.LocalPath(item, root) : ""), !r.Ok && !r.Cancelled);
        }

        private void StartSetup(SetupCard card)
        {
            InstallResult r = SetupStore.Start(card.Item, SetupStore.RootFor(_settings));
            _toast.ShowMessage(r.Message, !r.Ok && !r.Cancelled);
        }

        private void DeleteSetup(SetupCard card)
        {
            string path = SetupStore.LocalPath(card.Item, SetupStore.RootFor(_settings));
            if (!ThemedDialog.Confirm(this, card.Item.Name + " bilgisayardan silinsin mi?",
                "Bilgisayarınıza alınan kopya silinir: " + path + Environment.NewLine + Environment.NewLine +
                "Kurduğunuz program etkilenmez; ortak klasördeki kurulum da yerinde durur.", "Sil", "Vazgeç", true)) return;
            InstallResult r = SetupStore.Delete(card.Item, SetupStore.RootFor(_settings));
            card.Downloaded = SetupStore.IsDownloaded(card.Item, SetupStore.RootFor(_settings));
            _toast.ShowMessage(r.Message, !r.Ok);
        }

        // ---------- Taşınabilir paket (G10) ----------

        private void ExportPackage()
        {
            List<AppEntry> installed = _apps.Where(a => a.Kind == AppKind.Desktop && a.IsManaged && AppInstaller.IsInstalled(a)).ToList();
            if (installed.Count == 0)
            {
                ThemedDialog.Info(this, "Pakete aktar", "Bu bilgisayarda yüklü uygulama yok.",
                    "Pakete yalnız bu bilgisayara yüklenmiş uygulamalar konabilir. Önce Uygulamalar sekmesinden Yükle ile alın.");
                return;
            }
            using (var d = new PackageExportDialog(installed))
            {
                d.ShowDialog(this);
                if (d.Result != null && d.Result.Ok) _toast.ShowMessage(d.Result.Message, false);
            }
        }

        /// <summary>Menü → Paketten yükle: klasör seçilir (paketin kendisi ya da içinde Hangar-paketi olan yer).</summary>
        private void ChoosePackage()
        {
            string folder;
            using (var fb = new FolderBrowserDialog { Description = "Paketi seçin: \"" + AppPackage.FolderName + "\" klasörü ya da onu içeren yer (ör. USB bellek).", ShowNewFolderButton = false })
            {
                if (fb.ShowDialog(this) != DialogResult.OK) return;
                folder = fb.SelectedPath;
            }
            string pkg = AppPackage.FindIn(folder);
            if (pkg == null)
            {
                ThemedDialog.Info(this, "Paketten yükle", "Bu klasörde Hangar paketi yok.",
                    "Paket, içinde " + AppPackage.FileName + " bulunan \"" + AppPackage.FolderName + "\" klasörüdür. Bağlı bir bilgisayarda Menü → Yüklü uygulamaları pakete aktar ile oluşturulur.");
                return;
            }
            _pendingPackage = pkg;
            _pendingPackageManual = true;
            TryOfferPackage();
        }

        /// <summary>
        /// Paketteki yeni / daha yeni uygulamaları sorar ve yükler. Başka pencere açıkken ya da yükleme sürerken bekler.
        /// Açılışta "Şimdi değil" denen aynı paket bir daha sorulmaz (menüden seçilirse sorulur).
        /// </summary>
        private async void TryOfferPackage()
        {
            string folder = _pendingPackage;
            if (folder == null || IsDisposed) return;
            if (_installs.Count > 0 || Application.OpenForms.Cast<Form>().Any(f => f != this && f.Visible)) return;
            bool manual = _pendingPackageManual;
            _pendingPackage = null;
            CatalogLoadResult pkg = null;
            List<PackageOffer> offers = null;
            await Task.Run(() =>
            {
                pkg = AppPackage.Read(folder, LocalPaths.InstallRoot);
                if (pkg.Error == null) offers = AppPackage.Offers(pkg.Apps);
            });
            if (IsDisposed) return;
            if (pkg.Error != null) { _toast.ShowMessage(pkg.Error, true); return; }
            if (offers.Count == 0)
            {
                if (manual) _toast.ShowMessage("Paketteki uygulamalar bu bilgisayarda zaten yüklü ve güncel", false);
                return;
            }
            string sig = AppPackage.Signature(offers);
            if (!manual && sig == _settings.DeclinedPackage) return;
            if (!Visible || WindowState == FormWindowState.Minimized) ShowFromTray();

            var sb = new StringBuilder();
            foreach (PackageOffer o in offers) sb.AppendLine("•  " + o.App.Name + "   " + o.Text);
            sb.AppendLine();
            sb.Append("Uygulamalar bu bilgisayara kopyalanır; güncellenenlerin şimdiki sürümü yedeklenir. Paketin yeri: " + folder);
            var open = offers.Where(o => o.IsUpdate && _launcher.FindInstances(o.App).Count > 0).ToList();
            if (open.Count > 0)
                sb.Append(Environment.NewLine + Environment.NewLine + "Açık olduğu için atlanacak: " + string.Join(", ", open.Select(o => o.App.Name)) + ".");
            string heading = "Bu pakette " + offers.Count + " uygulama " + (offers.All(o => o.IsUpdate) ? "güncellemesi" : "") + " var";
            if (!ThemedDialog.Confirm(this, heading.Replace("  ", " "), sb.ToString(), "Yükle", "Şimdi değil", false))
            {
                _settings.DeclinedPackage = sig;
                SaveSettings();
                return;
            }
            List<PackageOffer> todo = offers.Where(o => !open.Contains(o)).ToList();
            List<InstallResult> results;
            using (var d = new PackageImportDialog(todo))
            {
                d.ShowDialog(this);
                results = d.Results;
            }
            try { AppPackage.MergeIntoCache(LocalPaths.CatalogCache, pkg.Apps); }
            catch (Exception ex) { ErrorText.LogTechnical("paket yerel listeye eklenemedi", ex); }
            int ok = results.Count(r => r.Ok);
            InstallResult bad = results.FirstOrDefault(r => !r.Ok && !r.Cancelled);
            if (bad != null) _toast.ShowMessage(ok + " / " + todo.Count + " uygulama yüklendi. " + bad.Message, true);
            else _toast.ShowMessage(ok == todo.Count ? "Paketten " + ok + " uygulama yüklendi" : "Paketten yükleme durduruldu (" + ok + " / " + todo.Count + ")", false);
            LoadCatalog(true);
        }

        // ---------- Uygulama güncellemeleri (G8) ----------

        /// <summary>
        /// Yüklü uygulamaların ortak klasörde daha yeni sürümü var mı (arka planda); kartlara "güncelleme var" yazılır.
        /// Yeni bulunan için bildirim: Hangar arka plandaysa pencere öne gelir ve uyarı gösterilir. manual: menüden
        /// istendi — "Sonra" denenler de gösterilir, hiç yoksa söylenir.
        /// </summary>
        private async void CheckAppUpdates(bool manual)
        {
            if (_checkingApps) return;
            _checkingApps = true;
            try
            {
                List<AppEntry> apps = _apps.ToList();
                int busy = 0;
                List<AppUpdateInfo> found = await Task.Run(() => AppUpdateCheck.CheckAll(apps, null, out busy));
                _lastAppCheckUtc = DateTime.UtcNow;
                // Yeni sürümü şu an ortak klasöre kopyalanan uygulama varsa 10 dakika sonra yeniden bakılır (G11.2)
                if (busy > 0) _lastAppCheckUtc = DateTime.UtcNow - UpdateWatcher.Interval + ShareSafety.RetryAfter;
                if (IsDisposed) return;
                _appUpdates = found;
                ApplyUpdatesToCards();
                List<AppUpdateInfo> notify = manual ? found
                    : AppUpdateCheck.ToNotify(found, _settings.DeclinedUpdates, _snoozedUtc, DateTime.UtcNow);
                if (notify.Count > 0) { _pendingNotice = notify; TryShowAppNotice(); }
                else if (manual && busy > 0) _toast.ShowMessage("Bir uygulamanın " + ShareSafety.BusyMessage, false);
                else if (manual) _toast.ShowMessage("Yüklü uygulamalar güncel", false);
            }
            catch (Exception ex) { ErrorText.LogTechnical("uygulama güncellemeleri denetlenemedi", ex); }
            finally { _checkingApps = false; }
        }

        private void ApplyUpdatesToCards()
        {
            foreach (AppCard card in _cardById.Values)
                card.PendingUpdate = _appUpdates.FirstOrDefault(u => u.App.Id == card.App.Id);
        }

        private AppUpdateInfo UpdateFor(AppEntry app)
        {
            return _appUpdates.FirstOrDefault(u => u.App.Id == app.Id);
        }

        /// <summary>
        /// Güncelleme uyarısını gösterir; başka bir pencere (ör. Hangar güncellemesi) açıksa ya da yükleme sürüyorsa
        /// sonraya bırakır (2 sn'lik yoklamada yeniden denenir).
        /// </summary>
        private void TryShowAppNotice()
        {
            List<AppUpdateInfo> notice = _pendingNotice;
            if (notice == null || IsDisposed) return;
            if (_installs.Count > 0 || Application.OpenForms.Cast<Form>().Any(f => f != this && f.Visible)) return;
            _pendingNotice = null;
            // Güncel listede hâlâ duranlar
            notice = notice.Where(n => _appUpdates.Any(u => u.Key == n.Key)).ToList();
            if (notice.Count == 0) return;
            if (!Visible || WindowState == FormWindowState.Minimized) ShowFromTray();

            foreach (AppUpdateInfo u in notice) _snoozedUtc[u.Key] = DateTime.UtcNow;   // "Sonra": 24 saat sonra yeniden
            var open = notice.Where(u => _launcher.FindInstances(CurrentEntry(u)).Count > 0).ToList();
            string heading = notice.Count == 1 ? notice[0].App.Name + " için güncelleme var"
                                               : notice.Count + " uygulama için güncelleme var";
            var sb = new StringBuilder();
            foreach (AppUpdateInfo u in notice) sb.AppendLine("•  " + u.App.Name + "   " + u.Text);
            sb.AppendLine();
            sb.Append("Güncellemeden önce şimdiki sürüm yedeklenir; yeni sürümde sorun olursa kartın menüsünden " +
                      "\"Önceki sürüme dön\" ile geri dönebilirsiniz.");
            if (open.Count > 0)
                sb.Append(Environment.NewLine + Environment.NewLine + "Açık olduğu için şimdi güncellenemeyecek: " +
                          string.Join(", ", open.Select(u => u.App.Name)) + ". Kapattıktan sonra kartın menüsünden güncelleyin.");
            if (!ThemedDialog.Confirm(this, heading, sb.ToString(), "Güncelle", "Sonra", false)) return;
            UpdateApps(notice.Where(u => !open.Contains(u)).ToList());
        }

        /// <summary>Uygulamaların güncel listedeki kaydı (liste yenilendiyse eski nesne değil).</summary>
        private AppEntry CurrentEntry(AppUpdateInfo u)
        {
            return _apps.FirstOrDefault(a => a.Id == u.App.Id) ?? u.App;
        }

        private async void UpdateApps(List<AppUpdateInfo> list)
        {
            // Hepsi bitince güncellenenlerin notları sırayla gösterilir (araya pencere girmesin)
            var done = new List<KeyValuePair<AppEntry, string>>();
            foreach (AppUpdateInfo u in list)
            {
                AppCard card;
                if (IsDisposed) return;
                if (!_cardById.TryGetValue(u.App.Id, out card)) continue;
                string previous = card.VersionText != null ? "v" + card.VersionText : null;
                if (await InstallAsync(card, true)) done.Add(new KeyValuePair<AppEntry, string>(card.App, previous));
            }
            foreach (KeyValuePair<AppEntry, string> d in done) ShowAppNotes(d.Key, false, WhatsNewDialog.Mode.AfterUpdate, d.Value);
        }

        /// <summary>Önceki sürüme dön (G8.3): yedekteki sürüm yerine konur; ortaktaki bu sürüm için yeniden haber verilmez.</summary>
        private async void RestorePrevious(AppCard card)
        {
            AppEntry app = card.App;
            if (_launcher.FindInstances(app).Count > 0)
            {
                _toast.ShowMessage(app.Name + " açık; önceki sürüme dönmeden önce kapatın", true);
                return;
            }
            string label = AppInstaller.BackupLabel(app);
            if (label == null) return;
            if (!ThemedDialog.Confirm(this, app.Name + " önceki sürüme (" + label + ") dönsün mü?",
                "Şimdiki sürüm yedeğe alınır; istediğinizde aynı menüden yeniden ona geçebilirsiniz. Ortak klasördeki bu " +
                "sürüm için bir daha uyarı gösterilmez (kartta \"güncelleme var\" yazmaya devam eder); daha yeni bir sürüm " +
                "gelince yeniden haber verilir.", "Önceki sürüme dön", "Vazgeç", false)) return;
            InstallResult r = AppInstaller.RestorePrevious(app);
            _toast.ShowMessage(r.Message, !r.Ok);
            if (!r.Ok) return;
            AppUpdateInfo now = await Task.Run(() => AppUpdateCheck.Check(app));
            if (IsDisposed) return;
            _appUpdates.RemoveAll(x => x.App.Id == app.Id);
            if (now != null)
            {
                _appUpdates.Add(now);
                if (!_settings.DeclinedUpdates.Contains(now.Key)) { _settings.DeclinedUpdates.Add(now.Key); SaveSettings(); }
            }
            ApplyUpdatesToCards();
            RefreshState();
            LoadMetaAsync(new[] { app }, false);
        }

        // ---------- Hangar'ın kendini güncellemesi (G6) ----------

        /// <summary>
        /// Güncellemeden sonraki ilk açılışta "Bu sürümde neler yeni" bir kez gösterilir; kapanınca (ya da gösterilmezse
        /// hemen) ortak klasörde yeni Hangar sürümü aranır. Hangar açık kaldıkça günde bir kez yeniden bakılır.
        /// </summary>
        private void StartUpdates()
        {
            _updates = new UpdateWatcher(this, () => AppUpdater.FolderFor(_settings), ExitHangar);
            _updates.Changed += RefreshUpdateNotice;
            // Arka plandaki Hangar yeni sürümünü günlük denetimde bulursa bildirim verir (G7.3)
            _updates.Found += c =>
            {
                if (Visible && WindowState != FormWindowState.Minimized) return;   // açık pencerede menüdeki nokta yeter
                ShowBalloon("Hangar " + AppUpdater.Short(c.Version) + " hazır",
                    "Güncellemek için tıklayın. Kullandığınız sürüm: " + AppUpdater.Short(AppUpdater.CurrentVersion) + ".", false,
                    () => _updates.OfferAvailable());
            };

            bool usedBefore = File.Exists(_settingsPath);
            bool show = ReleaseNotes.ShouldShow(_settings.LastSeenVersion, AppInfo.Version, usedBefore);
            Version previous = ReleaseNotes.ParseVersion(_settings.LastSeenVersion);
            if (_settings.LastSeenVersion != AppInfo.Version)
            {
                _settings.LastSeenVersion = AppInfo.Version;
                SaveSettings();
            }
            // Hangar bir paketin içinden açıldıysa (bağlantısız bilgisayar) paketteki uygulamalar sorulur (G10.2)
            string here = AppPackage.FindIn(AppDomain.CurrentDomain.BaseDirectory);
            if (here != null) { _pendingPackage = here; _pendingPackageManual = false; }
            if (!show) { _updates.Start(); return; }
            var w = new System.Windows.Forms.Timer { Interval = 500 };
            w.Tick += (s, a) =>
            {
                w.Stop();
                w.Dispose();
                if (IsDisposed) return;
                ShowWhatsNew(previous, WhatsNewDialog.Mode.AfterUpdate);
                if (!IsDisposed) _updates.Start();
            };
            w.Start();
        }

        /// <summary>Yeni sürüm bulunduysa menü düğmesinde nokta ve menünün başında "Yeni sürüm var" satırı.</summary>
        private void RefreshUpdateNotice()
        {
            UpdateCandidate a = _updates != null ? _updates.Available : null;
            _menuButton.Badge = a != null;
            _updateItem.Visible = a != null;
            _updateSep.Visible = a != null;
            if (a != null) _updateItem.Text = "Yeni sürüm var — Hangar " + AppUpdater.Short(a.Version) + "'e güncelle…";
            _tips.SetToolTip(_menuButton, a != null ? "Menü · yeni Hangar sürümü var" : "Menü");
        }

        private void ShowWhatsNew(Version previous, WhatsNewDialog.Mode mode)
        {
            try
            {
                using (var d = new WhatsNewDialog(ReleaseNotes.LoadEmbedded(), previous, mode)) d.ShowDialog(this);
            }
            catch (Exception ex) { ErrorText.LogTechnical("sürüm notları", ex); }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // X: bildirim alanına iner (G7.1). Windows kapanırken, Görev Yöneticisi'nde ya da "Hangar'dan çık"ta gerçekten kapanır.
            if (!_exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            if (_installs.Count > 0 || _setupCopies.Count > 0)
            {
                if (!ThemedDialog.Confirm(this, "Kopyalama sürüyor", "Süren yükleme / kurulum alma iptal edilip Hangar kapatılsın mı?", "İptal et ve kapat", "Vazgeç", true))
                { e.Cancel = true; return; }
                foreach (CancellationTokenSource c in _installs.Values) c.Cancel();
                foreach (CancellationTokenSource c in _setupCopies.Values) c.Cancel();
            }
            _poll.Stop();
            _daily.Stop();
            if (Visible) SaveBounds();
            _tray.Visible = false;
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Theme.Changed -= OnThemeChanged;
                Application.RemoveMessageFilter(this);
                _poll.Dispose();
                _daily.Dispose();
                _tray.Dispose();
                _trayMenu.Dispose();
                if (_updates != null) _updates.Dispose();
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
            if (keyData == (Keys.Control | Keys.Tab) || keyData == (Keys.Control | Keys.Shift | Keys.Tab))
            {
                int n = 3;
                bool back = (keyData & Keys.Shift) == Keys.Shift;
                _tabs.SelectedIndex = (_tabs.SelectedIndex + (back ? n - 1 : 1)) % n;
                return true;
            }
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

        /// <summary>
        /// Ana listeyi (sanal makinedeki apps.json) arka planda okur; ulaşılamazsa yerel kopyayı kullanır (G5.2) ve kartları
        /// kurar. Ağ klasörü cevap vermediğinde Windows uzun süre bekleyebilir; arayüz bu sırada donmaz.
        /// </summary>
        private async void LoadCatalog(bool quiet)
        {
            if (_loading) return;
            _loading = true;
            string remote = _settings.CatalogPath;
            _status.InfoText = "Uygulama listesi okunuyor: " + remote;
            _status.Invalidate();
            try
            {
                CatalogLoadResult r = await Task.Run(() => AppCatalogStore.LoadWithFallback(remote, LocalPaths.CatalogCache, LocalPaths.InstallRoot));
                if (IsDisposed) return;
                _catalog = r;
                _apps = r.Apps;
                AppIcons.Clear();
                BuildCards();
                UpdateBanner();
                RefreshState();
                CheckAppUpdates(false);
                ScanSetupsAsync();
                if (!quiet)
                {
                    if (r.Error != null) _toast.ShowMessage("Uygulama listesi okunamadı", true);
                    else if (r.FromCache) _toast.ShowMessage("Ortak klasöre ulaşılamadı; yerel kopya kullanılıyor", true);
                    else _toast.ShowMessage("Uygulama listesi yenilendi (" + _apps.Count + " uygulama)", false);
                }
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("uygulama listesi yüklenemedi", ex);
            }
            finally
            {
                _loading = false;
            }
        }

        private void UpdateStatusText()
        {
            int installed = _states.Count(x => x.App.Kind == AppKind.Desktop && x.App.IsManaged && x.Installed);
            int managed = _apps.Count(x => x.IsManaged);
            string source = _catalog.FromCache
                ? "Liste: yerel kopya (" + (_catalog.CacheTime == DateTime.MinValue ? "?" : _catalog.CacheTime.ToString("dd.MM.yyyy HH:mm")) + ")"
                : "Liste: " + (_catalog.Path ?? _settings.CatalogPath);
            int web = _apps.Count(x => x.Kind == AppKind.Web);
            _status.InfoText = (_apps.Count - web) + " uygulama" + (managed > 0 ? " · " + installed + " yüklü" : "") +
                               (web > 0 ? " · " + web + " web" : "") + (_setupCards.Count > 0 ? " · " + _setupCards.Count + " kurulum" : "") +
                               " · " + source;
            _status.Invalidate();
        }

        private void BuildCards()
        {
            _cards.SuspendLayout();
            foreach (AppCard c in _cardById.Values) { _cards.Controls.Remove(c); c.Dispose(); }
            _cardById.Clear();
            _cards.Controls.Remove(_empty);
            foreach (AppEntry app in _apps)
            {
                var card = new AppCard(app, AppIcons.Cached(app));
                card.ActivateRequested += (s, e) => OnCardAction((AppCard)s);
                card.UpdateRequested += async (s, e) => await UpdateAppAsync((AppCard)s);
                card.NotesRequested += (s, e) => ShowAppNotes(((AppCard)s).App, false, WhatsNewDialog.Mode.Menu, null);
                card.ContextMenuStrip = _cardMenu;
                _tips.SetToolTip(card, app.Kind == AppKind.Web ? app.Url : app.Path);
                _cardById[app.Id] = card;
                _cards.Controls.Add(card);
            }
            _cards.Controls.Add(_empty);
            foreach (Label h in _setupHeaders) _cards.Controls.Add(h);   // kurulum kartları yerinde kalır (G12)
            foreach (SetupCard c in _setupCards) _cards.Controls.Add(c);
            ReorderSetupControls();
            _cards.ResumeLayout(true);
            ApplyUpdatesToCards();
            UpdateTabTexts();
            LoadMetaAsync(_apps, true);
        }

        /// <summary>
        /// Simgeleri ve sürümleri arka planda exe'lerden okur (yüklü değilse ortak klasördeki exe'den; G4.7, G4.8) ve her
        /// uygulama bitince kartına koyar. Ağ yavaşsa arayüz beklemez.
        /// </summary>
        private void LoadMetaAsync(IList<AppEntry> apps, bool wholeList)
        {
            // Bütün liste yeniden yüklenirken önceki yükleme bırakılır; tek uygulamanınki (yükleme sonrası) süreni bozmaz
            int gen = wholeList ? ++_metaGeneration : _metaGeneration;
            List<AppEntry> list = apps.ToList();
            Task.Run(() =>
            {
                foreach (AppEntry app in list)
                {
                    if (gen != _metaGeneration) return;
                    Image icon = AppIcons.LoadFull(app);
                    string version = AppVersions.ForApp(app);
                    bool notes = AppInstaller.IsInstalled(app) && AppNotes.LocalPath(app) != null;
                    AppEntry a = app;
                    try
                    {
                        if (IsDisposed || !IsHandleCreated) return;
                        BeginInvoke((Action)(() =>
                        {
                            if (gen != _metaGeneration) return;
                            AppCard card;
                            if (_cardById.TryGetValue(a.Id, out card) && card.App == a)
                            {
                                if (icon != null) card.AppIcon = icon;
                                card.VersionText = version;
                                card.HasNotes = notes;
                            }
                            _running.Invalidate(true);
                        }));
                    }
                    catch (InvalidOperationException) { return; }   // pencere kapandı
                }
            });
        }

        /// <summary>
        /// Fare tekerleği bir kartın açıklamasının üzerindeyse ve açıklama sığmıyorsa onu kaydırır (G4.9); değilse ileti
        /// olağan yoluna gider (uygulama listesi kayar). Tekerlek iletisi Windows'ta odaktaki denetime gittiği için
        /// imlecin altındaki kart burada bulunur.
        /// </summary>
        public bool PreFilterMessage(ref Message m)
        {
            const int WM_MOUSEWHEEL = 0x020A;
            if (m.Msg != WM_MOUSEWHEEL) return false;
            long lp = m.LParam.ToInt64();
            var screen = new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
            int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
            Control c = Control.FromChildHandle(WindowFromPoint(screen));
            while (c != null && !(c is AppCard)) c = c.Parent;
            var card = c as AppCard;
            if (card == null || card.FindForm() != this) return false;
            return card.HandleWheel(delta, card.PointToClient(screen));
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point point);

        private void UpdateBanner()
        {
            if (_catalog.Error != null)
            {
                _banner.Text = _catalog.Error + "   Ağ bağlantısını kontrol edip F5'e basın.";
                _banner.ForeColor = Theme.Bad;
                _banner.BackColor = Theme.BadBg;
                _banner.Height = 40;
            }
            else if (_catalog.FromCache)
            {
                _banner.Text = "Ortak klasöre ulaşılamadı; son alınan liste gösteriliyor. Yüklü uygulamalar açılabilir, yeni yükleme yapılamaz. (F5: yeniden dene)";
                _banner.ForeColor = Theme.Warn;
                _banner.BackColor = Theme.WarnBg;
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
            if (_catalog.Error == null && !_catalog.FromCache && _catalog.Problems.Count == 0) return;
            var lines = new List<string>();
            if (_catalog.Error != null) lines.Add(_catalog.Error);
            if (_catalog.FromCache && _catalog.RemoteError != null) lines.Add(_catalog.RemoteError);
            lines.AddRange(_catalog.Problems.Select(p => "• " + p));
            string text = string.Join(Environment.NewLine, lines);
            ThemedDialog.Info(this, AppInfo.Name + " — uygulama listesi", "Uygulama listesi", text + Environment.NewLine + Environment.NewLine + "Dosya: " + _catalog.Path);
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
                    items.Add(new RunningItem { App = s.App, Instance = s.Instances[i], Icon = AppIcons.Peek(s.App), Number = n > 1 ? n - i : 0 });
                }
            }
            _running.SetItems(items);
            LayoutSide();
            UpdateStatusText();

            // Başlatılıp bulunamayan uygulama: teşhis islemler.log'a yazıldı, kullanıcıya bir kez söylenir (G3.6)
            IList<string> unseen = _launcher.CheckPendingLaunches(DateTime.UtcNow);
            if (unseen.Count > 0)
                _toast.ShowMessage(unseen[0].Split(':')[0] + " açıldı ama Hangar çalışan sürecini bulamadı; ayrıntı logs\\islemler.log'da", true);
        }

        private AppTab CurrentTab { get { return (AppTab)_tabs.SelectedIndex; } }

        /// <summary>Sekmeye göre alt başlık ve süzgeç (Tarayıcı ve Kurulumlar'da Tümü / Yüklü / Açık yok).</summary>
        private void UpdateTabTexts()
        {
            AppTab tab = CurrentTab;
            if (tab == AppTab.Browser) _subtitle.Text = "Karta tıklayınca adres varsayılan tarayıcınızda açılır.";
            else if (tab == AppTab.Setups)
                _subtitle.Text = "Kurulum dosyalarını bilgisayarınıza alıp kurun. Alınanlar: " + SetupStore.RootFor(_settings);
            else _subtitle.Text = "Bu bilgisayarda olmayan uygulamayı Yükle ile alın; kapalı olanı açın, açık olanı öne getirin.";
            _filter.Visible = tab == AppTab.Apps;
            _tabs.SetCount(0, _apps.Count(a => AppFilter.TabOf(a) == AppTab.Apps));
            _tabs.SetCount(1, _apps.Count(a => AppFilter.TabOf(a) == AppTab.Browser));
            _tabs.SetCount(2, _setupCards.Count);
        }

        private void ApplyFilter()
        {
            AppTab tab = CurrentTab;
            if (tab == AppTab.Setups) { ApplySetupFilter(); return; }
            foreach (SetupCard c in _setupCards) c.Visible = false;
            foreach (Label h in _setupHeaders) h.Visible = false;
            string q = _search.Box.Text;
            IList<AppState> visible = AppFilter.Apply(_states, q, (AppFilterKind)_filter.SelectedIndex, tab);
            var ids = new HashSet<string>(visible.Select(s => s.App.Id));
            _cards.SuspendLayout();
            foreach (KeyValuePair<string, AppCard> kv in _cardById) kv.Value.Visible = ids.Contains(kv.Key);
            bool browser = tab == AppTab.Browser;
            if (_apps.Count == 0) _empty.Text = _catalog.Error != null ? "Uygulama listesi okunamadı." : "Uygulama listesi boş.";
            else if (q.Trim().Length > 0)
            {
                // Bu sekmede yok ama öbüründe varsa söylenir
                AppTab other = browser ? AppTab.Apps : AppTab.Browser;
                int there = AppFilter.Apply(_states, q, AppFilterKind.All, other).Count;
                _empty.Text = there > 0 ? "Bu sekmede aramaya uyan yok; " + (browser ? "Uygulamalar" : "Tarayıcı") + " sekmesinde " + there + " sonuç var (Ctrl+Tab)."
                                        : "Aramaya uyan uygulama yok.";
            }
            else if (browser) _empty.Text = "Listede tarayıcıda açılacak web uygulaması yok. apps.json'a \"tur\": \"web\" ve \"adres\" ile eklenir.";
            else if (!_apps.Any(a => AppFilter.TabOf(a) == AppTab.Apps)) _empty.Text = "Listede masaüstü uygulaması yok.";
            else _empty.Text = _filter.SelectedIndex == 1 ? "Bu bilgisayarda yüklü uygulama yok. Tümü'nden bir uygulamayı Yükle ile alın." : "Şu an açık uygulama yok.";
            _empty.Visible = ids.Count == 0;
            _cards.ResumeLayout(true);
        }

        // ---------- İşlemler ----------

        /// <summary>Kart düğmesi / çift tık: yükleniyorsa iptal, yüklü değilse yükle, değilse aç / öne getir.</summary>
        private void OnCardAction(AppCard card)
        {
            CancellationTokenSource running;
            if (_installs.TryGetValue(card.App.Id, out running)) { running.Cancel(); return; }
            AppState st = card.State;
            if (st != null && !st.Installed) { Install(card); return; }
            Activate(card.App);
        }

        private void Activate(AppEntry app)
        {
            LaunchResult r = _launcher.Activate(app);
            AppCard card;
            if (r.Outcome == LaunchOutcome.NotInstalled && _cardById.TryGetValue(app.Id, out card)) { Install(card); return; }
            ShowResult(r);
        }

        /// <summary>Uygulama klasörünü arka planda yerele kopyalar (G5.1); kartta ilerleme gösterilir, düğme İptal olur.</summary>
        private async void Install(AppCard card)
        {
            await InstallAsync(card, false);
        }

        /// <param name="update">Güncelleme (G8.2): şimdiki sürüm yedeklenir (önceki sürüme dönülebilir).</param>
        private async Task<bool> InstallAsync(AppCard card, bool update)
        {
            AppEntry app = card.App;
            if (_installs.ContainsKey(app.Id)) return false;
            if (_launcher.FindInstances(app).Count > 0)
            {
                _toast.ShowMessage(app.Name + (update ? " açıkken güncellenemez; önce kapatın" : " açıkken yeniden yüklenemez; önce kapatın"), true);
                return false;
            }
            var cts = new CancellationTokenSource();
            _installs[app.Id] = cts;
            card.Installing = true;
            IProgress<int> ui = new Progress<int>(pct => { if (!card.IsDisposed) card.Percent = pct; });
            int last = -1;
            Action<InstallProgress> report = p => { int pct = p.Percent; if (pct != last) { last = pct; ui.Report(pct); } };
            InstallResult r;
            try
            {
                r = await Task.Run(() => AppInstaller.Install(app, report, cts.Token, update));
            }
            finally
            {
                _installs.Remove(app.Id);
                cts.Dispose();
                if (!card.IsDisposed) card.Installing = false;
            }
            if (IsDisposed) return false;
            _toast.ShowMessage(r.Message, !r.Ok && !r.Cancelled);
            RefreshState();
            if (r.Ok)
            {
                LoadMetaAsync(new[] { app }, false);   // yerel exe'nin sürümü, simgesi ve notları
                _appUpdates.RemoveAll(x => x.App.Id == app.Id);
                if (_settings.DeclinedUpdates.RemoveAll(k => k.StartsWith(app.Id + "|", StringComparison.Ordinal)) > 0) SaveSettings();
                ApplyUpdatesToCards();
            }
            return r.Ok;
        }

        /// <summary>Tek uygulamayı günceller; başarıyla bitince yeni sürümün notları kendiliğinden açılır (G8.4).</summary>
        private async Task UpdateAppAsync(AppCard card)
        {
            string previous = card.VersionText != null ? "v" + card.VersionText : null;
            if (await InstallAsync(card, true)) ShowAppNotes(card.App, false, WhatsNewDialog.Mode.AfterUpdate, previous);
        }

        /// <summary>
        /// Uygulamanın sürüm notlarını gösterir (G8.4). remote: ortak klasördeki yeni sürümün notları (güncellemeden önce);
        /// değilse yüklü sürümünkü. Güncellemeden sonra notu olmayan uygulamada sessizce geçilir.
        /// </summary>
        private void ShowAppNotes(AppEntry app, bool remote, WhatsNewDialog.Mode mode, string previous)
        {
            if (IsDisposed) return;
            string path = remote ? AppNotes.RemotePath(app) : AppNotes.LocalPath(app);
            if (path == null)
            {
                if (mode != WhatsNewDialog.Mode.AfterUpdate)
                    _toast.ShowMessage(app.Name + (remote ? " yeni sürümü için" : " için") + " sürüm notu bulunamadı", false);
                return;
            }
            string exeVersion = AppVersions.Read(remote ? app.SourceExe : app.Path);
            ReleaseNotes notes = AppNotes.Load(app, path, exeVersion);
            if (notes == null)
            {
                _toast.ShowMessage(app.Name + " sürüm notları okunamadı; ayrıntı hatalar.log'da", true);
                return;
            }
            string version = notes.Version ?? exeVersion;
            string hint = mode == WhatsNewDialog.Mode.AfterUpdate ? "Bu notlara sonra kartındaki \"Sürüm notları\" ile de ulaşabilirsiniz." : null;
            try
            {
                using (var d = new WhatsNewDialog(app.Name, notes, version != null ? "v" + version.TrimStart('v') : null,
                                                  previous, mode, null, hint))
                    d.ShowDialog(this);
            }
            catch (Exception ex) { ErrorText.LogTechnical("sürüm notları gösterilemedi: " + app.Name, ex); }
        }

        private void Uninstall(AppEntry app)
        {
            if (_launcher.FindInstances(app).Count > 0)
            {
                _toast.ShowMessage(app.Name + " açık; kaldırmadan önce kapatın", true);
                return;
            }
            if (!ThemedDialog.Confirm(this, app.Name + " bu bilgisayardan kaldırılsın mı?",
                "Yalnız bu bilgisayardaki kopya silinir; uygulamanın ayarları ve ortak klasördeki asıl dosyalar kalır. " +
                "İstediğiniz zaman yeniden yükleyebilirsiniz.", "Kaldır", "Vazgeç", true)) return;
            InstallResult r = AppInstaller.Uninstall(app);
            _toast.ShowMessage(r.Message, !r.Ok);
            RefreshState();
            if (r.Ok) LoadMetaAsync(new[] { app }, false);   // sürüm ortak klasördekine döner, notlar bağlantısı kalkar
        }

        private void ShowResult(LaunchResult r)
        {
            _toast.ShowMessage(r.Message, r.IsError);
            RefreshState();
        }

        private void CloseApp(AppEntry app, int processId)
        {
            if (!ThemedDialog.Confirm(this, app.Name + " kapatılsın mı?",
                "Uygulamaya \"kapat\" isteği gönderilir; kaydedilmemiş bir iş varsa uygulama size soracaktır.", "Kapat", "Vazgeç", true)) return;
            ShowResult(_launcher.RequestClose(app, processId));
        }

        private void BuildMenus()
        {
            _menu.Renderer = new ThemedMenuRenderer();
            _updateItem.Visible = false;
            _updateSep.Visible = false;
            _updateItem.Font = new Font(_menu.Font, FontStyle.Bold);
            _updateItem.Click += (s, e) => { if (_updates != null) _updates.OfferAvailable(); };
            _menu.Items.Add(_updateItem);
            _menu.Items.Add(_updateSep);
            _menu.Items.Add("Uygulama listesini yenile (F5)", null, (s, e) => LoadCatalog(false));
            _menu.Items.Add("Ortak klasörü aç", null, (s, e) => OpenFolder(SafeDir(_settings.CatalogPath), null));
            _menu.Items.Add("Yüklü uygulamaların klasörünü aç", null, (s, e) => OpenFolder(LocalPaths.InstallRoot, null));
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("Kayıt klasörünü aç (logs)", null, (s, e) => OpenFolder(ErrorText.LogFolder, null));
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("Güncellemeleri denetle", null, (s, e) => CheckAllUpdates());
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("Yüklü uygulamaları pakete aktar…", null, (s, e) => ExportPackage());
            _menu.Items.Add("Paketten yükle…", null, (s, e) => ChoosePackage());
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("Sürüm notları", null, (s, e) => ShowWhatsNew(null, WhatsNewDialog.Mode.Menu));
            _menu.Items.Add("Hakkında", null, (s, e) => ShowAbout());
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("Hangar'dan çık", null, (s, e) => ExitHangar());

            _cardMenu.Renderer = new ThemedMenuRenderer();
            var open = new ToolStripMenuItem("Aç / öne getir", null, (s, e) => { if (_menuCard != null) Activate(_menuCard.App); });
            var install = new ToolStripMenuItem("Yükle", null, (s, e) => { if (_menuCard != null) Install(_menuCard); });
            var newWin = new ToolStripMenuItem("Yeni pencere aç", null, (s, e) => { if (_menuCard != null) ShowResult(_launcher.StartNew(_menuCard.App)); });
            var shortcut = new ToolStripMenuItem("Masaüstüne kısayol koy", null, (s, e) =>
            {
                if (_menuCard == null) return;
                InstallResult r = AppInstaller.CreateDesktopShortcut(_menuCard.App);
                _toast.ShowMessage(r.Message, !r.Ok);
            });
            var location = new ToolStripMenuItem("Dosya konumunu aç", null, (s, e) => { if (_menuCard != null) OpenFolder(Path.GetDirectoryName(_menuCard.App.Path), _menuCard.App.Path); });
            var copyUrl = new ToolStripMenuItem("Adresi kopyala", null, (s, e) => { if (_menuCard != null) { Clipboard.SetText(_menuCard.App.Url); _toast.ShowMessage("Adres kopyalandı", false); } });
            var updateApp = new ToolStripMenuItem("Güncelle", null, async (s, e) => { if (_menuCard != null) await UpdateAppAsync(_menuCard); });
            var notesItem = new ToolStripMenuItem("Sürüm notları", null, (s, e) => { if (_menuCard != null) ShowAppNotes(_menuCard.App, false, WhatsNewDialog.Mode.Menu, null); });
            var newNotes = new ToolStripMenuItem("Yeni sürümün notları", null, (s, e) => { if (_menuCard != null) ShowAppNotes(_menuCard.App, true, WhatsNewDialog.Mode.Preview, null); });
            var restore = new ToolStripMenuItem("Önceki sürüme dön", null, (s, e) => { if (_menuCard != null) RestorePrevious(_menuCard); });
            var uninstallSep = new ToolStripSeparator();
            var uninstall = new ToolStripMenuItem("Bu bilgisayardan kaldır", null, (s, e) => { if (_menuCard != null) Uninstall(_menuCard.App); });
            _cardMenu.Items.AddRange(new ToolStripItem[] { open, install, updateApp, newNotes, restore, notesItem, newWin, shortcut, location, copyUrl, uninstallSep, uninstall });
            _cardMenu.Opening += (s, e) =>
            {
                _menuCard = _cardMenu.SourceControl as AppCard;
                if (_menuCard == null) { e.Cancel = true; return; }
                AppEntry a = _menuCard.App;
                AppState st = _menuCard.State;
                bool desktop = a.Kind == AppKind.Desktop;
                bool installed = st == null || st.Installed;
                bool busy = _installs.ContainsKey(a.Id);
                open.Visible = installed;
                open.Enabled = !busy;
                install.Visible = desktop && a.IsManaged && !installed;
                install.Enabled = !busy;
                newWin.Visible = desktop && installed && a.MaxInstances > 1;
                newWin.Enabled = st == null || st.CanOpenAnother;
                shortcut.Visible = desktop && installed;
                location.Visible = desktop && installed;
                copyUrl.Visible = !desktop;
                uninstallSep.Visible = uninstall.Visible = desktop && a.IsManaged && installed;
                AppUpdateInfo up = UpdateFor(a);
                updateApp.Visible = up != null && installed;
                updateApp.Enabled = !busy;
                if (up != null) updateApp.Text = "Güncelle (" + up.Text + ")";
                newNotes.Visible = up != null && installed;
                if (up != null) newNotes.Text = "Yeni sürümün notları" + (up.ByDate || up.RemoteVersion == null ? "" : " (v" + up.RemoteVersion + ")");
                notesItem.Visible = _menuCard.HasNotes && installed;
                string prev = desktop && a.IsManaged && installed ? AppInstaller.BackupLabel(a) : null;
                restore.Visible = prev != null;
                restore.Enabled = !busy;
                if (prev != null) restore.Text = "Önceki sürüme dön (" + prev + ")";
                uninstall.Enabled = !busy;
            };
        }

        private static string SafeDir(string path)
        {
            try { return Path.GetDirectoryName(path); }
            catch { return path; }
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
            ThemedDialog.Info(this, "Hakkında", AppInfo.Name + " v" + AppInfo.Version + " — " + AppInfo.Tagline,
                "Şirket içi uygulamaları tek yerden açar." + Environment.NewLine + Environment.NewLine +
                "Ana uygulama listesi: " + _settings.CatalogPath + Environment.NewLine +
                "Yüklenen uygulamalar: " + LocalPaths.InstallRoot + Environment.NewLine +
                "Hangar güncellemeleri: " + (AppUpdater.FolderFor(_settings).Length > 0 ? AppUpdater.FolderFor(_settings) : "kapalı") + Environment.NewLine +
                "Ayarlar: " + _settingsPath + Environment.NewLine +
                "Kayıtlar: " + ErrorText.LogFolder + Environment.NewLine + Environment.NewLine + AppInfo.Copyright);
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
            _tabs.Invalidate();
            foreach (Label h in _setupHeaders) h.ForeColor = Theme.Muted;
            _subtitle.ForeColor = Theme.Muted;
            _empty.ForeColor = Theme.Muted;
            _header.BackColor = Theme.Panel;
            _search.ApplyTheme();
            bool dark = Theme.Mode == ThemeMode.Dark;
            _themeButton.Icon = dark ? IconKind.Sun : IconKind.Moon;
            _themeButton.Label = dark ? "Açık temaya geç" : "Koyu temaya geç";
            _tips.SetToolTip(_themeButton, _themeButton.Label);
            UpdateBanner();
            Theme.ApplyTitleBar(this);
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
