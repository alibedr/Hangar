using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Hangar;

namespace HangarTests
{
    /// <summary>Kurulumlar sekmesi (G12): klasörden okuma, sıralama, alma, başlatılacak dosya.</summary>
    public class SetupCatalogTests
    {
        private static void Write(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }

        [Test]
        public void Klasor_ListeAyarlanmamissaSunucudanTuretilir()
        {
            Check.Equal(@"\\18.210.6.81\HangarKurulumlar", SetupCatalog.FolderFor(null, @"\\18.210.6.81\Hangar\apps.json"), "aynı sunucu");
            Check.Equal(@"\\baska\Kur", SetupCatalog.FolderFor(@" \\baska\Kur ", @"\\18.210.6.81\Hangar\apps.json"), "apps.json'daki yazılı");
            Check.Null(SetupCatalog.FolderFor(null, @"C:\liste\apps.json"), "liste ağda değilse yok");
            CatalogLoadResult r = AppCatalogStore.Parse("{\"kurulumKlasoru\":\"\\\\\\\\s\\\\K\",\"uygulamalar\":[]}", @"C:\x", @"C:\y");
            Check.Equal(@"\\s\K", r.SetupFolder, "apps.json'dan okunur");
        }

        [Test]
        public void Tarama_KategorilerVeSiralama()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                Write(Path.Combine(dir, "WindRiver VxWorks", "VxWorks 6.9", "setup.exe"), "x");
                Write(Path.Combine(dir, "WindRiver VxWorks", "VxWorks 7.0", "setup.exe"), "x");
                Write(Path.Combine(dir, "WindRiver VxWorks", "VxWorks 7.0", "aciklama.txt"), "VxWorks 7 kurulumu.\r\nLisans ayrıca.");
                Write(Path.Combine(dir, "WindRiver VxWorks", "VxWorks 10", "a.iso"), "x");
                Write(Path.Combine(dir, "Yardımcı araçlar", "npp.8.6.Installer.x64.exe"), "x");
                Write(Path.Combine(dir, "Yardımcı araçlar", "aciklama.txt"), "kategori açıklaması atlanır");
                Write(Path.Combine(dir, "Yardımcı araçlar", "VSCode.yeni", "a.exe"), "yarım");
                Write(Path.Combine(dir, "_gecici", "x", "a.exe"), "x");
                Write(Path.Combine(dir, "tek.msi"), "x");

                List<SetupItem> items = SetupCatalog.Scan(dir);
                Check.Equal("WindRiver VxWorks\\VxWorks 10|WindRiver VxWorks\\VxWorks 7.0|WindRiver VxWorks\\VxWorks 6.9|" +
                            "Yardımcı araçlar\\npp.8.6.Installer.x64.exe|Diğer\\tek.msi",
                            string.Join("|", items.Select(i => i.Id)), "kategori A→Z, sürüm büyükten küçüğe, Diğer sonda, geçiciler yok");
                SetupItem vx7 = items[1];
                Check.True(vx7.IsFolder, "klasör kurulum");
                Check.Equal("VxWorks 7 kurulumu. Lisans ayrıca.", vx7.Description, "aciklama.txt tek satır");
                Check.Equal("Klasör", vx7.KindText, "tür");
                Check.Equal("Windows Installer (msi)", items[4].KindText, "msi");
                Check.Equal(1, SetupStore.SourceSize(items[4]), "dosya boyutu");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Siralama_SayilarBuyuktenKucuge()
        {
            Check.True(SetupCatalog.NaturalDescending("VxWorks 7.0", "VxWorks 6.9") < 0, "7.0 önce");
            Check.True(SetupCatalog.NaturalDescending("VxWorks 10", "VxWorks 9") < 0, "10 önce (sayı olarak)");
            Check.True(SetupCatalog.NaturalDescending("Notepad++ 8.6", "Visual Studio 2022") < 0, "metin A→Z");
            Check.Equal(0, SetupCatalog.NaturalDescending("A 1", "a 1"), "büyük / küçük harf");
        }

