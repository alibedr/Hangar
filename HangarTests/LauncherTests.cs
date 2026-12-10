using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Hangar;

namespace HangarTests
{
    /// <summary>Hangar'ın "trafik polisi" kararları (G3): aç, öne getir, sınır, Hangar dışında açılanlar, hatalar.</summary>
    public class LauncherTests
    {
        private const string VisionExe = @"C:\Araclar\Vision\Vision.exe";

        private static AppLauncher Setup(out FakeProcessHost host)
        {
            host = new FakeProcessHost();
            host.AddFile(VisionExe);
            return new AppLauncher(host);
        }

        [Test]
        public void Ac_KapaliUygulamaBaslatilir()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            LaunchResult r = l.Activate(Apps.Desktop("Vision", VisionExe));
            Check.Equal(LaunchOutcome.Started, r.Outcome, "sonuç");
            Check.Equal(1, host.CountRunning(VisionExe), "çalışan süreç");
            Check.True(l.StartedByHangar(r.ProcessId), "Hangar başlattı olarak işaretlenmeli");
            Check.True(!r.IsError, "hata değil");
        }

        [Test]
        public void Ac_AcikUygulamaIkinciKezAcilmazOneGetirilir()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            AppEntry app = Apps.Desktop("Vision", VisionExe);
            LaunchResult first = l.Activate(app);
            LaunchResult second = l.Activate(app);
            Check.Equal(LaunchOutcome.BroughtToFront, second.Outcome, "ikinci tıklama");
            Check.Equal(1, host.CountRunning(VisionExe), "yine tek süreç");
            Check.Equal(first.ProcessId, host.Fronted.Single(), "öne getirilen süreç");
        }

        [Test]
        public void Ac_HangarDisindaAcilmisUygulamaOneGetirilir()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            int external = host.AddExternal(VisionExe);
            LaunchResult r = l.Activate(Apps.Desktop("Vision", VisionExe));
            Check.Equal(LaunchOutcome.BroughtToFront, r.Outcome, "sonuç");
            Check.Equal(external, r.ProcessId, "dışarıdan açılan süreç öne gelmeli");
            Check.Equal(1, host.CountRunning(VisionExe), "yeni kopya açılmamalı");
            Check.True(!l.FindInstances(Apps.Desktop("Vision", VisionExe)).Single().FromHangar, "Hangar dışında açıldı bilgisi");
        }

        [Test]
        public void Ac_PenceresiOlmayanAcikUygulamadaYeniKopyaAcilmaz()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            int pid = host.AddExternal(VisionExe);
            host.Windowless.Add(pid);
            LaunchResult r = l.Activate(Apps.Desktop("Vision", VisionExe));
            Check.Equal(LaunchOutcome.NoWindow, r.Outcome, "sonuç");
            Check.Equal(1, host.CountRunning(VisionExe), "ikinci kopya açılmamalı");
            Check.True(r.IsError, "kullanıcıya uyarı olarak gösterilmeli");
        }

        [Test]
        public void Ac_BirdenFazlaKopyadaEnSonAcilanOneGelir()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            host.AddExternal(VisionExe);
            int newest = host.AddExternal(VisionExe);
            LaunchResult r = l.Activate(Apps.Desktop("Vision", VisionExe, 3));
            Check.Equal(newest, r.ProcessId, "en son açılan");
        }

        [Test]
        public void YeniPencere_VarsayilanSinirTekPencere()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            AppEntry app = Apps.Desktop("Vision", VisionExe);
            l.Activate(app);
            LaunchResult r = l.StartNew(app);
            Check.Equal(LaunchOutcome.LimitReached, r.Outcome, "sınır");
            Check.Equal(1, host.CountRunning(VisionExe), "yeni kopya açılmamalı");
            Check.True(r.Message.Contains("tek pencerede"), "mesaj sınırı söylemeli: " + r.Message);
        }

        [Test]
        public void YeniPencere_MaksPencereKadarAcilir()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            AppEntry app = Apps.Desktop("Logger", VisionExe, 2);
            Check.Equal(LaunchOutcome.Started, l.StartNew(app).Outcome, "1. pencere");
            Check.Equal(LaunchOutcome.Started, l.StartNew(app).Outcome, "2. pencere");
            LaunchResult third = l.StartNew(app);
            Check.Equal(LaunchOutcome.LimitReached, third.Outcome, "3. pencere");
            Check.True(third.Message.Contains("en fazla 2"), "mesaj: " + third.Message);
            Check.Equal(2, host.CountRunning(VisionExe), "iki süreç");
        }

        [Test]
        public void YeniPencere_DisaridanAcilanlarSinira_Sayilir()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            host.AddExternal(VisionExe);
            LaunchResult r = l.StartNew(Apps.Desktop("Vision", VisionExe));
            Check.Equal(LaunchOutcome.LimitReached, r.Outcome, "dışarıdan açılan da sınıra sayılmalı");
        }

        [Test]
        public void Ac_ExeYoksaBulunamadi()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            LaunchResult r = l.Activate(Apps.Desktop("Vision", @"C:\Yok\Vision.exe"));
            Check.Equal(LaunchOutcome.NotFound, r.Outcome, "sonuç");
            Check.True(r.Message.Contains(@"C:\Yok\Vision.exe"), "mesajda yol olmalı");
            Check.Equal(0, host.Started.Count, "başlatma denenmemeli");
        }

        [Test]
        public void Ac_BaslatmaHatasiTurkceAnlatilir()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            host.StartError = new Win32Exception(740);
            LaunchResult r = l.Activate(Apps.Desktop("Vision", VisionExe));
            Check.Equal(LaunchOutcome.Failed, r.Outcome, "sonuç");
            Check.True(r.Message.Contains("yönetici izni"), "Türkçe neden: " + r.Message);
        }

        [Test]
        public void Web_TarayicidaAcilir()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            AppEntry web = Apps.Web("Konfig", "http://konfig.local");
            Check.Equal(LaunchOutcome.OpenedInBrowser, l.Activate(web).Outcome, "1. tıklama");
            Check.Equal(LaunchOutcome.OpenedInBrowser, l.StartNew(web).Outcome, "yeni pencere");
            Check.Equal(2, host.OpenedUrls.Count, "iki kez açıldı");
            Check.Equal(0, l.FindInstances(web).Count, "web uygulaması süreç olarak izlenmez");
        }

        [Test]
        public void Web_AdresAcilamazsaHata()
        {
            var host = new FakeProcessHost { UrlError = new Win32Exception(1155) };
            var l = new AppLauncher(host);
            LaunchResult r = l.Activate(Apps.Web("Konfig", "konfig"));
            Check.Equal(LaunchOutcome.Failed, r.Outcome, "sonuç");
            Check.True(r.IsError, "hata");
        }

        [Test]
        public void Kapat_IstekGonderilirSurecKapanir()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            AppEntry app = Apps.Desktop("Vision", VisionExe);
            int pid = l.Activate(app).ProcessId;
            l.RequestClose(app, pid);
            Check.Equal(pid, host.CloseRequests.Single(), "kapatma isteği");
            Check.Equal(0, l.FindInstances(app).Count, "süreç kalmadı");
        }

        [Test]
        public void Durum_KapananSurecHangarIsaretiniKaybeder()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            AppEntry app = Apps.Desktop("Vision", VisionExe);
            int pid = l.Activate(app).ProcessId;
            host.Exit(pid);
            Check.Equal(0, l.FindInstances(app).Count, "kapandı");
            Check.True(!l.StartedByHangar(pid), "kapanan sürecin işareti silinmeli (kimlik yeniden kullanılabilir)");
        }

        [Test]
        public void Durum_AnlikGorunumTumUygulamalari_Icerir()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            host.AddFile(@"C:\Araclar\Salter\Salter.exe");
            AppEntry vision = Apps.Desktop("Vision", VisionExe);
            AppEntry salter = Apps.Desktop("Salter", @"C:\Araclar\Salter\Salter.exe");
            l.Activate(vision);
            var states = l.Snapshot(new[] { vision, salter, Apps.Web("Konfig", "http://k") });
            Check.Equal(3, states.Count, "üç uygulama");
            Check.True(states[0].IsOpen, "Vision açık");
            Check.True(!states[1].IsOpen, "Şalter kapalı");
            Check.True(!states[0].CanOpenAnother, "Vision tek pencere: başka açılamaz");
            Check.True(states[2].CanOpenAnother, "web her zaman açılabilir");
        }

        [Test]
        public void Yukleme_YuklenmemisUygulamaAcilmazYuklemeIstenir()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            AppEntry app = Managed("vision");
            LaunchResult r = l.Activate(app);
            Check.Equal(LaunchOutcome.NotInstalled, r.Outcome, "sonuç");
            Check.Equal(0, host.Started.Count, "başlatma denenmemeli");
            Check.Equal(LaunchOutcome.NotInstalled, l.StartNew(app).Outcome, "yeni pencere de");
            var st = l.Snapshot(new[] { app }).Single();
            Check.True(!st.Installed, "yüklü değil");
            Check.True(!st.CanOpenAnother, "yüklü değilken pencere açılamaz");
        }

        [Test]
        public void Yukleme_YukluUygulamaYerelKopyadanBaslar()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            AppEntry app = Managed("vision");
            host.AddFile(app.Path);
            LaunchResult r = l.Activate(app);
            Check.Equal(LaunchOutcome.Started, r.Outcome, "sonuç");
            Check.Equal(app.Path, host.Started.Single(), "yerel exe başlatıldı (ortak klasördeki değil)");
            Check.True(l.Snapshot(new[] { app }).Single().Installed, "yüklü");
        }

        // ---------- Açık uygulamayı tanıma (G3.6) ----------

        [Test]
        public void Tanima_BaslaticiKapanipKlasordekiAsilExeyiAcarsa()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            AppEntry app = Managed("logger");
            host.AddFile(app.Path);
            string main = app.InstallFolder + @"\bin\LoggerMain.exe";
            host.LauncherSpawns[app.Path] = main;
            l.Activate(app);
            RunningInstance inst = l.FindInstances(app).Single();
            Check.Equal(main, host.ListProcesses().Single(p => p.Id == inst.ProcessId).ImagePath, "asıl program bulunmalı");
            Check.True(inst.FromHangar, "Hangar'ın açtığı sayılmalı (başlatıcıdan hemen sonra açıldı)");
            Check.Equal(LaunchOutcome.BroughtToFront, l.Activate(app).Outcome, "ikinci tıklama öne getirir");
            Check.Equal(1, host.Started.Count, "ikinci kopya başlatılmamalı");
        }

        [Test]
        public void Tanima_PenceresizYardimciSurecPencereSayilmaz()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            AppEntry app = Managed("logger");
            host.AddFile(app.Path);
            l.Activate(app);
            host.AddProcess(app.InstallFolder + @"\QtWebEngineProcess.exe", false);
            host.AddProcess(app.InstallFolder + @"\QtWebEngineProcess.exe", false);
            Check.Equal(1, l.FindInstances(app).Count, "yalnız pencereli süreç");
            Check.Equal(LaunchOutcome.LimitReached, l.StartNew(app).Outcome, "tek pencere sınırı yardımcılar yüzünden değişmemeli");
        }

        [Test]
        public void Tanima_YalnizPenceresizSurecVarsaYineAcik()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            AppEntry app = Managed("logger");
            host.AddFile(app.Path);
            host.AddProcess(app.InstallFolder + @"\yardimci.exe", false);
            ProcessInfo mainProc = host.AddProcess(app.Path, false);
            RunningInstance inst = l.FindInstances(app).Single();
            Check.Equal(mainProc.Id, inst.ProcessId, "asıl exe tercih edilir");
            Check.Equal(LaunchOutcome.NoWindow, l.Activate(app).Outcome, "penceresiz: yeni kopya açılmaz");
        }

        [Test]
        public void Tanima_SurecAdlariIleYorumlayiciylaCalisan()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            AppEntry app = Apps.Desktop("pyapp", @"C:\Araclar\PyApp\baslat.exe");
            host.AddFile(app.Path);
            host.LauncherSpawns[app.Path] = @"C:\Python\pythonw.exe";
            l.Activate(app);
            Check.Equal(0, l.FindInstances(app).Count, "surecAdlari olmadan bulunamaz");
            app.ProcessNames = new[] { "pythonw.exe" };
            Check.Equal(1, l.FindInstances(app).Count, "surecAdlari ile bulunur (.exe yazılsa da)");
        }

        [Test]
        public void Tanima_YoluOkunamayanSurecAdiylaBulunur()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            ProcessInfo p = host.AddProcess(VisionExe, true);
            host.HiddenPath.Add(p.Id);
            Check.Equal(1, l.FindInstances(Apps.Desktop("Vision", VisionExe)).Count, "ad eşleşmesi yeterli");
        }

        [Test]
        public void Tanima_BaskaKlasordekiAyniAdliExeSayilmaz()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            host.AddProcess(@"C:\Eski\Vision.exe", true);
            Check.Equal(0, l.FindInstances(Apps.Desktop("Vision", VisionExe)).Count, "yolu farklı");
            AppEntry managed = Managed("vision");
            host.AddProcess(@"C:\Yerel\Uygulamalar\visionx\vision.exe", true);
            Check.Equal(0, l.FindInstances(managed).Count, "benzer adlı başka klasör de sayılmaz");
        }

        [Test]
        public void Tani_BulunamayanUygulamaIcinYeniSureclerYazilir()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            AppEntry app = Apps.Desktop("pyapp", @"C:\Araclar\PyApp\baslat.exe");
            host.AddFile(app.Path);
            host.LauncherSpawns[app.Path] = @"C:\Python\pythonw.exe";
            host.AddProcess(@"C:\Windows\explorer.exe", true);   // önceden açık: listede olmamalı
            l.Activate(app);
            Check.Equal(0, l.CheckPendingLaunches(DateTime.UtcNow).Count, "süre dolmadan teşhis yok");
            IList<string> msgs = l.CheckPendingLaunches(DateTime.UtcNow + AppLauncher.DiagnoseAfter);
            Check.Equal(1, msgs.Count, "bir teşhis");
            Check.True(msgs[0].Contains(@"pythonw (C:\Python\pythonw.exe)"), "yeni süreç adı ve yolu: " + msgs[0]);
            Check.True(!msgs[0].Contains("explorer"), "eski süreçler yazılmaz");
            Check.Equal(0, l.CheckPendingLaunches(DateTime.UtcNow.AddMinutes(1)).Count, "bir kez yazılır");
        }

        [Test]
        public void Tani_BulunanUygulamaIcinYazilmaz()
        {
            FakeProcessHost host;
            AppLauncher l = Setup(out host);
            l.Activate(Apps.Desktop("Vision", VisionExe));
            Check.Equal(0, l.CheckPendingLaunches(DateTime.UtcNow + AppLauncher.DiagnoseAfter).Count, "bulundu: teşhis yok");
        }

        [Test]
        public void ArkaPlan_BildirimAlanindakiUygulamaAcikGorunurVeOneGelir()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            AppEntry app = Managed("izleyici");
            host.AddFile(app.Path);
            ProcessInfo p = host.AddProcess(app.Path, false);   // X ile bildirim alanına küçültülmüş
            host.RestorableHidden.Add(p.Id);
            AppState st = l.Snapshot(new[] { app }).Single();
            Check.True(st.IsOpen, "arka planda da açık sayılmalı");
            Check.True(st.InBackground, "arka planda işaretli");
            Check.True(st.Instances.Single().InBackground, "kopya da arka planda");
            LaunchResult r = l.Activate(app);
            Check.Equal(LaunchOutcome.BroughtToFront, r.Outcome, "gizli pencere geri açılır");
            Check.True(r.Message.Contains("arka plandan"), "mesaj: " + r.Message);
            Check.Equal(0, host.Started.Count, "yeni kopya açılmamalı");
        }

        [Test]
        public void ArkaPlan_PenceresiAcilamazsaSimgeyiSoyler()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            AppEntry app = Managed("izleyici");
            host.AddFile(app.Path);
            ProcessInfo p = host.AddProcess(app.Path, false);
            LaunchResult r = l.Activate(app);
            Check.Equal(LaunchOutcome.NoWindow, r.Outcome, "sonuç");
            Check.True(r.Message.Contains("görev çubuğunun sağındaki"), "kullanıcıya nereden açacağı söylenmeli: " + r.Message);
            LaunchResult c = l.RequestClose(app, p.Id);
            Check.True(c.IsError && c.Message.Contains("görev çubuğunun sağındaki"), "kapatma da yönlendirmeli: " + c.Message);
        }

        [Test]
        public void Tani_AyniAdlaBaskaKonumdanAcikOlaniSoyler()
        {
            var host = new FakeProcessHost();
            var l = new AppLauncher(host);
            AppEntry app = Managed("izleyici");
            host.AddFile(app.Path);
            host.AddProcess(@"C:\Program Files\Izleyici\izleyici.exe", true);   // Windows açılışında başlamış
            host.LauncherSpawns[app.Path] = null;                                  // yeni kopya kendini kapatır
            l.Activate(app);
            IList<string> msgs = l.CheckPendingLaunches(DateTime.UtcNow + AppLauncher.DiagnoseAfter);
            Check.True(msgs.Single().Contains(@"Aynı adla başka bir konumdan çalışan: izleyici (C:\Program Files\Izleyici\izleyici.exe)"), msgs.Single());
        }

        private static AppEntry Managed(string id)
        {
            AppEntry a = Apps.Desktop(id, @"C:\Yerel\Uygulamalar\" + id + @"\" + id + ".exe");
            a.SourceFolder = @"\\18.210.6.81\HangarUygulamalari\" + id;
            a.ExeRelative = id + ".exe";
            a.InstallFolder = @"C:\Yerel\Uygulamalar\" + id;
            return a;
        }
    }
}
