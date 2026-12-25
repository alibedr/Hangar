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
        /// <summary>
        /// Çalıştırılacak exe'nin tam yolu. Ortak klasörden yüklenen uygulamada (klasor + exe) yerel kopyadaki exe:
        /// %LOCALAPPDATA%\Hangar\Uygulamalar\&lt;kimlik&gt;\&lt;exe&gt;; doğrudan "yol" verilmişse o yol.
        /// </summary>
        public string Path { get; internal set; }
        /// <summary>Ortak klasördeki uygulama klasörü (apps.json'da "klasor"); yüklemede bütün olarak kopyalanır. Yoksa null.</summary>
        public string SourceFolder { get; internal set; }
        /// <summary>Exe'nin uygulama klasörü içindeki göreli yeri (apps.json'da "exe"; ör. "bin\Logger.exe").</summary>
        public string ExeRelative { get; internal set; }
        /// <summary>Uygulamanın bu bilgisayardaki kopyasının klasörü (yalnız ortak klasörden yüklenenlerde).</summary>
        public string InstallFolder { get; internal set; }

        /// <summary>Ortak klasörden yerele kopyalanarak mı çalışıyor (G5)? Değilse "yol" doğrudan çalıştırılır.</summary>
        public bool IsManaged { get { return SourceFolder != null; } }

        /// <summary>Ortak klasördeki exe (yüklemeden önce var mı diye bakılır).</summary>
        public string SourceExe
        {
            get { return SourceFolder == null ? null : System.IO.Path.Combine(SourceFolder, ExeRelative); }
        }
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
        /// <summary>
        /// Uygulamanın çalışırken görünen süreç adları (uzantısız; apps.json'da "surecAdlari"). Exe başka bir programı
        /// başlatıp kapanıyorsa ya da uygulama yorumlayıcıyla (pythonw, javaw) çalışıyorsa bulunması için (G3.6). Boş olabilir.
        /// </summary>
        public IList<string> ProcessNames { get; internal set; }
        /// <summary>
        /// Sürüm notları dosyası, uygulama klasörüne göre (apps.json'da "notlar"; varsayılan SurumNotlari.md). Yalnız ortak
        /// klasörden yüklenen uygulamalarda (G8.4).
        /// </summary>
        public string NotesRelative { get; internal set; }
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
        /// <summary>Kurulum dosyalarının klasörü (G12); yoksa aynı sunucudaki HangarKurulumlar.</summary>
        [DataMember(Name = "kurulumKlasoru", Order = 2, EmitDefaultValue = false)]
        public string SetupFolder;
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
        [DataMember(Name = "klasor", Order = 12, EmitDefaultValue = false)] public string Folder;
        [DataMember(Name = "exe", Order = 13, EmitDefaultValue = false)] public string Exe;
        [DataMember(Name = "surecAdlari", Order = 14, EmitDefaultValue = false)] public List<string> ProcessNames;
        [DataMember(Name = "notlar", Order = 15, EmitDefaultValue = false)] public string Notes;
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
        /// <summary>Ana uygulama listesi (sanal makinedeki ortak klasör). Değiştirmek için ayarlar.xml düzenlenir.</summary>
        public string CatalogPath = DefaultCatalogPath;
        /// <summary>
        /// Hangar'ın yeni sürümüne bakılan klasör (G6). Boşsa ana listenin klasörü (\\18.210.6.81\Hangar\); "-" yazılırsa
        /// güncelleme denetimi kapalıdır.
        /// </summary>
        public string UpdateFolder;
        /// <summary>"Bu sürümde neler yeni" penceresinin en son gösterildiği sürüm (G6.4).</summary>
        public string LastSeenVersion;
        /// <summary>
        /// "Önceki sürüme dön" ile geri çevrilen uygulama güncellemeleri ("kimlik|sürüm"); bunlar için yeniden haber
        /// verilmez, ortak klasöre daha yeni sürüm gelince verilir (G8.3).
        /// </summary>
        public List<string> DeclinedUpdates = new List<string>();
        /// <summary>"Hangar arka planda çalışıyor" balonu bir kez gösterildi (G7.1).</summary>
        public bool TrayHintShown;
        /// <summary>Kurulum dosyalarının alındığı klasör (G12); boşsa İndirilenler\Hangar.</summary>
        public string SetupDownloadFolder;
        /// <summary>Son seçili sekme: 0 Uygulamalar, 1 Tarayıcı (G9).</summary>
        public int SelectedTab;
        /// <summary>"Şimdi değil" denen paket (G10.2): aynı paket için açılışta yeniden sorulmaz.</summary>
        public string DeclinedPackage;

        public const string DefaultCatalogPath = @"\\18.210.6.81\Hangar\apps.json";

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
            if (string.IsNullOrEmpty(CatalogPath) || CatalogPath.Trim().Length == 0) CatalogPath = DefaultCatalogPath;
            CatalogPath = CatalogPath.Trim();
        }
    }

    /// <summary>Bu bilgisayara özel Hangar klasörleri: %LOCALAPPDATA%\Hangar (G5).</summary>
    public static class LocalPaths
    {
        /// <summary>%LOCALAPPDATA%\Hangar: yüklenen uygulamalar ve ana listenin yerel kopyası.</summary>
        public static string Root
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppInfo.DataFolder); }
        }

        /// <summary>Yüklenen uygulamaların klasörü: %LOCALAPPDATA%\Hangar\Uygulamalar.</summary>
        public static string InstallRoot
        {
            get { return Path.Combine(Root, "Uygulamalar"); }
        }

        /// <summary>Ana listenin son okunan kopyası: %LOCALAPPDATA%\Hangar\apps.json.</summary>
        public static string CatalogCache
        {
            get { return Path.Combine(Root, "apps.json"); }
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
