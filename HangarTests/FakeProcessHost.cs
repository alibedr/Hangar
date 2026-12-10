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
        private readonly Dictionary<string, List<ProcessInfo>> _running = new Dictionary<string, List<ProcessInfo>>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int _nextPid = 1000;
        private DateTime _clock = new DateTime(2026, 12, 10, 9, 0, 0);

        public readonly List<string> OpenedUrls = new List<string>();
        public readonly List<int> Fronted = new List<int>();
        public readonly List<int> CloseRequests = new List<int>();
        public readonly List<string> Started = new List<string>();
        /// <summary>Penceresi olmayan (tepside / gizli) süreçler.</summary>
        public readonly HashSet<int> Windowless = new HashSet<int>();
        /// <summary>Verilirse Start bu hatayı fırlatır.</summary>
        public Exception StartError;
        /// <summary>Verilirse OpenUrl bu hatayı fırlatır.</summary>
        public Exception UrlError;

        public void AddFile(string path) { _files.Add(path); }

        /// <summary>Hangar dışından (ör. masaüstü kısayolu) açılmış bir süreç ekler.</summary>
        public int AddExternal(string path)
        {
            ProcessInfo p = NewProcess();
            List(path).Add(p);
            return p.Id;
        }

        /// <summary>Süreç kendiliğinden kapandı.</summary>
        public void Exit(int pid)
        {
            foreach (List<ProcessInfo> l in _running.Values) l.RemoveAll(p => p.Id == pid);
        }

        public int CountRunning(string path) { return List(path).Count; }

        public bool FileExists(string path) { return path != null && _files.Contains(path); }

        public IList<ProcessInfo> FindByPath(string exePath)
        {
            return List(exePath).Select(p => new ProcessInfo(p.Id, p.StartTime)).ToList();
        }

        public ProcessInfo Start(string path, string arguments, string workingDirectory)
        {
            if (StartError != null) throw StartError;
            if (!_files.Contains(path)) throw new Win32Exception(2);
            ProcessInfo p = NewProcess();
            List(path).Add(p);
            Started.Add(path + (string.IsNullOrEmpty(arguments) ? "" : " " + arguments));
            return new ProcessInfo(p.Id, p.StartTime);
        }

        public bool BringToFront(int processId)
        {
            if (Windowless.Contains(processId)) return false;
            if (!_running.Values.Any(l => l.Any(p => p.Id == processId))) return false;
            Fronted.Add(processId);
            return true;
        }

        public bool RequestClose(int processId)
        {
            if (Windowless.Contains(processId)) return false;
            if (!_running.Values.Any(l => l.Any(p => p.Id == processId))) return false;
            CloseRequests.Add(processId);
            Exit(processId);
            return true;
        }

        public void OpenUrl(string url)
        {
            if (UrlError != null) throw UrlError;
            OpenedUrls.Add(url);
        }

        private ProcessInfo NewProcess()
        {
            _clock = _clock.AddMinutes(1);
            return new ProcessInfo(_nextPid++, _clock);
        }

        private List<ProcessInfo> List(string path)
        {
            List<ProcessInfo> l;
            if (!_running.TryGetValue(path ?? "", out l)) { l = new List<ProcessInfo>(); _running[path ?? ""] = l; }
            return l;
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
