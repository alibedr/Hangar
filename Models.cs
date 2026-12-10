using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Xml.Serialization;

namespace Hangar
{
    /// <summary>Uygulamanın türü: bilgisayarda çalışan bir program ya da tarayıcıda açılan bir web arayüzü.</summary>
    public enum AppKind { Desktop = 0, Web = 1 }

    /// <summary>
    /// Hangar'da kart olarak görünen bir uygulama (apps.json'daki bir kayıt, doğrulanmış ve yolları çözülmüş hâli).
    /// Oluşturulduktan sonra değişmez; liste yenilenince yeni nesneler oluşturulur.
    /// </summary>
    public sealed class AppEntry
    {
        /// <summary>Benzersiz, ASCII kimlik (apps.json'da "kimlik"; yoksa addan türetilir).</summary>
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public string Description { get; internal set; }
        public AppKind Kind { get; internal set; }
        /// <summary>Masaüstü uygulamasında exe'nin tam yolu (ortam değişkenleri açılmış, göreli yol apps.json'a göre çözülmüş).</summary>
        public string Path { get; internal set; }
        public string Arguments { get; internal set; }
        /// <summary>Çalışma klasörü; boşsa exe'nin klasörü kullanılır.</summary>
        public string WorkingDirectory { get; internal set; }
        /// <summary>Web uygulamasının adresi.</summary>
        public string Url { get; internal set; }
        /// <summary>Kartta gösterilecek simge dosyası (png / ico); boşsa exe'nin simgesi, o da yoksa baş harfler.</summary>
        public string IconPath { get; internal set; }
        /// <summary>
        /// Bu uygulamayı görebilecek roller. Şimdilik yalnız kaydedilir; yetkilendirme sonraki sürümde (YAPILACAKLAR.md).
        /// </summary>
        public IList<string> Roles { get; internal set; }
        /// <summary>Aynı anda en fazla kaç pencere (süreç) açılabilir; varsayılan 1 (G3).</summary>
        public int MaxInstances { get; internal set; }

        /// <summary>Kartta adın altında görünen kısa tür bilgisi.</summary>
        public string KindText
        {
            get { return Kind == AppKind.Web ? "Web · tarayıcıda açılır" : "Masaüstü"; }
        }

        /// <summary>Simge yoksa kartta gösterilen iki harf (ör. "Şalter" → "Şa").</summary>
        public string Monogram
        {
            get
            {
                string n = (Name ?? "").Trim();
                if (n.Length == 0) return "?";
                string[] words = n.Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length >= 2) return (words[0].Substring(0, 1) + words[1].Substring(0, 1)).ToUpper(Tr);
                return n.Length == 1 ? n.ToUpper(Tr) : n.Substring(0, 1).ToUpper(Tr) + n.Substring(1, 1).ToLower(Tr);
            }
        }

        internal static readonly System.Globalization.CultureInfo Tr = new System.Globalization.CultureInfo("tr-TR");
    }

    // ---------- apps.json dosyasının biçimi ----------
    // Alan adları Türkçe ve ASCII'dir (dosyayı elle düzenleyen kişi okusun diye). Adlar dosyada saklandığı için
    // değiştirilmemelidir: değişirse eski apps.json dosyaları okunamaz.

    [DataContract]
    internal sealed class AppCatalogJson
    {
        [DataMember(Name = "uygulamalar", Order = 1)]
        public List<AppEntryJson> Apps;
    }

    [DataContract]
    internal sealed class AppEntryJson
    {
        [DataMember(Name = "kimlik", Order = 1, EmitDefaultValue = false)] public string Id;
        [DataMember(Name = "ad", Order = 2, EmitDefaultValue = false)] public string Name;
        [DataMember(Name = "aciklama", Order = 3, EmitDefaultValue = false)] public string Description;
        [DataMember(Name = "tur", Order = 4, EmitDefaultValue = false)] public string Kind;
        [DataMember(Name = "yol", Order = 5, EmitDefaultValue = false)] public string Path;
        [DataMember(Name = "argumanlar", Order = 6, EmitDefaultValue = false)] public string Arguments;
        [DataMember(Name = "calismaKlasoru", Order = 7, EmitDefaultValue = false)] public string WorkingDirectory;
        [DataMember(Name = "adres", Order = 8, EmitDefaultValue = false)] public string Url;
        [DataMember(Name = "simge", Order = 9, EmitDefaultValue = false)] public string Icon;
        [DataMember(Name = "roller", Order = 10, EmitDefaultValue = false)] public List<string> Roles;
        [DataMember(Name = "maksPencere", Order = 11, EmitDefaultValue = false)] public int MaxInstances;
    }

    // ---------- Kullanıcı ayarları ----------

    public enum ThemeMode { Dark = 0, Light = 1 }

    /// <summary>Kullanıcıya özel ayarlar: %APPDATA%\Hangar\ayarlar.xml.</summary>
    public sealed class AppSettings
    {
        public ThemeMode Theme = ThemeMode.Dark;
        public int WindowX = -1;
        public int WindowY = -1;
        public int WindowWidth = 1280;
        public int WindowHeight = 820;
        public bool Maximized;

        /// <summary>En küçük pencere boyutu (MainForm.MinimumSize ile aynı).</summary>
        public const int MinWidth = 900;
        public const int MinHeight = 600;

        /// <summary>Elle bozulmuş ya da eski değerleri kullanılabilir aralığa çeker.</summary>
        public void Normalize()
        {
            if (Theme != ThemeMode.Dark && Theme != ThemeMode.Light) Theme = ThemeMode.Dark;
            if (WindowWidth < MinWidth) WindowWidth = MinWidth;
            if (WindowHeight < MinHeight) WindowHeight = MinHeight;
            if (WindowWidth > 10000) WindowWidth = 1280;
            if (WindowHeight > 10000) WindowHeight = 820;
        }
    }

    /// <summary>Ayar dosyasını okur / yazar (Vision'daki ConfigStore gibi: XmlSerializer, önce .tmp, sonra yer değiştirme).</summary>
    public static class SettingsStore
    {
        public const string FileName = "ayarlar.xml";

        /// <summary>%APPDATA%\Hangar klasörü.</summary>
        public static string DataFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.DataFolder); }
        }

        public static string DefaultPath
        {
            get { return Path.Combine(DataFolder, FileName); }
        }

        /// <summary>Dosya yoksa ya da okunamazsa varsayılan ayarlar döner (okunamayan dosya log'a yazılır).</summary>
        public static AppSettings Load(string path)
        {
            AppSettings st = null;
            try
            {
                if (File.Exists(path))
                {
                    var xs = new XmlSerializer(typeof(AppSettings));
                    using (var fs = File.OpenRead(path)) st = xs.Deserialize(fs) as AppSettings;
                }
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("ayarlar okunamadı (" + path + "); varsayılanlar kullanılıyor", ex);
                st = null;
            }
            if (st == null) st = new AppSettings();
            st.Normalize();
            return st;
        }

        /// <summary>Ayarları yazar; yarım kalan yazma eski dosyayı bozmasın diye önce .tmp dosyasına yazılır.</summary>
        public static void Save(AppSettings st, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            var xs = new XmlSerializer(typeof(AppSettings));
            using (var fs = File.Create(tmp)) xs.Serialize(fs, st);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
}
