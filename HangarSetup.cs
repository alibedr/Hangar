using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Hangar
{
    /// <summary>
    /// Hangar'ı ortak klasörden bu bilgisayara kurma (G11.1). Ortak klasördeki (ağdaki) Hangar.exe açılınca:
    /// - bu bilgisayarda aynı ya da daha yeni Hangar kuruluysa soru sorulmadan o açılır (ortak klasördeki exe "açıcı" gibi);
    /// - kurulu değilse ya da eskiyse "Hangar bu bilgisayara kurulsun mu?" sorulur; Kur denirse Hangar
    ///   %LOCALAPPDATA%\Programs\Hangar'a kopyalanır, masaüstüne ve Başlat menüsüne kısayol konur ve oradan açılır.
    /// Böylece ilk dağıtımda kullanıcıya "ortak klasördeki Hangar.exe'yi açın" demek yeter; Hangar yanlış yere (ör. Program
    /// Files, yazılamaz) kopyalanmaz ve kurulan Hangar kendini ortak klasörden günceller (G6). Yönetici izni gerekmez.
    /// </summary>
    public static class HangarSetup
    {
        /// <summary>Kurulum klasörü: %LOCALAPPDATA%\Programs\Hangar (kullanıcıya ait, yazılabilir).</summary>
        public static string InstallFolder
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppInfo.DataFolder);
            }
        }

        /// <summary>Klasör ağda mı (UNC yol ya da ağ sürücüsü harfi)?</summary>
        public static bool IsNetworkLocation(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return false;
            if (folder.StartsWith(@"\\")) return true;
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(folder));
                return !string.IsNullOrEmpty(root) && new DriveInfo(root).DriveType == DriveType.Network;
            }
            catch { return false; }
        }

        public enum Decision { Continue, OpenInstalled, AskInstall, AskUpdate }

        /// <summary>Karar kuralı (test edilir): ağdan mı çalışıyor, kurulu sürüm hangisi?</summary>
        public static Decision Decide(bool runningFromNetwork, Version running, Version installed)
        {
            if (!runningFromNetwork) return Decision.Continue;
            if (installed == null) return Decision.AskInstall;
            if (running == null || AppUpdater.Normalize(installed) >= AppUpdater.Normalize(running)) return Decision.OpenInstalled;
            return Decision.AskUpdate;
        }

        /// <summary>
        /// Açılışta, tek kopya denetiminden sonra ve ana pencereden önce (Program.Main). Kurulu Hangar açılacaksa onun yolunu
        /// döndürür (bu Hangar kapanır), yoksa null (bu Hangar açılır).
        /// </summary>
        public static string HandleStart()
        {
            string here = AppDomain.CurrentDomain.BaseDirectory;
            bool network = IsNetworkLocation(here);
            if (!network) return null;
            string target = InstallFolder;
            string localExe = Path.Combine(target, AppUpdater.ExeName);
            Version installed = AppUpdater.ReadExeVersion(target);
            Decision d = Decide(true, AppUpdater.CurrentVersion, installed);
            if (d == Decision.OpenInstalled)
            {
                ErrorText.LogDetail("kurulum: ortak klasörden açıldı; bu bilgisayardaki Hangar " + AppUpdater.Short(installed) + " açılıyor (" + localExe + ")", null);
                return localExe;
            }
            string version = AppUpdater.Short(AppUpdater.CurrentVersion);
            bool update = d == Decision.AskUpdate;
            string heading = update ? "Bilgisayarınızdaki Hangar " + version + " sürümüne güncellensin mi?"
                                    : "Hangar bu bilgisayara kurulsun mu?";
            string message = (update
                    ? "Bilgisayarınızda Hangar " + AppUpdater.Short(installed) + " kurulu; ortak klasörde " + version + " var."
                    : "Hangar şu an ortak klasörden çalışıyor. Bilgisayarınıza kurulursa daha hızlı açılır, ağ yokken de çalışır ve yeni sürümler kendiliğinden gelir.")
                + Environment.NewLine + Environment.NewLine
                + "Kurulacağı yer: " + target + Environment.NewLine
                + "Masaüstüne ve Başlat menüsüne Hangar kısayolu konur. Yönetici izni gerekmez.";
            if (!ThemedDialog.Confirm(null, heading, message, update ? "Güncelle ve aç" : "Kur ve aç", "Ortak klasörden devam et", false))
                return null;
            string error = Install(here, target);
            if (error != null)
            {
                ThemedDialog.Info(null, AppInfo.Name, "Hangar kurulamadı.", "Neden: " + error + "." + Environment.NewLine + Environment.NewLine +
                    "Hangar bu sefer ortak klasörden açılacak; ayrıntı hatalar.log'da.");
                return null;
            }
            CreateShortcuts(localExe);
            ActivityLog.Write("Hangar", "Hangar " + version + " bu bilgisayara " + (update ? "güncellendi" : "kuruldu") + " (" + target + ")");
            return localExe;
        }

        /// <summary>
        /// Hangar dosyalarını (exe, .config, sürüm notları) hedefe kopyalar: önce hedefin içinde geçici klasöre, sonra
        /// kendini güncellemedeki gibi .eski ile değiştirerek (yarıda kalan kurulum eskisini bozmaz). Hata: nedeni, başarı: null.
        /// </summary>
        public static string Install(string sourceFolder, string target)
        {
            string staging = Path.Combine(target, AppUpdater.StagingFolderName);
            try
            {
                Directory.CreateDirectory(target);
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
                Directory.CreateDirectory(staging);
                List<string> files = AppPackage.HangarFiles(sourceFolder);
                if (!files.Exists(f => string.Equals(Path.GetFileName(f), AppUpdater.ExeName, StringComparison.OrdinalIgnoreCase)))
                    throw new FileNotFoundException(AppUpdater.ExeName + " yok: " + sourceFolder);
                foreach (string f in files)
                {
                    string dst = Path.Combine(staging, Path.GetFileName(f));
                    File.Copy(f, dst, true);
                    if (new FileInfo(dst).Length != new FileInfo(f).Length) throw new ShareBusyException(Path.GetFileName(f));
                }
                AppUpdater.Swap(staging, target);
                AppUpdater.CleanupOld(target);
                return null;
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("Hangar kurulamadı (" + sourceFolder + " → " + target + ")", ex);
                try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch { }
                return AppInstaller.DescribeCopy(ex);
            }
        }

        private static void CreateShortcuts(string exe)
        {
            var places = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),   // Başlat menüsü
            };
            foreach (string dir in places)
            {
                try
                {
                    if (string.IsNullOrEmpty(dir)) continue;
                    AppInstaller.WriteShortcut(Path.Combine(dir, AppInfo.Name + ".lnk"), exe, Path.GetDirectoryName(exe), null,
                        "Uygulamaları tek yerden açın");
                }
                catch (Exception ex) { ErrorText.LogTechnical("Hangar kısayolu konamadı: " + dir, ex); }
            }
        }

        /// <summary>Kurulan Hangar'ı başlatır (bu Hangar tek kopya kilidini bıraktıktan sonra).</summary>
        public static void Launch(string exe)
        {
            try
            {
                Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false });
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("kurulan Hangar açılamadı: " + exe, ex);
                System.Windows.Forms.MessageBox.Show("Hangar açılamadı: " + exe + "\n\n" + ex.Message, AppInfo.Name,
                    System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
            }
        }
    }
}