        [Test]
        public void Baslatilacak_Dosya()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string a = Path.Combine(dir, "a");
                Write(Path.Combine(a, "readme.txt"), "x");
                Write(Path.Combine(a, "Setup.exe"), "x");
                Write(Path.Combine(a, "vcredist.exe"), "x");
                Check.Equal("Setup.exe", Path.GetFileName(SetupCatalog.Launcher(a, true)), "setup.exe öncelikli");
                string b = Path.Combine(dir, "b");
                Write(Path.Combine(b, "urun.msi"), "x");
                Write(Path.Combine(b, "yardim.exe"), "x");
                Check.Equal("urun.msi", Path.GetFileName(SetupCatalog.Launcher(b, true)), "tek msi");
                string c = Path.Combine(dir, "c");
                Write(Path.Combine(c, "x.exe"), "x");
                Write(Path.Combine(c, "y.exe"), "x");
                Check.Null(SetupCatalog.Launcher(c, true), "birden çok exe: klasör açılır");
                string d = Path.Combine(dir, "d");
                Write(Path.Combine(d, "vx.iso"), "x");
                Check.Equal("vx.iso", Path.GetFileName(SetupCatalog.Launcher(d, true)), "tek iso");
                Check.Equal(Path.Combine(d, "vx.iso"), SetupCatalog.Launcher(Path.Combine(d, "vx.iso"), false), "tek dosya kendisi");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Alma_KlasorVeDosya()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string share = Path.Combine(dir, "ortak");
                Write(Path.Combine(share, "VxWorks", "VxWorks 7.0", "setup.exe"), "kurulum");
                Write(Path.Combine(share, "VxWorks", "VxWorks 7.0", "disk1", "data.cab"), "veri");
                Write(Path.Combine(share, "Araçlar", "npp.exe"), "npp");
                List<SetupItem> items = SetupCatalog.Scan(share);
                string local = Path.Combine(dir, "Indirilenler", "Hangar");
                SetupItem vx = items.Single(i => i.IsFolder), npp = items.Single(i => !i.IsFolder);

                Check.True(!SetupStore.IsDownloaded(vx, local), "henüz alınmadı");
                InstallResult r = SetupStore.Download(vx, local, null, CancellationToken.None);
                Check.True(r.Ok, "klasör alındı: " + r.Message);
                Check.Equal("veri", File.ReadAllText(Path.Combine(local, "VxWorks", "VxWorks 7.0", "disk1", "data.cab")), "alt klasörlerle");
                Check.True(SetupStore.IsDownloaded(vx, local), "alındı");
                Check.True(SetupStore.Download(npp, local, null, CancellationToken.None).Ok, "dosya alındı");
                Check.Equal("npp", File.ReadAllText(Path.Combine(local, "Araçlar", "npp.exe")), "dosya yerinde");
                Check.Equal(0, Directory.GetDirectories(Path.Combine(local, "VxWorks")).Count(d => Path.GetFileName(d).StartsWith(".")), "geçici klasör kalmadı");

                Write(Path.Combine(share, "VxWorks", "VxWorks 7.0", "setup.exe"), "yeni kurulum");
                Check.True(SetupStore.Download(vx, local, null, CancellationToken.None).Ok, "yeniden al");
                Check.Equal("yeni kurulum", File.ReadAllText(Path.Combine(local, "VxWorks", "VxWorks 7.0", "setup.exe")), "yenisiyle değişti");

                var cts = new CancellationTokenSource();
                cts.Cancel();
                SetupItem vx2 = new SetupItem { Id = "VxWorks\\Yeni", Category = "VxWorks", Name = "Yeni", SourcePath = vx.SourcePath, IsFolder = true };
                Check.True(SetupStore.Download(vx2, local, null, cts.Token).Cancelled, "iptal");
                Check.True(!SetupStore.IsDownloaded(vx2, local), "iptalde yarım klasör yok");

                Check.True(SetupStore.Delete(vx, local).Ok, "silindi");
                Check.True(!SetupStore.IsDownloaded(vx, local), "artık yok");
                Check.True(File.Exists(Path.Combine(share, "VxWorks", "VxWorks 7.0", "setup.exe")), "ortak klasör yerinde");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Alma_VarsayilanYer()
        {
            Check.True(SetupStore.DefaultRoot.EndsWith(@"\Downloads\Hangar"), "İndirilenler\\Hangar: " + SetupStore.DefaultRoot);
            Check.Equal(@"D:\Kur", SetupStore.RootFor(new AppSettings { SetupDownloadFolder = @"D:\Kur" }), "ayardan");
            Check.True(ErrorText.LogFolder.StartsWith(LocalPaths.Root), "loglar kullanıcının klasöründe: " + ErrorText.LogFolder);
        }
    }
}
