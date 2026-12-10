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
    }

    /// <summary>Bir uygulama ve o anki çalışan kopyaları.</summary>
    public sealed class AppState
    {
        public AppEntry App;
        public IList<RunningInstance> Instances = new RunningInstance[0];
        /// <summary>Bu bilgisayarda yüklü mü (ortak klasörden yüklenmeyen uygulamalar hep yüklü sayılır).</summary>
        public bool Installed = true;

        public bool IsOpen { get { return Instances.Count > 0; } }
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
                // En son açılan pencere öne getirilir
                RunningInstance target = running[0];
                if (_host.BringToFront(target.ProcessId))
                    return Log(app, new LaunchResult(LaunchOutcome.BroughtToFront, app.Name + " zaten açık, öne getirildi", target.ProcessId));
                return Log(app, new LaunchResult(LaunchOutcome.NoWindow,
                    app.Name + " çalışıyor ama penceresi bulunamadı (simge durumunda ya da bildirim alanında olabilir)", target.ProcessId));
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
            return Log(app, new LaunchResult(LaunchOutcome.NoWindow, app.Name + " penceresi bulunamadı", processId));
        }

        /// <summary>Kapatma isteği gönderir (uygulama kaydedilmemiş iş için kendisi sorabilir).</summary>
        public LaunchResult RequestClose(AppEntry app, int processId)
        {
            if (_host.RequestClose(processId))
            {
                ActivityLog.Write(app.Name, "kapatma istendi (süreç " + processId + ")");
                return new LaunchResult(LaunchOutcome.Started, app.Name + " kapatılıyor", processId);
            }
            return Log(app, new LaunchResult(LaunchOutcome.NoWindow, app.Name + " penceresi bulunamadı; kapatılamadı", processId));
        }

        /// <summary>Uygulamanın çalışan kopyaları, en son açılan önce.</summary>
        public IList<RunningInstance> FindInstances(AppEntry app)
        {
            if (app.Kind != AppKind.Desktop || string.IsNullOrEmpty(app.Path)) return new RunningInstance[0];
            IList<ProcessInfo> procs;
            try { procs = _host.FindByPath(app.Path); }
            catch (Exception ex) { ErrorText.LogTechnical("süreçler bulunamadı (" + app.Name + ")", ex); return new RunningInstance[0]; }
            lock (_lock)
            {
                // Bu uygulamanın kapanmış süreçleri unutulur (Windows aynı kimliği sonra başka sürece verebilir)
                var alive = new HashSet<int>(procs.Select(p => p.Id));
                var gone = _startedByHangar.Where(kv => kv.Value == app.Id && !alive.Contains(kv.Key)).Select(kv => kv.Key).ToList();
                foreach (int id in gone) _startedByHangar.Remove(id);
                return procs
                    .OrderByDescending(p => p.StartTime).ThenByDescending(p => p.Id)
                    .Select(p => new RunningInstance { ProcessId = p.Id, StartTime = p.StartTime, FromHangar = _startedByHangar.ContainsKey(p.Id) })
                    .ToList();
            }
        }

        /// <summary>Tüm uygulamaların anlık durumu (arayüz her yenilemede bunu çizer).</summary>
        public IList<AppState> Snapshot(IList<AppEntry> apps)
        {
            var list = new List<AppState>(apps.Count);
            foreach (AppEntry a in apps)
            {
                bool installed = a.Kind != AppKind.Desktop || !a.IsManaged || _host.FileExists(a.Path);
                list.Add(new AppState { App = a, Installed = installed, Instances = installed ? FindInstances(a) : new RunningInstance[0] });
            }
            return list;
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
                if (p != null && p.Id != 0) lock (_lock) _startedByHangar[p.Id] = app.Id;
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

    /// <summary>Arama kutusu ve süzgece göre gösterilecek kartları seçer (arayüzden bağımsız, test edilir).</summary>
    public static class AppFilter
    {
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
