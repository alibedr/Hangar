using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace Hangar
{
    /// <summary>Yüklü bir uygulamanın ortak klasörde daha yeni sürümü (G8.1).</summary>
    public sealed class AppUpdateInfo
    {
        public AppEntry App;
        /// <summary>Bu bilgisayardaki ve ortak klasördeki exe'nin sürümü ("1.13"); exe'de sürüm yoksa null.</summary>
        public string LocalVersion;
        public string RemoteVersion;
        /// <summary>Sürüm bilgisi olmadığı için exe'lerin değişme tarihine bakılarak bulundu.</summary>
        public bool ByDate;
        public DateTime LocalTimeUtc;
        public DateTime RemoteTimeUtc;

        /// <summary>
        /// Bu güncellemenin kimliği ("vision|1.14" ya da "logger|t638…"): "Sonra" ve "önceki sürüme dön" bu kimlikle
        /// hatırlanır; ortak klasöre daha yeni bir sürüm gelince kimlik değişir ve yeniden haber verilir.
        /// </summary>
        public string Key
        {
            get { return App.Id + "|" + (ByDate ? "t" + RemoteTimeUtc.Ticks : RemoteVersion); }
        }

        /// <summary>Kullanıcıya: "v1.13 → v1.14" ya de "03.12.2026 → 10.12.2026 tarihli".</summary>
        public string Text
        {
            get
            {
                if (!ByDate) return "v" + LocalVersion + " → v" + RemoteVersion;
                return LocalTimeUtc.ToLocalTime().ToString("dd.MM.yyyy") + " → " + RemoteTimeUtc.ToLocalTime().ToString("dd.MM.yyyy") + " tarihli";
            }
        }
    }

    /// <summary>
    /// Uygulama güncellemesi (G8): yüklü uygulamanın bu bilgisayardaki exe'si ortak klasördekiyle karşılaştırılır.
    /// İkisinde de sürüm bilgisi varsa sürüme bakılır (ortaktaki yüksekse güncelleme var; eşit ya da düşükse yok).
    /// Birinde sürüm bilgisi yoksa exe'nin değişme tarihine bakılır: yerel kopya ortaktakinden eskiyse güncelleme var
    /// (yükleme dosya tarihlerini korur; 2 sn'lik fark dosya sistemi yuvarlamasıdır).
    /// </summary>
    public static class AppUpdateCheck
    {
        /// <summary>Tarih karşılaştırmasında yok sayılan fark (FAT / ağ paylaşımı yuvarlaması).</summary>
        public static readonly TimeSpan DateTolerance = TimeSpan.FromSeconds(2);

        /// <summary>Yüklü, ortak klasörden gelen bir uygulama için güncelleme; yoksa null. Ağa çıkar: arka planda çağrılmalı.</summary>
        public static AppUpdateInfo Check(AppEntry app, Func<string, string> readVersion = null, Func<string, DateTime> readTime = null)
        {
            if (app == null || app.Kind != AppKind.Desktop || !app.IsManaged) return null;
            readVersion = readVersion ?? (p => AppVersions.Read(p));
            readTime = readTime ?? (p => File.GetLastWriteTimeUtc(p));
            try
            {
                if (string.IsNullOrEmpty(app.Path) || !File.Exists(app.Path)) return null;     // yüklü değil
                if (string.IsNullOrEmpty(app.SourceExe) || !File.Exists(app.SourceExe)) return null;   // ortak klasöre ulaşılamıyor
                return Compare(app, readVersion(app.Path), readVersion(app.SourceExe), readTime(app.Path), readTime(app.SourceExe));
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme denetlenemedi: " + app.Name, ex);
                return null;
            }
        }

        /// <summary>Karar kuralı (dosyaya dokunmaz; test edilir).</summary>
        public static AppUpdateInfo Compare(AppEntry app, string localVersion, string remoteVersion, DateTime localTimeUtc, DateTime remoteTimeUtc)
        {
            var info = new AppUpdateInfo
            {
                App = app, LocalVersion = localVersion, RemoteVersion = remoteVersion,
                LocalTimeUtc = localTimeUtc, RemoteTimeUtc = remoteTimeUtc,
            };
            Version lv = AppUpdater.ParseVersion(localVersion), rv = AppUpdater.ParseVersion(remoteVersion);
            if (lv != null && rv != null) return rv > lv ? info : null;
            info.ByDate = true;
            return remoteTimeUtc - localTimeUtc > DateTolerance ? info : null;
        }

        /// <summary>
        /// Bütün yüklü uygulamalara bakar. Ortak klasörün sunucusu kısa sürede yanıt vermiyorsa (ağ yok) o sunucudaki
        /// uygulamalar atlanır; Windows'un uzun beklemesine girilmez.
        /// </summary>
        public static List<AppUpdateInfo> CheckAll(IEnumerable<AppEntry> apps, Func<string, bool> reachable = null)
        {
            int busy;
            return CheckAll(apps, reachable, out busy);
        }

        /// <summary>
        /// busy: ortak klasörü şu an değişen (yeni sürümü kopyalanan) ve bu yüzden bu sefer bildirilmeyen uygulama sayısı;
        /// çağıran kısa süre sonra yeniden bakar (G11.2).
        /// </summary>
        public static List<AppUpdateInfo> CheckAll(IEnumerable<AppEntry> apps, Func<string, bool> reachable, out int busy)
        {
            busy = 0;
            reachable = reachable ?? (h => Reachable(h));
            var hosts = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            var result = new List<AppUpdateInfo>();
            foreach (AppEntry app in apps)
            {
                if (app.Kind != AppKind.Desktop || !app.IsManaged || !AppInstaller.IsInstalled(app)) continue;
                string host = AppUpdater.UncHost(app.SourceFolder);
                if (host != null)
                {
                    bool ok;
                    if (!hosts.TryGetValue(host, out ok)) hosts[host] = ok = reachable(host);
                    if (!ok) continue;
                }
                AppUpdateInfo u = Check(app);
                if (u == null) continue;
                if (ShareSafety.IsBusy(app.SourceFolder, true, DateTime.UtcNow)) { busy++; continue; }
                result.Add(u);
            }
            return result;
        }

        internal static bool Reachable(string host)
        {
            try
            {
                using (var c = new TcpClient())
                {
                    Task t = c.ConnectAsync(host, 445);
                    return t.Wait(AppUpdater.ReachTimeoutMs) && c.Connected;
                }
            }
            catch { return false; }
        }

        /// <summary>
        /// Haber verilecek güncellemeler: kullanıcının "önceki sürüme dön" ile geri çevirdikleri (kalıcı) ve son 24 saatte
        /// "Sonra" dedikleri dışındakiler.
        /// </summary>
        public static List<AppUpdateInfo> ToNotify(IEnumerable<AppUpdateInfo> found, ICollection<string> declined,
                                                   IDictionary<string, DateTime> snoozedUtc, DateTime nowUtc)
        {
            var result = new List<AppUpdateInfo>();
            foreach (AppUpdateInfo u in found)
            {
                if (declined != null && declined.Contains(u.Key)) continue;
                DateTime t;
                if (snoozedUtc != null && snoozedUtc.TryGetValue(u.Key, out t) && nowUtc - t < SnoozeTime) continue;
                result.Add(u);
            }
            return result;
        }

        /// <summary>"Sonra" denen güncelleme bu süre sonra yeniden haber verilir.</summary>
        public static readonly TimeSpan SnoozeTime = TimeSpan.FromHours(23);
    }
}
