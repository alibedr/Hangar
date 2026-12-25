using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Hangar
{
    /// <summary>apps.json okumasının sonucu: kullanılabilir uygulamalar ve kullanıcıya gösterilecek uyarılar.</summary>
    public sealed class CatalogLoadResult
    {
        public readonly List<AppEntry> Apps = new List<AppEntry>();
        /// <summary>Atlanan kayıtlar ve düzeltilen değerler için Türkçe uyarılar (ör. "3. uygulamanın adı yok").</summary>
        public readonly List<string> Problems = new List<string>();
        /// <summary>Liste hiç okunamadıysa (ne ana liste ne yerel kopya) Türkçe neden; okunduysa null.</summary>
        public string Error;
        /// <summary>Ana listenin yolu (sanal makinedeki ortak klasör).</summary>
        public string Path;
        /// <summary>Ana listeye ulaşılamadı, yerel kopya kullanıldı (G5.2).</summary>
        public bool FromCache;
        /// <summary>Yerel kopyanın alındığı zaman (FromCache ise).</summary>
        public DateTime CacheTime;
        /// <summary>Ana listeye neden ulaşılamadığı (FromCache ise).</summary>
        public string RemoteError;
        /// <summary>apps.json'daki "kurulumKlasoru" (göreli ise listenin klasörüne göre); yazılmamışsa null (G12).</summary>
        public string SetupFolder;
    }

    /// <summary>
    /// Uygulama listesi (apps.json): ana listenin (sanal makinedeki ortak klasör) okunması, doğrulanması ve yerel kopyası.
    /// Ana liste her başarılı okumada %LOCALAPPDATA%\Hangar\apps.json'a kopyalanır; ana listeye ulaşılamazsa bu kopya
    /// kullanılır (G2, G5.2).
    /// </summary>
    public static class AppCatalogStore
    {
        public const string FileName = "apps.json";
        /// <summary>Exe'ye gömülü örnek liste (yönetici için başvuru; README'de anlatılır).</summary>
        internal const string ExampleResource = "Hangar.apps.ornek.json";

        /// <summary>Gömülü örnek apps.json içeriği.</summary>
        internal static string ReadExample()
        {
            Assembly asm = typeof(AppCatalogStore).Assembly;
            using (Stream s = asm.GetManifestResourceStream(ExampleResource))
            {
                if (s == null) return "{\r\n  \"uygulamalar\": []\r\n}\r\n";
                using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
        }

        /// <summary>
        /// Ana listeyi okur; okunursa yerel kopyayı yeniler. Okunamazsa (sanal makine kapalı, ağ yok, dosya bozuk) yerel
        /// kopyayı okur ve FromCache'i işaretler. Göreli yollar her iki durumda da ana listenin klasörüne göre çözülür.
        /// Ağ klasörü cevap vermezse uzun sürebilir: arayüz bunu arka planda çağırır.
        /// </summary>
        public static CatalogLoadResult LoadWithFallback(string remotePath, string cachePath, string installRoot, Func<string, bool> reachable = null)
        {
            string baseFolder = SafeDirectory(remotePath);
            string remoteText = null;
            // Ağ yokken (bağlantısız bilgisayar) Windows'un UNC yolunda uzun beklemesine girilmez: sunucu 1,5 sn'de
            // yanıt vermezse doğrudan yerel kopyaya geçilir (G10.3)
            string host = AppUpdater.UncHost(remotePath);
            Func<string, bool> reach = reachable ?? (h => AppUpdateCheck.Reachable(h));
            string remoteError = host != null && !reach(host)
                ? "Ortak klasöre ulaşılamadı (" + host + " yanıt vermedi)."
                : ReadText(remotePath, out remoteText);
            if (remoteError == null)
            {
                CatalogLoadResult r = Parse(remoteText, baseFolder, installRoot);
                r.Path = remotePath;
                if (r.Error == null)
                {
                    try
                    {
                        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(cachePath));
                        string tmp = cachePath + ".tmp";
                        File.WriteAllText(tmp, remoteText, new UTF8Encoding(false));
                        if (File.Exists(cachePath)) File.Delete(cachePath);
                        File.Move(tmp, cachePath);
                    }
                    catch (Exception ex) { ErrorText.LogTechnical("uygulama listesinin yerel kopyası yazılamadı (" + cachePath + ")", ex); }
                    return r;
                }
                remoteError = r.Error;   // ana liste bozuk: yerel kopya denenir
            }

            string cacheText;
            if (ReadText(cachePath, out cacheText) != null)
                return new CatalogLoadResult { Path = remotePath, Error = remoteError + " Yerel kopya da yok." };
            CatalogLoadResult c = Parse(cacheText, baseFolder, installRoot);
            c.Path = remotePath;
            c.FromCache = true;
            c.RemoteError = remoteError;
            try { c.CacheTime = File.GetLastWriteTime(cachePath); } catch { }
            return c;
        }

        /// <summary>Dosyayı okur; okunamazsa Türkçe neden döner (okunduysa null).</summary>
        private static string ReadText(string path, out string text)
        {
            text = null;
            try
            {
                text = File.ReadAllText(path, Encoding.UTF8);
                return null;
            }
            catch (FileNotFoundException) { return "Uygulama listesi bulunamadı: " + path + "."; }
            catch (DirectoryNotFoundException) { return "Uygulama listesinin klasörüne ulaşılamadı: " + path + "."; }
            catch (IOException ex)
            {
                ErrorText.LogTechnical("apps.json okunamadı (" + path + ")", ex);
                return "Uygulama listesine ulaşılamadı (ağ bağlantısını ya da sanal makineyi kontrol edin): " + path + ".";
            }
            catch (UnauthorizedAccessException ex)
            {
                ErrorText.LogTechnical("apps.json okunamadı (" + path + ")", ex);
                return "Uygulama listesine erişim izni yok: " + path + ".";
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("apps.json okunamadı (" + path + ")", ex);
                return "Uygulama listesi okunamadı: " + path + ".";
            }
        }

        private static string SafeDirectory(string path)
        {
            try { return System.IO.Path.GetDirectoryName(path); }
            catch { return null; }
        }

        /// <summary>
        /// JSON metnini uygulama listesine çevirir. baseFolder: göreli yolların çözüleceği klasör (ana listenin klasörü);
        /// installRoot: ortak klasörden yüklenen uygulamaların yerel kök klasörü.
        /// Kurallar (G2.3, G5.1): adı olmayan, klasörü / yolu / adresi olmayan kayıt atlanır; "klasor" verilmişse "exe"
        /// zorunlu ve klasörün içinde olmalı; tür verilmemişse adresten çıkarılır; maksPencere verilmemişse 1; kimlik
        /// yoksa addan türetilir, tekrar ederse sonuna sayı eklenir.
        /// </summary>
        public static CatalogLoadResult Parse(string json, string baseFolder, string installRoot)
        {
            var result = new CatalogLoadResult();
            AppCatalogJson file;
            try
            {
                string clean = (json ?? "").TrimStart('\uFEFF');
                if (clean.Trim().Length == 0)
                {
                    result.Error = "Uygulama listesi boş.";
                    return result;
                }
                var ser = new DataContractJsonSerializer(typeof(AppCatalogJson));
                using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(clean)))
                    file = ser.ReadObject(ms) as AppCatalogJson;
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("apps.json ayrıştırılamadı", ex);
                result.Error = "Uygulama listesi okunamadı: dosya geçerli bir JSON değil (virgül, tırnak ya da parantez eksik olabilir).";
                return result;
            }
            if (file == null || file.Apps == null)
            {
                result.Error = "Uygulama listesinde \"uygulamalar\" bölümü yok.";
                return result;
            }

            if (!string.IsNullOrWhiteSpace(file.SetupFolder))
            {
                string sf = file.SetupFolder.Trim();
                try { result.SetupFolder = Path.IsPathRooted(sf) ? sf : Path.GetFullPath(Path.Combine(baseFolder ?? "", sf)); }
                catch { result.SetupFolder = sf; }
            }

            var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < file.Apps.Count; i++)
            {
                AppEntryJson j = file.Apps[i];
                string label = (i + 1) + ". uygulama";
                if (j == null) { result.Problems.Add(label + " boş; atlandı."); continue; }
                string name = Trim(j.Name);
                if (name == null) { result.Problems.Add(label + "nın adı (\"ad\") yok; atlandı."); continue; }
                label = "\"" + name + "\"";

                string path = Trim(j.Path);
                string url = Trim(j.Url);
                string folder = Trim(j.Folder);
                string exe = Trim(j.Exe);
                AppKind kind;
                string kindText = Trim(j.Kind);
                if (kindText == null) kind = (path == null && folder == null && url != null) ? AppKind.Web : AppKind.Desktop;
                else if (TextFold.Fold(kindText) == "web") kind = AppKind.Web;
                else if (TextFold.Fold(kindText) == "masaustu") kind = AppKind.Desktop;
                else
                {
                    result.Problems.Add(label + ": tür \"" + kindText + "\" tanınmadı (\"masaustu\" ya da \"web\" olmalı); atlandı.");
                    continue;
                }

                if (kind == AppKind.Desktop && folder == null && path == null)
                {
                    result.Problems.Add(label + ": uygulama klasörü (\"klasor\") ya da yolu (\"yol\") yok; atlandı.");
                    continue;
                }
                if (kind == AppKind.Desktop && folder != null)
                {
                    if (exe == null) { result.Problems.Add(label + ": klasördeki exe (\"exe\") yazılmamış; atlandı."); continue; }
                    exe = exe.Trim('"').Replace('/', '\\').TrimStart('\\');
                    if (System.IO.Path.IsPathRooted(exe) || exe.Split('\\').Any(p => p == ".."))
                    {
                        result.Problems.Add(label + ": \"exe\" klasörün içindeki yeri olmalı (ör. \"Vision.exe\" ya da \"bin\\\\Logger.exe\"); atlandı.");
                        continue;
                    }
                }
                if (kind == AppKind.Web && url == null) { result.Problems.Add(label + ": web adresi (\"adres\") yok; atlandı."); continue; }

                int max = j.MaxInstances;
                if (max < 0) { result.Problems.Add(label + ": maksPencere eksi olamaz; 1 kabul edildi."); max = 1; }
                if (max == 0) max = 1;

                string id = Trim(j.Id);
                if (id == null) id = TextFold.Slug(name);
                if (id.Length == 0) id = "uygulama";
                string unique = id;
                for (int n = 2; usedIds.Contains(unique); n++) unique = id + "-" + n;
                if (unique != id && Trim(j.Id) != null) result.Problems.Add(label + ": kimlik \"" + id + "\" tekrar ediyor; \"" + unique + "\" kullanıldı.");
                usedIds.Add(unique);

                var roles = new List<string>();
                if (j.Roles != null)
                    foreach (string r in j.Roles) { string t = Trim(r); if (t != null) roles.Add(t); }

                var procNames = new List<string>();
                if (j.ProcessNames != null)
                    foreach (string pn in j.ProcessNames)
                    {
                        string t = Trim(pn);
                        if (t == null) continue;
                        if (t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) t = t.Substring(0, t.Length - 4);
                        procNames.Add(t);
                    }

                var entry = new AppEntry
                {
                    Id = unique,
                    Name = name,
                    Description = Trim(j.Description) ?? "",
                    Kind = kind,
                    Arguments = Trim(j.Arguments) ?? "",
                    Url = kind == AppKind.Web ? url : null,
                    IconPath = Trim(j.Icon) != null ? ResolveFile(Trim(j.Icon), baseFolder) : null,
                    Roles = roles.AsReadOnly(),
                    ProcessNames = procNames.AsReadOnly(),
                    MaxInstances = max,
                };
                if (kind == AppKind.Desktop && folder != null)
                {
                    // Ortak klasörden yüklenen uygulama: yerel kopyadaki exe çalıştırılır (G5.1). Yerel klasör adı ASCII kimlik.
                    entry.SourceFolder = ResolveFile(folder, baseFolder);
                    entry.ExeRelative = exe;
                    entry.NotesRelative = Trim(j.Notes) ?? ReleaseNotes.FileName;
                    entry.InstallFolder = System.IO.Path.Combine(installRoot ?? "", unique);
                    entry.Path = System.IO.Path.Combine(entry.InstallFolder, exe);
                    string wd = Trim(j.WorkingDirectory);
                    entry.WorkingDirectory = wd != null ? System.IO.Path.Combine(entry.InstallFolder, wd) : null;
                }
                else if (kind == AppKind.Desktop)
                {
                    entry.Path = ResolveFile(path, baseFolder);
                    entry.WorkingDirectory = Trim(j.WorkingDirectory) != null ? ResolveFile(Trim(j.WorkingDirectory), baseFolder) : null;
                }
                result.Apps.Add(entry);
            }
            return result;
        }

        /// <summary>
        /// Ortam değişkenlerini açar (%USERPROFILE% gibi), çevreleyen tırnakları kaldırır ve göreli yolu baseFolder'a göre
        /// çözer. Ağ yolları (\\sunucu\...) olduğu gibi kalır.
        /// </summary>
        internal static string ResolveFile(string value, string baseFolder)
        {
            if (value == null) return null;
            string v = Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
            try
            {
                if (!System.IO.Path.IsPathRooted(v) && !string.IsNullOrEmpty(baseFolder))
                    v = System.IO.Path.Combine(baseFolder, v);
                return System.IO.Path.GetFullPath(v);
            }
            catch (Exception)
            {
                return v;   // geçersiz karakterli yol: olduğu gibi bırakılır, başlatırken "bulunamadı" denir
            }
        }

        private static string Trim(string s)
        {
            if (s == null) return null;
            s = s.Trim();
            return s.Length == 0 ? null : s;
        }
    }

    /// <summary>Türkçe harfleri ASCII'ye indirger: arama ("salter" → "Şalter") ve kimlik üretimi için.</summary>
    public static class TextFold
    {
        /// <summary>Küçük harfe çevirir ve Türkçe harfleri ASCII karşılığına indirger (ç→c, ğ→g, ı/İ→i, ö→o, ş→s, ü→u).</summary>
        public static string Fold(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c0 in s)
            {
                char c = c0;
                switch (c)
                {
                    case 'İ': case 'I': case 'ı': sb.Append('i'); continue;
                    case 'Ç': case 'ç': sb.Append('c'); continue;
                    case 'Ğ': case 'ğ': sb.Append('g'); continue;
                    case 'Ö': case 'ö': sb.Append('o'); continue;
                    case 'Ş': case 'ş': sb.Append('s'); continue;
                    case 'Ü': case 'ü': sb.Append('u'); continue;
                }
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        /// <summary>Kimlik için: Fold + harf / rakam dışındakiler tek '-' (baştaki ve sondaki '-' atılır).</summary>
        public static string Slug(string s)
        {
            string f = Fold(s);
            var sb = new StringBuilder(f.Length);
            bool dash = false;
            foreach (char c in f)
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) { sb.Append(c); dash = false; }
                else if (!dash && sb.Length > 0) { sb.Append('-'); dash = true; }
            }
            return sb.ToString().TrimEnd('-');
        }
    }
}
