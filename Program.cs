using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Hangar
{
    internal static class Program
    {
        /// <summary>Hangar'ın kendisi de tek kopya çalışır (G1.3): ikinci açılış var olan pencereyi öne getirir.</summary>
        private const string SingleInstanceName = "Local\\Hangar-tek-kopya";

        [STAThread]
        private static void Main(string[] args)
        {
            InstallCrashHandlers();
            // Güncellemeden sonra yeniden başlatıldıysa eski Hangar'ın kapanması beklenir (tek kopya kilidini bıraksın);
            // önceki güncellemeden kalan .eski dosyalar silinir (G6.3)
            AppUpdater.PrepareAtStartup(args);
            bool createdNew;
            string installed = null;
            using (var mutex = new Mutex(true, SingleInstanceName, out createdNew))
            {
                if (!createdNew)
                {
                    BringExistingToFront();
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                // Tema, hiçbir pencere oluşturulmadan önce seçilmeli
                string settingsPath = SettingsStore.DefaultPath;
                AppSettings settings = SettingsStore.Load(settingsPath);
                Theme.Initialize(settings.Theme);

                // Ortak klasörden (ağdan) açıldıysa: kurulu Hangar'ı aç ya da bu bilgisayara kurmayı öner (G11.1)
                installed = HangarSetup.HandleStart();
                if (installed == null)
                {
                    var launcher = new AppLauncher(new WindowsProcessHost());
                    Application.Run(new MainForm(launcher, settings, settingsPath));
                }
                GC.KeepAlive(mutex);
            }
            // Kurulu Hangar, tek kopya kilidi bırakıldıktan sonra açılır
            if (installed != null) { HangarSetup.Launch(installed); return; }
            // Güncelleme yapıldıysa yeni sürüm, tek kopya kilidi bırakıldıktan sonra başlatılır
            AppUpdater.RestartIfRequested();
        }

        /// <summary>
        /// Açık Hangar'a "pencereni göster" iletisi yollar (G7.4). Hangar bildirim alanındayken penceresi gizli olduğundan
        /// dışarıdan "göster" denmez (WinForms kendini hâlâ gizli sanar); iletiyi alan Hangar kendisi açılır.
        /// </summary>
        private static void BringExistingToFront()
        {
            try
            {
                AllowSetForegroundWindow(ASFW_ANY);   // açık Hangar kendini öne alabilsin
                PostMessage((IntPtr)HWND_BROADCAST, MainForm.ShowRequestMessage, IntPtr.Zero, IntPtr.Zero);
            }
            catch (Exception ex) { ErrorText.LogTechnical("açık Hangar öne getirilemedi", ex); }
        }

        private const int HWND_BROADCAST = 0xFFFF;
        private const int ASFW_ANY = -1;
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int processId);

        // ---------- Beklenmeyen hatalar ----------

        private static DateTime _lastCrashNoticeUtc = DateTime.MinValue;
        private static bool _showingCrashNotice;

        /// <summary>
        /// Öngörülmemiş hatalar için genel yakalayıcı (Vision'daki gibi): hata yığın iziyle logs\hatalar.log'a yazılır,
        /// kullanıcıya Türkçe kısa bir pencere gösterilir ve (arayüz hatasıysa) Hangar çalışmaya devam eder.
        /// </summary>
        private static void InstallCrashHandlers()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => OnUiException(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                ErrorText.LogCrash(e.IsTerminating ? "arka plan (Hangar kapanıyor)" : "arka plan", ex);
                if (e.IsTerminating)
                {
                    try
                    {
                        MessageBox.Show("Hangar beklenmeyen bir hata nedeniyle kapanmak zorunda.\n\n" +
                                        (ex != null ? ex.Message + "\n\n" : "") +
                                        "Ayrıntı şu dosyaya yazıldı:\n" + ErrorText.LogPath,
                                        "Hangar", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    catch { }
                }
            };
            // Beklenmeyen görev hataları: yalnız log'a (Hangar'ı kapatmasın)
            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                ErrorText.LogCrash("gözlenmeyen görev", e.Exception);
                e.SetObserved();
            };
        }

        private static void OnUiException(Exception ex)
        {
            ErrorText.LogCrash("arayüz", ex);
            // Art arda gelen hatalarda pencere yağmuru olmasın: 10 sn içinde yalnız bir pencere, diğerleri yalnız log'a
            if (_showingCrashNotice || (DateTime.UtcNow - _lastCrashNoticeUtc).TotalSeconds < 10) return;
            _lastCrashNoticeUtc = DateTime.UtcNow;
            _showingCrashNotice = true;
            try
            {
                MessageBox.Show("Hangar'da beklenmeyen bir hata oluştu; Hangar çalışmaya devam ediyor.\n\n" +
                                (ex != null ? ex.Message + "\n\n" : "") +
                                "Ayrıntı şu dosyaya yazıldı:\n" + ErrorText.LogPath,
                                "Hangar — beklenmeyen hata", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch { }
            finally { _showingCrashNotice = false; }
        }
    }
}
