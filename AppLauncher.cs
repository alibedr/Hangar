using System;
using System.Collections.Generic;
using System.Linq;

namespace Hangar
{
    public enum LaunchOutcome
    {
        /// <summary>Uygulama başlatıldı.</summary>
        Started,
        /// <summary>Uygulama zaten açıktı; penceresi öne getirildi.</summary>
        BroughtToFront,
        /// <summary>Uygulama açık ama penceresi bulunamadı (tepside / gizli olabilir); yeni kopya açılmadı.</summary>
        NoWindow,
        /// <summary>Pencere sınırına ulaşıldı (maksPencere); yeni kopya açılmadı.</summary>
        LimitReached,
        /// <summary>Web uygulaması tarayıcıda açıldı.</summary>
        OpenedInBrowser,
        /// <summary>Exe bulunamadı.</summary>
        NotFound,
        /// <summary>Ortak klasörden yüklenen uygulama bu bilgisayarda yok; önce yüklenmeli (G5.1).</summary>
        NotInstalled,
        /// <summary>Başlatma / tarayıcı açma hata verdi.</summary>
        Failed,
    }

    /// <summary>Bir açma isteğinin sonucu ve kullanıcıya gösterilecek kısa Türkçe mesaj.</summary>
    public sealed class LaunchResult
    {
        public LaunchOutcome Outcome;
        public string Message;
        /// <summary>Başlatılan ya da öne getirilen sürecin kimliği (yoksa 0).</summary>
        public int ProcessId;

        public bool IsError
        {
            get { return Outcome == LaunchOutcome.NotFound || Outcome == LaunchOutcome.Failed || Outcome == LaunchOutcome.NoWindow || Outcome == LaunchOutcome.NotInstalled; }
        }

        public LaunchResult(LaunchOutcome outcome, string message, int processId)
        {
            Outcome = outcome; Message = message; ProcessId = processId;
        }
    }

    /// <summary>Bir uygulamanın çalışan bir kopyası.</summary>
    public sealed class RunningInstance
    {
        public int ProcessId;
        public DateTime StartTime;
        /// <summary>Hangar başlattıysa true; masaüstü kısayolu vb. ile Hangar dışından açıldıysa false (G3.3).</summary>
        public bool FromHangar;
        /// <summary>Görünür penceresi yok: X ile bildirim alanına küçülmüş ya da açılmakta (G3.7).</summary>
        public bool InBackground;
    }

    /// <summary>Bir uygulama ve o anki çalışan kopyaları.</summary>
    public sealed class AppState
    {
        public AppEntry App;
        public IList<RunningInstance> Instances = new RunningInstance[0];
        /// <summary>Bu bilgisayarda yüklü mü (ortak klasörden yüklenmeyen uygulamalar hep yüklü sayılır).</summary>
        public bool Installed = true;

        public bool IsOpen { get { return Instances.Count > 0; } }
        /// <summary>Açık ama hiçbir penceresi görünmüyor (bildirim alanında çalışıyor).</summary>
        public bool InBackground { get { return Instances.Count > 0 && Instances.All(i => i.InBackground); } }
        /// <summary>Başka pencere açılabilir mi (maksPencere sınırı).</summary>
        public bool CanOpenAnother { get { return App.Kind == AppKind.Web || (Installed && Instances.Count < App.MaxInstances); } }
    }

    /// <summary>
    /// Hangar'ın "trafik polisi" görevi (G3): karta tıklanınca uygulama kapalıysa başlatır, açıksa (Hangar dışından
    /// açılmış olsa bile) öne getirir; ikinci kopyayı yalnız maksPencere izin veriyorsa açar. İşletim sistemine
    /// IProcessHost üzerinden erişir, böylece tamamı sahte sürecilerle test edilir.
    /// </summary>
    public sealed class AppLauncher
    {
        private readonly IProcessHost _host;
        private readonly object _lock = new object();
        /// <summary>Hangar'ın başlattığı süreçler: süreç kimliği → uygulama kimliği.</summary>
        private readonly Dictionary<int, string> _startedByHangar = new Dictionary<int, string>();
        /// <summary>Uygulamanın Hangar'dan son başlatıldığı an (sürecin başlama saati, işletim sisteminin saatiyle).</summary>
        private readonly Dictionary<string, DateTime> _launchTimes = new Dictionary<string, DateTime>();
        /// <summary>Başlatıldıktan sonra bulunup bulunmadığı denetlenecek uygulamalar (G3.6 teşhis).</summary>
        private readonly Dictionary<string, PendingCheck> _pending = new Dictionary<string, PendingCheck>();

