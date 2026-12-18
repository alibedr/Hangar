using System;
using System.IO;
using System.Linq;

namespace Hangar
{
    /// <summary>Kopyalanırken ortak klasördeki dosyanın değiştiği anlaşıldı (yarım kopya alınmaz).</summary>
    public sealed class ShareBusyException : IOException
    {
        public ShareBusyException(string file) : base("Kopyalanırken değişti: " + file) { }
    }

    /// <summary>
    /// Yarım kopyaya karşı koruma (G11.2). Yeni sürüm ortak klasöre kopyalanırken biri Yükle / Güncelle'ye basarsa yarım
    /// dosyalar alınabilir. İki önlem:
    /// 1) Klasörde son <see cref="Window"/> içinde oluşturulmuş ya da değiştirilmiş dosya varsa "şu an kopyalanıyor"
    ///    sayılır: yükleme başlamaz, güncelleme bildirimi ertelenir (10 dakika sonra yeniden bakılır). Windows'ta
    ///    kopyalanan dosyanın değişme tarihi kaynağınki kalır ama oluşturma tarihi kopyalama anı olur; ikisine de bakılır.
    ///    Sunucunun saati bu bilgisayarınkinden ilerideyse "gelecekteki" tarih de yeni sayılır.
    /// 2) Kopyalama sırasında kaynak dosyanın boyu ya da tarihi değişirse kopya bırakılır (AppInstaller.Install).
    /// Önerilen yayınlama yolu (Yardim/KullanimKilavuzu.md): yeni sürüm önce geçici adlı klasöre kopyalanır, bitince adı
    /// değiştirilir.
    /// </summary>
    public static class ShareSafety
    {
        /// <summary>Bu süre içinde değişen dosya varsa klasör "kopyalanıyor" sayılır.</summary>
        public static readonly TimeSpan Window = TimeSpan.FromMinutes(2);

        /// <summary>Sunucu saati bu kadar ilerideyse bile "gelecekteki" tarih kopyalanıyor sayılır (daha ilerisi saat hatası).</summary>
        public static readonly TimeSpan FutureLimit = TimeSpan.FromMinutes(30);

        /// <summary>Ertelenen denetimin yeniden yapılacağı süre.</summary>
        public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(10);

        public const string BusyMessage = "yeni sürüm şu an ortak klasöre kopyalanıyor; birkaç dakika sonra yeniden deneyin";

        /// <summary>Klasördeki en yeni dosya tarihi (oluşturma ya da değişme, UTC); dosya yoksa ya da okunamazsa null.</summary>
        public static DateTime? Newest(string folder, bool recursive)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null;
                var files = new DirectoryInfo(folder).GetFiles("*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
                if (files.Length == 0) return null;
                return files.Max(f => f.CreationTimeUtc > f.LastWriteTimeUtc ? f.CreationTimeUtc : f.LastWriteTimeUtc);
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("klasör tarihleri okunamadı: " + folder, ex);
                return null;
            }
        }

        /// <summary>Karar kuralı (test edilir): en yeni tarih son 2 dakikada ya da (en çok 30 dk) gelecekte mi?</summary>
        public static bool IsRecent(DateTime? newestUtc, DateTime nowUtc)
        {
            if (newestUtc == null) return false;
            TimeSpan age = nowUtc - newestUtc.Value;
            return age < Window && age > -FutureLimit;
        }

        /// <summary>
        /// Klasör ağdaysa (ortak klasör) ve son 2 dakikada değiştiyse true. Yerel klasörler (paket, USB, bu bilgisayardaki
        /// kopya) denetlenmez: onlara başka biri o an yazmaz.
        /// </summary>
        public static bool IsBusy(string folder, bool recursive, DateTime nowUtc)
        {
            if (!HangarSetup.IsNetworkLocation(folder)) return false;
            bool busy = IsRecent(Newest(folder, recursive), nowUtc);
            if (busy) ErrorText.LogDetail("ortak klasör: " + folder + " şu an değişiyor (son " + Window.TotalMinutes + " dk); beklenecek", null);
            return busy;
        }
    }
}
