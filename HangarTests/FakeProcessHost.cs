using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Hangar;

namespace HangarTests
{
    /// <summary>
    /// Sahte işletim sistemi (IProcessHost): bellekte süreç listesi, dosya listesi ve açılan adresler. Gerçek bir
    /// uygulama başlatmadan AppLauncher'ın kararları (aç / öne getir / sınır / hata) sınanır.
    /// </summary>
    public sealed class FakeProcessHost : IProcessHost
    {
        private readonly List<ProcessInfo> _procs = new List<ProcessInfo>();
        private readonly HashSet<string> _files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int _nextPid = 1000;
        private DateTime _clock = new DateTime(2026, 12, 10, 9, 0, 0);

        public readonly List<string> OpenedUrls = new List<string>();
        public readonly List<int> Fronted = new List<int>();
        public readonly List<int> CloseRequests = new List<int>();
        public readonly List<string> Started = new List<string>();
        /// <summary>Penceresi olmayan (tepside / gizli / yardımcı) süreçler.</summary>
        public readonly HashSet<int> Windowless = new HashSet<int>();
        /// <summary>Görünür penceresi olmayan ama gizli ana penceresi geri açılabilen süreçler (bildirim alanındaki uygulama).</summary>
        public readonly HashSet<int> RestorableHidden = new HashSet<int>();
        /// <summary>Exe yolu okunamayan (korumalı) süreçler.</summary>
        public readonly HashSet<int> HiddenPath = new HashSet<int>();
        /// <summary>
        /// Başlatıcı exe'ler: anahtar başlatılınca kendisi kapanır ve değerdeki exe'yi açar (birkaç saniye sonra açılan
        /// asıl program gibi; saat bir saniye ilerler).
        /// </summary>
        public readonly Dictionary<string, string> LauncherSpawns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Verilirse Start bu hatayı fırlatır.</summary>
        public Exception StartError;
        /// <summary>Verilirse OpenUrl bu hatayı fırlatır.</summary>
        public Exception UrlError;

        public void AddFile(string path) { _files.Add(path); }

        /// <summary>Hangar dışından (ör. masaüstü kısayolu) açılmış bir süreç ekler.</summary>
        public int AddExternal(string path)
        {
            return AddProcess(path, true).Id;
        }

        /// <summary>Herhangi bir süreç ekler (yardımcı süreç, yorumlayıcı vb.).</summary>
        public ProcessInfo AddProcess(string path, bool hasWindow)
        {
            _clock = _clock.AddMinutes(1);
            return Add(path, hasWindow);
        }

        /// <summary>Süreç kendiliğinden kapandı.</summary>
        public void Exit(int pid)
        {
            _procs.RemoveAll(p => p.Id == pid);
        }

        public int CountRunning(string path) { return _procs.Count(p => string.Equals(p.ImagePath, path, StringComparison.OrdinalIgnoreCase)); }

        public bool FileExists(string path) { return path != null && _files.Contains(path); }

        public IList<ProcessInfo> ListProcesses()
        {
            return _procs.Select(p => new ProcessInfo { Id = p.Id, Name = p.Name, ImagePath = HiddenPath.Contains(p.Id) ? null : p.ImagePath }).ToList();
        }

        public void FillDetails(ProcessInfo info)
        {
            ProcessInfo p = _procs.FirstOrDefault(x => x.Id == info.Id);
            if (p == null) return;
            info.StartTime = p.StartTime;
            info.HasWindow = !Windowless.Contains(p.Id);
        }

        public ProcessInfo Start(string path, string arguments, string workingDirectory)
        {
            if (StartError != null) throw StartError;
            if (!_files.Contains(path)) throw new Win32Exception(2);
            _clock = _clock.AddMinutes(1);
            ProcessInfo p = Add(path, true);
            Started.Add(path + (string.IsNullOrEmpty(arguments) ? "" : " " + arguments));
            var result = new ProcessInfo(p.Id, p.StartTime);
            string spawned;
            if (LauncherSpawns.TryGetValue(path, out spawned))
            {
                Exit(p.Id);                        // başlatıcı kapandı
                _clock = _clock.AddSeconds(1);
                if (spawned != null) Add(spawned, true);   // asıl program açıldı (null: hiçbir şey açmadan kapandı)
            }
            return result;
        }

        private ProcessInfo Add(string path, bool hasWindow)
        {
            var p = new ProcessInfo { Id = _nextPid++, Name = System.IO.Path.GetFileNameWithoutExtension(path), ImagePath = path, StartTime = _clock };
            _procs.Add(p);
            if (!hasWindow) Windowless.Add(p.Id);
            return p;
        }

        public bool BringToFront(int processId)
        {
            if (Windowless.Contains(processId) && !RestorableHidden.Contains(processId)) return false;
            if (!_procs.Any(p => p.Id == processId)) return false;
            Fronted.Add(processId);
            return true;
        }

        public bool RequestClose(int processId)
        {
            if (Windowless.Contains(processId)) return false;
            if (!_procs.Any(p => p.Id == processId)) return false;
            CloseRequests.Add(processId);
            Exit(processId);
            return true;
        }

        public void OpenUrl(string url)
        {
            if (UrlError != null) throw UrlError;
            OpenedUrls.Add(url);
        }
    }

    /// <summary>Testlerde kısa yoldan uygulama kaydı.</summary>
    public static class Apps
    {
        public static AppEntry Desktop(string id, string path, int max = 1)
        {
            return new AppEntry
            {
                Id = id, Name = id, Description = "", Kind = AppKind.Desktop, Path = path, Arguments = "",
                Roles = new string[0], MaxInstances = max,
            };
        }

        public static AppEntry Web(string id, string url)
        {
            return new AppEntry
            {
                Id = id, Name = id, Description = "", Kind = AppKind.Web, Url = url, Arguments = "",
                Roles = new string[0], MaxInstances = 1,
            };
        }
    }
}
