using System;
using System.IO;
using System.Linq;
using System.Threading;
using Hangar;

namespace HangarTests
{
    /// <summary>Ortak klasörden kurma (G11.1) ve yarım kopyaya karşı koruma (G11.2).</summary>
    public class SetupTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);

        [Test]
        public void Kurulum_Karar()
        {
            var v1 = new Version(1, 0);
            var v11 = new Version(1, 1);
            Check.True(HangarSetup.Decide(false, v1, null) == HangarSetup.Decision.Continue, "yerelden: soru yok");
            Check.True(HangarSetup.Decide(true, v1, null) == HangarSetup.Decision.AskInstall, "ağdan, kurulu değil: kurulsun mu");
            Check.True(HangarSetup.Decide(true, v1, v1) == HangarSetup.Decision.OpenInstalled, "aynı sürüm kurulu: o açılır");
            Check.True(HangarSetup.Decide(true, v1, v11) == HangarSetup.Decision.OpenInstalled, "daha yenisi kurulu: o açılır");
            Check.True(HangarSetup.Decide(true, v11, v1) == HangarSetup.Decision.AskUpdate, "kurulu eski: güncellensin mi");
            Check.True(HangarSetup.Decide(true, new Version(1, 1, 0, 0), new Version(1, 1)) == HangarSetup.Decision.OpenInstalled, "1.1 = 1.1.0.0");
        }

        [Test]
        public void Kurulum_AgYolu()
        {
            Check.True(HangarSetup.IsNetworkLocation(@"\\18.210.6.81\Hangar\"), "UNC");
            Check.True(!HangarSetup.IsNetworkLocation(AppDomain.CurrentDomain.BaseDirectory), "yerel disk");
            Check.True(!HangarSetup.IsNetworkLocation(""), "boş");
            Check.True(HangarSetup.InstallFolder.EndsWith(@"\Programs\Hangar"), "kullanıcının Programs klasörü: " + HangarSetup.InstallFolder);
        }

        [Test]
        public void Kurulum_DosyalarKopyalanirEskisiDegisir()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string share = Path.Combine(dir, "ortak");
                string target = Path.Combine(dir, "Programs", "Hangar");
                Directory.CreateDirectory(share);
                File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Hangar.exe"), Path.Combine(share, "Hangar.exe"));
                File.WriteAllText(Path.Combine(share, "SurumNotlari.md"), "notlar");
                File.WriteAllText(Path.Combine(share, "apps.json"), "{}");
                Directory.CreateDirectory(Path.Combine(share, "Vision"));

                Check.Null(HangarSetup.Install(share, target), "kuruldu");
                Check.Equal(AppUpdater.CurrentVersion, AppUpdater.ReadExeVersion(target), "kurulan sürüm");
                Check.Equal("notlar", File.ReadAllText(Path.Combine(target, "SurumNotlari.md")), "notlar da");
                Check.True(!File.Exists(Path.Combine(target, "apps.json")), "ana liste kopyalanmaz");
                Check.True(!Directory.Exists(Path.Combine(target, "Vision")), "uygulama klasörleri kopyalanmaz");

                File.WriteAllText(Path.Combine(share, "SurumNotlari.md"), "yeni notlar");
                Check.Null(HangarSetup.Install(share, target), "üzerine kurulum");
                Check.Equal("yeni notlar", File.ReadAllText(Path.Combine(target, "SurumNotlari.md")), "yenilendi");
                Check.True(!Directory.GetFiles(target, "*" + AppUpdater.OldSuffix).Any(), ".eski kalmadı");
                Check.True(!Directory.Exists(Path.Combine(target, AppUpdater.StagingFolderName)), "geçici klasör kalmadı");

                string empty = Path.Combine(dir, "bos");
                Directory.CreateDirectory(empty);
                Check.NotNull(HangarSetup.Install(empty, Path.Combine(dir, "hedef2")), "Hangar.exe yoksa kurulmaz");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Koruma_SonIkiDakika()
        {
            Check.True(ShareSafety.IsRecent(Now.AddSeconds(-30), Now), "30 sn önce değişti: kopyalanıyor");
            Check.True(!ShareSafety.IsRecent(Now.AddMinutes(-3), Now), "3 dk önce: bitmiş");
            Check.True(ShareSafety.IsRecent(Now.AddMinutes(5), Now), "sunucu saati ileride: yeni sayılır");
            Check.True(!ShareSafety.IsRecent(Now.AddHours(2), Now), "çok ileride: saat hatası, engellemez");
            Check.True(!ShareSafety.IsRecent(null, Now), "dosya yok");
        }

        [Test]
        public void Koruma_OlusturmaTarihineDeBakilir()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string f = Path.Combine(dir, "a.exe");
                File.WriteAllText(f, "x");
                File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddDays(-30));   // kopyalanan dosya: kaynağın tarihi
                DateTime? n = ShareSafety.Newest(dir, true);
                Check.NotNull(n, "en yeni tarih");
                Check.True(ShareSafety.IsRecent(n, DateTime.UtcNow), "oluşturma tarihi yeni: kopyalanıyor sayılır");
                Check.True(!ShareSafety.IsBusy(dir, true, DateTime.UtcNow), "yerel klasör denetlenmez");
            }
            finally { CatalogTests.Remove(dir); }
        }

        /// <summary>Gerçek ağ yolu (\\localhost\C$): yeni kopyalanmış uygulama yüklenmez, "kopyalanıyor" denir.</summary>
        [Test]
        public void Koruma_AgdakiYeniKopyaYuklenmez()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string full = Path.GetFullPath(dir);
                string unc = @"\\localhost\" + full.Substring(0, 1) + "$" + full.Substring(2);
                if (!Directory.Exists(unc)) { Console.WriteLine("          (ağ yolu bu makinede yok; atlandı)"); return; }
                string source = Path.Combine(unc, "ortak", "Logger");
                Directory.CreateDirectory(source);
                File.WriteAllText(Path.Combine(source, "Logger.exe"), "x");
                CatalogLoadResult r = AppCatalogStore.Parse(
                    "{\"uygulamalar\":[{\"kimlik\":\"logger\",\"ad\":\"Logger\",\"klasor\":\"" + source.Replace("\\", "\\\\") + "\",\"exe\":\"Logger.exe\"}]}",
                    dir, Path.Combine(dir, "yerel"));
                AppEntry app = r.Apps.Single();
                Check.True(ShareSafety.IsBusy(app.SourceFolder, true, DateTime.UtcNow), "ağdaki yeni dosya: kopyalanıyor");
                InstallResult res = AppInstaller.Install(app, null, CancellationToken.None);
                Check.True(!res.Ok && res.Busy, "yüklenmedi: " + res.Message);
                Check.True(res.Message.Contains("kopyalanıyor"), "neden söylendi");
                Check.True(AppInstaller.Install(app, null, CancellationToken.None, false, false).Ok, "denetim kapalıyken yüklenir");
            }
            finally { CatalogTests.Remove(dir); }
        }
    }
}