        /// <summary>
        /// Başlatıcı exe kapanıp asıl programı açtığında yeni süreç bu süre içinde başladıysa "Hangar açtı" sayılır.
        /// </summary>
        internal static readonly TimeSpan LaunchWindow = TimeSpan.FromSeconds(30);
        /// <summary>Başlatmadan bu kadar sonra uygulama hâlâ bulunamıyorsa islemler.log'a teşhis yazılır.</summary>
        internal static TimeSpan DiagnoseAfter = TimeSpan.FromSeconds(8);

        private sealed class PendingCheck
        {
            public AppEntry App;
            public DateTime Launch;
            public DateTime RegisteredUtc;
        }

        public AppLauncher(IProcessHost host)
        {
            if (host == null) throw new ArgumentNullException("host");
            _host = host;
        }

        public IProcessHost Host { get { return _host; } }

        /// <summary>Kartın ana düğmesi: kapalıysa aç, açıksa öne getir. Web uygulaması her seferinde tarayıcıda açılır.</summary>
        public LaunchResult Activate(AppEntry app)
        {
            if (app.Kind == AppKind.Web) return OpenWeb(app);
            LaunchResult missing = CheckExe(app);
            if (missing != null) return missing;

            IList<RunningInstance> running = FindInstances(app);
            if (running.Count > 0)
            {
                // En son açılan pencere öne getirilir; olmazsa sıradaki denenir
                foreach (RunningInstance target in running)
                    if (_host.BringToFront(target.ProcessId))
                        return Log(app, new LaunchResult(LaunchOutcome.BroughtToFront,
                            app.Name + (target.InBackground ? " arka plandan öne getirildi" : " zaten açık, öne getirildi"), target.ProcessId));
                return Log(app, new LaunchResult(LaunchOutcome.NoWindow, NoWindowText(app), running[0].ProcessId));
            }
            return StartProcess(app);
        }

        /// <summary>Yeni pencere: maksPencere izin veriyorsa ek bir kopya başlatır (G3.2).</summary>
        public LaunchResult StartNew(AppEntry app)
        {
            if (app.Kind == AppKind.Web) return OpenWeb(app);
            LaunchResult missing = CheckExe(app);
            if (missing != null) return missing;
            int count = FindInstances(app).Count;
            if (count >= app.MaxInstances)
            {
                string limit = app.MaxInstances == 1 ? "tek pencerede" : "en fazla " + app.MaxInstances + " pencerede";
                return Log(app, new LaunchResult(LaunchOutcome.LimitReached, app.Name + " " + limit + " açılabilir", 0));
            }
            return StartProcess(app);
        }

        /// <summary>Exe yoksa sonucu döner: yüklenmemiş (ortak klasörden) ya da bulunamadı (doğrudan yol).</summary>
        private LaunchResult CheckExe(AppEntry app)
        {
            if (_host.FileExists(app.Path)) return null;
            if (app.IsManaged)
                return new LaunchResult(LaunchOutcome.NotInstalled, app.Name + " bu bilgisayarda yüklü değil", 0);
            return Log(app, new LaunchResult(LaunchOutcome.NotFound, app.Name + " bulunamadı: " + app.Path, 0));
        }

        /// <summary>Pencereyi öne getirir (Açık uygulamalar listesindeki düğme).</summary>
        public LaunchResult BringToFront(AppEntry app, int processId)
        {
            if (_host.BringToFront(processId))
                return new LaunchResult(LaunchOutcome.BroughtToFront, app.Name + " öne getirildi", processId);
            return Log(app, new LaunchResult(LaunchOutcome.NoWindow, NoWindowText(app), processId));
        }

        private static string NoWindowText(AppEntry app)
        {
            return app.Name + " arka planda çalışıyor ama penceresi açılamadı; görev çubuğunun sağındaki simgesinden açın";
        }

        /// <summary>Kapatma isteği gönderir (uygulama kaydedilmemiş iş için kendisi sorabilir).</summary>
        public LaunchResult RequestClose(AppEntry app, int processId)
        {
            if (_host.RequestClose(processId))
            {
                ActivityLog.Write(app.Name, "kapatma istendi (süreç " + processId + ")");
                return new LaunchResult(LaunchOutcome.Started, app.Name + " kapatılıyor", processId);
            }
            return Log(app, new LaunchResult(LaunchOutcome.NoWindow,
                app.Name + " arka planda çalışıyor; kapatmak için görev çubuğunun sağındaki simgesini kullanın", processId));
        }

