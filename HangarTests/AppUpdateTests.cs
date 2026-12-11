using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Hangar;

namespace HangarTests
{
    /// <summary>Uygulama güncellemesi (G8): sürüm / tarih kuralı, ne zaman haber verileceği, yedek ve önceki sürüme dönme.</summary>
    public class AppUpdateTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);

        private static AppEntry App(string id)
        {
            return new AppEntry { Id = id, Name = id, Kind = AppKind.Desktop, SourceFolder = @"C:\ortak\" + id, ExeRelative = id + ".exe" };
        }

        [Test]
        public void Kural_SurumVarsaSurumeBakilir()
        {
            AppEntry a = App("vision");
            AppUpdateInfo u = AppUpdateCheck.Compare(a, "1.13", "1.14", T0, T0);
            Check.NotNull(u, "ortaktaki sürüm yüksek");
            Check.True(!u.ByDate, "sürümle bulundu");
            Check.Equal("v1.13 → v1.14", u.Text, "kullanıcıya");
            Check.Equal("vision|1.14", u.Key, "kimlik");
            Check.Null(AppUpdateCheck.Compare(a, "1.14", "1.14", T0, T0.AddDays(5)), "sürüm aynı: tarih farklı olsa da güncelleme yok");
            Check.Null(AppUpdateCheck.Compare(a, "1.15", "1.14", T0, T0.AddDays(5)), "yerel daha yeni: yok");
            Check.NotNull(AppUpdateCheck.Compare(a, "1.9", "1.10", T0, T0), "1.9 → 1.10 (ondalık değil)");
        }

        [Test]
        public void Kural_SurumYoksaTariheBakilir()
        {
            AppEntry a = App("logger");
            AppUpdateInfo u = AppUpdateCheck.Compare(a, null, null, T0, T0.AddDays(7));
            Check.NotNull(u, "yerel kopya ortaktakinden eski");
            Check.True(u.ByDate, "tarihle bulundu");
            Check.True(u.Key.StartsWith("logger|t"), "kimlik tarihten");
            Check.Null(AppUpdateCheck.Compare(a, null, null, T0, T0), "aynı tarih: yok");
            Check.Null(AppUpdateCheck.Compare(a, null, null, T0, T0.AddSeconds(2)), "2 sn yuvarlama farkı: yok");
            Check.Null(AppUpdateCheck.Compare(a, null, null, T0.AddDays(1), T0), "yerel daha yeni: yok");
            Check.NotNull(AppUpdateCheck.Compare(a, "1.0", null, T0, T0.AddDays(1)), "yalnız birinde sürüm var: tarihe bakılır");
        }

        [Test]
        public void Bildirim_SonraVeGeriCevrilen()
        {
            var found = new List<AppUpdateInfo>
            {
                AppUpdateCheck.Compare(App("vision"), "1.13", "1.14", T0, T0),
                AppUpdateCheck.Compare(App("salter"), "2.0", "2.1", T0, T0),
                AppUpdateCheck.Compare(App("logger"), null, null, T0, T0.AddDays(1)),
            };
            var declined = new List<string> { "salter|2.1" };
            var snoozed = new Dictionary<string, DateTime> { { "vision|1.14", T0 } };
            List<AppUpdateInfo> n = AppUpdateCheck.ToNotify(found, declined, snoozed, T0.AddHours(1));
            Check.Equal("logger", string.Join(",", n.Select(x => x.App.Id)), "Sonra denen ve geri çevrilen haber verilmez");
            n = AppUpdateCheck.ToNotify(found, declined, snoozed, T0.AddHours(24));
            Check.Equal("vision,logger", string.Join(",", n.Select(x => x.App.Id)), "Sonra: ertesi günkü denetimde yeniden");
            found[1] = AppUpdateCheck.Compare(App("salter"), "2.0", "2.2", T0, T0);
            n = AppUpdateCheck.ToNotify(found, declined, snoozed, T0.AddHours(1));
            Check.True(n.Any(x => x.App.Id == "salter"), "geri çevrilenden daha yeni sürüm gelince yeniden");
        }

        [Test]
        public void Denetim_UlasilamayanSunucuAtlanir()
        {
            AppEntry a = App("vision");
            a.SourceFolder = @"\\10.0.0.250\HangarUygulamalari\Vision";
            a.Path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HangarTests.exe");   // "yüklü"
            var asked = new List<string>();
            List<AppUpdateInfo> r = AppUpdateCheck.CheckAll(new[] { a, a }, h => { asked.Add(h); return false; });
            Check.Equal(0, r.Count, "ulaşılamayan sunucu: güncelleme yok");
            Check.Equal("10.0.0.250", string.Join(",", asked), "sunucu bir kez sorulur");
        }

        [Test]
        public void Denetim_GercekDosyalarla()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                AppEntry app = Setup(dir);
                Check.True(AppInstaller.Install(app, null, CancellationToken.None).Ok, "yüklendi");
                Check.Null(AppUpdateCheck.Check(app), "yeni yüklendi: güncel (tarih korunur)");
                File.SetLastWriteTimeUtc(app.SourceExe, DateTime.UtcNow.AddDays(1));
                AppUpdateInfo u = AppUpdateCheck.Check(app);
                Check.NotNull(u, "ortaktaki exe daha yeni tarihli (sürüm bilgisi yok)");
                Check.True(u.ByDate, "tarihle");
            }
            finally { CatalogTests.Remove(dir); }
        }

        private static AppEntry Setup(string dir)
        {
            string source = Path.Combine(dir, "ortak", "Logger");
            Directory.CreateDirectory(Path.Combine(source, "lib"));
            File.WriteAllText(Path.Combine(source, "Logger.exe"), "sürüm 1");
            File.WriteAllText(Path.Combine(source, "lib", "a.dll"), "a1");
            CatalogLoadResult r = AppCatalogStore.Parse(
                "{\"uygulamalar\":[{\"kimlik\":\"logger\",\"ad\":\"Logger\",\"klasor\":\"" + source.Replace("\\", "\\\\") + "\",\"exe\":\"Logger.exe\"}]}",
                dir, Path.Combine(dir, "yerel", "Uygulamalar"));
            return r.Apps.Single();
        }

        [Test]
        public void Guncelleme_EskiSurumYedeklenirVeGeriDonulur()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                AppEntry app = Setup(dir);
                Check.True(AppInstaller.Install(app, null, CancellationToken.None).Ok, "ilk yükleme");
                Check.True(!AppInstaller.HasBackup(app), "ilk yüklemede yedek yok");
                File.WriteAllText(Path.Combine(app.InstallFolder, "kullanici.ini"), "ayar");

                File.WriteAllText(app.SourceExe, "sürüm 2");
                File.WriteAllText(Path.Combine(app.SourceFolder, "lib", "a.dll"), "a2");
                InstallResult r = AppInstaller.Install(app, null, CancellationToken.None, true);
                Check.True(r.Ok, "güncellendi: " + r.Message);
                Check.Equal("Logger güncellendi", r.Message, "mesaj");
                Check.Equal("sürüm 2", File.ReadAllText(app.Path), "yeni sürüm yerinde");
                Check.True(AppInstaller.HasBackup(app), "eski sürüm yedekte");
                string backup = AppInstaller.BackupFolder(app);
                Check.Equal(Path.Combine(dir, "yerel", AppInstaller.BackupFolderName, "logger"), backup, "yedek klasörü");
                Check.Equal("sürüm 1", File.ReadAllText(Path.Combine(backup, "Logger.exe")), "yedekteki exe eski");
                Check.Equal("ayar", File.ReadAllText(Path.Combine(backup, "kullanici.ini")), "yedek eski kopyanın tamamı");
                Check.NotNull(AppInstaller.BackupLabel(app), "menüde gösterilecek ad");

                r = AppInstaller.RestorePrevious(app);
                Check.True(r.Ok, "önceki sürüme dönüldü: " + r.Message);
                Check.Equal("sürüm 1", File.ReadAllText(app.Path), "eski sürüm yerinde");
                Check.Equal("a1", File.ReadAllText(Path.Combine(app.InstallFolder, "lib", "a.dll")), "eski DLL de");
                Check.Equal("sürüm 2", File.ReadAllText(Path.Combine(backup, "Logger.exe")), "yeni sürüm yedekte (yeniden geçilebilir)");

                r = AppInstaller.RestorePrevious(app);
                Check.Equal("sürüm 2", File.ReadAllText(app.Path), "yeniden yeni sürüme geçildi");

                // İkinci güncelleme: yalnız bir yedek tutulur (bir öncekinin yerine)
                File.WriteAllText(app.SourceExe, "sürüm 3");
                Check.True(AppInstaller.Install(app, null, CancellationToken.None, true).Ok, "ikinci güncelleme");
                Check.Equal("sürüm 2", File.ReadAllText(Path.Combine(backup, "Logger.exe")), "yedek: bir önceki sürüm");
                Check.Equal(1, Directory.GetDirectories(Path.GetDirectoryName(app.InstallFolder)).Length, "geçici klasör kalmadı");

                Check.True(AppInstaller.Uninstall(app).Ok, "kaldırıldı");
                Check.True(!Directory.Exists(backup), "kaldırınca yedek de silinir");
                Check.True(!AppInstaller.HasBackup(app), "yedek yok");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Guncelleme_YenidenYuklemeYedekTutmaz()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                AppEntry app = Setup(dir);
                AppInstaller.Install(app, null, CancellationToken.None);
                AppInstaller.Install(app, null, CancellationToken.None);
                Check.True(!AppInstaller.HasBackup(app), "Yükle (güncelleme değil): eski kopya silinir");
                Check.True(!AppInstaller.RestorePrevious(app).Ok, "yedek yoksa dönülmez");
            }
            finally { CatalogTests.Remove(dir); }
        }

        [Test]
        public void Ayar_GeriCevrilenlerSaklanir()
        {
            string dir = CatalogTests.TempDir();
            try
            {
                string path = Path.Combine(dir, "ayarlar.xml");
                var s = new AppSettings();
                s.DeclinedUpdates.Add("vision|1.14");
                s.TrayHintShown = true;
                SettingsStore.Save(s, path);
                AppSettings back = SettingsStore.Load(path);
                Check.Equal("vision|1.14", string.Join(",", back.DeclinedUpdates), "liste tek kopya, yinelenmeden");
                Check.True(back.TrayHintShown, "balon bilgisi");
            }
            finally { CatalogTests.Remove(dir); }
        }
    }
}
