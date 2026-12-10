using System;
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
