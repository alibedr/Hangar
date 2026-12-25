using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Hangar
{
    /// <summary>Paketteki bir uygulama için yapılacak iş (G10.2): yeni yükleme ya da daha yeni sürümle güncelleme.</summary>
    public sealed class PackageOffer
    {
        public AppEntry App;
        public bool IsUpdate;
        /// <summary>Kullanıcıya: "v1.14 (yeni)", "v1.13 → v1.14".</summary>
        public string Text;
    }

    /// <summary>
    /// Bağlantısız bilgisayarlar için taşınabilir paket (G10). Bağlı bilgisayarda seçilen yüklü uygulamalar Hangar.exe ile
    /// birlikte bir klasöre kopyalanır:
    /// <code>
    /// Hangar-paketi\
    ///     Hangar.exe, SurumNotlari.md
    ///     hangar-paket.json          ← apps.json biçiminde; klasor: "Uygulamalar\&lt;kimlik&gt;"
    ///     Uygulamalar\&lt;kimlik&gt;\...  ← bu bilgisayardaki yüklü kopya (kullanılan sürüm)
    ///     BENIOKU.txt
    /// </code>
    /// Bağlantısız bilgisayarda paketteki Hangar açılınca (ya da Menü → Paketten yükle) paket okunur; yüklü olmayan ya da
    /// daha yeni olan uygulamalar sorulup yüklenir ve listeleri Hangar'ın yerel listesine eklenir (ortak klasöre
    /// ulaşılamadığında kartlar oradan gelir).
    /// </summary>
    public static class AppPackage
    {
        public const string FileName = "hangar-paket.json";
        public const string FolderName = "Hangar-paketi";
        public const string AppsFolder = "Uygulamalar";
        public const string ReadmeName = "BENIOKU.txt";

        // ---------- Boyut ----------

        /// <summary>Klasörün toplam boyutu (alt klasörlerle); okunamazsa -1.</summary>
        public static long FolderSize(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return -1;
                return Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("klasör boyutu okunamadı: " + dir, ex);
                return -1;
            }
        }

        /// <summary>1536 → "1,5 KB"; 734003200 → "700 MB".</summary>
        public static string FormatSize(long bytes)
        {
            if (bytes < 0) return "?";
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double v = bytes;
            int u = 0;
            while (v >= 1024 && u < units.Length - 1) { v /= 1024; u++; }
            string n = u == 0 || v >= 100 ? Math.Round(v).ToString("0") : v.ToString(v >= 10 ? "0" : "0.#");
            return n.Replace('.', ',') + " " + units[u];
        }

        // ---------- JSON ----------

        /// <summary>Uygulamanın kaydı; klasor: verilen değer (pakette göreli, yerel listede paketin tam yolu).</summary>
        internal static AppEntryJson ToJson(AppEntry app, string folder)
        {
            string wd = null;
            if (!string.IsNullOrEmpty(app.WorkingDirectory) && !string.IsNullOrEmpty(app.InstallFolder))
            {
                string root = app.InstallFolder.TrimEnd('\\') + "\\";
                if (app.WorkingDirectory.StartsWith(root, StringComparison.OrdinalIgnoreCase)) wd = app.WorkingDirectory.Substring(root.Length);
            }
            return new AppEntryJson
            {
                Id = app.Id,
                Name = app.Name,
                Description = string.IsNullOrEmpty(app.Description) ? null : app.Description,
                Arguments = string.IsNullOrEmpty(app.Arguments) ? null : app.Arguments,
                WorkingDirectory = wd,
                Roles = app.Roles != null && app.Roles.Count > 0 ? app.Roles.ToList() : null,
                MaxInstances = app.MaxInstances > 1 ? app.MaxInstances : 0,
                Folder = folder,
                Exe = app.ExeRelative,
                ProcessNames = app.ProcessNames != null && app.ProcessNames.Count > 0 ? app.ProcessNames.ToList() : null,
                Notes = app.NotesRelative != null && app.NotesRelative != ReleaseNotes.FileName ? app.NotesRelative : null,
            };
        }

        internal static string Serialize(AppCatalogJson file)
        {
            var ser = new DataContractJsonSerializer(typeof(AppCatalogJson));
            using (var ms = new MemoryStream())
            {
                using (var w = JsonReaderWriterFactory.CreateJsonWriter(ms, new UTF8Encoding(false), false, true, "  "))
                {
                    ser.WriteObject(w, file);
                    w.Flush();
                }
                return new UTF8Encoding(false).GetString(ms.ToArray()).Replace("\\/", "/");
            }
        }

        internal static AppCatalogJson Deserialize(string json)
        {
            var ser = new DataContractJsonSerializer(typeof(AppCatalogJson));
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes((json ?? "").TrimStart('\uFEFF'))))
                return ser.ReadObject(ms) as AppCatalogJson;
        }

        // ---------- Dışa aktarma ----------

        /// <summary>
        /// Paketi oluşturur: <c>&lt;hedef&gt;\Hangar-paketi</c>. Önce geçici klasöre yazılır, bitince eski paketin yerine
        /// konur (yarıda kalan paket eskisini bozmaz). Uygulamaların bu bilgisayardaki yüklü kopyaları alınır.
        /// </summary>
        public static InstallResult Export(IList<AppEntry> apps, string target, string hangarFolder,
                                           Action<InstallProgress> progress, CancellationToken cancel)
        {
            string final = Path.Combine(target, FolderName);
            string temp = Path.Combine(target, "." + FolderName + ".yaziliyor-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                var p = new InstallProgress();
                var sources = new List<KeyValuePair<string, string>>();   // kaynak dosya → hedef (göreli)
                foreach (string f in HangarFiles(hangarFolder))
                    sources.Add(new KeyValuePair<string, string>(f, Path.GetFileName(f)));
                foreach (AppEntry app in apps)
                {
                    if (!AppInstaller.IsInstalled(app)) throw new InvalidOperationException(app.Name + " bu bilgisayarda yüklü değil");
                    string root = app.InstallFolder.TrimEnd('\\') + "\\";
                    foreach (string f in Directory.GetFiles(app.InstallFolder, "*", SearchOption.AllDirectories))
                        sources.Add(new KeyValuePair<string, string>(f, Path.Combine(AppsFolder, app.Id, f.Substring(root.Length))));
                }
                p.TotalFiles = sources.Count;
                foreach (KeyValuePair<string, string> s in sources) p.TotalBytes += new FileInfo(s.Key).Length;
                CheckSpace(target, p.TotalBytes);
                if (progress != null) progress(p);

                Directory.CreateDirectory(temp);
                FileCopier.CopyAll(sources, temp, p, progress, cancel, false);

                var file = new AppCatalogJson { Apps = apps.Select(a => ToJson(a, AppsFolder + "\\" + a.Id)).ToList() };
                File.WriteAllText(Path.Combine(temp, FileName), Serialize(file), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(temp, ReadmeName), Readme(apps), new UTF8Encoding(true));

                if (Directory.Exists(final)) Directory.Delete(final, true);
                Directory.Move(temp, final);
                temp = null;
                string msg = "Paket oluşturuldu: " + apps.Count + " uygulama, " + FormatSize(p.TotalBytes) + " (" + final + ")";
                ActivityLog.Write("Paket", msg + ": " + string.Join(", ", apps.Select(a => a.Name)));
                return new InstallResult(true, msg);
            }
            catch (OperationCanceledException)
            {
                return new InstallResult(false, "Paket oluşturma iptal edildi") { Cancelled = true };
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("paket oluşturulamadı (" + final + ")", ex);
                string why = ex is InvalidOperationException || ex is PackageSpaceException ? ex.Message : AppInstaller.DescribeCopy(ex);
                return new InstallResult(false, "Paket oluşturulamadı: " + why);
            }
            finally
            {
                if (temp != null) { try { Directory.Delete(temp, true); } catch { } }
            }
        }

        private sealed class PackageSpaceException : Exception
        {
            public PackageSpaceException(string m) : base(m) { }
        }

        private static void CheckSpace(string target, long bytes)
        {
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(target));
                if (string.IsNullOrEmpty(root) || root.StartsWith(@"\\")) return;
                var d = new DriveInfo(root);
                if (d.IsReady && d.AvailableFreeSpace < bytes + 16 * 1024 * 1024)
                    throw new PackageSpaceException("hedefte yer yok (gereken " + FormatSize(bytes) + ", boş " + FormatSize(d.AvailableFreeSpace) + ")");
            }
            catch (PackageSpaceException) { throw; }
            catch (Exception ex) { ErrorText.LogTechnical("boş alan okunamadı: " + target, ex); }
        }

        /// <summary>Pakete konan Hangar dosyaları: çalışan Hangar.exe (+ .config) ve sürüm notları.</summary>
        internal static List<string> HangarFiles(string hangarFolder)
        {
            var list = new List<string>();
            foreach (string n in new[] { AppUpdater.ExeName, AppUpdater.ExeName + ".config", AppUpdater.NotesFileName })
            {
                string p = Path.Combine(hangarFolder, n);
                if (File.Exists(p)) list.Add(p);
            }
            return list;
        }

        private static string Readme(IList<AppEntry> apps)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Hangar taşınabilir paketi");
            sb.AppendLine("Oluşturulma: " + DateTime.Now.ToString("dd.MM.yyyy HH:mm") + " · Hangar " + AppInfo.Version);
            sb.AppendLine();
            sb.AppendLine("Ortak klasöre bağlantısı olmayan bir bilgisayarda kullanmak için:");
            sb.AppendLine("1. Bu klasörü (Hangar-paketi) o bilgisayara kopyalayın ya da USB bellekten açın.");
            sb.AppendLine("2. Klasördeki Hangar.exe'yi çalıştırın.");
            sb.AppendLine("3. \"Bu pakette N uygulama var\" sorusuna Yükle deyin.");
            sb.AppendLine();
            sb.AppendLine("Hangar zaten kuruluysa: Menü → Paketten yükle… ile bu klasörü seçin.");
            sb.AppendLine();
            sb.AppendLine("Paketteki uygulamalar:");
            foreach (AppEntry a in apps)
            {
                string v = AppVersions.Read(a.Path);
                sb.AppendLine("- " + a.Name + (v != null ? " v" + v : ""));
            }
            return sb.ToString();
        }

        // ---------- Paketten yükleme ----------

        /// <summary>Klasörde (ya da içindeki Hangar-paketi klasöründe) paket varsa paketin klasörü; yoksa null.</summary>
        public static string FindIn(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return null;
            try
            {
                if (File.Exists(Path.Combine(folder, FileName))) return folder;
                string inner = Path.Combine(folder, FolderName);
                if (File.Exists(Path.Combine(inner, FileName))) return inner;
            }
            catch { }
            return null;
        }

        /// <summary>Paketi okur (uygulamaların kaynak klasörü paketin içi olur).</summary>
        public static CatalogLoadResult Read(string packageFolder, string installRoot)
        {
            string text;
            try { text = File.ReadAllText(Path.Combine(packageFolder, FileName), Encoding.UTF8); }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("paket okunamadı: " + packageFolder, ex);
                return new CatalogLoadResult { Error = "Paket okunamadı (" + packageFolder + ")." };
            }
            CatalogLoadResult r = AppCatalogStore.Parse(text, packageFolder, installRoot);
            r.Path = Path.Combine(packageFolder, FileName);
            return r;
        }

        /// <summary>
        /// Paketteki uygulamalardan bu bilgisayarda yüklü olmayanlar ve paketteki daha yeni olanlar (uygulama
        /// güncellemesiyle aynı kural: sürüm, sürüm yoksa tarih). Pakette olmayan exe'li kayıt atlanır.
        /// </summary>
        public static List<PackageOffer> Offers(IEnumerable<AppEntry> packageApps)
        {
            var list = new List<PackageOffer>();
            foreach (AppEntry app in packageApps)
            {
                if (!app.IsManaged || !File.Exists(app.SourceExe)) continue;
                string pv = AppVersions.Read(app.SourceExe);
                if (!AppInstaller.IsInstalled(app))
                {
                    list.Add(new PackageOffer { App = app, Text = (pv != null ? "v" + pv + " " : "") + "(yeni)" });
                    continue;
                }
                AppUpdateInfo u = AppUpdateCheck.Check(app);
                if (u != null) list.Add(new PackageOffer { App = app, IsUpdate = true, Text = u.Text });
            }
            return list;
        }

        /// <summary>"Şimdi değil" denen paketi tanımak için: uygulamalar ve sürümleri / tarihleri.</summary>
        public static string Signature(IEnumerable<PackageOffer> offers)
        {
            return string.Join(";", offers.Select(o => o.App.Id + "=" + o.Text).OrderBy(x => x, StringComparer.Ordinal));
        }

        /// <summary>
        /// Paketin kayıtlarını Hangar'ın yerel listesine (%LOCALAPPDATA%\Hangar\apps.json) ekler; aynı kimlik varsa
        /// yerine koyar. Kaynak klasör paketin tam yolu olur. Ortak klasöre ulaşılamadığında kartlar bu listeden gelir;
        /// ortak klasöre ulaşılınca liste yine oradan okunur ve bu kopya yenilenir.
        /// </summary>
        public static void MergeIntoCache(string cachePath, IEnumerable<AppEntry> packageApps)
        {
            AppCatalogJson file = null;
            try { if (File.Exists(cachePath)) file = Deserialize(File.ReadAllText(cachePath, Encoding.UTF8)); }
            catch (Exception ex) { ErrorText.LogTechnical("yerel liste okunamadı; paketle yeniden yazılıyor", ex); }
            if (file == null || file.Apps == null) file = new AppCatalogJson { Apps = new List<AppEntryJson>() };
            foreach (AppEntry app in packageApps)
            {
                AppEntryJson j = ToJson(app, app.SourceFolder);
                int i = file.Apps.FindIndex(x => string.Equals(x.Id, app.Id, StringComparison.OrdinalIgnoreCase) ||
                                                  (x.Id == null && TextFold.Slug(x.Name ?? "") == app.Id));
                if (i >= 0) file.Apps[i] = j; else file.Apps.Add(j);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(cachePath));
            string tmp = cachePath + ".tmp";
            File.WriteAllText(tmp, Serialize(file), new UTF8Encoding(false));
            if (File.Exists(cachePath)) File.Delete(cachePath);
            File.Move(tmp, cachePath);
        }
    }

    /// <summary>Dosya listesini bir klasöre kopyalar (paket ve kurulumlar ortak kullanır): ilerleme, iptal, tarih korunur.</summary>
    internal static class FileCopier
    {
        /// <param name="sources">kaynak dosya → hedefe göre göreli yol</param>
        /// <param name="verify">kopyalanırken kaynak değişirse (biri yazıyor) <see cref="ShareBusyException"/></param>
        public static void CopyAll(IList<KeyValuePair<string, string>> sources, string destRoot, InstallProgress p,
                                   Action<InstallProgress> progress, CancellationToken cancel, bool verify)
        {
            var buffer = new byte[1024 * 1024];
            foreach (KeyValuePair<string, string> s in sources)
            {
                cancel.ThrowIfCancellationRequested();
                string dst = Path.Combine(destRoot, s.Value);
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                var before = new FileInfo(s.Key);
                long len = before.Length;
                DateTime time = before.LastWriteTimeUtc;
                using (var src = new FileStream(s.Key, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var o = new FileStream(dst, FileMode.CreateNew, FileAccess.Write))
                {
                    int n;
                    while ((n = src.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        cancel.ThrowIfCancellationRequested();
                        o.Write(buffer, 0, n);
                        p.DoneBytes += n;
                        if (progress != null) progress(p);
                    }
                }
                if (verify)
                {
                    var after = new FileInfo(s.Key);
                    if (after.Length != len || after.LastWriteTimeUtc != time || new FileInfo(dst).Length != len)
                        throw new ShareBusyException(s.Value);
                }
                File.SetLastWriteTimeUtc(dst, time);   // tarihe bakan güncelleme denetimi için
                p.DoneFiles++;
            }
        }
    }

    /// <summary>
    /// Menü → Yüklü uygulamaları pakete aktar (G10.1): yüklü uygulamalar onay kutularıyla, her birinin boyutu ve seçilenlerin
    /// toplamı; "Paketi oluştur…" hedef klasörü sorar ve kopyalar (ilerleme, iptal).
    /// </summary>
    internal sealed class PackageExportDialog : Form
    {
        private const int Pad = 24;
        private readonly List<AppEntry> _apps;
        private readonly Dictionary<string, long> _sizes = new Dictionary<string, long>();
        private readonly List<CheckBox> _checks = new List<CheckBox>();
        private readonly List<Label> _sizeLabels = new List<Label>();
        private readonly Label _total;
        private readonly Label _status;
        private readonly FlatButton _create;
        private readonly FlatButton _cancel;
        private readonly Panel _bar;
        private int _percent;
        private CancellationTokenSource _cts;

        public InstallResult Result { get; private set; }

        public PackageExportDialog(IList<AppEntry> installedApps)
        {
            _apps = installedApps.ToList();
            Text = "Pakete aktar  —  " + AppInfo.Name;
            Font = Theme.Body;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            int w = 560;

            var title = new Label { Text = "Yüklü uygulamaları pakete aktar", Font = Theme.CardTitle, AutoSize = true, Location = new Point(Pad, Pad), UseMnemonic = false };
            var sub = new Label
            {
                Text = "Ortak klasöre bağlantısı olmayan bir bilgisayarda kullanmak için seçtiğiniz uygulamalar Hangar'la birlikte " +
                       "bir klasöre (ör. USB bellek) kopyalanır. Yalnız ihtiyacınız olanları seçin.",
                ForeColor = Theme.Muted, AutoSize = false, Size = new Size(w - 2 * Pad, 40), Location = new Point(Pad, Pad + 30), UseMnemonic = false,
            };
            Controls.Add(title);
            Controls.Add(sub);

            var list = new Panel { Location = new Point(Pad, Pad + 80), Size = new Size(w - 2 * Pad, Math.Min(300, Math.Max(1, _apps.Count) * 36 + 8)), AutoScroll = true, BackColor = Theme.Card };
            Theme.ApplyScrollBars(list);
            int y = 4;
            foreach (AppEntry a in _apps)
            {
                string v = AppVersions.Read(a.Path);
                var cb = new CheckBox
                {
                    Text = a.Name + (v != null ? "   v" + v : ""), Checked = true, AutoSize = false, Size = new Size(list.Width - 140, 32),
                    Location = new Point(12, y), FlatStyle = FlatStyle.Flat, ForeColor = Theme.Text, BackColor = Theme.Card, UseMnemonic = false, Tag = a,
                };
                cb.FlatAppearance.BorderColor = Theme.LineStrong;
                cb.FlatAppearance.CheckedBackColor = Theme.AccentBg;
                cb.CheckedChanged += (s, e) => UpdateTotal();
                var size = new Label { Text = "hesaplanıyor…", ForeColor = Theme.Muted, AutoSize = false, Size = new Size(110, 32), Location = new Point(list.Width - 130, y), TextAlign = ContentAlignment.MiddleRight, BackColor = Theme.Card };
                list.Controls.Add(cb);
                list.Controls.Add(size);
                _checks.Add(cb);
                _sizeLabels.Add(size);
                y += 36;
            }
            if (_apps.Count == 0)
                list.Controls.Add(new Label { Text = "Bu bilgisayarda yüklü uygulama yok.", ForeColor = Theme.Muted, AutoSize = true, Location = new Point(12, 10) });
            Controls.Add(list);

            int by = list.Bottom + 14;
            _total = new Label { ForeColor = Theme.Text, Font = Theme.BodyBold, AutoSize = false, Size = new Size(w - 2 * Pad, 22), Location = new Point(Pad, by), UseMnemonic = false };
            _bar = new Panel { Location = new Point(Pad, by + 30), Size = new Size(w - 2 * Pad, 6), Visible = false, BackColor = Theme.Panel };
            _bar.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Theme.FillRounded(e.Graphics, Theme.Card2, new RectangleF(0, 0, _bar.Width - 1, 5), 2.5f);
                float fw = (_bar.Width - 1) * _percent / 100f;
                if (fw > 5) Theme.FillRounded(e.Graphics, Theme.Accent, new RectangleF(0, 0, fw, 5), 2.5f);
            };
            _status = new Label { ForeColor = Theme.Muted, Font = Theme.Small, AutoSize = false, Size = new Size(w - 2 * Pad, 36), Location = new Point(Pad, by + 42), UseMnemonic = false };
            Controls.Add(_total);
            Controls.Add(_bar);
            Controls.Add(_status);

            _create = new FlatButton("Paketi oluştur…", ButtonKind.Primary, IconKind.None) { Height = 38 };
            _create.SizeToContent();
            _cancel = new FlatButton("Vazgeç", ButtonKind.Secondary, IconKind.None) { Height = 38 };
            _cancel.SizeToContent();
            _cancel.Width = Math.Max(_cancel.Width, 100);
            int fy = by + 88;
            _create.Location = new Point(w - Pad - _create.Width, fy);
            _cancel.Location = new Point(_create.Left - 10 - _cancel.Width, fy);
            _create.Click += async (s, e) => await CreateAsync();
            _cancel.Click += (s, e) => { if (_cts != null) _cts.Cancel(); else Close(); };
            Controls.Add(_create);
            Controls.Add(_cancel);
            ClientSize = new Size(w, fy + 38 + Pad);
            UpdateTotal();
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape && _cts == null) Close(); };
            Shown += async (s, e) => await MeasureAsync();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBar(this);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_cts != null) e.Cancel = true;   // kopyalama sürerken: önce İptal
            base.OnFormClosing(e);
        }

        private async Task MeasureAsync()
        {
            for (int i = 0; i < _apps.Count; i++)
            {
                AppEntry a = _apps[i];
                long size = await Task.Run(() => AppPackage.FolderSize(a.InstallFolder));
                if (IsDisposed) return;
                _sizes[a.Id] = size;
                _sizeLabels[i].Text = AppPackage.FormatSize(size);
                UpdateTotal();
            }
        }

        private List<AppEntry> Selected
        {
            get { return _checks.Where(c => c.Checked).Select(c => (AppEntry)c.Tag).ToList(); }
        }

        private void UpdateTotal()
        {
            List<AppEntry> sel = Selected;
            bool measuring = sel.Any(a => !_sizes.ContainsKey(a.Id));
            long sum = sel.Where(a => _sizes.ContainsKey(a.Id)).Sum(a => Math.Max(0, _sizes[a.Id]));
            _total.Text = "Seçilen: " + sel.Count + " uygulama · " + (measuring ? "boyut hesaplanıyor…" : AppPackage.FormatSize(sum)) +
                          "  (Hangar dahil)";
            _create.Enabled = sel.Count > 0 && _cts == null;
        }

        private async Task CreateAsync()
        {
            List<AppEntry> sel = Selected;
            if (sel.Count == 0) return;
            string target;
            using (var fb = new FolderBrowserDialog
            {
                Description = "Paketin oluşturulacağı yeri seçin (ör. USB bellek). İçinde \"" + AppPackage.FolderName + "\" klasörü oluşturulur.",
                ShowNewFolderButton = true,
            })
            {
                if (fb.ShowDialog(this) != DialogResult.OK) return;
                target = fb.SelectedPath;
            }
            if (Directory.Exists(Path.Combine(target, AppPackage.FolderName)) &&
                !ThemedDialog.Confirm(this, "Bu yerde bir paket zaten var",
                    Path.Combine(target, AppPackage.FolderName) + " silinip yeni paket yazılsın mı?", "Üzerine yaz", "Vazgeç", true))
                return;

            _cts = new CancellationTokenSource();
            foreach (CheckBox c in _checks) c.Enabled = false;
            _create.Enabled = false;
            _cancel.Text = "İptal";
            _bar.Visible = true;
            _status.ForeColor = Theme.Muted;
            _status.Text = "Kopyalanıyor…";
            string hangarFolder = AppDomain.CurrentDomain.BaseDirectory;
            var progress = new Progress<InstallProgress>(p =>
            {
                _percent = p.Percent;
                _bar.Invalidate();
                _status.Text = "Kopyalanıyor… " + p.Percent + "%  (" + AppPackage.FormatSize(p.DoneBytes) + " / " + AppPackage.FormatSize(p.TotalBytes) + ")";
            });
            int last = -1;
            InstallResult r = await Task.Run(() => AppPackage.Export(sel, target, hangarFolder, p =>
            {
                if (p.Percent == last && p.DoneBytes < p.TotalBytes) return;   // arayüzü yormamak için yüzde değişince
                last = p.Percent;
                ((IProgress<InstallProgress>)progress).Report(new InstallProgress { DoneBytes = p.DoneBytes, TotalBytes = p.TotalBytes, DoneFiles = p.DoneFiles, TotalFiles = p.TotalFiles });
            }, _cts.Token));
            _cts.Dispose();
            _cts = null;
            if (IsDisposed) return;
            Result = r;
            _bar.Visible = false;
            if (r.Ok) { DialogResult = DialogResult.OK; Close(); return; }
            foreach (CheckBox c in _checks) c.Enabled = true;
            _cancel.Text = "Kapat";
            _status.ForeColor = r.Cancelled ? Theme.Muted : Theme.Bad;
            _status.Text = r.Message;
            UpdateTotal();
        }
    }

    /// <summary>Paketten yükleme ilerlemesi (G10.2): sırayla her uygulama; kapatılamaz, İptal ile durur.</summary>
    internal sealed class PackageImportDialog : Form
    {
        private readonly List<PackageOffer> _offers;
        private readonly Label _status;
        private readonly Panel _bar;
        private readonly FlatButton _cancel;
        private int _percent;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private bool _working;

        public readonly List<InstallResult> Results = new List<InstallResult>();

        public PackageImportDialog(List<PackageOffer> offers)
        {
            _offers = offers;
            Text = "Paketten yükleme  —  " + AppInfo.Name;
            Font = Theme.Body;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ControlBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            ClientSize = new Size(480, 170);
            Controls.Add(new Label { Text = "Paketten yükleniyor", Font = Theme.CardTitle, AutoSize = true, Location = new Point(24, 22) });
            _status = new Label { AutoSize = false, Size = new Size(432, 22), Location = new Point(24, 60), ForeColor = Theme.Muted, UseMnemonic = false };
            _bar = new Panel { Location = new Point(24, 90), Size = new Size(432, 6), BackColor = Theme.Panel };
            _bar.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Theme.FillRounded(e.Graphics, Theme.Card2, new RectangleF(0, 0, _bar.Width - 1, 5), 2.5f);
                float fw = (_bar.Width - 1) * _percent / 100f;
                if (fw > 5) Theme.FillRounded(e.Graphics, Theme.Accent, new RectangleF(0, 0, fw, 5), 2.5f);
            };
            _cancel = new FlatButton("İptal", ButtonKind.Secondary, IconKind.None) { Height = 36 };
            _cancel.SizeToContent();
            _cancel.Width = Math.Max(_cancel.Width, 100);
            _cancel.Location = new Point(456 - _cancel.Width, 116);
            _cancel.Click += (s, e) => _cts.Cancel();
            Controls.Add(_status);
            Controls.Add(_bar);
            Controls.Add(_cancel);
            Shown += async (s, e) => await RunAsync();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBar(this);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_working) e.Cancel = true;
            base.OnFormClosing(e);
        }

        private async Task RunAsync()
        {
            _working = true;
            for (int i = 0; i < _offers.Count && !_cts.IsCancellationRequested; i++)
            {
                PackageOffer o = _offers[i];
                _status.Text = o.App.Name + " " + (o.IsUpdate ? "güncelleniyor" : "yükleniyor") + " (" + (i + 1) + " / " + _offers.Count + ")";
                _percent = 0;
                _bar.Invalidate();
                int last = -1;
                var progress = new Progress<int>(p => { _percent = p; _bar.Invalidate(); });
                InstallResult r = await Task.Run(() => AppInstaller.Install(o.App, p =>
                {
                    if (p.Percent == last) return;
                    last = p.Percent;
                    ((IProgress<int>)progress).Report(p.Percent);
                }, _cts.Token, o.IsUpdate, false));
                Results.Add(r);
            }
            _working = false;
            _cts.Dispose();
            Close();
        }
    }
}
