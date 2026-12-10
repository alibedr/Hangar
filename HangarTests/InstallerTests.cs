using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Hangar;

namespace HangarTests
{
    /// <summary>Uygulama klasörünün yerele kopyalanması, yeniden yükleme, iptal ve kaldırma (G5.1) — geçici klasörlerle.</summary>
    public class InstallerTests
    {
        /// <summary>Kaynak: exe, alt klasörde DLL ve ayar dosyası; hedef kök ayrı geçici klasör.</summary>
        private static AppEntry Setup(string dir, out string source)
        {
            source = Path.Combine(dir, "ortak", "Vision");
            Directory.CreateDirectory(Path.Combine(source, "lib", "runtimes"));
            File.WriteAllBytes(Path.Combine(source, "Vision.exe"), Bytes(300000, 1));
            File.WriteAllBytes(Path.Combine(source, "lib", "Core.dll"), Bytes(120000, 2));
            File.WriteAllText(Path.Combine(source, "lib", "runtimes", "ayar.xml"), "<ayar/>");
            Directory.CreateDirectory(Path.Combine(source, "bos-klasor"));
            CatalogLoadResult r = AppCatalogStore.Parse(
                "{\"uygulamalar\":[{\"kimlik\":\"vision\",\"ad\":\"Vision\",\"klasor\":\"" + source.Replace("\\", "\\\\") + "\",\"exe\":\"Vision.exe\"}]}",
                dir, Path.Combine(dir, "yerel", "Uygulamalar"));
            return r.Apps.Single();
        }

        private static byte[] Bytes(int n, int seed)
        {
            var b = new byte[n];
            new Random(seed).NextBytes(b);
            return b;
        }