        /// <summary>Uygulamanın çalışan kopyaları (pencereleri), en son açılan önce.</summary>
        public IList<RunningInstance> FindInstances(AppEntry app)
        {
            if (app.Kind != AppKind.Desktop || string.IsNullOrEmpty(app.Path)) return new RunningInstance[0];
            return FromList(app, ListAll());
        }

        /// <summary>Tüm uygulamaların anlık durumu (arayüz her yenilemede bunu çizer). Süreç listesi bir kez alınır.</summary>
        public IList<AppState> Snapshot(IList<AppEntry> apps)
        {
            IList<ProcessInfo> all = null;
            var list = new List<AppState>(apps.Count);
            foreach (AppEntry a in apps)
            {
                bool installed = a.Kind != AppKind.Desktop || !a.IsManaged || _host.FileExists(a.Path);
                IList<RunningInstance> inst = new RunningInstance[0];
                if (installed && a.Kind == AppKind.Desktop && !string.IsNullOrEmpty(a.Path))
                {
                    if (all == null) all = ListAll();
                    inst = FromList(a, all);
                }
                list.Add(new AppState { App = a, Installed = installed, Instances = inst });
            }
            return list;
        }

        private IList<ProcessInfo> ListAll()
        {
            try { return _host.ListProcesses(); }
            catch (Exception ex) { ErrorText.LogTechnical("süreç listesi alınamadı", ex); return new ProcessInfo[0]; }
        }

        /// <summary>
        /// Sürecin bu uygulamaya ait olup olmadığı (G3.6):
        /// ortak klasörden yüklenen uygulamada exe'si uygulamanın yerel klasöründe olan her süreç (başlatıcı exe kapanıp
        /// klasördeki başka bir exe'yi açıyorsa da bulunur); doğrudan yol verilende tam yol; exe yolu okunamayan süreçte
        /// exe adı; ayrıca apps.json'daki "surecAdlari" (yorumlayıcıyla çalışan uygulamalar için).
        /// </summary>
        internal static bool Belongs(AppEntry app, ProcessInfo p)
        {
            if (app.Kind != AppKind.Desktop || p == null) return false;
            if (p.ImagePath != null)
            {
                if (app.IsManaged && !string.IsNullOrEmpty(app.InstallFolder) && InFolder(p.ImagePath, app.InstallFolder)) return true;
                if (SamePath(p.ImagePath, app.Path)) return true;
            }
            else if (!string.IsNullOrEmpty(app.Path) && NameIs(p.Name, System.IO.Path.GetFileNameWithoutExtension(app.Path)))
                return true;
            if (app.ProcessNames != null)
                foreach (string n in app.ProcessNames) if (NameIs(p.Name, n)) return true;
            return false;
        }

        /// <summary>
        /// Eşleşen süreçlerden kullanıcıya görünenler: ana penceresi olanlar (her biri bir pencere sayılır). Hiçbirinin
        /// penceresi yoksa (açılıyor, tepside) uygulama yine açık sayılır ama tek kayıt gösterilir — penceresiz yardımcı
        /// süreçler (ör. QtWebEngineProcess) pencere sayısını ve maksPencere sınırını şişirmesin.
        /// </summary>
        private IList<RunningInstance> FromList(AppEntry app, IList<ProcessInfo> all)
        {
            var matched = all.Where(p => Belongs(app, p)).Select(Copy).ToList();
            foreach (ProcessInfo p in matched)
            {
                try { _host.FillDetails(p); }
                catch (Exception ex) { ErrorText.LogTechnical("süreç ayrıntısı alınamadı (" + p.Id + ")", ex); }
            }
            List<ProcessInfo> shown = matched.Where(p => p.HasWindow).ToList();
            if (shown.Count == 0 && matched.Count > 0)
            {
                ProcessInfo main = matched.Where(p => p.ImagePath != null && SamePath(p.ImagePath, app.Path))
                                          .OrderByDescending(p => p.StartTime).FirstOrDefault()
                                   ?? matched.OrderByDescending(p => p.StartTime).First();
                shown.Add(main);
            }
            lock (_lock)
            {
                // Bu uygulamanın kapanmış süreçleri unutulur (Windows aynı kimliği sonra başka sürece verebilir)
                var alive = new HashSet<int>(matched.Select(p => p.Id));
                var gone = _startedByHangar.Where(kv => kv.Value == app.Id && !alive.Contains(kv.Key)).Select(kv => kv.Key).ToList();
                foreach (int id in gone) _startedByHangar.Remove(id);
                DateTime launch;
                bool hasLaunch = _launchTimes.TryGetValue(app.Id, out launch);
                return shown
                    .OrderByDescending(p => p.StartTime).ThenByDescending(p => p.Id)
                    .Select(p => new RunningInstance
                    {
                        ProcessId = p.Id,
                        StartTime = p.StartTime,
                        FromHangar = _startedByHangar.ContainsKey(p.Id) ||
                                     (hasLaunch && p.StartTime >= launch.AddSeconds(-1) && p.StartTime <= launch + LaunchWindow),
                        InBackground = !p.HasWindow,
                    })
                    .ToList();
            }
        }

