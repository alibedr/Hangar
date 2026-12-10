using System;
using System.ComponentModel;
using System.IO;
using Hangar;

namespace HangarTests
{
    /// <summary>Kullanıcı ayarları, hata metinleri ve sürüm bilgisi.</summary>
    public class SettingsTests
    {
        [Test]
        public void Ayarlar_KaydedilipOkunur()
        {
            string dir = Path.Combine(Path.GetTempPath(), "HangarTest_" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "ayarlar.xml");
            try
            {
                var st = new AppSettings { Theme = ThemeMode.Light, WindowX = 10, WindowY = 20, WindowWidth = 1400, WindowHeight = 900, Maximized = true };
                SettingsStore.Save(st, path);
                SettingsStore.Save(st, path);   // var olan dosyanın üzerine de yazılabilmeli
                AppSettings back = SettingsStore.Load(path);
                Check.Equal(ThemeMode.Light, back.Theme, "tema");
                Check.Equal(1400, back.WindowWidth, "genişlik");
                Check.Equal(20, back.WindowY, "konum");
                Check.True(back.Maximized, "tam ekran");
                Check.True(!File.Exists(path + ".tmp"), "geçici dosya kalmamalı");
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        [Test]
        public void Ayarlar_BozukDosyadaVarsayilanlar()
        {
            string path = Path.Combine(Path.GetTempPath(), "HangarTest_" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(path, "<AppSettings><Theme>Mor</Theme>");
                AppSettings st = SettingsStore.Load(path);
                Check.Equal(ThemeMode.Dark, st.Theme, "varsayılan tema");
                Check.Equal(1280, st.WindowWidth, "varsayılan genişlik");
                Check.Equal(ThemeMode.Dark, SettingsStore.Load(path + ".yok").Theme, "dosya yoksa da varsayılan");
            }
            finally
            {
                try { File.Delete(path); } catch { }
            }
        }

        [Test]
        public void Ayarlar_PencereBoyutuSinirlanir()
        {
            var st = new AppSettings { WindowWidth = 100, WindowHeight = 50000, Theme = (ThemeMode)7 };
            st.Normalize();
            Check.Equal(AppSettings.MinWidth, st.WindowWidth, "en küçük genişlik");
            Check.Equal(820, st.WindowHeight, "aşırı yükseklik varsayılana döner");
            Check.Equal(ThemeMode.Dark, st.Theme, "bilinmeyen tema");
        }

        [Test]
        public void Hata_BaslatmaHatalariTurkce()
        {
            Check.Equal("Dosya bulunamadı (yolu kontrol edin)", ErrorText.DescribeStart(new Win32Exception(2)), "2");
            Check.Equal("Erişim engellendi (dosyayı çalıştırma izniniz yok)", ErrorText.DescribeStart(new Win32Exception(5)), "5");
            Check.Equal("Uygulama yönetici izni istiyor", ErrorText.DescribeStart(new Win32Exception(740)), "740");
            Check.Equal("Uygulama başlatılamadı", ErrorText.DescribeStart(new Win32Exception(12345)), "bilinmeyen kod");
            Check.True(ErrorText.Technical(new Win32Exception(5)).Contains("[Win32 5]"), "log'da kod");
        }

        [Test]
        public void Log_SinirAsilincaDondurulur()
        {
            string dir = Path.Combine(Path.GetTempPath(), "HangarTest_" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "deneme.log");
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(path, new string('x', (int)ErrorText.MaxLogBytes + 10));
                ErrorText.WriteLine(path, "yeni satır");
                Check.True(File.Exists(path + ".1"), "eski dosya .1 olmalı");
                Check.True(new FileInfo(path).Length < 1000, "yeni dosya küçük");
                Check.True(File.ReadAllText(path).Contains("yeni satır"), "satır yazıldı");
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        [Test]
        public void Surum_CiIcinOkunabilirBicimde()
        {
            Check.True(System.Text.RegularExpressions.Regex.IsMatch(AppInfo.Version, @"^[0-9]+(\.[0-9]+){1,2}$"), "sürüm biçimi: " + AppInfo.Version);
            Check.True(AppInfo.Signature.Contains("v" + AppInfo.Version), "imzada sürüm");
        }
    }
}