        [Test]
        public void Yukle_KlasorunTamamiKopyalanir()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string source;
                AppEntry app = Setup(dir, out source);
                Check.True(!AppInstaller.IsInstalled(app), "başta yüklü değil");
                var reports = new List<int>();
                InstallResult r = AppInstaller.Install(app, p => reports.Add(p.Percent), CancellationToken.None);
                Check.True(r.Ok, "yüklenmeli: " + r.Message);
                Check.True(AppInstaller.IsInstalled(app), "artık yüklü");
                Check.SameBytes(File.ReadAllBytes(Path.Combine(source, "Vision.exe")), File.ReadAllBytes(app.Path), "exe aynı");
                Check.SameBytes(File.ReadAllBytes(Path.Combine(source, "lib", "Core.dll")), File.ReadAllBytes(Path.Combine(app.InstallFolder, "lib", "Core.dll")), "alt klasördeki DLL");
                Check.True(File.Exists(Path.Combine(app.InstallFolder, "lib", "runtimes", "ayar.xml")), "iç içe klasör");
                Check.True(Directory.Exists(Path.Combine(app.InstallFolder, "bos-klasor")), "boş klasör de");
                Check.Equal(100, reports.Last(), "ilerleme %100'de biter");
                Check.True(reports.SequenceEqual(reports.OrderBy(x => x)), "ilerleme geri gitmez");
                Check.Equal(1, Directory.GetDirectories(Path.GetDirectoryName(app.InstallFolder)).Length, "geçici klasör kalmamalı");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Yukle_YenidenYuklemeEskiKopyaninYerineGecer()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string source;
                AppEntry app = Setup(dir, out source);
                AppInstaller.Install(app, null, CancellationToken.None);
                File.WriteAllText(Path.Combine(app.InstallFolder, "kullanicinin-eski-dosyasi.txt"), "x");
                File.WriteAllBytes(Path.Combine(source, "Vision.exe"), Bytes(1000, 9));   // ortak klasörde yeni sürüm
                InstallResult r = AppInstaller.Install(app, null, CancellationToken.None);
                Check.True(r.Ok, r.Message);
                Check.Equal(1000L, new FileInfo(app.Path).Length, "yeni exe");
                Check.True(!File.Exists(Path.Combine(app.InstallFolder, "kullanicinin-eski-dosyasi.txt")), "kopya ortak klasörün aynısı olur");
                Check.Equal(1, Directory.GetDirectories(Path.GetDirectoryName(app.InstallFolder)).Length, "eski kopya kenarda kalmamalı");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Yukle_IptalYarimKlasorBirakmazEskiKopyayiBozmaz()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string source;
                AppEntry app = Setup(dir, out source);
                AppInstaller.Install(app, null, CancellationToken.None);
                byte[] before = File.ReadAllBytes(app.Path);
                File.WriteAllBytes(Path.Combine(source, "Vision.exe"), Bytes(5 * AppInstaller.BufferSize, 7));
                using (var cts = new CancellationTokenSource())
                {
                    InstallResult r = AppInstaller.Install(app, p => { if (p.DoneBytes > AppInstaller.BufferSize) cts.Cancel(); }, cts.Token);
                    Check.True(!r.Ok && r.Cancelled, "iptal edildi: " + r.Message);
                }
                Check.SameBytes(before, File.ReadAllBytes(app.Path), "eski kopya olduğu gibi");
                Check.Equal(1, Directory.GetDirectories(Path.GetDirectoryName(app.InstallFolder)).Length, "yarım kopya silinmeli");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Yukle_OrtakKlasorYoksaYaDaExeYoksaHata()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string source;
                AppEntry app = Setup(dir, out source);
                File.Delete(Path.Combine(source, "Vision.exe"));
                InstallResult r = AppInstaller.Install(app, null, CancellationToken.None);
                Check.True(!r.Ok && r.Message.Contains("Vision.exe yok"), "exe yok: " + r.Message);
                Directory.Delete(source, true);
                r = AppInstaller.Install(app, null, CancellationToken.None);
                Check.True(!r.Ok && r.Message.Contains("ortak klasöre ulaşılamıyor"), "klasör yok: " + r.Message);
                Check.True(!Directory.Exists(app.InstallFolder), "hiçbir şey kopyalanmamalı");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Yukle_YarimKalmisEskiGeciciKlasorTemizlenir()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string source;
                AppEntry app = Setup(dir, out source);
                string root = Path.GetDirectoryName(app.InstallFolder);
                Directory.CreateDirectory(Path.Combine(root, ".vision.yukleniyor-eski1234"));   // önceki oturumda bilgisayar kapanmış
                AppInstaller.Install(app, null, CancellationToken.None);
                Check.Equal(1, Directory.GetDirectories(root).Length, "artık geçici klasör kalmamalı");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Kaldir_YerelKopyaSilinirOrtakKlasorKalir()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string source;
                AppEntry app = Setup(dir, out source);
                AppInstaller.Install(app, null, CancellationToken.None);
                InstallResult r = AppInstaller.Uninstall(app);
                Check.True(r.Ok, r.Message);
                Check.True(!AppInstaller.IsInstalled(app), "yüklü değil");
                Check.True(!Directory.Exists(app.InstallFolder), "yerel klasör silindi");
                Check.True(File.Exists(Path.Combine(source, "Vision.exe")), "ortak klasöre dokunulmadı");
                Check.True(AppInstaller.Uninstall(app).Ok, "yüklü değilken kaldırmak hata değil");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Kisayol_AdindakiGecersizKarakterlerAtilir()
        {
            AppEntry a = Apps.Desktop("x", @"C:\x.exe");
            a.Name = "Konfig: Kontrol/Test?";
            Check.Equal("Konfig KontrolTest.lnk", Path.GetFileName(AppInstaller.ShortcutPath(a)), "dosya adı");
        }

        [Test]
        public void Hata_KopyalamaHatalariTurkce()
        {
            Check.Equal("erişim izni yok ya da bir dosya kullanımda", AppInstaller.DescribeCopy(new UnauthorizedAccessException()), "erişim");
            Check.Equal("diskte yer yok", AppInstaller.DescribeCopy(new IOException("x", unchecked((int)0x80070070))), "disk dolu");
            Check.Equal("ortak klasörle bağlantı koptu", AppInstaller.DescribeCopy(new IOException("x", unchecked((int)0x80070040))), "ağ");
        }
    }
}
