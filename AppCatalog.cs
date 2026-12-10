using System;
using System.Collections.Generic;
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
        /// <summary>Dosya hiç okunamadıysa (biçim hatası, erişim) Türkçe neden; okunduysa null.</summary>
        public string Error;
        /// <summary>Okunan dosyanın yolu.</summary>
        public string Path;
    }

    /// <summary>
    /// Uygulama listesi (apps.json): nerede durduğu, okunması, doğrulanması ve ilk açılışta örnek dosyanın yazılması (G2).
    /// </summary>
    public static class AppCatalogStore
    {
        public const string FileName = "apps.json";
        /// <summary>Exe'ye gömülü örnek liste (ilk açılışta apps.json yoksa yazılır).</summary>
        internal const string ExampleResource = "Hangar.apps.ornek.json";

        /// <summary>Exe'nin yanındaki apps.json: varsa bu kullanılır (ağ klasöründen herkese aynı liste dağıtılabilsin).</summary>
        public static string ExeSidePath
        {
            get { return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FileName); }
        }

        /// <summary>Kullanıcıya özel liste: %APPDATA%\Hangar\apps.json.</summary>
        public static string UserPath
        {
            get { return System.IO.Path.Combine(SettingsStore.DataFolder, FileName); }
        }

        /// <summary>
        /// Kullanılacak dosya: exe'nin yanında apps.json varsa o (ortak liste), yoksa %APPDATA%\Hangar\apps.json.
        /// </summary>
        public static string ResolvePath()
        {
            return File.Exists(ExeSidePath) ? ExeSidePath : UserPath;
        }

        /// <summary>Dosya yoksa gömülü örnek listeyi yazar. Yazıldıysa true.</summary>
        public static bool EnsureExample(string path)
        {
            if (File.Exists(path)) return false;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            File.WriteAllText(path, ReadExample(), new UTF8Encoding(false));
            return true;
        }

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

        /// <summary>Dosyayı okur ve doğrular. Hata fırlatmaz: sorun Error / Problems alanlarındadır.</summary>
        public static CatalogLoadResult Load(string path)
        {
            string text;
            try
            {
                text = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (FileNotFoundException)
            {
                var r = new CatalogLoadResult { Path = path, Error = "Uygulama listesi bulunamadı: " + path };
                return r;
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("apps.json okunamadı (" + path + ")", ex);
                return new CatalogLoadResult { Path = path, Error = "Uygulama listesi okunamadı (dosya açık ya da erişim izni yok): " + path };
            }
            CatalogLoadResult result = Parse(text, System.IO.Path.GetDirectoryName(path));
            result.Path = path;
            return result;
        }

        /// <summary>
        /// JSON metnini uygulama listesine çevirir. baseFolder: göreli yolların çözüleceği klasör (apps.json'un klasörü).
        /// Kurallar (G2.3): adı olmayan, yolu / adresi olmayan kayıt atlanır; tür verilmemişse adresten çıkarılır;
        /// maksPencere verilmemişse 1; kimlik yoksa addan türetilir, tekrar ederse sonuna sayı eklenir.
        /// </summary>
        public static CatalogLoadResult Parse(string json, string baseFolder)
        {
            var result = new CatalogLoadResult();
            AppCatalogJson file;
            try
            {
                string clean = (json ?? "").TrimStart('﻿');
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
                AppKind kind;
                string kindText = Trim(j.Kind);
                if (kindText == null) kind = (path == null && url != null) ? AppKind.Web : AppKind.Desktop;
                else if (TextFold.Fold(kindText) == "web") kind = AppKind.Web;
                else if (TextFold.Fold(kindText) == "masaustu") kind = AppKind.Desktop;
                else
                {
                    result.Problems.Add(label + ": tür \"" + kindText + "\" tanınmadı (\"masaustu\" ya da \"web\" olmalı); atlandı.");
                    continue;
                }

                if (kind == AppKind.Desktop && path == null) { result.Problems.Add(label + ": çalıştırma yolu (\"yol\") yok; atlandı."); continue; }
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

                result.Apps.Add(new AppEntry
                {
                    Id = unique,
                    Name = name,
                    Description = Trim(j.Description) ?? "",
                    Kind = kind,
                    Path = kind == AppKind.Desktop ? ResolveFile(path, baseFolder) : null,
                    Arguments = Trim(j.Arguments) ?? "",
                    WorkingDirectory = Trim(j.WorkingDirectory) != null ? ResolveFile(Trim(j.WorkingDirectory), baseFolder) : null,
                    Url = kind == AppKind.Web ? url : null,
                    IconPath = Trim(j.Icon) != null ? ResolveFile(Trim(j.Icon), baseFolder) : null,
                    Roles = roles.AsReadOnly(),
                    MaxInstances = max,
                });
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
