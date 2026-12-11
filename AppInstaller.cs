using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace Hangar
{
    /// <summary>Yükleme ilerlemesi (arayüz çubuğu ve yüzde için).</summary>
    public sealed class InstallProgress
    {
        public long DoneBytes;
        public long TotalBytes;
        public int DoneFiles;
        public int TotalFiles;

        public int Percent
        {
            get
            {
                if (TotalBytes > 0) return (int)Math.Min(100, DoneBytes * 100 / TotalBytes);
                return TotalFiles > 0 ? DoneFiles * 100 / TotalFiles : 0;
            }
        }
    }

    /// <summary>Yükleme / kaldırma sonucu ve kullanıcıya gösterilecek kısa Türkçe mesaj.</summary>
    public sealed class InstallResult
    {
        public bool Ok;
        public bool Cancelled;
        public string Message;

        public InstallResult(bool ok, string message) { Ok = ok; Message = message; }
    }

    /// <summary>
    /// Ortak klasördeki uygulamayı bu bilgisayara kopyalar (G5.1). Uygulama yalnız exe'den oluşmadığı için klasörün
    /// tamamı (alt klasörlerle) kopyalanır. Kopyalama önce geçici bir klasöre yapılır, bitince eski kopyanın yerine
    /// konur: yarıda kesilen (ağ kopması, iptal) yükleme mevcut kopyayı bozmaz ve yarım klasör bırakmaz.
    /// </summary>
    public static class AppInstaller
    {
        /// <summary>Kopyalama tampon boyutu.</summary>
        internal const int BufferSize = 1024 * 1024;

        /// <summary>Uygulama bu bilgisayarda yüklü mü (yerel kopyada exe var mı)? Yönetilmeyen uygulamalar hep yüklü sayılır.</summary>
        public static bool IsInstalled(AppEntry app)
        {
            if (app.Kind != AppKind.Desktop || !app.IsManaged) return true;
            return !string.IsNullOrEmpty(app.Path) && File.Exists(app.Path);
        }

        /// <summary>
        /// Klasörü kopyalar. Uygulama açıkken çağrılmamalıdır (çağıran denetler). Hata fırlatmaz: sonuç InstallResult'tadır.
        /// progress her dosyada ve her tamponda çağrılır (arka plan iş parçacığından).
        /// </summary>
        /// <param name="keepBackup">
        /// Güncelleme (G8.3): var olan kopya silinmez, yedek klasörüne alınır (bir önceki yedeğin yerine); kullanıcı yeni
        /// sürümde sorun görürse <see cref="RestorePrevious"/> ile ona döner.
        /// </param>
        public static InstallResult Install(AppEntry app, Action<InstallProgress> progress, CancellationToken cancel, bool keepBackup = false)
        {
            string verb = keepBackup ? "güncellendi" : "yüklendi";
            string fail = keepBackup ? " güncellenemedi" : " yüklenemedi";
            if (!app.IsManaged) return new InstallResult(false, app.Name + " ortak klasörden yüklenen bir uygulama değil");
            if (!Directory.Exists(app.SourceFolder))
                return Log(app, new InstallResult(false, app.Name + fail + ": ortak klasöre ulaşılamıyor (" + app.SourceFolder + ")"));
            if (!File.Exists(app.SourceExe))
                return Log(app, new InstallResult(false, app.Name + fail + ": klasörde " + app.ExeRelative + " yok (" + app.SourceFolder + ")"));

            string root = Path.GetDirectoryName(app.InstallFolder);
            string temp = Path.Combine(root, "." + app.Id + ".yukleniyor-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Directory.CreateDirectory(root);
                CleanupLeftovers(root, app.Id);
                List<string> files = Directory.GetFiles(app.SourceFolder, "*", SearchOption.AllDirectories).ToList();
                var p = new InstallProgress { TotalFiles = files.Count };
                foreach (string f in files) p.TotalBytes += new FileInfo(f).Length;
                Report(progress, p);

                Directory.CreateDirectory(temp);
                foreach (string dir in Directory.GetDirectories(app.SourceFolder, "*", SearchOption.AllDirectories))
                    Directory.CreateDirectory(Path.Combine(temp, Relative(app.SourceFolder, dir)));
                var buffer = new byte[BufferSize];
                foreach (string f in files)
                {
                    cancel.ThrowIfCancellationRequested();
                    string target = Path.Combine(temp, Relative(app.SourceFolder, f));
                    using (var src = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var dst = new FileStream(target, FileMode.CreateNew, FileAccess.Write))
                    {
                        int n;
                        while ((n = src.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            cancel.ThrowIfCancellationRequested();
                            dst.Write(buffer, 0, n);
                            p.DoneBytes += n;
                            Report(progress, p);
                        }
                    }
                    File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(f));
                    p.DoneFiles++;
                    Report(progress, p);
                }

                // Eski kopya önce kenara alınır, yenisi yerine konur, sonra eskisi silinir
                string old = null;
                if (Directory.Exists(app.InstallFolder))
                {
                    old = Path.Combine(root, "." + app.Id + ".eski-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                    Directory.Move(app.InstallFolder, old);
                }
                Directory.Move(temp, app.InstallFolder);
                temp = null;
                if (old != null)
                {
                    if (keepBackup) KeepAsBackup(app, old);
                    else TryDelete(old);
                }
                return Log(app, new InstallResult(true, app.Name + " " + verb));
            }
            catch (OperationCanceledException)
            {
                return Log(app, new InstallResult(false, app.Name + (keepBackup ? " güncellemesi" : " yüklemesi") + " iptal edildi") { Cancelled = true });
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical(fail.Trim() + ": " + app.Name + " (" + app.SourceFolder + " → " + app.InstallFolder + ")", ex);
                return Log(app, new InstallResult(false, app.Name + fail + ": " + DescribeCopy(ex)));
            }
            finally
            {
                if (temp != null) TryDelete(temp);
            }
        }

        /// <summary>Yerel kopyayı siler (uygulamanın kendi ayarları başka yerde olduğu için silinmez). Uygulama açıkken çağrılmamalı.</summary>
        public static InstallResult Uninstall(AppEntry app)
        {
            if (!app.IsManaged) return new InstallResult(false, app.Name + " ortak klasörden yüklenen bir uygulama değil");
            try
            {
                if (Directory.Exists(app.InstallFolder)) Directory.Delete(app.InstallFolder, true);
                string backup = BackupFolder(app);
                if (backup != null && Directory.Exists(backup)) Directory.Delete(backup, true);
                // Masaüstü kısayolu yalnız Hangar'ın koyduğu kısayolsa (bu yerel exe'yi gösteriyorsa) silinir:
                // kullanıcının aynı adlı başka bir kısayolu (ör. ortak klasördeki exe'ye) kalır.
                string lnk = ShortcutPath(app);
                if (File.Exists(lnk) && WindowsProcessHost.SamePath(ShortcutTarget(lnk) ?? "", app.Path)) File.Delete(lnk);
                return Log(app, new InstallResult(true, app.Name + " bu bilgisayardan kaldırıldı"));
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("kaldırılamadı: " + app.Name + " (" + app.InstallFolder + ")", ex);
                return Log(app, new InstallResult(false, app.Name + " kaldırılamadı: " + DescribeCopy(ex)));
            }
        }

        // ---------- Yedek ve önceki sürüme dönme (G8.3) ----------

        /// <summary>
        /// Güncellemeden önceki sürümün saklandığı klasör: <c>%LOCALAPPDATA%\Hangar\Yedekler\&lt;kimlik&gt;</c> (yüklü
        /// uygulamalar klasörünün yanında). Uygulama başına bir yedek tutulur.
        /// </summary>
        public static string BackupFolder(AppEntry app)
        {
            if (app == null || string.IsNullOrEmpty(app.InstallFolder)) return null;
            string root = Path.GetDirectoryName(Path.GetDirectoryName(app.InstallFolder.TrimEnd('\\', '/')));
            return root == null ? null : Path.Combine(root, BackupFolderName, app.Id);
        }

        public const string BackupFolderName = "Yedekler";

        /// <summary>Önceki sürüme dönülebilir mi (yedekte exe var mı)?</summary>
        public static bool HasBackup(AppEntry app)
        {
            string b = BackupFolder(app);
            return b != null && app.IsManaged && File.Exists(Path.Combine(b, app.ExeRelative ?? ""));
        }

        /// <summary>Yedekteki exe'nin sürümü (yoksa tarihi) — menüde "Önceki sürüme dön (v1.13)".</summary>
        public static string BackupLabel(AppEntry app)
        {
            if (!HasBackup(app)) return null;
            string exe = Path.Combine(BackupFolder(app), app.ExeRelative);
            string v = AppVersions.Read(exe);
            return v != null ? "v" + v : File.GetLastWriteTime(exe).ToString("dd.MM.yyyy") + " tarihli";
        }

        private static void KeepAsBackup(AppEntry app, string oldCopy)
        {
            try
            {
                string backup = BackupFolder(app);
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                if (Directory.Exists(backup)) Directory.Delete(backup, true);
                Directory.Move(oldCopy, backup);
            }
            catch (Exception ex)
            {
                // Güncelleme yapıldı; yalnız yedek tutulamadı (ör. farklı disk): eski kopya silinir
                ErrorText.LogTechnical("yedek alınamadı: " + app.Name, ex);
                TryDelete(oldCopy);
            }
        }

        /// <summary>
        /// Önceki sürüme döner: yedekteki kopya yerine konur, şimdiki kopya yedeğe alınır (yani yeniden "önceki sürüme
        /// dön" denirse yeni sürüme geri gelinir). Uygulama açıkken çağrılmamalı. Bir adım başarısız olursa geri alınır.
        /// </summary>
        public static InstallResult RestorePrevious(AppEntry app)
        {
            if (!HasBackup(app)) return new InstallResult(false, app.Name + " için saklanmış önceki sürüm yok");
            string backup = BackupFolder(app);
            string label = BackupLabel(app);
            string swap = Path.Combine(Path.GetDirectoryName(app.InstallFolder), "." + app.Id + ".eski-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            bool movedCurrent = false;
            try
            {
                if (Directory.Exists(app.InstallFolder)) { Directory.Move(app.InstallFolder, swap); movedCurrent = true; }
                try { Directory.Move(backup, app.InstallFolder); }
                catch
                {
                    if (movedCurrent) Directory.Move(swap, app.InstallFolder);   // şimdiki kopya yerine döner
                    throw;
                }
                if (movedCurrent) Directory.Move(swap, backup);
                return Log(app, new InstallResult(true, app.Name + " önceki sürüme döndü (" + label + ")"));
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("önceki sürüme dönülemedi: " + app.Name, ex);
                return Log(app, new InstallResult(false, app.Name + " önceki sürüme döndürülemedi: " + DescribeCopy(ex)));
            }
        }

        /// <summary>Masaüstündeki kısayolun yolu ("&lt;ad&gt;.lnk"; dosya adında kullanılamayan karakterler atılır).</summary>
        public static string ShortcutPath(AppEntry app)
        {
            string name = new string(app.Name.Where(c => Array.IndexOf(Path.GetInvalidFileNameChars(), c) < 0).ToArray()).Trim();
            if (name.Length == 0) name = app.Id;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), name + ".lnk");
        }

        /// <summary>Masaüstüne yerel exe'yi açan kısayol koyar (Windows Script Host ile; ek kütüphane gerekmez).</summary>
        public static InstallResult CreateDesktopShortcut(AppEntry app)
        {
            try
            {
                string lnk = ShortcutPath(app);
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(shellType);
                object link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                Type linkType = link.GetType();
                linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { app.Path });
                linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link,
                    new object[] { !string.IsNullOrEmpty(app.WorkingDirectory) ? app.WorkingDirectory : Path.GetDirectoryName(app.Path) });
                if (!string.IsNullOrEmpty(app.Arguments)) linkType.InvokeMember("Arguments", BindingFlags.SetProperty, null, link, new object[] { app.Arguments });
                if (!string.IsNullOrEmpty(app.Description)) linkType.InvokeMember("Description", BindingFlags.SetProperty, null, link, new object[] { app.Description });
                linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
                return Log(app, new InstallResult(true, app.Name + " için masaüstüne kısayol kondu"));
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("kısayol oluşturulamadı: " + app.Name, ex);
                return Log(app, new InstallResult(false, app.Name + " için kısayol oluşturulamadı"));
            }
        }

        /// <summary>Kısayolun gösterdiği dosya; okunamazsa null.</summary>
        private static string ShortcutTarget(string lnk)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(shellType);
                object link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                return link.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, link, null) as string;
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("kısayol okunamadı (" + lnk + ")", ex);
                return null;
            }
        }

        /// <summary>Önceki yarım kalmış yüklemelerden kalan geçici klasörler (Hangar kapanmış / bilgisayar kapanmış olabilir).</summary>
        private static void CleanupLeftovers(string root, string id)
        {
            foreach (string d in Directory.GetDirectories(root, "." + id + ".*"))
                TryDelete(d);
        }

        private static string Relative(string root, string full)
        {
            string r = root.TrimEnd('\\', '/') + "\\";
            return full.StartsWith(r, StringComparison.OrdinalIgnoreCase) ? full.Substring(r.Length) : Path.GetFileName(full);
        }

        private static void TryDelete(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch (Exception ex) { ErrorText.LogTechnical("geçici klasör silinemedi (" + dir + ")", ex); }
        }

        private static void Report(Action<InstallProgress> progress, InstallProgress p)
        {
            if (progress != null) progress(p);
        }

        /// <summary>Kopyalama / silme hatasının Türkçe nedeni.</summary>
        internal static string DescribeCopy(Exception ex)
        {
            if (ex is UnauthorizedAccessException) return "erişim izni yok ya da bir dosya kullanımda";
            if (ex is DirectoryNotFoundException) return "klasör bulunamadı";
            if (ex is PathTooLongException) return "dosya yolu çok uzun";
            var io = ex as IOException;
            if (io != null)
            {
                int code = io.HResult & 0xFFFF;
                if (code == 32 || code == 33) return "bir dosya başka bir program tarafından kullanılıyor";
                if (code == 112) return "diskte yer yok";
                if (code == 53 || code == 64 || code == 67) return "ortak klasörle bağlantı koptu";
                return "dosya kopyalanamadı";
            }
            return "beklenmeyen hata (ayrıntı hatalar.log'da)";
        }

        private static InstallResult Log(AppEntry app, InstallResult r)
        {
            ActivityLog.Write(app.Name, r.Message);
            return r;
        }
    }
}
