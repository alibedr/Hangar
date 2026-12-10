using System;
using System.Collections.Generic;
using System.IO;
using Hangar;

namespace HangarTests
{
    /// <summary>Hangar'ın kendini güncellemesi (G6): sürüm seçimi, dosya kopyalama / yerleştirme, geri alma, temizlik.</summary>
    public class UpdateTests
    {
        private static string NewTemp()
        {
            string d = Path.Combine(Path.GetTempPath(), "HangarUpd_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(d);
            return d;
        }

        private static void Write(string root, string rel, string text)
        {
            string p = Path.Combine(root, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text);
        }

        private static string Read(string root, string rel) { return File.ReadAllText(Path.Combine(root, rel)); }

        private static void Clean(string d) { try { Directory.Delete(d, true); } catch { } }

        [Test]
        public void Surum_OrtakKlasordekiExeIleKarsilastirilir()
        {
            string root = NewTemp();
            try
            {
                var versions = new Dictionary<string, string> { { root, "1.1.0.0" } };
                Func<string, Version> read = dir =>
                {
                    string v;
                    return versions.TryGetValue(dir, out v) ? AppUpdater.ParseVersion(v) : null;
                };
                UpdateCandidate c = AppUpdater.FindNewer(root, new Version(1, 0), read);
                Check.NotNull(c, "ortak klasördeki Hangar.exe daha yeni");
                Check.Equal(root, c.Folder, "klasörün kendisi");
                Check.Equal(new Version(1, 1, 0, 0), c.Version, "sürüm exe'den");
                Check.Null(AppUpdater.FindNewer(root, new Version(1, 1), read), "aynı sürüm: güncelleme yok");
                Check.Null(AppUpdater.FindNewer(root, new Version(2, 0), read), "eski sürüme dönülmez");
                Check.Null(AppUpdater.FindNewer(Path.Combine(root, "yok"), new Version(1, 0), read), "klasör yok");
            }
            finally { Clean(root); }
        }

        [Test]
        public void Surum_AltKlasorlerdenEnYuksegi()
        {
            string root = NewTemp();
            try
            {
                var versions = new Dictionary<string, string>
                {
                    { "v1.1", "1.1.0.0" }, { "v1.2", "1.2.0.0" }, { "v1.3_hazirlaniyor", "1.3.0.0" },
                    { "eski", "9.0.0.0" }, { "V1.2.1", "1.2.1.0" }, { "Vision", "5.0.0.0" },
                };
                foreach (string k in versions.Keys) Directory.CreateDirectory(Path.Combine(root, k));
                Func<string, Version> read = dir =>
                {
                    string v;
                    return versions.TryGetValue(Path.GetFileName(dir), out v) ? AppUpdater.ParseVersion(v) : AppUpdater.ParseVersion("1.0");
                };
                UpdateCandidate c = AppUpdater.FindNewer(root, new Version(1, 0), read);
                Check.Equal("V1.2.1", Path.GetFileName(c.Folder), "en yüksek; _hazirlaniyor ve v ile başlamayan atlanır");
                versions["V1.2.1"] = null;   // exe yok / okunamadı
                Check.Equal("v1.2", Path.GetFileName(AppUpdater.FindNewer(root, new Version(1, 0), read).Folder), "exe'siz klasör atlanır");
            }
            finally { Clean(root); }
        }

        /// <summary>Gerçek exe: ortak klasöre konmuş Hangar.exe'nin sürümü okunur, çalışan sürümle karşılaştırılır.</summary>
        [Test]
        public void Surum_GercekExe()
        {
            string root = NewTemp();
            try
            {
                File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Hangar.exe"), Path.Combine(root, AppUpdater.ExeName));
                Check.Equal(AppUpdater.CurrentVersion, AppUpdater.ReadExeVersion(root), "exe'nin dosya sürümü = çalışan sürüm");
                Check.Null(AppUpdater.FindNewer(root, AppUpdater.CurrentVersion), "aynı sürüm: güncelleme önerilmez");
                UpdateCandidate c = AppUpdater.FindNewer(root, new Version(0, 0, 0, 1));
                Check.NotNull(c, "daha eski bir Hangar için güncelleme var");
                Check.Equal(AppUpdater.ParseVersion(AppInfo.Version), c.Version, "AppInfo.Version ile exe sürümü aynı");
            }
            finally { Clean(root); }
        }

        [Test]
        public void Surum_Okuma()
        {
            Check.Equal(new Version(1, 2, 0, 0), AppUpdater.ParseVersion("1.2.0.0"), "dört parça");
            Check.Equal(new Version(1, 2, 0, 0), AppUpdater.ParseVersion("1.2"), "iki parça");
            Check.Equal(new Version(1, 1, 0, 0), AppUpdater.ParseVersion("1.1, beta"), "ek metin");
            Check.Null(AppUpdater.ParseVersion("abc"), "okunamaz");
            Check.True(AppUpdater.Normalize(new Version(1, 1)) == new Version(1, 1, 0, 0), "1.1 = 1.1.0.0");
            Check.Equal("1.3", AppUpdater.Short(new Version(1, 3, 0, 0)), "kısa");
            Check.Equal("1.2.1", AppUpdater.Short(new Version(1, 2, 1, 0)), "yama");
        }

        [Test]
        public void Guncelleme_DosyalarDegisirListeVeKlasorlerAlinmaz()
        {
            string app = NewTemp(), src = NewTemp();
            try
            {
                Write(app, "Hangar.exe", "eski exe");
                Write(app, "SurumNotlari.md", "eski notlar");
                Write(app, @"logs\hatalar.log", "kayıt");
                Write(app, "kendi.txt", "kullanıcının dosyası");
                Write(src, "Hangar.exe", "yeni exe");
                Write(src, "SurumNotlari.md", "yeni notlar");
                Write(src, "apps.json", "ana liste");
                Write(src, @"logs\hatalar.log", "sunucudaki log");
                Write(src, @"Vision\Vision.exe", "başka uygulama");

                string staging = AppUpdater.Stage(src, app);
                Check.Equal("eski exe", Read(app, "Hangar.exe"), "kopyalama aşamasında Hangar'ın dosyalarına dokunulmaz");
                AppUpdater.Swap(staging, app);

                Check.Equal("yeni exe", Read(app, "Hangar.exe"), "exe yenilendi");
                Check.Equal("yeni notlar", Read(app, "SurumNotlari.md"), "notlar yenilendi");
                Check.True(!File.Exists(Path.Combine(app, "apps.json")), "ana liste kopyalanmaz");
                Check.True(!Directory.Exists(Path.Combine(app, "Vision")), "ortak klasördeki alt klasörler kopyalanmaz");
                Check.Equal("kayıt", Read(app, @"logs\hatalar.log"), "logs'a dokunulmaz");
                Check.Equal("kullanıcının dosyası", Read(app, "kendi.txt"), "yeni sürümde olmayan dosya kalır");
                Check.Equal("eski exe", Read(app, "Hangar.exe" + AppUpdater.OldSuffix), "eski exe .eski");
                Check.True(!Directory.Exists(Path.Combine(app, AppUpdater.StagingFolderName)), "geçici klasör silindi");

                Check.Equal(2, AppUpdater.CleanupOld(app), "sonraki açılışta .eski dosyalar silinir");
                Check.True(!File.Exists(Path.Combine(app, "Hangar.exe" + AppUpdater.OldSuffix)), ".eski yok");
                Check.Equal("yeni exe", Read(app, "Hangar.exe"), "yeni exe yerinde");
            }
            finally { Clean(app); Clean(src); }
        }

        [Test]
        public void Guncelleme_HatadaGeriAlinir()
        {
            string app = NewTemp(), src = NewTemp();
            try
            {
                Write(app, "Hangar.exe", "eski exe");
                Write(app, "a.txt", "eski a");
                Directory.CreateDirectory(Path.Combine(app, "c.txt"));   // aynı adda klasör: c.txt yerleştirilemez
                Write(src, "Hangar.exe", "yeni exe");
                Write(src, "a.txt", "yeni a");
                Write(src, "c.txt", "yeni c");

                string staging = AppUpdater.Stage(src, app);
                bool threw = false;
                try { AppUpdater.Swap(staging, app); } catch { threw = true; }
                Check.True(threw, "yerleştirme başarısız olmalı");
                Check.Equal("eski a", Read(app, "a.txt"), "a.txt eski haline döndü");
                Check.Equal("eski exe", Read(app, "Hangar.exe"), "exe eski haline döndü");
                Check.True(!File.Exists(Path.Combine(app, "a.txt" + AppUpdater.OldSuffix)), ".eski kalmadı");
                Check.True(!File.Exists(Path.Combine(app, "Hangar.exe" + AppUpdater.OldSuffix)), "exe .eski kalmadı");
            }
            finally { Clean(app); Clean(src); }
        }

        [Test]
        public void Guncelleme_ExeYoksaYapilmaz()
        {
            string app = NewTemp(), src = NewTemp();
            try
            {
                Write(app, "Hangar.exe", "eski exe");
                Write(src, "SurumNotlari.md", "notlar");
                bool threw = false;
                try { AppUpdater.Stage(src, app); } catch { threw = true; }
                Check.True(threw, "Hangar.exe olmayan klasör reddedilir");
                Check.True(!Directory.Exists(Path.Combine(app, AppUpdater.StagingFolderName)), "geçici klasör kalmadı");
                Check.Equal("eski exe", Read(app, "Hangar.exe"), "dokunulmadı");
            }
            finally { Clean(app); Clean(src); }
        }

        [Test]
        public void Arama_SonucVeNeden()
        {
            AppUpdater.SearchResult off = AppUpdater.SearchAsync("").Result;
            Check.NotNull(off.Problem, "klasör boş: güncelleme kapalı");
            Check.Null(off.Found, "boş klasörde sürüm yok");
            string root = NewTemp();
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "v99.0"));   // exe'siz: atlanır
                AppUpdater.SearchResult r = AppUpdater.SearchAsync(root).Result;
                Check.Null(r.Problem, "klasöre bakıldı");
                Check.Null(r.Found, "yeni sürüm yok");
            }
            finally { Clean(root); }
            Check.True(UpdateWatcher.Interval == TimeSpan.FromHours(24), "günde bir kez");
        }

        [Test]
        public void Klasor_AnaListeninKlasoru()
        {
            var st = new AppSettings();
            Check.Equal(@"\\18.210.6.81\Hangar\", AppUpdater.FolderFor(st), "varsayılan: ana listenin klasörü");
            st.CatalogPath = @"D:\deneme\liste\apps.json";
            Check.Equal(@"D:\deneme\liste\", AppUpdater.FolderFor(st), "liste başka yerdeyse onun klasörü");
            st.UpdateFolder = @"\\baska\Hangar";
            Check.Equal(@"\\baska\Hangar", AppUpdater.FolderFor(st), "ayarda yazan klasör");
            st.UpdateFolder = " - ";
            Check.Equal("", AppUpdater.FolderFor(st), "\"-\": güncelleme kapalı");
        }

        [Test]
        public void Yollar()
        {
            Check.Equal("18.210.6.81", AppUpdater.UncHost(@"\\18.210.6.81\Hangar\"), "UNC sunucu");
            Check.Null(AppUpdater.UncHost(@"C:\Hangar"), "yerel yol");
            Check.True(AppUpdater.IsUnder(@"C:\paylasim\Hangar\", @"C:\paylasim\Hangar"), "ortak klasörün içinden çalışıyor");
            Check.True(AppUpdater.IsUnder(@"C:\paylasim\Hangar\v1.1\", @"C:\paylasim\Hangar"), "alt klasör");
            Check.True(!AppUpdater.IsUnder(@"C:\Araclar\Hangar\", @"C:\paylasim\Hangar"), "başka yer");
            Check.True(!AppUpdater.IsUnder(@"C:\paylasim\Hangar2\", @"C:\paylasim\Hangar"), "ad benzerliği yanıltmaz");
        }
    }
}
