using System;
using System.IO;
using System.Linq;
using Hangar;

namespace HangarTests
{
    /// <summary>Uygulama listesi (apps.json) okuma ve doğrulama kuralları (G2).</summary>
    public class CatalogTests
    {
        private const string Base = @"\\18.210.6.81\Hangar";
        private const string Root = @"C:\Yerel\Hangar\Uygulamalar";

        [Test]
        public void Liste_TumAlanlarOkunur()
        {
            string json = @"{ ""uygulamalar"": [ {
                ""kimlik"": ""salter"", ""ad"": ""Şalter"", ""aciklama"": ""PDU çıkışları"", ""tur"": ""masaustu"",
                ""yol"": ""C:\\Araclar\\Salter\\Salter.exe"", ""argumanlar"": ""--sessiz"", ""calismaKlasoru"": ""C:\\Araclar"",
                ""simge"": ""C:\\Simgeler\\salter.png"", ""roller"": [""test"", ""  ""], ""maksPencere"": 2 } ] }";
            CatalogLoadResult r = AppCatalogStore.Parse(json, Base, Root);
            Check.Null(r.Error, "hata");
            Check.Equal(0, r.Problems.Count, "uyarı");
            AppEntry a = r.Apps.Single();
            Check.Equal("salter", a.Id, "kimlik");
            Check.Equal("Şalter", a.Name, "Türkçe ad korunmalı");
            Check.Equal("PDU çıkışları", a.Description, "açıklama");
            Check.Equal(AppKind.Desktop, a.Kind, "tür");
            Check.Equal(@"C:\Araclar\Salter\Salter.exe", a.Path, "yol");
            Check.Equal("--sessiz", a.Arguments, "argümanlar");
            Check.Equal(@"C:\Araclar", a.WorkingDirectory, "çalışma klasörü");
            Check.Equal(@"C:\Simgeler\salter.png", a.IconPath, "simge");
            Check.Equal(1, a.Roles.Count, "boş rol atılmalı");
            Check.Equal("test", a.Roles[0], "rol");
            Check.Equal(2, a.MaxInstances, "maksPencere");
        }

        [Test]
        public void Liste_MaksPencereVerilmezseBir()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[{""ad"":""Vision"",""yol"":""C:\\V\\Vision.exe""}]}", Base, Root);
            Check.Equal(1, r.Apps.Single().MaxInstances, "varsayılan tek pencere (G3.1)");
        }

        [Test]
        public void Liste_TurVerilmezseAdrestenAnlasilir()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[
                {""ad"":""Konfig"",""adres"":""http://konfig.local""},
                {""ad"":""Vision"",""yol"":""C:\\V\\Vision.exe""}]}", Base, Root);
            Check.Equal(AppKind.Web, r.Apps[0].Kind, "adresli kayıt web");
            Check.Equal("http://konfig.local", r.Apps[0].Url, "adres");
            Check.Null(r.Apps[0].Path, "web uygulamasında yol yok");
            Check.Equal(AppKind.Desktop, r.Apps[1].Kind, "yollu kayıt masaüstü");
        }

        [Test]
        public void Liste_EksikKayitlarAtlanirUyariVerilir()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[
                {""yol"":""C:\\a.exe""},
                {""ad"":""Yolsuz"",""tur"":""masaustu""},
                {""ad"":""Adressiz"",""tur"":""web""},
                {""ad"":""Garip"",""tur"":""mobil"",""yol"":""C:\\b.exe""},
                {""ad"":""Sağlam"",""yol"":""C:\\c.exe""}]}", Base, Root);
            Check.Null(r.Error, "dosya okunmalı");
            Check.Equal(1, r.Apps.Count, "yalnız sağlam kayıt");
            Check.Equal("Sağlam", r.Apps[0].Name, "kalan");
            Check.Equal(4, r.Problems.Count, "dört uyarı");
            Check.True(r.Problems[0].StartsWith("1. uygulama"), "sıra numarasıyla: " + r.Problems[0]);
            Check.True(r.Problems[3].Contains("mobil"), "tanınmayan tür: " + r.Problems[3]);
        }

        [Test]
        public void Liste_KimlikYoksaAddanTuretilirTekrarlarAyrilir()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[
                {""ad"":""Konfigürasyon Kontrol"",""adres"":""http://a""},
                {""ad"":""Konfigürasyon  Kontrol!"",""adres"":""http://b""},
                {""kimlik"":""x"",""ad"":""X1"",""adres"":""http://c""},
                {""kimlik"":""X"",""ad"":""X2"",""adres"":""http://d""}]}", Base, Root);
            Check.Equal("konfigurasyon-kontrol", r.Apps[0].Id, "ASCII kimlik");
            Check.Equal("konfigurasyon-kontrol-2", r.Apps[1].Id, "tekrar eden kimlik");
            Check.Equal("x", r.Apps[2].Id, "verilen kimlik");
            Check.Equal("X-2", r.Apps[3].Id, "büyük / küçük harf farkı tekrar sayılır");
            Check.Equal(1, r.Problems.Count, "yalnız elle verilen tekrar uyarılır");
        }

        [Test]
        public void Liste_GoreliYolListeKlasorunegoreCozulur()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[{""ad"":""Logger"",""yol"":""Araclar\\Logger.exe"",""simge"":""simgeler\\logger.png""}]}", @"\\sunucu\paylasim\Hangar", Root);
            Check.Equal(@"\\sunucu\paylasim\Hangar\Araclar\Logger.exe", r.Apps[0].Path, "ağ klasörüne göre");
            Check.Equal(@"\\sunucu\paylasim\Hangar\simgeler\logger.png", r.Apps[0].IconPath, "simge de");
        }

        [Test]
        public void Liste_OrtamDegiskenleriVeTirnaklarAcilir()
        {
            string expected = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "notepad.exe");
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[{""ad"":""Not"",""yol"":""\""%SystemRoot%\\notepad.exe\""""}]}", Base, Root);
            Check.Equal(expected, r.Apps[0].Path, "ortam değişkeni ve tırnak");
        }

        [Test]
        public void Liste_BozukJsonTurkceHataVerir()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[{""ad"":""Vision"" ""yol"":""a""}]}", Base, Root);
            Check.NotNull(r.Error, "hata olmalı");
            Check.True(r.Error.Contains("geçerli bir JSON değil"), "Türkçe: " + r.Error);
            Check.Equal(0, r.Apps.Count, "uygulama yok");
        }

        [Test]
        public void Liste_BosVeBolumsuzDosya()
        {
            Check.NotNull(AppCatalogStore.Parse("   ", Base, Root).Error, "boş dosya");
            Check.NotNull(AppCatalogStore.Parse("{}", Base, Root).Error, "uygulamalar bölümü yok");
            CatalogLoadResult empty = AppCatalogStore.Parse(@"{""uygulamalar"":[]}", Base, Root);
            Check.Null(empty.Error, "boş liste hata değil");
            Check.Equal(0, empty.Apps.Count, "uygulama yok");
        }

        [Test]
        public void Liste_BomluDosyaOkunur()
        {
            CatalogLoadResult r = AppCatalogStore.Parse("\uFEFF{\"uygulamalar\":[{\"ad\":\"Vision\",\"yol\":\"C:\\\\V.exe\"}]}", Base, Root);
            Check.Null(r.Error, "Not Defteri'nin BOM'u sorun olmamalı");
            Check.Equal(1, r.Apps.Count, "uygulama");
        }

        [Test]
        public void Ornek_GomuluOrnekListeHatasizOkunur()
        {
            string example = AppCatalogStore.ReadExample();
            Check.True(example.Contains("uygulamalar"), "örnek gömülü olmalı");
            CatalogLoadResult r = AppCatalogStore.Parse(example, Base, Root);
            Check.Null(r.Error, "hata");
            Check.Equal(0, r.Problems.Count, "uyarı olmamalı: " + string.Join(" | ", r.Problems));
            Check.True(r.Apps.Any(a => a.Name == "Şalter"), "Şalter örnekte");
            Check.True(r.Apps.Any(a => a.Kind == AppKind.Web), "web örneği de var");
        }

        [Test]
        public void Klasor_YerelKopyadanCalisir()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[
                {""kimlik"":""logger"",""ad"":""Logger"",""klasor"":""\\\\18.210.6.81\\HangarUygulamalari\\Logger"",""exe"":""bin/Logger.exe"",""calismaKlasoru"":""bin""}]}", Base, Root);
            Check.Null(r.Error, "hata");
            Check.Equal(0, r.Problems.Count, "uyarı");
            AppEntry a = r.Apps.Single();
            Check.True(a.IsManaged, "ortak klasörden yüklenen uygulama");
            Check.Equal(AppKind.Desktop, a.Kind, "tür verilmese de masaüstü");
            Check.Equal(@"\\18.210.6.81\HangarUygulamalari\Logger", a.SourceFolder, "kaynak klasör");
            Check.Equal(@"\\18.210.6.81\HangarUygulamalari\Logger\bin\Logger.exe", a.SourceExe, "kaynaktaki exe");
            Check.Equal(@"C:\Yerel\Hangar\Uygulamalar\logger", a.InstallFolder, "yerel klasör kimlikle");
            Check.Equal(@"C:\Yerel\Hangar\Uygulamalar\logger\bin\Logger.exe", a.Path, "çalıştırılan exe yerel kopyada");
            Check.Equal(@"C:\Yerel\Hangar\Uygulamalar\logger\bin", a.WorkingDirectory, "çalışma klasörü de yerel kopyada");
        }

        [Test]
        public void Liste_SurecAdlariOkunur()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[{""ad"":""Py"",""klasor"":""P"",""exe"":""baslat.exe"",""surecAdlari"":[""pythonw.exe"","" "",""PyMain""]}]}", Base, Root);
            AppEntry a = r.Apps.Single();
            Check.Equal(2, a.ProcessNames.Count, "boş ad atılır");
            Check.Equal("pythonw", a.ProcessNames[0], ".exe uzantısı atılır");
            Check.Equal("PyMain", a.ProcessNames[1], "ikinci ad");
            Check.Equal(0, AppCatalogStore.Parse(@"{""uygulamalar"":[{""ad"":""V"",""yol"":""C:\\V.exe""}]}", Base, Root).Apps[0].ProcessNames.Count, "verilmezse boş liste");
        }

        [Test]
        public void Klasor_GoreliKlasorAnaListeyeGoreCozulur()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[{""ad"":""Şalter"",""klasor"":""Uygulamalar\\Salter"",""exe"":""Salter.exe""}]}", Base, Root);
            Check.Equal(@"\\18.210.6.81\Hangar\Uygulamalar\Salter", r.Apps[0].SourceFolder, "ana listenin klasörüne göre");
            Check.Equal("salter", r.Apps[0].Id, "kimlik addan (ASCII) — yerel klasör adı");
        }

        [Test]
        public void Klasor_ExeEksikYaDaDisaridaysaAtlanir()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[
                {""ad"":""A"",""klasor"":""C:\\A""},
                {""ad"":""B"",""klasor"":""C:\\B"",""exe"":""..\\diger\\B.exe""},
                {""ad"":""C"",""klasor"":""C:\\C"",""exe"":""D:\\C.exe""},
                {""ad"":""D"",""klasor"":""C:\\D"",""exe"":""\\D.exe""}]}", Base, Root);
            Check.Equal(1, r.Apps.Count, "yalnız D (baştaki \\ atılır)");
            Check.Equal("D", r.Apps[0].Name, "kalan");
            Check.Equal(@"C:\Yerel\Hangar\Uygulamalar\d\D.exe", r.Apps[0].Path, "yol");
            Check.Equal(3, r.Problems.Count, "üç uyarı");
            Check.True(r.Problems[0].Contains("exe"), "exe yok: " + r.Problems[0]);
        }

        [Test]
        public void YerelKopya_AnaListeOkununcaYazilir()
        {
            string dir = TempDir();
            try
            {
                string remote = Path.Combine(dir, "uzak", "apps.json");
                string cache = Path.Combine(dir, "yerel", "apps.json");
                Directory.CreateDirectory(Path.GetDirectoryName(remote));
                File.WriteAllText(remote, AppCatalogStore.ReadExample());
                CatalogLoadResult r = AppCatalogStore.LoadWithFallback(remote, cache, Root);
                Check.Null(r.Error, "hata");
                Check.True(!r.FromCache, "ana liste kullanıldı");
                Check.Equal(4, r.Apps.Count, "örnekteki dört uygulama");
                Check.Equal(File.ReadAllText(remote), File.ReadAllText(cache), "yerel kopya ana listenin aynısı");
            }
            finally { Remove(dir); }
        }

        [Test]
        public void YerelKopya_AnaListeyeUlasilamazsaKullanilir()
        {
            string dir = TempDir();
            try
            {
                string remote = Path.Combine(dir, "uzak", "apps.json");
                string cache = Path.Combine(dir, "yerel", "apps.json");
                Directory.CreateDirectory(Path.GetDirectoryName(remote));
                File.WriteAllText(remote, @"{""uygulamalar"":[{""ad"":""Şalter"",""klasor"":""Uygulamalar\\Salter"",""exe"":""Salter.exe""}]}");
                AppCatalogStore.LoadWithFallback(remote, cache, Root);
                Directory.Delete(Path.GetDirectoryName(remote), true);   // sanal makine kapandı

                CatalogLoadResult r = AppCatalogStore.LoadWithFallback(remote, cache, Root);
                Check.Null(r.Error, "yerel kopyayla açılmalı");
                Check.True(r.FromCache, "yerel kopya işaretli");
                Check.NotNull(r.RemoteError, "neden ulaşılamadığı");
                Check.Equal("Şalter", r.Apps.Single().Name, "uygulama");
                Check.Equal(Path.Combine(dir, "uzak", "Uygulamalar", "Salter"), r.Apps[0].SourceFolder, "göreli yol yine ana listeye göre");
                Check.True(r.CacheTime > DateTime.MinValue, "kopya zamanı");
            }
            finally { Remove(dir); }
        }

        [Test]
        public void YerelKopya_AnaListeBozuksaKopyaBozulmaz()
        {
            string dir = TempDir();
            try
            {
                string remote = Path.Combine(dir, "apps.json");
                string cache = Path.Combine(dir, "yerel", "apps.json");
                File.WriteAllText(remote, @"{""uygulamalar"":[{""ad"":""Vision"",""klasor"":""V"",""exe"":""Vision.exe""}]}");
                AppCatalogStore.LoadWithFallback(remote, cache, Root);
                File.WriteAllText(remote, @"{""uygulamalar"":[{""ad"":""Vision"" ""klasor"":""V""}]}");   // yönetici yanlış kaydetti
                CatalogLoadResult r = AppCatalogStore.LoadWithFallback(remote, cache, Root);
                Check.True(r.FromCache, "bozuk ana listede yerel kopya");
                Check.Equal(1, r.Apps.Count, "eski liste");
                Check.True(File.ReadAllText(cache).Contains("Vision.exe"), "kopya bozuk listeyle değişmemeli");
            }
            finally { Remove(dir); }
        }

        [Test]
        public void YerelKopya_IkisiDeYoksaHata()
        {
            string dir = TempDir();
            try
            {
                CatalogLoadResult r = AppCatalogStore.LoadWithFallback(Path.Combine(dir, "yok", "apps.json"), Path.Combine(dir, "yerel", "apps.json"), Root);
                Check.NotNull(r.Error, "hata");
                Check.True(r.Error.Contains("Yerel kopya da yok"), "Türkçe: " + r.Error);
            }
            finally { Remove(dir); }
        }

        internal static string TempDir()
        {
            string d = Path.Combine(Path.GetTempPath(), "HangarTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        internal static void Remove(string dir)
        {
            try { Directory.Delete(dir, true); } catch { }
        }

        [Test]
        public void Ad_BasHarfler()
        {
            Check.Equal("Şa", Apps.Desktop("x", "y").WithName("Şalter").Monogram, "tek kelime");
            Check.Equal("KK", Apps.Desktop("x", "y").WithName("Konfigürasyon Kontrol").Monogram, "iki kelime");
            Check.Equal("İz", Apps.Desktop("x", "y").WithName("izleme").Monogram, "Türkçe büyük İ");
        }
    }

    internal static class AppEntryTestExtensions
    {
        public static AppEntry WithName(this AppEntry a, string name)
        {
            a.Name = name;
            return a;
        }
    }
}
