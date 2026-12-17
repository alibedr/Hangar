using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Hangar;

namespace HangarTests
{
    /// <summary>Taşınabilir paket (G10): dışa aktarma, paketi okuma, ne yükleneceği, yerel listeye ekleme.</summary>
    public class PackageTests
    {
        private static AppEntry Installed(string dir, string id, string content)
        {
            string source = Path.Combine(dir, "ortak", id);
            Directory.CreateDirectory(Path.Combine(source, "lib"));
            File.WriteAllText(Path.Combine(source, id + ".exe"), content);
            File.WriteAllText(Path.Combine(source, "lib", "a.dll"), "dll");
            CatalogLoadResult r = AppCatalogStore.Parse(
                "{\"uygulamalar\":[{\"kimlik\":\"" + id + "\",\"ad\":\"" + id.ToUpperInvariant() + "\",\"aciklama\":\"Açıklama ş\",\"klasor\":\"" +
                source.Replace("\\", "\\\\") + "\",\"exe\":\"" + id + ".exe\",\"surecAdlari\":[\"" + id + "\"],\"maksPencere\":2}]}",
                dir, Path.Combine(dir, "pc1", "Uygulamalar"));
            AppEntry app = r.Apps.Single();
            Check.True(AppInstaller.Install(app, null, CancellationToken.None).Ok, "kaynak bilgisayarda yüklü: " + id);
            return app;
        }

        [Test]
        public void Boyut_Yazimi()
        {
            Check.Equal("512 B", AppPackage.FormatSize(512), "bayt");
            Check.Equal("1,5 KB", AppPackage.FormatSize(1536), "KB");
            Check.Equal("700 MB", AppPackage.FormatSize(700L * 1024 * 1024), "MB");
            Check.Equal("1,2 GB", AppPackage.FormatSize(1288490189L), "GB");
            Check.Equal("?", AppPackage.FormatSize(-1), "okunamadı");
        }

        [Test]
        public void Paket_OlusturOkuYukle()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                AppEntry logger = Installed(dir, "logger", "sürüm 1");
                AppEntry salter = Installed(dir, "salter", "şalter");
                Check.True(AppPackage.FolderSize(logger.InstallFolder) > 0, "boyut");

                string usb = Path.Combine(dir, "usb");
                Directory.CreateDirectory(usb);
                string hangarDir = AppDomain.CurrentDomain.BaseDirectory;   // içinde Hangar.exe var
                InstallResult r = AppPackage.Export(new[] { logger }, usb, hangarDir, null, CancellationToken.None);
                Check.True(r.Ok, "paket oluşturuldu: " + r.Message);
                string pkg = Path.Combine(usb, AppPackage.FolderName);
                Check.True(File.Exists(Path.Combine(pkg, "Hangar.exe")), "Hangar pakette");
                Check.True(File.Exists(Path.Combine(pkg, AppPackage.FileName)), "liste pakette");
                Check.True(File.Exists(Path.Combine(pkg, AppPackage.ReadmeName)), "benioku");
                Check.Equal("dll", File.ReadAllText(Path.Combine(pkg, "Uygulamalar", "logger", "lib", "a.dll")), "uygulama klasörü tamamıyla");
                Check.True(!Directory.Exists(Path.Combine(pkg, "Uygulamalar", "salter")), "seçilmeyen uygulama pakette yok");
                Check.Equal(1, Directory.GetDirectories(usb).Length, "geçici klasör kalmadı");

                Check.Equal(pkg, AppPackage.FindIn(usb), "USB'nin kökünden bulunur");
                Check.Equal(pkg, AppPackage.FindIn(pkg), "paketin kendisinden bulunur");
                Check.Null(AppPackage.FindIn(dir), "paket olmayan yer");

                // Bağlantısız bilgisayar: başka bir yükleme klasörü
                string pc2 = Path.Combine(dir, "pc2", "Uygulamalar");
                CatalogLoadResult read = AppPackage.Read(pkg, pc2);
                Check.Null(read.Error, "paket okundu");
                AppEntry p = read.Apps.Single();
                Check.Equal("logger", p.Id, "kimlik");
                Check.Equal("Açıklama ş", p.Description, "Türkçe karakterler korunur");
                Check.Equal(2, p.MaxInstances, "maksPencere");
                Check.Equal("logger", p.ProcessNames.Single(), "surecAdlari");
                Check.Equal(Path.Combine(pkg, "Uygulamalar", "logger"), p.SourceFolder, "kaynak paketin içi");

