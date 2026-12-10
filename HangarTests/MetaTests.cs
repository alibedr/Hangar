using System;
using System.Drawing;
using System.IO;
using System.Linq;
using Hangar;

namespace HangarTests
{
    /// <summary>Exe'den simge ve sürüm (G4.7, G4.8): gerçek exe'lerle (Hangar.exe, Windows'un notepad'i).</summary>
    public class MetaTests
    {
        private static string HangarExe
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Hangar.exe"); }
        }

        [Test]
        public void Surum_Bicimleme()
        {
            Check.Equal("1.13", AppVersions.Format("1.13.0.0"), "sondaki sıfırlar");
            Check.Equal("1.13", AppVersions.Format("1.13"), "kısa");
            Check.Equal("2.0", AppVersions.Format("2.0.0.0"), "en az iki parça");
            Check.Equal("1.2.3", AppVersions.Format("1, 2, 3, 0"), "C++ biçimi (virgüllü)");
            Check.Equal("2.4.1", AppVersions.Format("2.4.1+abc123"), "ek bilgi atılır");
            Check.Equal("5.0", AppVersions.Format("5"), "tek sayı");
            Check.Equal("1.10.1", AppVersions.Format("1.10.1.0"), "1.10 ile 1.1 karışmaz");
            Check.Null(AppVersions.Format("0.0.0.0"), "sıfır sürüm");
            Check.Null(AppVersions.Format(""), "boş");
            Check.Null(AppVersions.Format("beta"), "sayı değil");
        }

        [Test]
        public void Surum_ExedenOkunur()
        {
            Check.Equal(AppInfo.Version, AppVersions.Read(HangarExe), "Hangar.exe'nin ürün sürümü");
            Check.Null(AppVersions.Read(Path.Combine(Path.GetTempPath(), "yok_" + Guid.NewGuid().ToString("N") + ".exe")), "olmayan dosya");
        }

        [Test]
        public void Simge_ExedenIstenenBoyuttaCekilir()
        {
            using (Image img = AppIcons.FromExe(HangarExe, 48))
            {
                Check.NotNull(img, "Hangar.exe'nin simgesi");
                Check.Equal(48, img.Width, "genişlik");
            }
            string notepad = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe");
            if (File.Exists(notepad))
                using (Image img = AppIcons.FromExe(notepad, 48)) Check.NotNull(img, "başka bir programın simgesi");
        }

        [Test]
        public void Simge_SimgesiOlmayanExedeNull()
        {
            string testExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HangarTests.exe");
            Check.Null(AppIcons.FromExe(testExe, 48), "simgesiz konsol exe'si");
        }

        [Test]
        public void Simge_AgYolundanCekilir()
        {
            // Yönetici paylaşımı (\\localhost\C$) üzerinden: .NET'in ExtractAssociatedIcon'unun kabul etmediği ağ yolu
            string full = Path.GetFullPath(HangarExe);
            string unc = @"\\localhost\" + full.Substring(0, 1) + "$" + full.Substring(2);
            if (!File.Exists(unc)) { Console.WriteLine("          (ağ yolu bu makinede yok; atlandı)"); return; }
            using (Image img = AppIcons.FromExe(unc, 48)) Check.NotNull(img, "ağ yolundaki exe'nin simgesi");
            Check.Equal(AppInfo.Version, AppVersions.Read(unc), "ağ yolundaki exe'nin sürümü");
        }

        [Test]
        public void Simge_YukluDegilkenOrtakKlasordenAlinirOnbellegeYazilir()
        {
            string dir = CatalogTests.TempDir();
            string oldCache = AppIcons.CacheFolder;
            try
            {
                AppIcons.CacheFolder = Path.Combine(dir, "simgeler");
                string source = Path.Combine(dir, "ortak", "Ornek");
                Directory.CreateDirectory(source);
                File.Copy(HangarExe, Path.Combine(source, "Ornek.exe"));
                AppEntry app = AppCatalogStore.Parse(
                    "{\"uygulamalar\":[{\"kimlik\":\"ornek-simge\",\"ad\":\"Örnek\",\"klasor\":\"" + source.Replace("\\", "\\\\") + "\",\"exe\":\"Ornek.exe\"}]}",
                    dir, Path.Combine(dir, "yerel")).Apps.Single();
                Check.True(!AppInstaller.IsInstalled(app), "yüklü değil");
                AppIcons.Clear();
                Check.NotNull(AppIcons.LoadFull(app), "ortak klasördeki exe'den");
                Check.True(File.Exists(Path.Combine(AppIcons.CacheFolder, "ornek-simge.png")), "önbelleğe yazıldı");
                Check.Equal(AppInfo.Version, AppVersions.ForApp(app), "sürüm de ortak klasördeki exe'den");

                Directory.Delete(Path.Combine(dir, "ortak"), true);   // sanal makine kapandı
                AppIcons.Clear();
                Check.NotNull(AppIcons.Cached(app), "önbellekten gösterilir");
                Check.NotNull(AppIcons.LoadFull(app), "kaynağa ulaşılamazsa önbellekteki");
                Check.Null(AppVersions.ForApp(app), "sürüm okunamaz: gösterilmez");
            }
            finally
            {
                AppIcons.Clear();
                AppIcons.CacheFolder = oldCache;
                CatalogTests.Remove(dir);
            }
        }
    }
}
