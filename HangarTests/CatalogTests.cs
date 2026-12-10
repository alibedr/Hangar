using System;
using System.IO;
using System.Linq;
using Hangar;

namespace HangarTests
{
    /// <summary>Uygulama listesi (apps.json) okuma ve doğrulama kuralları (G2).</summary>
    public class CatalogTests
    {
        private const string Base = @"C:\Hangar";

        [Test]
        public void Liste_TumAlanlarOkunur()
        {
            string json = @"{ ""uygulamalar"": [ {
                ""kimlik"": ""salter"", ""ad"": ""Şalter"", ""aciklama"": ""PDU çıkışları"", ""tur"": ""masaustu"",
                ""yol"": ""C:\\Araclar\\Salter\\Salter.exe"", ""argumanlar"": ""--sessiz"", ""calismaKlasoru"": ""C:\\Araclar"",
                ""simge"": ""C:\\Simgeler\\salter.png"", ""roller"": [""test"", ""  ""], ""maksPencere"": 2 } ] }";
            CatalogLoadResult r = AppCatalogStore.Parse(json, Base);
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
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[{""ad"":""Vision"",""yol"":""C:\\V\\Vision.exe""}]}", Base);
            Check.Equal(1, r.Apps.Single().MaxInstances, "varsayılan tek pencere (G3.1)");
        }

        [Test]
        public void Liste_TurVerilmezseAdrestenAnlasilir()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[
                {""ad"":""Konfig"",""adres"":""http://konfig.local""},
                {""ad"":""Vision"",""yol"":""C:\\V\\Vision.exe""}]}", Base);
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
                {""ad"":""Sağlam"",""yol"":""C:\\c.exe""}]}", Base);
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
                {""kimlik"":""X"",""ad"":""X2"",""adres"":""http://d""}]}", Base);
            Check.Equal("konfigurasyon-kontrol", r.Apps[0].Id, "ASCII kimlik");
            Check.Equal("konfigurasyon-kontrol-2", r.Apps[1].Id, "tekrar eden kimlik");
            Check.Equal("x", r.Apps[2].Id, "verilen kimlik");
            Check.Equal("X-2", r.Apps[3].Id, "büyük / küçük harf farkı tekrar sayılır");
            Check.Equal(1, r.Problems.Count, "yalnız elle verilen tekrar uyarılır");
        }

        [Test]
        public void Liste_GoreliYolListeKlasorunegoreCozulur()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[{""ad"":""Logger"",""yol"":""Araclar\\Logger.exe"",""simge"":""simgeler\\logger.png""}]}", @"\\sunucu\paylasim\Hangar");
            Check.Equal(@"\\sunucu\paylasim\Hangar\Araclar\Logger.exe", r.Apps[0].Path, "ağ klasörüne göre");
            Check.Equal(@"\\sunucu\paylasim\Hangar\simgeler\logger.png", r.Apps[0].IconPath, "simge de");
        }

        [Test]
        public void Liste_OrtamDegiskenleriVeTirnaklarAcilir()
        {
            string expected = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot"), "notepad.exe");
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[{""ad"":""Not"",""yol"":""\""%SystemRoot%\\notepad.exe\""""}]}", Base);
            Check.Equal(expected, r.Apps[0].Path, "ortam değişkeni ve tırnak");
        }

        [Test]
        public void Liste_BozukJsonTurkceHataVerir()
        {
            CatalogLoadResult r = AppCatalogStore.Parse(@"{""uygulamalar"":[{""ad"":""Vision"" ""yol"":""a""}]}", Base);
            Check.NotNull(r.Error, "hata olmalı");
            Check.True(r.Error.Contains("geçerli bir JSON değil"), "Türkçe: " + r.Error);
            Check.Equal(0, r.Apps.Count, "uygulama yok");
        }

        [Test]
        public void Liste_BosVeBolumsuzDosya()
        {
            Check.NotNull(AppCatalogStore.Parse("   ", Base).Error, "boş dosya");
            Check.NotNull(AppCatalogStore.Parse("{}", Base).Error, "uygulamalar bölümü yok");
            CatalogLoadResult empty = AppCatalogStore.Parse(@"{""uygulamalar"":[]}", Base);
            Check.Null(empty.Error, "boş liste hata değil");
            Check.Equal(0, empty.Apps.Count, "uygulama yok");
        }

        [Test]
        public void Liste_BomluDosyaOkunur()
        {
            CatalogLoadResult r = AppCatalogStore.Parse("\uFEFF{\"uygulamalar\":[{\"ad\":\"Vision\",\"yol\":\"C:\\\\V.exe\"}]}", Base);
            Check.Null(r.Error, "Not Defteri'nin BOM'u sorun olmamalı");
            Check.Equal(1, r.Apps.Count, "uygulama");
        }

        [Test]
        public void Ornek_GomuluOrnekListeHatasizOkunur()
        {
            string example = AppCatalogStore.ReadExample();
            Check.True(example.Contains("uygulamalar"), "örnek gömülü olmalı");
            CatalogLoadResult r = AppCatalogStore.Parse(example, Base);
            Check.Null(r.Error, "hata");
            Check.Equal(0, r.Problems.Count, "uyarı olmamalı: " + string.Join(" | ", r.Problems));
            Check.True(r.Apps.Any(a => a.Name == "Şalter"), "Şalter örnekte");
            Check.True(r.Apps.Any(a => a.Kind == AppKind.Web), "web örneği de var");
        }

        [Test]
        public void Ornek_DosyaYoksaYazilirVarsaDokunulmaz()
        {
            string dir = Path.Combine(Path.GetTempPath(), "HangarTest_" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "apps.json");
            try
            {
                Check.True(AppCatalogStore.EnsureExample(path), "ilk seferde yazılmalı");
                CatalogLoadResult r = AppCatalogStore.Load(path);
                Check.Null(r.Error, "yazılan dosya okunmalı");
                File.WriteAllText(path, "{\"uygulamalar\":[]}");
                Check.True(!AppCatalogStore.EnsureExample(path), "var olan dosyaya dokunulmamalı");
                Check.Equal(0, AppCatalogStore.Load(path).Apps.Count, "kullanıcının listesi korunmalı");
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        [Test]
        public void Ornek_OlmayanDosyaHataVerir()
        {
            CatalogLoadResult r = AppCatalogStore.Load(Path.Combine(Path.GetTempPath(), "yok_" + Guid.NewGuid().ToString("N"), "apps.json"));
            Check.NotNull(r.Error, "hata");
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
