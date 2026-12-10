using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Hangar
{
    /// <summary>Çalışan bir sürecin Hangar için gereken bilgisi.</summary>
    public sealed class ProcessInfo
    {
        public int Id;
        /// <summary>Süreç adı (exe adı, uzantısız).</summary>
        public string Name;
        /// <summary>Exe'nin tam yolu; okunamadıysa (korumalı süreç) null.</summary>
        public string ImagePath;
        /// <summary>Sürecin başlama zamanı (yerel saat); okunamadıysa DateTime.MinValue. FillDetails doldurur.</summary>
        public DateTime StartTime;
        /// <summary>Görünür bir ana penceresi var mı? FillDetails doldurur.</summary>
        public bool HasWindow;

        public ProcessInfo() { }
        public ProcessInfo(int id, DateTime startTime) { Id = id; StartTime = startTime; }
    }

    /// <summary>
    /// İşletim sistemiyle ilgili işlemler (süreç listesi, başlatma, öne getirme, kapatma, tarayıcı açma). Uygulama mantığı
    /// (AppLauncher) yalnız bu arayüzü kullanır; testlerde sahtesi (FakeProcessHost) konur. Vision'daki ITransferHost gibi.
    /// </summary>
    public interface IProcessHost
    {
        bool FileExists(string path);
        /// <summary>
        /// Çalışan tüm süreçler: kimlik, ad ve exe yolu (G3.6). Pahalı ayrıntılar (başlama zamanı, pencere) burada
        /// doldurulmaz; yalnız bir uygulamaya ait çıkan süreçler için FillDetails çağrılır.
        /// </summary>
        IList<ProcessInfo> ListProcesses();
        /// <summary>Sürecin başlama zamanını ve ana penceresi olup olmadığını doldurur.</summary>
        void FillDetails(ProcessInfo process);
        /// <summary>Uygulamayı başlatır; başlatılamazsa hata fırlatır (Win32Exception vb.).</summary>
        ProcessInfo Start(string path, string arguments, string workingDirectory);
        /// <summary>Sürecin ana penceresini (simge durumundaysa geri açarak) öne getirir. Pencere yoksa false.</summary>
        bool BringToFront(int processId);
        /// <summary>Sürecin ana penceresine "kapat" isteği gönderir (kullanıcının X'e basması gibi). Pencere yoksa false.</summary>
        bool RequestClose(int processId);
        /// <summary>Adresi varsayılan tarayıcıda açar; açılamazsa hata fırlatır.</summary>
        void OpenUrl(string url);
    }

    /// <summary>Gerçek Windows uygulaması.</summary>
    public sealed class WindowsProcessHost : IProcessHost
    {
        public bool FileExists(string path)
        {
            return !string.IsNullOrEmpty(path) && File.Exists(path);
        }

        public IList<ProcessInfo> ListProcesses()
        {
            var list = new List<ProcessInfo>();
            Process[] procs;
            try { procs = Process.GetProcesses(); }
            catch (Exception ex) { ErrorText.LogTechnical("süreç listesi alınamadı", ex); return list; }
            int self = SelfId;
            foreach (Process p in procs)
            {
                try
                {
                    if (p.Id == 0 || p.Id == 4 || p.Id == self) continue;   // boşta, sistem, Hangar'ın kendisi
                    list.Add(new ProcessInfo { Id = p.Id, Name = p.ProcessName, ImagePath = QueryImagePath(p.Id) });
                }
                catch { }
                finally { p.Dispose(); }
            }
            return list;
        }

        public void FillDetails(ProcessInfo info)
        {
            try
            {
                using (Process p = Process.GetProcessById(info.Id))
                {
                    try { info.StartTime = p.StartTime; } catch { info.StartTime = DateTime.MinValue; }
                    try { info.HasWindow = p.MainWindowHandle != IntPtr.Zero; } catch { info.HasWindow = false; }
                }
            }
            catch (ArgumentException) { }            // süreç bu arada kapanmış
            catch (InvalidOperationException) { }
        }

        private static readonly int SelfId = Process.GetCurrentProcess().Id;

        public ProcessInfo Start(string path, string arguments, string workingDirectory)
        {
            var psi = new ProcessStartInfo(path)
            {
                Arguments = arguments ?? "",
                UseShellExecute = true,
                WorkingDirectory = !string.IsNullOrEmpty(workingDirectory) ? workingDirectory : (Path.GetDirectoryName(path) ?? ""),
            };
            using (Process p = Process.Start(psi))
            {
                if (p == null) return new ProcessInfo(0, DateTime.Now);
                DateTime start = DateTime.Now;
                try { start = p.StartTime; } catch { }
                return new ProcessInfo(p.Id, start);
            }
        }

        public bool BringToFront(int processId)
        {
            IntPtr h = MainWindow(processId);
            // Görünür penceresi yoksa: X ile bildirim alanına (görev çubuğunun sağı) küçülmüş uygulamanın gizli ana
            // penceresi aranır ve yeniden gösterilir (G3.7)
            if (h == IntPtr.Zero) h = HiddenMainWindow(processId);
            if (h == IntPtr.Zero) return false;
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            else ShowWindow(h, SW_SHOW);
            // Hangar o an öndeki pencere olduğu için (kullanıcı tıkladı) Windows öne getirmeye izin verir
            return SetForegroundWindow(h);
        }

        public bool RequestClose(int processId)
        {
            try
            {
                using (Process p = Process.GetProcessById(processId))
                    return p.CloseMainWindow();
            }
            catch (ArgumentException) { return false; }          // süreç bu arada kapanmış
            catch (InvalidOperationException) { return false; }  // süreç kapatılırken çıktı
        }

        public void OpenUrl(string url)
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }

        private static IntPtr MainWindow(int processId)
        {
            try
            {
                using (Process p = Process.GetProcessById(processId))
                {
                    p.Refresh();
                    return p.MainWindowHandle;
                }
            }
            catch (ArgumentException) { return IntPtr.Zero; }
            catch (InvalidOperationException) { return IntPtr.Zero; }
        }

        /// <summary>
        /// Sürecin gizlenmiş ana penceresi: sahibi olmayan, başlığı ve başlık çubuğu (WS_CAPTION) olan üst düzey pencere.
        /// .NET / GDI+ / IME gibi yardımcı pencerelerin başlık çubuğu olmadığı için seçilmez. Bulunamazsa IntPtr.Zero.
        /// </summary>
        private static IntPtr HiddenMainWindow(int processId)
        {
            IntPtr found = IntPtr.Zero;
            try
            {
                EnumWindows((h, l) =>
                {
                    uint pid;
                    GetWindowThreadProcessId(h, out pid);
                    if (pid != (uint)processId) return true;
                    if (GetWindow(h, GW_OWNER) != IntPtr.Zero) return true;
                    if (GetWindowTextLength(h) == 0) return true;
                    if ((GetWindowLong(h, GWL_STYLE) & WS_CAPTION) != WS_CAPTION) return true;
                    found = h;
                    return false;
                }, IntPtr.Zero);
            }
            catch (Exception ex) { ErrorText.LogTechnical("gizli pencere aranamadı (" + processId + ")", ex); }
            return found;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        private const uint GW_OWNER = 4;
        private const int GWL_STYLE = -16;
        private const int WS_CAPTION = 0x00C00000;
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int index);

        internal static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        }

        /// <summary>
        /// Sürecin exe yolu. Process.MainModule 32/64 bit farkında ve yetki eksikliğinde hata verdiği için
        /// QueryFullProcessImageName kullanılır (yalnız "sınırlı sorgu" izni ister).
        /// </summary>
        private static string QueryImagePath(int processId)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString(0, size) : null;
            }
            finally { CloseHandle(h); }
        }

        private const int SW_SHOW = 5;
        private const int SW_RESTORE = 9;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int processId);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder exeName, ref int size);
    }
}
