using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Hangar
{
    /// <summary>
    /// Uygulama simgeleri (G4.7): apps.json'daki "simge" dosyası, yoksa doğrudan exe'nin kendi simgesi — uygulama yüklü
    /// değilse ortak klasördeki exe'den. Çekilen simge %LOCALAPPDATA%\Hangar\simgeler altına png olarak saklanır; sanal
    /// makineye ulaşılamadığında ve sonraki açılışlarda oradan gösterilir. Ağdan okuma arka planda yapılır (LoadFull).
    /// </summary>
    public static class AppIcons
    {
        /// <summary>Exe'den çekilen simgenin boyutu (kartta 34 px çizilir; büyük çekmek küçültünce net durur).</summary>
        internal const int ExtractSize = 48;

        private static readonly object Lock = new object();
        private static readonly Dictionary<string, Image> Memory = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Diskteki simge önbelleği; testlerde geçici klasöre çevrilir.</summary>
        internal static string CacheFolder = Path.Combine(LocalPaths.Root, "simgeler");

        /// <summary>Ağa çıkmadan hemen gösterilebilen simge: bellekte ya da diskteki önbellekte varsa; yoksa null.</summary>
        public static Image Cached(AppEntry app)
        {
            Image img;
            lock (Lock) if (Memory.TryGetValue(app.Id, out img)) return img;
            img = ReadPng(CachePath(app));
            if (img != null) lock (Lock) Memory[app.Id] = img;
            return img;
        }

        /// <summary>Yalnız bellekte olan simge (sık çağrılan çizimler için; dosyaya bakmaz).</summary>
        public static Image Peek(AppEntry app)
        {
            Image img;
            lock (Lock) return Memory.TryGetValue(app.Id, out img) ? img : null;
        }

        /// <summary>
        /// Simgeyi kaynağından okur (ağ klasörüne çıkabilir: arka planda çağrılmalı). Sıra: "simge" dosyası, yerel (yüklü)
        /// exe, ortak klasördeki exe. Bulunursa disk önbelleğine yazılır. Hiçbirinden okunamazsa önbellektekini döner.
        /// </summary>
        public static Image LoadFull(AppEntry app)
        {
            Image img = null;
            try
            {
                if (!string.IsNullOrEmpty(app.IconPath) && File.Exists(app.IconPath)) img = FromImageFile(app.IconPath);
                if (img == null && app.Kind == AppKind.Desktop)
                {
                    if (!string.IsNullOrEmpty(app.Path) && File.Exists(app.Path)) img = FromExe(app.Path, ExtractSize);
                    if (img == null && app.IsManaged && File.Exists(app.SourceExe)) img = FromExe(app.SourceExe, ExtractSize);
                }
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("simge yüklenemedi (" + app.Name + ")", ex);
                img = null;
            }
            if (img == null) return Cached(app);
            SavePng(img, CachePath(app));
            lock (Lock) Memory[app.Id] = img;
            return img;
        }

        /// <summary>Liste yenilenince bellekteki simgeler bırakılır (yeniden okunur). Kartlar hâlâ kullanıyor olabileceği için Dispose edilmez.</summary>
        public static void Clear()
        {
            lock (Lock) Memory.Clear();
        }

        /// <summary>
        /// Exe'nin (ya da dll / ico) ilk simgesi, istenen boyutta. PrivateExtractIcons ağ yollarıyla (\\sunucu\...) da
        /// çalışır; .NET'in Icon.ExtractAssociatedIcon'u ağ yolunu kabul etmez — yüklü olmayan uygulamaların simgesi bu
        /// yüzden gelmiyordu. Simgesi olmayan exe'de null.
        /// </summary>
        public static Image FromExe(string path, int size)
        {
            var handles = new IntPtr[1];
            var ids = new int[1];
            uint n = PrivateExtractIcons(path, 0, size, size, handles, ids, 1, 0);
            if (n == 0 || n == 0xFFFFFFFF || handles[0] == IntPtr.Zero) return null;
            try
            {
                using (Icon ico = Icon.FromHandle(handles[0])) return ico.ToBitmap();
            }
            finally { DestroyIcon(handles[0]); }
        }

        private static Image FromImageFile(string path)
        {
            if (path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                using (var ico = new Icon(path, ExtractSize, ExtractSize)) return ico.ToBitmap();
            if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                return FromExe(path, ExtractSize);
            byte[] bytes = File.ReadAllBytes(path);   // dosya kilitlenmesin diye bellekten
            using (var ms = new MemoryStream(bytes))
            using (Image src = Image.FromStream(ms)) return new Bitmap(src);
        }

        private static string CachePath(AppEntry app)
        {
            return Path.Combine(CacheFolder, app.Id + ".png");
        }

        internal static Image ReadPng(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                byte[] bytes = File.ReadAllBytes(path);
                using (var ms = new MemoryStream(bytes))
                using (Image src = Image.FromStream(ms)) return new Bitmap(src);
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("önbellekteki simge okunamadı (" + path + ")", ex);
                return null;
            }
        }

        internal static void SavePng(Image img, string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp = path + ".tmp";
                lock (Lock) img.Save(tmp, ImageFormat.Png);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception ex) { ErrorText.LogTechnical("simge önbelleğe yazılamadı (" + path + ")", ex); }
        }

        private static readonly Color[] Tints =
        {
            Color.FromArgb(0x3B, 0xC9, 0xDB), Color.FromArgb(0xB1, 0x97, 0xFC), Color.FromArgb(0xF0, 0xB4, 0x29),
            Color.FromArgb(0x4C, 0xC7, 0x64), Color.FromArgb(0x74, 0xA9, 0xFF), Color.FromArgb(0xFF, 0x7A, 0x7D),
        };

        /// <summary>Baş harf zemini için uygulamaya özgü, her açılışta aynı kalan renk.</summary>
        public static Color TintFor(string id)
        {
            int h = 0;
            foreach (char c in id ?? "") h = unchecked(h * 31 + c);
            return Tints[(h & 0x7fffffff) % Tints.Length];
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint PrivateExtractIcons(string file, int index, int cx, int cy, IntPtr[] icons, int[] ids, uint count, uint flags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);
    }

    /// <summary>Exe'nin sürüm bilgisi (G4.8): dosyanın Özellikler → Ayrıntılar sekmesindeki ürün / dosya sürümü.</summary>
    public static class AppVersions
    {
        /// <summary>
        /// Kartta gösterilecek sürüm: yüklüyse bu bilgisayardaki exe'nin, değilse ortak klasördeki exe'nin. Okunamazsa ya
        /// da exe'de sürüm yoksa null. Ağ klasörüne çıkabilir: arka planda çağrılmalı.
        /// </summary>
        public static string ForApp(AppEntry app)
        {
            if (app.Kind != AppKind.Desktop) return null;
            if (!string.IsNullOrEmpty(app.Path) && File.Exists(app.Path)) return Read(app.Path);
            if (app.IsManaged && File.Exists(app.SourceExe)) return Read(app.SourceExe);
            return null;
        }

        public static string Read(string exePath)
        {
            try
            {
                FileVersionInfo v = FileVersionInfo.GetVersionInfo(exePath);
                return Format(v.ProductVersion) ?? Format(v.FileVersion);
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("sürüm okunamadı (" + exePath + ")", ex);
                return null;
            }
        }

        /// <summary>
        /// "1.13.0.0" → "1.13", "1, 2, 3, 0" → "1.2.3", "2.4.1+abc" → "2.4.1". Sondaki sıfırlar atılır ama en az iki
        /// parça kalır; "0.0.0.0" ve sayı olmayan değerler null.
        /// </summary>
        public static string Format(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            var sb = new StringBuilder();
            foreach (char c in raw.Replace(',', '.').Replace(" ", ""))
            {
                if ((c >= '0' && c <= '9') || c == '.') sb.Append(c);
                else break;
            }
            var parts = new List<string>(sb.ToString().Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries));
            if (parts.Count == 0) return null;
            for (int i = 0; i < parts.Count; i++) parts[i] = parts[i].TrimStart('0').Length == 0 ? "0" : parts[i].TrimStart('0');
            while (parts.Count > 2 && parts[parts.Count - 1] == "0") parts.RemoveAt(parts.Count - 1);
            if (parts.TrueForAll(p => p == "0")) return null;
            if (parts.Count == 1) parts.Add("0");
            return string.Join(".", parts);
        }
    }
}
