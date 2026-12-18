using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Hangar
{
    /// <summary>Ortak klasörde bulunan, kullanılandan yeni Hangar sürümü (G6).</summary>
    public sealed class UpdateCandidate
    {
        public string Folder { get; set; }
        public Version Version { get; set; }
    }

    /// <summary>
    /// Hangar'ın kendini güncellemesi (G6; Vision'daki otomatik güncellemeyle aynı düşünce). Hangar kullanıcının
    /// bilgisayarındaki exe'den çalışır ve ortak Hangar klasörüne (varsayılan: ana uygulama listesinin klasörü,
    /// <c>\\18.210.6.81\Hangar\</c>) bakar. Oradaki Hangar.exe'nin (ya da "v1.2" gibi alt klasörlerdekilerin) dosya
    /// sürümü çalışan sürümden yeniyse kullanıcıya sorulur; "Güncelle" denirse:
    ///   1) yeni sürümün dosyaları Hangar'ın klasöründe geçici bir klasöre kopyalanır (ağdan okuma; burada bir sorun
    ///      çıkarsa Hangar'ın kendi dosyalarına dokunulmamıştır),
    ///   2) Hangar'ın yeni sürümde de bulunan dosyalarının adı ".eski" yapılır (Windows çalışan exe'nin adının
    ///      değiştirilmesine izin verir), yeni dosyalar yerlerine taşınır; bir adım başarısız olursa her şey geri alınır,
    ///   3) Hangar kapanıp yeni sürümle açılır; ilk açılışta "Bu sürümde neler yeni" penceresi gösterilir,
    ///   4) bir sonraki açılışta ".eski" dosyalar silinir.
    /// Yalnız klasördeki dosyalar alınır, alt klasörler alınmaz (Hangar tek exe'dir; ortak klasördeki uygulama
    /// klasörlerine ve ana listeye — apps.json — dokunulmaz). "logs" klasörüne dokunulmaz; ayarlar AppData'dadır.
    /// Klasöre ulaşılamazsa (ağ yok, sunucu kapalı) birkaç saniye içinde sessizce geçilir; ayrıntı hatalar.log'a.
    /// </summary>
    public static class AppUpdater
    {
        public const string ExeName = "Hangar.exe";
        public const string OldSuffix = ".eski";
        public const string StagingFolderName = "_guncelleme";
        public const string LogsFolderName = "logs";
        public const string NotesFileName = "SurumNotlari.md";

        /// <summary>Ortak klasörde bulunsa da Hangar'ın klasörüne kopyalanmayan dosyalar (ana liste).</summary>
        public static readonly string[] NeverCopied = { "apps.json" };

        /// <summary>Sunucuya ulaşılabiliyor mu sınaması (SMB, 445) için en fazla bekleme.</summary>
        public const int ReachTimeoutMs = 1500;
        /// <summary>Klasörü tarama için en fazla bekleme (ulaşılabilen ama yavaş paylaşım).</summary>
        public const int ScanTimeoutMs = 5000;

        private static readonly Regex VersionFolder = new Regex(@"^v(\d+(?:\.\d+){0,3})$", RegexOptions.IgnoreCase);

        /// <summary>
        /// Güncellemenin bakılacağı klasör: ayarlar.xml'de GuncellemeKlasoru yazıyorsa o, yoksa ana uygulama listesinin
        /// bulunduğu klasör (<c>\\18.210.6.81\Hangar\apps.json</c> → <c>\\18.210.6.81\Hangar\</c>). "-" yazılırsa güncelleme
        /// kapalıdır (boş döner).
        /// </summary>
        public static string FolderFor(AppSettings settings)
        {
            if (settings == null) return "";
            string f = settings.UpdateFolder;
            if (f != null && f.Trim() == "-") return "";
            if (!string.IsNullOrWhiteSpace(f)) return f.Trim();
            try
            {
                string dir = Path.GetDirectoryName(settings.CatalogPath ?? "");
                return string.IsNullOrEmpty(dir) ? "" : dir.TrimEnd('\\', '/') + "\\";
            }
            catch { return ""; }
        }

        /// <summary>Çalışan Hangar'ın sürümü (derleme özniteliği: 0.1 → 0.1.0.0).</summary>
        public static Version CurrentVersion
        {
            get { return Normalize(typeof(AppUpdater).Assembly.GetName().Version); }
        }

        /// <summary>Eksik parçaları 0 yapar (1.2 → 1.2.0.0) — karşılaştırma tutarlı olsun.</summary>
        public static Version Normalize(Version v)
        {
            if (v == null) return null;
            return new Version(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build), Math.Max(0, v.Revision));
        }

        /// <summary>Dosya sürümü metni ("1.2.0.0") → Version; okunamazsa null.</summary>
        public static Version ParseVersion(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string t = text.Trim();
            int sp = t.IndexOfAny(new[] { ' ', ',' });
            if (sp > 0) t = t.Substring(0, sp);
            Version v;
            if (!Version.TryParse(t, out v))
            {
                int n;
                if (!int.TryParse(t, out n)) return null;
                v = new Version(n, 0);
            }
            return Normalize(v);
        }

        /// <summary>Bir klasördeki Hangar.exe'nin dosya sürümü; exe yoksa ya da okunamazsa null.</summary>
        public static Version ReadExeVersion(string folder)
        {
            try
            {
                string exe = Path.Combine(folder, ExeName);
                if (!File.Exists(exe)) return null;
                return ParseVersion(FileVersionInfo.GetVersionInfo(exe).FileVersion);
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme: sürüm okunamadı " + folder, ex);
                return null;
            }
        }

        /// <summary>
        /// Güncelleme klasöründe çalışan sürümden yeni olan en yüksek sürüm; yoksa null. Klasörün kendisindeki Hangar.exe
        /// ile "v" ile başlayıp numarayla devam eden alt klasörlerdekilere bakılır ("v1.2_hazirlaniyor" gibi adlar atlanır);
        /// sürüm klasör adından değil exe'den okunur. Hiçbir zaman eski sürüme dönülmez.
        /// </summary>
        public static UpdateCandidate FindNewer(string root, Version current, Func<string, Version> readVersion = null)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return null;
            readVersion = readVersion ?? ReadExeVersion;
            current = Normalize(current);
            var folders = new List<string> { root };
            folders.AddRange(Directory.GetDirectories(root).Where(d => VersionFolder.IsMatch(Path.GetFileName(d))));
            UpdateCandidate best = null;
            foreach (string dir in folders)
            {
                Version v = Normalize(readVersion(dir));
                if (v == null || (current != null && v <= current)) continue;
                if (best == null || v > best.Version) best = new UpdateCandidate { Folder = dir, Version = v };
            }
            return best;
        }

        /// <summary>Sürüm klasöründen alınacak dosyalar (yalnız klasörün kendi dosyaları; .eski ve ana liste alınmaz).</summary>
        public static List<string> SourceFiles(string sourceDir)
        {
            var result = new List<string>();
            foreach (string f in Directory.GetFiles(sourceDir, "*", SearchOption.TopDirectoryOnly))
            {
                string name = Path.GetFileName(f);
                if (name.EndsWith(OldSuffix, StringComparison.OrdinalIgnoreCase)) continue;
                if (NeverCopied.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase))) continue;
                result.Add(name);
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        /// <summary>
        /// 1. adım: yeni sürümü Hangar'ın klasöründe geçici klasöre kopyalar (ağdan okuma). Hangar'ın dosyalarına
        /// dokunmaz; başarısız olursa geçici klasör silinir ve hata fırlatılır.
        /// </summary>
        public static string Stage(string sourceDir, string appDir, IProgress<int> progress = null)
        {
            string staging = Path.Combine(appDir, StagingFolderName);
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            Directory.CreateDirectory(staging);   // yazma izni yoksa burada anlaşılır
            try
            {
                if (ShareSafety.IsBusy(sourceDir, false, DateTime.UtcNow)) throw new ShareBusyException(ExeName);
                List<string> files = SourceFiles(sourceDir);
                if (!files.Any(f => string.Equals(f, ExeName, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Sürüm klasöründe " + ExeName + " yok: " + sourceDir);
                for (int i = 0; i < files.Count; i++)
                {
                    string src = Path.Combine(sourceDir, files[i]);
                    string dst = Path.Combine(staging, files[i]);
                    File.Copy(src, dst, true);
                    if (new FileInfo(dst).Length != new FileInfo(src).Length)
                        throw new IOException("Kopya eksik: " + files[i]);
                    if (progress != null) progress.Report((i + 1) * 100 / files.Count);
                }
                return staging;
            }
            catch
            {
                TryDeleteDir(staging);
                throw;
            }
        }

        /// <summary>
        /// 2. adım: geçici klasördeki dosyaları Hangar'ın klasörüne yerleştirir. Var olan dosyanın adı ".eski" yapılır,
        /// yenisi yerine taşınır. Bir adım başarısız olursa yapılanlar geri alınır (taşınan yeni dosyalar silinir,
        /// ".eski"ler eski adlarına döner) ve hata fırlatılır. Başarıda geçici klasör silinir.
        /// </summary>
        public static void Swap(string staging, string appDir)
        {
            List<string> files = SourceFiles(staging);
            var renamed = new List<string>();   // adı .eski yapılan hedefler
            var placed = new List<string>();    // yerine taşınan yeni dosyalar
            try
            {
                foreach (string name in files)
                {
                    string target = Path.Combine(appDir, name);
                    if (File.Exists(target))
                    {
                        string old = target + OldSuffix;
                        if (File.Exists(old)) File.Delete(old);   // önceki güncellemeden kalan (silinemiyorsa hata: geri alınır)
                        File.Move(target, old);
                        renamed.Add(target);
                    }
                    File.Move(Path.Combine(staging, name), target);
                    placed.Add(target);
                }
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme: dosyalar yerleştirilemedi, geri alınıyor", ex);
                foreach (string p in placed) { try { File.Delete(p); } catch (Exception e2) { ErrorText.LogTechnical("güncelleme geri alma (sil) " + p, e2); } }
                foreach (string t in renamed)
                {
                    try { if (!File.Exists(t)) File.Move(t + OldSuffix, t); }
                    catch (Exception e3) { ErrorText.LogTechnical("güncelleme geri alma (ad) " + t, e3); }
                }
                throw;
            }
            TryDeleteDir(staging);
        }

        /// <summary>Önceki güncellemeden kalan ".eski" dosyaları ve yarım kalmış geçici klasörü siler (kilitliyse sonra).</summary>
        public static int CleanupOld(string appDir)
        {
            int n = 0;
            try
            {
                foreach (string f in Directory.GetFiles(appDir, "*" + OldSuffix, SearchOption.TopDirectoryOnly))
                {
                    try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); n++; }
                    catch { }   // bir önceki süreç henüz kapanmadıysa: bir sonraki açılışta
                }
                TryDeleteDir(Path.Combine(appDir, StagingFolderName));
            }
            catch (Exception ex) { ErrorText.LogTechnical("güncelleme: eski dosyalar temizlenemedi", ex); }
            return n;
        }

        private static void TryDeleteDir(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch (Exception ex) { ErrorText.LogTechnical("güncelleme: geçici klasör silinemedi " + dir, ex); }
        }

        /// <summary>dir, root'un içinde mi (ya da kendisi mi)? Yollar karşılaştırılamazsa false.</summary>
        public static bool IsUnder(string dir, string root)
        {
            try
            {
                string d = Path.GetFullPath(dir).TrimEnd('\\', '/') + "\\";
                string r = Path.GetFullPath(root).TrimEnd('\\', '/') + "\\";
                return d.StartsWith(r, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        /// <summary>"\\\\18.210.6.81\\Hangar\\" → "18.210.6.81"; UNC değilse null.</summary>
        public static string UncHost(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith(@"\\")) return null;
            string rest = path.Substring(2);
            int slash = rest.IndexOfAny(new[] { '\\', '/' });
            string host = slash >= 0 ? rest.Substring(0, slash) : rest;
            return host.Length > 0 ? host : null;
        }

        /// <summary>Sunucunun dosya paylaşımı (445) kısa sürede yanıt veriyor mu? Ağ yokken Windows'un uzun beklemesini önler.</summary>
        private static bool Reachable(string host)
        {
            try
            {
                using (var c = new TcpClient())
                {
                    Task t = c.ConnectAsync(host, 445);
                    return t.Wait(ReachTimeoutMs) && c.Connected;
                }
            }
            catch { return false; }
        }

        /// <summary>Güncelleme yapıldı: Hangar kapanınca yeni sürüm başlatılır (Program.Main).</summary>
        public static bool RestartAfterExit { get; set; }

        /// <summary>
        /// Açılışta, pencere açılmadan ve tek kopya denetiminden önce (Program.Main): Hangar bir güncellemeden sonra yeniden
        /// başlatıldıysa ("--bekle=pid") eski süreç kapanana kadar beklenir — eski Hangar'ın tek kopya kilidi bırakılsın ve
        /// iki Hangar aynı anda ayarlara dokunmasın. Sonra önceki güncellemeden kalanlar silinir.
        /// </summary>
        public static void PrepareAtStartup(string[] args)
        {
            foreach (string a in args ?? new string[0])
            {
                if (!a.StartsWith(WaitArgument, StringComparison.Ordinal)) continue;
                int pid;
                if (!int.TryParse(a.Substring(WaitArgument.Length), out pid)) continue;
                try { using (Process p = Process.GetProcessById(pid)) p.WaitForExit(15000); }
                catch { }   // süreç zaten kapanmış
            }
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            int cleaned = CleanupOld(appDir);
            if (cleaned > 0) ErrorText.LogDetail("güncelleme: önceki sürümden kalan " + cleaned + " dosya silindi", null);
        }

        public const string WaitArgument = "--bekle=";

        /// <summary>Hangar kapandıktan sonra (Program.Main): güncelleme yapıldıysa yeni sürümü başlatır.</summary>
        public static void RestartIfRequested()
        {
            if (!RestartAfterExit) return;
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            try
            {
                Process.Start(new ProcessStartInfo(Path.Combine(appDir, ExeName), WaitArgument + Process.GetCurrentProcess().Id)
                { WorkingDirectory = appDir, UseShellExecute = false });
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme: yeni sürüm başlatılamadı", ex);
                MessageBox.Show("Hangar yeniden başlatılamadı. Lütfen Hangar'ı yeniden açın.\n\n" + ex.Message,
                                "Hangar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>Bir arama sonucu: bulunan daha yeni sürüm (yoksa null) ya da klasöre bakılamadıysa nedeni.</summary>
        internal sealed class SearchResult
        {
            public UpdateCandidate Found;
            public string Problem;   // null: klasöre bakıldı
            /// <summary>Yeni sürüm bulundu ama şu an ortak klasöre kopyalanıyor (G11.2): kısa süre sonra yeniden bakılır.</summary>
            public bool Busy;
        }

        /// <summary>
        /// Güncelleme klasöründe daha yeni sürüm arar (arka planda; sunucu cevap vermezse ya da tarama uzarsa beklemeden
        /// vazgeçer, nedeni hatalar.log'a yazılır).
        /// </summary>
        internal static Task<SearchResult> SearchAsync(string folder)
        {
            return Task.Run(() =>
            {
                if (string.IsNullOrWhiteSpace(folder)) return new SearchResult { Problem = "güncelleme klasörü ayarlanmamış (güncelleme kapalı)" };
                string appDir = AppDomain.CurrentDomain.BaseDirectory;
                if (IsUnder(appDir, folder))
                {
                    ErrorText.LogDetail("güncelleme: Hangar güncelleme klasörünün içinden çalışıyor (" + appDir + "); atlandı", null);
                    return new SearchResult { Problem = "Hangar ortak klasörün içinden çalışıyor; kendi bilgisayarınıza kopyalayıp oradan açın" };
                }
                string host = UncHost(folder);
                if (host != null && !Reachable(host))
                {
                    ErrorText.LogDetail("güncelleme: " + folder + " ulaşılamadı (sunucu yanıt vermedi); atlandı", null);
                    return new SearchResult { Problem = "ortak klasöre ulaşılamadı (" + folder + ")" };
                }
                Task<UpdateCandidate> scan = Task.Run(() => FindNewer(folder, CurrentVersion));
                if (!scan.Wait(ScanTimeoutMs))
                {
                    ErrorText.LogDetail("güncelleme: " + folder + " taraması zaman aşımına uğradı; atlandı", null);
                    return new SearchResult { Problem = "ortak klasör zamanında cevap vermedi (" + folder + ")" };
                }
                UpdateCandidate found = scan.Result;
                if (found != null && ShareSafety.IsBusy(found.Folder, false, DateTime.UtcNow))
                    return new SearchResult { Busy = true };
                return new SearchResult { Found = found };
            });
        }

        /// <summary>
        /// Güncelle / Şimdi değil penceresini gösterir. Güncellendiyse Hangar kapanır ve yeni sürümle açılır (true).
        /// </summary>
        internal static bool Offer(Form owner, UpdateCandidate found, Action exit = null)
        {
            if (found == null || owner == null || owner.IsDisposed) return false;
            using (var d = new UpdateDialog(found, CurrentVersion, AppDomain.CurrentDomain.BaseDirectory))
            {
                d.ShowDialog(owner);
                if (!d.Succeeded) return false;
            }
            RestartAfterExit = true;
            // Hangar gerçekten kapanır (bildirim alanına inmez); ayarlar kaydedilir, Program.Main yeni sürümü başlatır
            if (exit != null) exit(); else owner.Close();
            if (!owner.IsDisposed && owner.Visible)
                ThemedDialog.Info(owner, AppInfo.Name, "Hangar güncellendi.",
                    "Hangar'ı kapattığınızda yeni sürümle yeniden açılacak.");
            return true;
        }

        /// <summary>Sürümü kısa yazar: 1.2, 1.2.1.</summary>
        internal static string Short(Version v)
        {
            if (v == null) return "?";
            if (v.Revision > 0) return v.ToString(4);
            if (v.Build > 0) return v.ToString(3);
            return v.ToString(2);
        }
    }

    /// <summary>
    /// Yeni sürüm denetimi. Açılışta bakılır; bulunursa sorulur. Hangar açık kaldıkça günde bir kez yeniden bakılır;
    /// bulunursa yalnız menü düğmesinde bildirim noktası yanar ve menüde "Yeni sürüm var" satırı çıkar (pencere açılmaz,
    /// işi bölmez). Menü → "Güncellemeleri denetle" ile elle de bakılır.
    /// </summary>
    internal sealed class UpdateWatcher : IDisposable
    {
        /// <summary>Açık kalan Hangar'ın yeniden bakma aralığı.</summary>
        public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

        private readonly Form _owner;
        private readonly Func<string> _folder;
        private readonly Action _exit;
        private readonly Timer _timer = new Timer { Interval = 10 * 60 * 1000 };   // 10 dk'da bir "24 saat doldu mu?"
        private DateTime _lastCheckUtc = DateTime.MinValue;
        private bool _checking;

        /// <summary>Bulunan, henüz kurulmamış yeni sürüm (yoksa null).</summary>
        public UpdateCandidate Available { get; private set; }

        /// <summary>Available değişti (menü düğmesi ve menü yenilenir).</summary>
        public event Action Changed;

        /// <summary>Kendiliğinden yapılan (açılış dışındaki günlük) bir denetimde yeni sürüm bulundu (G7.3: arka plandaki Hangar bildirim verir).</summary>
        public event Action<UpdateCandidate> Found;

        public UpdateWatcher(Form owner, Func<string> folder, Action exit = null)
        {
            _owner = owner;
            _folder = folder;
            _exit = exit;
            _timer.Tick += async (s, e) =>
            {
                if (DateTime.UtcNow - _lastCheckUtc >= Interval) await CheckAsync(false, false);
            };
        }

        /// <summary>Açılıştaki denetim: bulunursa sorulur; sonra günlük denetim başlar.</summary>
        public async void Start()
        {
            await CheckAsync(true, false);
            if (!_owner.IsDisposed) _timer.Start();
        }

        /// <summary>
        /// Klasöre bakar. ask: bulunursa Güncelle / Şimdi değil sorulur. manual: "Güncellemeleri denetle" — sonuç ne olursa
        /// olsun kullanıcıya söylenir.
        /// </summary>
        public async Task CheckAsync(bool ask, bool manual)
        {
            if (_checking) return;
            _checking = true;
            try
            {
                AppUpdater.SearchResult r = await AppUpdater.SearchAsync(_folder());
                _lastCheckUtc = DateTime.UtcNow;
                // Yeni Hangar şu an kopyalanıyorsa 10 dakika sonra yeniden bakılır (günlük denetimi beklemeden)
                if (r.Busy) _lastCheckUtc = DateTime.UtcNow - Interval + ShareSafety.RetryAfter;
                if (_owner.IsDisposed) return;
                if (r.Problem == null && !r.Busy && !SameCandidate(r.Found, Available))
                {
                    Available = r.Found;
                    Action h = Changed;
                    if (h != null) h();
                }
                if (r.Found != null && (ask || manual)) { AppUpdater.Offer(_owner, r.Found, _exit); return; }
                if (r.Found != null)
                {
                    Action<UpdateCandidate> f = Found;
                    if (f != null) f(r.Found);
                }
                if (!manual) return;
                string current = AppUpdater.Short(AppUpdater.CurrentVersion);
                if (r.Busy)
                    ThemedDialog.Info(_owner, "Güncellemeleri denetle", "Yeni Hangar şu an ortak klasöre kopyalanıyor.",
                        "Birkaç dakika sonra Hangar kendisi yeniden bakacak; isterseniz siz de yeniden denetleyin.");
                else if (r.Problem != null)
                    ThemedDialog.Info(_owner, "Güncellemeleri denetle", "Güncelleme denetlenemedi.",
                        "Neden: " + r.Problem + "." + Environment.NewLine + Environment.NewLine +
                        "Hangar " + current + " ile çalışmaya devam edebilirsiniz; bir sonraki açılışta yeniden bakılır.");
                else
                    ThemedDialog.Info(_owner, "Güncellemeleri denetle", "Hangar güncel.",
                        "Kullandığınız sürüm: " + current + ". Ortak klasörde daha yeni bir sürüm yok.");
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme denetimi", ex.GetBaseException());
            }
            finally { _checking = false; }
        }

        /// <summary>Menüdeki "Yeni sürüm var — Güncelle…": bulunan sürüm için pencere açılır.</summary>
        public void OfferAvailable()
        {
            if (Available != null) AppUpdater.Offer(_owner, Available, _exit);
        }

        private static bool SameCandidate(UpdateCandidate a, UpdateCandidate b)
        {
            if (a == null || b == null) return a == b;
            return a.Version == b.Version && string.Equals(a.Folder, b.Folder, StringComparison.OrdinalIgnoreCase);
        }

        public void Dispose()
        {
            _timer.Stop();
            _timer.Dispose();
        }
    }

    /// <summary>
    /// Güncelleme penceresi (temalı): önce sorar — "Hangar 1.1 hazır. Kullandığınız sürüm: 1.0. Şimdi güncellensin mi?"
    /// Güncelle: ilerleme çizgisiyle dosyalar yüklenir (bu sırada kapatılamaz), bitince pencere kendiliğinden kapanır ve
    /// Hangar yeni sürümle yeniden açılır. Şimdi değil: bu sürümle devam edilir. "Neler yeni": ortak klasördeki
    /// SurumNotlari.md'den yeni sürümün notları. Başarısızsa nedeni yazar, Hangar bu sürümle sürer.
    /// </summary>
    internal sealed class UpdateDialog : Form
    {
        private const int Pad = 24;
        private const int Inner = 440;

        private readonly UpdateCandidate _found;
        private readonly string _appDir;
        private readonly Label _status;
        private readonly ProgressLine _bar;
        private readonly FlatButton _update;
        private readonly FlatButton _later;
        private readonly LinkLabel _notes;
        private bool _working;

        public bool Succeeded { get; private set; }

        public UpdateDialog(UpdateCandidate found, Version current, string appDir)
        {
            _found = found;
            _appDir = appDir;
            Text = "Hangar güncellemesi";
            Font = Theme.Body;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            ClientSize = new Size(Pad + Inner + Pad, 222);

            var title = new Label { Text = "Hangar " + AppUpdater.Short(found.Version) + " hazır", Font = Theme.CardTitle, ForeColor = Theme.Text, AutoSize = false, UseMnemonic = false };
            title.SetBounds(Pad, Pad, Inner, 26);
            var sub = new Label { Text = "Kullandığınız sürüm: " + AppUpdater.Short(current) + ". Şimdi güncellensin mi?", Font = Theme.Body, ForeColor = Theme.Muted, AutoSize = false, UseMnemonic = false };
            sub.SetBounds(Pad, 56, Inner, 22);
            _bar = new ProgressLine { Visible = false };
            _bar.SetBounds(Pad, 90, Inner, 6);
            _status = new Label
            {
                Text = "Güncelleme birkaç saniye sürer; bitince Hangar kendiliğinden kapanıp yeni sürümle açılır. " +
                       "Yüklü uygulamalarınız ve ayarlarınız değişmez.",
                Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = false, UseMnemonic = false,
            };
            _status.SetBounds(Pad, 104, Inner, 44);
            _notes = new LinkLabel
            {
                Text = "Neler yeni", AutoSize = true, Font = Theme.Body, BackColor = Color.Transparent,
                LinkColor = Theme.Accent, ActiveLinkColor = Theme.Accent, VisitedLinkColor = Theme.Accent,
                LinkBehavior = LinkBehavior.HoverUnderline, Visible = NotesPath != null,
            };
            _notes.Location = new Point(Pad, 172);
            _notes.LinkClicked += (s, e) => OpenNotes();
            _update = new FlatButton("Güncelle", ButtonKind.Primary, IconKind.None) { Height = 38 };
            _update.SizeToContent();
            _update.Width = Math.Max(_update.Width, 120);
            _later = new FlatButton("Şimdi değil", ButtonKind.Secondary, IconKind.None) { Height = 38 };
            _later.SizeToContent();
            _later.Width = Math.Max(_later.Width, 120);
            _update.Location = new Point(Pad + Inner - _update.Width, 164);
            _later.Location = new Point(_update.Left - 10 - _later.Width, 164);
            _update.Click += async (s, e) => await RunAsync();
            _later.Click += (s, e) => Close();
            Controls.AddRange(new Control[] { title, sub, _bar, _status, _notes, _later, _update });
            _update.TabIndex = 0;
            _later.TabIndex = 1;
        }

        /// <summary>Ortak klasördeki sürüm notları (yoksa null).</summary>
        private string NotesPath
        {
            get
            {
                foreach (string n in new[] { AppUpdater.NotesFileName, "SurumNotlari.txt" })
                {
                    string p = Path.Combine(_found.Folder, n);
                    try { if (File.Exists(p)) return p; } catch { }
                }
                return null;
            }
        }

        /// <summary>Yeni sürümün notları Hangar'ın kendi penceresinde; okunamazsa dosya Windows'un programıyla açılır.</summary>
        private void OpenNotes()
        {
            string path = NotesPath;
            if (path == null) return;
            try
            {
                ReleaseNotes notes = ReleaseNotes.Parse(File.ReadAllText(path, System.Text.Encoding.UTF8));
                if (notes.ItemCount > 0)
                {
                    using (var d = new WhatsNewDialog(notes, null, WhatsNewDialog.Mode.Preview)) d.ShowDialog(this);
                    return;
                }
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex) { ErrorText.LogTechnical("güncelleme: sürüm notları açılamadı", ex); }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBar(this);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            _update.Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape && !_working) Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int y = _update.Top - 12;
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, Pad, y, ClientSize.Width - Pad, y);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_working) e.Cancel = true;   // dosyalar yazılırken kapatılamaz (Alt+F4 dahil)
            base.OnFormClosing(e);
        }

        private async Task RunAsync()
        {
            if (_working) return;
            _working = true;
            ControlBox = false;
            _update.Visible = _later.Visible = false;
            _notes.Visible = false;
            _bar.Visible = true;
            _status.ForeColor = Theme.Text;
            _status.Text = "Yeni sürüm kopyalanıyor…";
            var progress = new Progress<int>(p => _bar.Value = p);
            try
            {
                string staging = await Task.Run(() => AppUpdater.Stage(_found.Folder, _appDir, progress));
                _status.Text = "Dosyalar yerleştiriliyor…";
                await Task.Run(() => AppUpdater.Swap(staging, _appDir));
                Succeeded = true;
                ErrorText.LogDetail("güncelleme: " + AppUpdater.CurrentVersion + " → " + _found.Version + " (" + _found.Folder + ")", null);
                _bar.Value = 100;
                _status.Text = "Güncelleme tamamlandı. Hangar yeniden başlatılıyor…";
                await Task.Delay(900);
                _working = false;
                Close();
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme yapılamadı (" + _found.Folder + ")", ex);
                _working = false;
                ControlBox = true;
                _bar.Visible = false;
                _status.ForeColor = Theme.Bad;
                _status.Text = "Güncelleme yapılamadı: " + AppInstaller.DescribeCopy(ex) +
                               "  Hangar bu sürümle devam ediyor; bir sonraki açılışta yeniden sorulur.";
                _later.Text = "Tamam";
                _later.SizeToContent();
                _later.Width = Math.Max(_later.Width, 120);
                _later.Left = Pad + Inner - _later.Width;
                _later.Visible = true;
                _later.Focus();
            }
        }

        /// <summary>İnce, temaya uyan ilerleme çizgisi (0–100).</summary>
        private sealed class ProgressLine : Control
        {
            private int _value;

            public ProgressLine()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }

            public int Value
            {
                get { return _value; }
                set { _value = Math.Max(0, Math.Min(100, value)); Invalidate(); }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float r = Height / 2f;
                Theme.FillRounded(g, Theme.Card2, new RectangleF(0, 0, Width - 1, Height - 1), r);
                float w = (Width - 1) * _value / 100f;
                if (w >= Height) Theme.FillRounded(g, Theme.Accent, new RectangleF(0, 0, w, Height - 1), r);
            }
        }
    }
}