        /// <summary>
        /// Hangar'ın başlattığı ama DiagnoseAfter süresi geçtiği hâlde bulunamayan uygulamalar için islemler.log'a teşhis
        /// yazar: başlatmadan sonra açılan süreçlerin adı ve yolu. Böylece "açıldı ama Hangar görmüyor" durumunda hangi
        /// sürecin "surecAdlari"na yazılacağı görülür. Arayüz her yenilemede çağırır. Yazılan teşhisleri döner.
        /// </summary>
        public IList<string> CheckPendingLaunches(DateTime utcNow)
        {
            var due = new List<PendingCheck>();
            lock (_lock)
            {
                foreach (PendingCheck c in _pending.Values.ToList())
                    if (utcNow - c.RegisteredUtc >= DiagnoseAfter) { due.Add(c); _pending.Remove(c.App.Id); }
            }
            var written = new List<string>();
            foreach (PendingCheck c in due)
            {
                if (FindInstances(c.App).Count > 0) continue;
                var fresh = new List<string>();
                var sameName = new List<string>();
                string exeName = System.IO.Path.GetFileNameWithoutExtension(c.App.Path ?? "");
                foreach (ProcessInfo p in ListAll())
                {
                    if (NameIs(p.Name, exeName)) sameName.Add(p.Name + " (" + (p.ImagePath ?? "yol okunamadı") + ")");
                    ProcessInfo q = Copy(p);
                    try { _host.FillDetails(q); } catch { continue; }
                    if (q.StartTime >= c.Launch.AddSeconds(-2))
                        fresh.Add(q.Name + " (" + (q.ImagePath ?? "yol okunamadı") + ")");
                }
                string text = "başlatıldı ama çalışan süreci bulunamadı (exe başka bir programı açıp kapanmış olabilir). " +
                              "Başlatmadan sonra açılan süreçler: " + (fresh.Count == 0 ? "yok" : string.Join("; ", fresh.Take(20))) + ". " +
                              (sameName.Count > 0
                                  ? "Aynı adla başka bir konumdan çalışan: " + string.Join("; ", sameName.Take(5)) +
                                    " (uygulama zaten açıkken yeni kopya kendini kapatmış olabilir; ör. Windows açılışında başlayan uygulama). "
                                  : "") +
                              "Uygulamanın süreci bunlardan biriyse apps.json'da \"surecAdlari\" alanına yazın.";
                ActivityLog.Write(c.App.Name, text);
                written.Add(c.App.Name + ": " + text);
            }
            return written;
        }

        private static ProcessInfo Copy(ProcessInfo p)
        {
            return new ProcessInfo { Id = p.Id, Name = p.Name, ImagePath = p.ImagePath, StartTime = p.StartTime, HasWindow = p.HasWindow };
        }

        internal static bool SamePath(string a, string b)
        {
            if (a == null || b == null) return false;
            return string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);
        }

