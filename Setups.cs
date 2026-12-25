using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Hangar
{
    /// <summary>Kurulumlar sekmesindeki bir kurulum (G12): ortak klasördeki bir alt klasör ya da tek bir dosya.</summary>
    public sealed class SetupItem
    {
        /// <summary>Kategori\Ad (benzersiz; menü ve alma işleri bununla tutulur).</summary>
        public string Id;
        public string Category;
        /// <summary>Kartta görünen ad: klasörün ya da dosyanın adı ("VxWorks 7.0", "npp.8.6.Installer.x64.exe").</summary>
        public string Name;
        /// <summary>aciklama.txt'nin ilk satırları (yoksa null).</summary>
        public string Description;
        /// <summary>Ortak klasördeki tam yol.</summary>
        public string SourcePath;
        public bool IsFolder;
        /// <summary>Toplam boyut; hesaplanmadıysa -1.</summary>
        public long Size = -1;

        /// <summary>Türü: "Klasör", "Kurulum (exe)", "Windows Installer (msi)", "Disk görüntüsü (iso)", "Arşiv (zip)".</summary>
        public string KindText
        {
            get
            {
                if (IsFolder) return "Klasör";
                switch (Path.GetExtension(Name).ToLowerInvariant())
                {
                    case ".exe": return "Kurulum (exe)";
                    case ".msi": return "Windows Installer (msi)";
                    case ".iso": return "Disk görüntüsü (iso)";
                    case ".zip": return "Arşiv (zip)";
                    case ".7z": return "Arşiv (7z)";
                    default: return "Dosya";
                }
            }
        }

        /// <summary>Kartta baş harfler (uzantısız ad).</summary>
        public string Monogram
        {
            get
            {
                string n = IsFolder ? Name : Path.GetFileNameWithoutExtension(Name);
                var e = new AppEntry { Name = n };
                return e.Monogram;
            }
        }
    }

    /// <summary>
    /// Kurulumlar listesi klasörden okunur (G12.1), JSON yazmak gerekmez:
    /// <code>
    /// \\18.210.6.81\HangarKurulumlar\
    ///     WindRiver VxWorks\VxWorks 7.0\      ← bir kart (klasör; içinde isteğe bağlı aciklama.txt)
    ///     Yardımcı araçlar\npp.8.6.exe        ← bir kart (tek dosya)
    ///     kurulum.msi                         ← kategorisiz: "Diğer"
    /// </code>
    /// Nokta ya da alt çizgiyle başlayan ve .yeni / .eski / .tmp ile biten adlar atlanır (yayınlama sırasında geçici
    /// adlar). Kategoriler alfabetik, aynı kategorideki kurulumlar ada göre; adlardaki sayılar büyükten küçüğe (en yeni
    /// sürüm üstte: VxWorks 7.0, VxWorks 6.9).
    /// </summary>
    public static class SetupCatalog
    {
        public const string DefaultShareName = "HangarKurulumlar";
        public const string DescriptionFile = "aciklama.txt";
        public const string OtherCategory = "Diğer";

        private static readonly string[] IgnoredFiles = { DescriptionFile, "desktop.ini", "thumbs.db" };

        /// <summary>
        /// Kurulumlar klasörü: apps.json'daki "kurulumKlasoru"; yoksa ana listenin sunucusundaki HangarKurulumlar
        /// (\\18.210.6.81\Hangar\apps.json → \\18.210.6.81\HangarKurulumlar); liste ağda değilse null.
        /// </summary>
        public static string FolderFor(string listed, string catalogPath)
        {
            if (!string.IsNullOrWhiteSpace(listed)) return listed.Trim();
            string host = AppUpdater.UncHost(catalogPath);
            return host == null ? null : @"\\" + host + @"\" + DefaultShareName;
        }

        public static bool Skipped(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            string n = name.ToLowerInvariant();
            return n.StartsWith(".") || n.StartsWith("_") || n.EndsWith(".yeni") || n.EndsWith(".eski") || n.EndsWith(".tmp") ||
                   n.EndsWith(".partial") || n.EndsWith(".crdownload") || IgnoredFiles.Contains(n);
        }

        /// <summary>Klasörü tarar (boyutlar hesaplanmaz: -1). Klasör yoksa ya da okunamazsa hata fırlatır.</summary>
        public static List<SetupItem> Scan(string root)
        {
            var items = new List<SetupItem>();
            foreach (string cat in Directory.GetDirectories(root))
            {
                string catName = Path.GetFileName(cat);
                if (Skipped(catName)) continue;
                foreach (string d in Directory.GetDirectories(cat))
                    if (!Skipped(Path.GetFileName(d))) items.Add(FolderItem(catName, d));
                foreach (string f in Directory.GetFiles(cat))
                    if (!Skipped(Path.GetFileName(f))) items.Add(FileItem(catName, f));
            }
            foreach (string f in Directory.GetFiles(root))
                if (!Skipped(Path.GetFileName(f))) items.Add(FileItem(OtherCategory, f));
            items.Sort(Compare);
            return items;
        }

        private static SetupItem FolderItem(string category, string dir)
        {
            string name = Path.GetFileName(dir);
            return new SetupItem
            {
                Id = category + "\\" + name, Category = category, Name = name, SourcePath = dir, IsFolder = true,
                Description = ReadDescription(Path.Combine(dir, DescriptionFile)),
            };
        }

        private static SetupItem FileItem(string category, string file)
        {
            string name = Path.GetFileName(file);
            return new SetupItem
            {
                Id = category + "\\" + name, Category = category, Name = name, SourcePath = file, IsFolder = false,
                Description = ReadDescription(Path.Combine(Path.GetDirectoryName(file), Path.GetFileNameWithoutExtension(file) + ".aciklama.txt")),
            };
        }

        /// <summary>aciklama.txt'nin ilk 400 karakteri (satırlar boşlukla birleşir); yoksa null.</summary>
        internal static string ReadDescription(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string t = File.ReadAllText(path, Encoding.UTF8).Trim();
                t = Regex.Replace(t, @"\s+", " ");
                if (t.Length > 400) t = t.Substring(0, 397) + "…";
                return t.Length == 0 ? null : t;
            }
            catch { return null; }
        }

        /// <summary>Kategori (Diğer en sonda), sonra ad: metin parçaları alfabetik, sayılar büyükten küçüğe.</summary>
        public static int Compare(SetupItem a, SetupItem b)
        {
            bool ao = a.Category == OtherCategory, bo = b.Category == OtherCategory;
            if (ao != bo) return ao ? 1 : -1;
            int c = string.Compare(a.Category, b.Category, StringComparison.CurrentCultureIgnoreCase);
            return c != 0 ? c : NaturalDescending(a.Name, b.Name);
        }

        private static readonly Regex Parts = new Regex(@"\d+|\D+", RegexOptions.Compiled);

        /// <summary>"VxWorks 7.0" önce "VxWorks 6.9"; "VxWorks 10" önce "VxWorks 9"; metin kısımları A→Z.</summary>
        public static int NaturalDescending(string a, string b)
        {
            MatchCollection x = Parts.Matches(a ?? ""), y = Parts.Matches(b ?? "");
            for (int i = 0; i < Math.Min(x.Count, y.Count); i++)
            {
                string p = x[i].Value, q = y[i].Value;
                bool pn = char.IsDigit(p[0]), qn = char.IsDigit(q[0]);
                int c;
                if (pn && qn)
                {
                    decimal dp = decimal.Parse(p.Length > 25 ? p.Substring(0, 25) : p);
                    decimal dq = decimal.Parse(q.Length > 25 ? q.Substring(0, 25) : q);
                    c = dq.CompareTo(dp);   // büyük sayı önce
                }
                else c = string.Compare(p, q, StringComparison.CurrentCultureIgnoreCase);
                if (c != 0) return c;
            }
            return x.Count.CompareTo(y.Count);
        }

        /// <summary>
        /// Bilgisayara alınmış kurulumda çalıştırılacak dosya: tek dosyada kendisi (exe çalışır, msi kurulur, iso Windows'ta
        /// bağlanır, zip açılır); klasörde sırasıyla setup.exe, install.exe, klasördeki tek .msi, tek .exe, tek .iso.
        /// Bulunamazsa null (klasör açılır).
        /// </summary>
        public static string Launcher(string localPath, bool isFolder)
        {
            try
            {
                if (!isFolder) return File.Exists(localPath) ? localPath : null;
                if (!Directory.Exists(localPath)) return null;
                string[] files = Directory.GetFiles(localPath);
                foreach (string preferred in new[] { "setup.exe", "install.exe", "installer.exe", "kurulum.exe" })
                {
                    string f = files.FirstOrDefault(x => string.Equals(Path.GetFileName(x), preferred, StringComparison.OrdinalIgnoreCase));
                    if (f != null) return f;
                }
                foreach (string ext in new[] { ".msi", ".exe", ".iso" })
                {
                    string[] m = files.Where(x => string.Equals(Path.GetExtension(x), ext, StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (m.Length == 1) return m[0];
                }
                return null;
            }
            catch { return null; }
        }
    }

    /// <summary>
    /// Kurulumları bilgisayara alma (G12.2): varsayılan İndirilenler\Hangar\&lt;Kategori&gt;\&lt;Ad&gt;. Önce geçici adla kopyalanır,
    /// bitince adı verilir: yarıda kesilen alma bir şey bırakmaz, son klasörün / dosyanın varlığı "alındı" demektir.
    /// Ortak klasörde son 2 dakikada değişen kurulum alınmaz (G11.2).
    /// </summary>
    public static class SetupStore
    {
        /// <summary>İndirilenler\Hangar (kullanıcının İndirilenler klasörü).</summary>
        public static string DefaultRoot
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", AppInfo.DataFolder); }
        }

        public static string RootFor(AppSettings settings)
        {
            return settings != null && !string.IsNullOrWhiteSpace(settings.SetupDownloadFolder) ? settings.SetupDownloadFolder.Trim() : DefaultRoot;
        }

        public static string LocalPath(SetupItem item, string root)
        {
            return Path.Combine(root, Safe(item.Category), Safe(item.Name));
        }

        private static string Safe(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name;
        }

        public static bool IsDownloaded(SetupItem item, string root)
        {
            string p = LocalPath(item, root);
            return item.IsFolder ? Directory.Exists(p) : File.Exists(p);
        }

        /// <summary>Ortak klasördeki kurulumun boyutu (klasörse alt klasörlerle); okunamazsa -1. Ağa çıkar.</summary>
        public static long SourceSize(SetupItem item)
        {
            try
            {
                if (!item.IsFolder) return new FileInfo(item.SourcePath).Length;
                return AppPackage.FolderSize(item.SourcePath);
            }
            catch { return -1; }
        }

        public static InstallResult Download(SetupItem item, string root, Action<InstallProgress> progress, CancellationToken cancel)
        {
            string final = LocalPath(item, root);
            string parent = Path.GetDirectoryName(final);
            string temp = Path.Combine(parent, "." + Safe(item.Name) + ".aliniyor-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                bool exists = item.IsFolder ? Directory.Exists(item.SourcePath) : File.Exists(item.SourcePath);
                if (!exists) return new InstallResult(false, item.Name + " alınamadı: ortak klasörde bulunamadı (" + item.SourcePath + ")");
                string busyFolder = item.IsFolder ? item.SourcePath : Path.GetDirectoryName(item.SourcePath);
                if (ShareSafety.IsBusy(busyFolder, item.IsFolder, DateTime.UtcNow))
                    return new InstallResult(false, item.Name + " alınamadı: " + ShareSafety.BusyMessage) { Busy = true };

                var sources = new List<KeyValuePair<string, string>>();
                if (item.IsFolder)
                {
                    string r = item.SourcePath.TrimEnd('\\') + "\\";
                    foreach (string f in Directory.GetFiles(item.SourcePath, "*", SearchOption.AllDirectories))
                        sources.Add(new KeyValuePair<string, string>(f, f.Substring(r.Length)));
                }
                else sources.Add(new KeyValuePair<string, string>(item.SourcePath, Safe(item.Name)));
                var p = new InstallProgress { TotalFiles = sources.Count };
                foreach (KeyValuePair<string, string> s in sources) p.TotalBytes += new FileInfo(s.Key).Length;
                Directory.CreateDirectory(parent);
                CheckSpace(parent, p.TotalBytes);
                if (progress != null) progress(p);

                Directory.CreateDirectory(temp);
                FileCopier.CopyAll(sources, temp, p, progress, cancel, true);

                if (item.IsFolder)
                {
                    if (Directory.Exists(final)) Directory.Delete(final, true);
                    Directory.Move(temp, final);
                    temp = null;
                }
                else
                {
                    if (File.Exists(final)) File.Delete(final);
                    File.Move(Path.Combine(temp, Safe(item.Name)), final);
                }
                string msg = item.Name + " bilgisayara alındı (" + AppPackage.FormatSize(p.TotalBytes) + ")";
                ActivityLog.Write("Kurulumlar", msg + ": " + final);
                return new InstallResult(true, msg);
            }
            catch (OperationCanceledException)
            {
                return new InstallResult(false, item.Name + " alınması iptal edildi") { Cancelled = true };
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("kurulum alınamadı: " + item.SourcePath + " → " + final, ex);
                string why = ex is IOException && ex.Message.StartsWith("hedefte yer yok") ? ex.Message : AppInstaller.DescribeCopy(ex);
                return new InstallResult(false, item.Name + " alınamadı: " + why);
            }
            finally
            {
                if (temp != null) { try { Directory.Delete(temp, true); } catch { } }
            }
        }

        private static void CheckSpace(string folder, long bytes)
        {
            DriveInfo d = null;
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(folder));
                if (!string.IsNullOrEmpty(root) && !root.StartsWith(@"\\")) d = new DriveInfo(root);
            }
            catch (Exception ex) { ErrorText.LogTechnical("boş alan okunamadı: " + folder, ex); }
            if (d != null && d.IsReady && d.AvailableFreeSpace < bytes + 64L * 1024 * 1024)
                throw new IOException("hedefte yer yok (gereken " + AppPackage.FormatSize(bytes) + ", boş " + AppPackage.FormatSize(d.AvailableFreeSpace) + ")");
        }

        public static InstallResult Delete(SetupItem item, string root)
        {
            string p = LocalPath(item, root);
            try
            {
                if (item.IsFolder) { if (Directory.Exists(p)) Directory.Delete(p, true); }
                else if (File.Exists(p)) File.Delete(p);
                ActivityLog.Write("Kurulumlar", item.Name + " bilgisayardan silindi: " + p);
                return new InstallResult(true, item.Name + " bilgisayardan silindi");
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("kurulum silinemedi: " + p, ex);
                return new InstallResult(false, item.Name + " silinemedi: " + AppInstaller.DescribeCopy(ex));
            }
        }

        /// <summary>Kurulumu başlatır (yoksa klasörü açar). Windows ne yapacağını uzantıdan bilir (exe, msi, iso, zip).</summary>
        public static InstallResult Start(SetupItem item, string root)
        {
            string local = LocalPath(item, root);
            string run = SetupCatalog.Launcher(local, item.IsFolder);
            try
            {
                if (run == null)
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + (item.IsFolder ? local : Path.GetDirectoryName(local)) + "\"") { UseShellExecute = true });
                    return new InstallResult(true, item.Name + ": çalıştırılacak dosya seçilemedi, klasör açıldı");
                }
                Process.Start(new ProcessStartInfo(run) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(run) });
                ActivityLog.Write("Kurulumlar", item.Name + " başlatıldı: " + run);
                return new InstallResult(true, Path.GetFileName(run) + " başlatıldı");
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                return new InstallResult(false, item.Name + ": kurulum iptal edildi (yönetici izni verilmedi)") { Cancelled = true };
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("kurulum başlatılamadı: " + (run ?? local), ex);
                return new InstallResult(false, item.Name + " başlatılamadı: " + ex.Message);
            }
        }
    }
}