                List<PackageOffer> offers = AppPackage.Offers(read.Apps);
                Check.Equal(1, offers.Count, "yüklü değil: sorulur");
                Check.True(!offers[0].IsUpdate, "yeni yükleme");
                Check.True(AppInstaller.Install(p, null, CancellationToken.None).Ok, "paketten yüklendi");
                Check.Equal("sürüm 1", File.ReadAllText(Path.Combine(pc2, "logger", "logger.exe")), "exe yerinde");
                Check.Equal(0, AppPackage.Offers(read.Apps).Count, "yüklü ve aynı: sorulmaz");

                // Daha yeni paket
                File.WriteAllText(p.SourceExe, "sürüm 2");
                File.SetLastWriteTimeUtc(p.SourceExe, DateTime.UtcNow.AddDays(1));
                offers = AppPackage.Offers(read.Apps);
                Check.Equal(1, offers.Count, "paketteki daha yeni: sorulur");
                Check.True(offers[0].IsUpdate, "güncelleme");
                Check.True(AppPackage.Signature(offers) != AppPackage.Signature(new List<PackageOffer>()), "imza");

                // Aynı yere yeniden: eski paket değişir
                r = AppPackage.Export(new[] { logger, salter }, usb, hangarDir, null, CancellationToken.None);
                Check.True(r.Ok, "ikinci paket");
                Check.True(Directory.Exists(Path.Combine(pkg, "Uygulamalar", "salter")), "yeni seçim");
                Check.Equal("sürüm 1", File.ReadAllText(Path.Combine(pkg, "Uygulamalar", "logger", "logger.exe")), "eski paketin yerine");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Paket_IptalYarimBirakmaz()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                AppEntry logger = Installed(dir, "logger", "x");
                string usb = Path.Combine(dir, "usb");
                Directory.CreateDirectory(usb);
                var cts = new CancellationTokenSource();
                cts.Cancel();
                InstallResult r = AppPackage.Export(new[] { logger }, usb, AppDomain.CurrentDomain.BaseDirectory, null, cts.Token);
                Check.True(r.Cancelled, "iptal");
                Check.Equal(0, Directory.GetDirectories(usb).Length, "yarım paket kalmadı");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Paket_YerelListeyeEklenir()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                AppEntry logger = Installed(dir, "logger", "x");
                string usb = Path.Combine(dir, "usb");
                Directory.CreateDirectory(usb);
                AppPackage.Export(new[] { logger }, usb, AppDomain.CurrentDomain.BaseDirectory, null, CancellationToken.None);
                string pkg = Path.Combine(usb, AppPackage.FolderName);
                CatalogLoadResult read = AppPackage.Read(pkg, Path.Combine(dir, "pc2", "Uygulamalar"));

                string cache = Path.Combine(dir, "pc2", "apps.json");
                AppPackage.MergeIntoCache(cache, read.Apps);
                CatalogLoadResult c = AppCatalogStore.Parse(File.ReadAllText(cache), @"\\yok\Hangar", Path.Combine(dir, "pc2", "Uygulamalar"));
                Check.Equal("logger", string.Join(",", c.Apps.Select(a => a.Id)), "yerel liste yoktu: paketten oluşturuldu");
                Check.Equal(read.Apps[0].SourceFolder, c.Apps[0].SourceFolder, "kaynak paketin tam yolu");

                File.WriteAllText(cache, "{\"uygulamalar\":[{\"kimlik\":\"vision\",\"ad\":\"Vision\",\"klasor\":\"\\\\\\\\s\\\\V\",\"exe\":\"V.exe\"}," +
                                         "{\"ad\":\"Logger\",\"klasor\":\"\\\\\\\\s\\\\L\",\"exe\":\"L.exe\"}]}");
                AppPackage.MergeIntoCache(cache, read.Apps);
                c = AppCatalogStore.Parse(File.ReadAllText(cache), @"\\yok\Hangar", Path.Combine(dir, "pc2", "Uygulamalar"));
                Check.Equal("vision,logger", string.Join(",", c.Apps.Select(a => a.Id)), "var olan korunur, aynı kimlik (addan türetilen dahil) değişir");
                Check.Equal(read.Apps[0].SourceFolder, c.Apps[1].SourceFolder, "logger paketten");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Liste_UlasilamayanSunucuBeklenmez()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string cache = Path.Combine(dir, "apps.json");
                File.WriteAllText(cache, "{\"uygulamalar\":[{\"ad\":\"Not\",\"yol\":\"C:\\\\Windows\\\\notepad.exe\"}]}");
                var asked = new List<string>();
                CatalogLoadResult r = AppCatalogStore.LoadWithFallback(@"\\10.0.0.250\Hangar\apps.json", cache, dir, h => { asked.Add(h); return false; });
                Check.True(r.FromCache, "yerel kopya");
                Check.Equal("10.0.0.250", string.Join(",", asked), "sunucu sorulup geçildi");
                Check.True(r.RemoteError.Contains("yanıt vermedi"), "neden");
            }
            finally { CatalogTests.Remove(dir); }
        }
    }
}