        internal static bool InFolder(string path, string folder)
        {
            string f = Normalize(folder);
            return f.Length > 0 && Normalize(path).StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase);
        }

        private static string Normalize(string p)
        {
            string v = p.Trim().Replace('/', '\\');
            try { v = System.IO.Path.GetFullPath(v); } catch { }
            return v.TrimEnd('\\');
        }

        private static bool NameIs(string processName, string wanted)
        {
            if (string.IsNullOrEmpty(processName) || string.IsNullOrEmpty(wanted)) return false;
            if (wanted.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) wanted = wanted.Substring(0, wanted.Length - 4);
            return string.Equals(processName, wanted, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Bu süreci Hangar mı başlattı?</summary>
        public bool StartedByHangar(int processId)
        {
            lock (_lock) return _startedByHangar.ContainsKey(processId);
        }

        private LaunchResult StartProcess(AppEntry app)
        {
            try
            {
                ProcessInfo p = _host.Start(app.Path, app.Arguments, app.WorkingDirectory);
                lock (_lock)
                {
                    if (p != null && p.Id != 0) _startedByHangar[p.Id] = app.Id;
                    DateTime launch = p != null && p.StartTime != DateTime.MinValue ? p.StartTime : DateTime.Now;
                    _launchTimes[app.Id] = launch;
                    _pending[app.Id] = new PendingCheck { App = app, Launch = launch, RegisteredUtc = DateTime.UtcNow };
                }
                return Log(app, new LaunchResult(LaunchOutcome.Started, app.Name + " açılıyor…", p != null ? p.Id : 0));
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("başlatılamadı: " + app.Name + " (" + app.Path + ")", ex);
                return Log(app, new LaunchResult(LaunchOutcome.Failed, app.Name + " açılamadı: " + ErrorText.DescribeStart(ex), 0));
            }
        }

        private LaunchResult OpenWeb(AppEntry app)
        {
            try
            {
                _host.OpenUrl(app.Url);
                return Log(app, new LaunchResult(LaunchOutcome.OpenedInBrowser, app.Name + " tarayıcıda açılıyor…", 0));
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("tarayıcıda açılamadı: " + app.Name + " (" + app.Url + ")", ex);
                return Log(app, new LaunchResult(LaunchOutcome.Failed, app.Name + " tarayıcıda açılamadı (adresi kontrol edin)", 0));
            }
        }

        private static LaunchResult Log(AppEntry app, LaunchResult r)
        {
            string what;
            switch (r.Outcome)
            {
                case LaunchOutcome.Started: what = "başlatıldı (süreç " + r.ProcessId + ")"; break;
                case LaunchOutcome.BroughtToFront: what = "öne getirildi (süreç " + r.ProcessId + ")"; break;
                case LaunchOutcome.OpenedInBrowser: what = "tarayıcıda açıldı: " + app.Url; break;
                default: what = r.Message; break;
            }
            ActivityLog.Write(app.Name, what);
            return r;
        }
    }

    /// <summary>Kart listesindeki süzgeç: Tümü / Yüklü / Açık (G4.2, G5.3).</summary>
    public enum AppFilterKind { All = 0, Installed = 1, Open = 2 }

    /// <summary>Ana ekranın sekmeleri (G9): masaüstü uygulamaları ve tarayıcıda açılan web uygulamaları.</summary>
    public enum AppTab { Apps = 0, Browser = 1, Setups = 2 }

    /// <summary>Arama kutusu ve süzgece göre gösterilecek kartları seçer (arayüzden bağımsız, test edilir).</summary>
    public static class AppFilter
    {
        /// <summary>Uygulama hangi sekmede: "tur": "web" olanlar Tarayıcı'da, diğerleri Uygulamalar'da (G9.1).</summary>
        public static AppTab TabOf(AppEntry app)
        {
            return app.Kind == AppKind.Web ? AppTab.Browser : AppTab.Apps;
        }

        /// <summary>Bir sekmede arama (Tarayıcı sekmesinde Tümü / Yüklü / Açık süzgeci yoktur).</summary>
        public static IList<AppState> Apply(IList<AppState> states, string query, AppFilterKind kind, AppTab tab)
        {
            var inTab = states.Where(s => TabOf(s.App) == tab).ToList();
            return Apply(inTab, query, tab == AppTab.Browser ? AppFilterKind.All : kind);
        }

        public static IList<AppState> Apply(IList<AppState> states, string query, AppFilterKind kind)
        {
            string q = TextFold.Fold((query ?? "").Trim());
            var list = new List<AppState>();
            foreach (AppState s in states)
            {
                if (kind == AppFilterKind.Open && !s.IsOpen) continue;
                if (kind == AppFilterKind.Installed && !s.Installed) continue;
                if (q.Length > 0 && !Matches(s.App, q)) continue;
                list.Add(s);
            }
            return list;
        }

        /// <summary>Ad ya da açıklama, Türkçe harfler ASCII'ye indirgenmiş olarak aranır ("salter" → "Şalter").</summary>
        private static bool Matches(AppEntry app, string foldedQuery)
        {
            return TextFold.Fold(app.Name).Contains(foldedQuery) || TextFold.Fold(app.Description).Contains(foldedQuery);
        }
    }
}
