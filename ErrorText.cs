using System;
using System.ComponentModel;
using System.IO;

namespace Hangar
{
    /// <summary>
    /// Hataları kullanıcıya gösterilecek Türkçe mesajlara çevirir ve teknik ayrıntıyı logs\hatalar.log dosyasına yazar.
    /// İngilizce .NET / Windows hata metinleri kullanıcıya gösterilmez (Vision'daki ErrorText ile aynı yaklaşım).
    /// </summary>
    public static class ErrorText
    {
        /// <summary>Bir uygulama başlatılamadığında kullanıcıya gösterilecek Türkçe neden.</summary>
        public static string DescribeStart(Exception ex)
        {
            var w32 = ex as Win32Exception;
            if (w32 != null)
            {
                switch (w32.NativeErrorCode)
                {
                    case 2:
                    case 3: return "Dosya bulunamadı (yolu kontrol edin)";
                    case 5: return "Erişim engellendi (dosyayı çalıştırma izniniz yok)";
                    case 193: return "Dosya çalıştırılabilir bir program değil";
                    case 740: return "Uygulama yönetici izni istiyor";
                    case 1155: return "Bu dosya türünü açacak bir program yok";
                    case 1223: return "Başlatma iptal edildi";
                }
                return "Uygulama başlatılamadı";
            }
            if (ex is FileNotFoundException) return "Dosya bulunamadı (yolu kontrol edin)";
            if (ex is UnauthorizedAccessException) return "Erişim engellendi (dosyayı çalıştırma izniniz yok)";
            if (ex is InvalidOperationException) return "Uygulama başlatılamadı (yol boş ya da geçersiz)";
            return "Uygulama başlatılamadı";
        }

        /// <summary>Log için teknik ayrıntı: hata türü, Windows hata kodu ve özgün (çevrilmemiş) metin.</summary>
        public static string Technical(Exception ex)
        {
            if (ex == null) return "";
            var w32 = ex as Win32Exception;
            string code = w32 != null ? " [Win32 " + w32.NativeErrorCode + "]" : "";
            return ex.GetType().Name + code + ": " + ex.Message;
        }

        private static readonly object LogLock = new object();

        /// <summary>Log dosyası bu boyutu geçince .1 olarak saklanır, yenisine başlanır (en fazla iki dosya).</summary>
        public const long MaxLogBytes = 5L * 1024 * 1024;

        /// <summary>
        /// %LOCALAPPDATA%\Hangar\logs: her kullanıcının kendi bilgisayarında. (Eskiden exe'nin yanındaydı; Hangar ortak
        /// klasörden çalışınca oraya yazılamıyor, yazılsa da herkesin kaydı karışıyordu.)
        /// </summary>
        public static string LogFolder
        {
            get { return Path.Combine(LocalPaths.Root, "logs"); }
        }

        /// <summary>logs\hatalar.log dosyasının yolu.</summary>
        public static string LogPath
        {
            get { return Path.Combine(LogFolder, "hatalar.log"); }
        }

        /// <summary>Teknik ayrıntıyı logs\hatalar.log dosyasına yazar (kullanıcıya gösterilmez).</summary>
        public static void LogTechnical(string source, Exception ex)
        {
            if (ex == null) return;
            WriteLine(LogPath, source + "  " + Technical(ex));
        }

        /// <summary>İstisna olmayan bir sorunun ayrıntısını logs\hatalar.log dosyasına yazar.</summary>
        public static void LogDetail(string source, string details)
        {
            WriteLine(LogPath, source + (string.IsNullOrEmpty(details) ? "" : Environment.NewLine + details));
        }

        /// <summary>Beklenmeyen hata: yığın izi dahil tüm ayrıntı log'a yazılır.</summary>
        public static void LogCrash(string source, Exception ex)
        {
            WriteLine(LogPath, "BEKLENMEYEN HATA  " + source + Environment.NewLine + (ex != null ? ex.ToString() : "(ayrıntı yok)"));
        }

        /// <summary>
        /// Satırı tarih-saatle dosyaya ekler; dosya MaxLogBytes'ı geçmişse önce .1 olarak döndürülür (eski .1 silinir).
        /// Log yazılamazsa uygulama durmaz (hata yutulur).
        /// </summary>
        internal static void WriteLine(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + text + Environment.NewLine;
                lock (LogLock)
                {
                    var fi = new FileInfo(path);
                    if (fi.Exists && fi.Length > MaxLogBytes)
                    {
                        string old = path + ".1";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(path, old);
                    }
                    File.AppendAllText(path, line, System.Text.Encoding.UTF8);
                }
            }
            catch { }
        }
    }

    /// <summary>
    /// Hangar'ın yaptığı işlemlerin kısa kaydı (logs\islemler.log): hangi uygulama açıldı, öne getirildi, kapatıldı,
    /// neden açılamadı. Kullanıcı "dün neyi açtım / neden açılmadı" sorusuna buradan bakar.
    /// </summary>
    public static class ActivityLog
    {
        public static string LogPath
        {
            get { return Path.Combine(ErrorText.LogFolder, "islemler.log"); }
        }

        public static void Write(string appName, string what)
        {
            ErrorText.WriteLine(LogPath, appName + "  " + what);
        }
    }
}
