using System.Collections.Generic;
using System.Linq;
using Hangar;

namespace HangarTests
{
    /// <summary>Arama kutusu ve Tümü / Yüklü / Açık süzgeci (G4.2, G5.3).</summary>
    public class FilterTests
    {
        private static IList<AppState> States()
        {
            AppEntry salter = Apps.Desktop("salter", @"C:\S.exe");
            salter.Name = "Şalter";
            salter.Description = "PDU çıkışları";
            AppEntry vision = Apps.Desktop("vision", @"C:\V.exe");
            vision.Name = "Vision";
            vision.Description = "Kart terminali";
            AppEntry konfig = Apps.Web("konfig", "http://k");
            konfig.Name = "Konfigürasyon Kontrol";
            return new List<AppState>
            {
                new AppState { App = salter, Instances = new[] { new RunningInstance { ProcessId = 1 } } },
                new AppState { App = vision, Installed = false },
                new AppState { App = konfig },
            };
        }

        private static string Names(IList<AppState> list)
        {
            return string.Join(",", list.Select(s => s.App.Id));
        }

        [Test]
        public void Suzgec_TumuYukluAcik()
        {
            IList<AppState> s = States();
            Check.Equal("salter,vision,konfig", Names(AppFilter.Apply(s, "", AppFilterKind.All)), "tümü");
            Check.Equal("salter,konfig", Names(AppFilter.Apply(s, "", AppFilterKind.Installed)), "yüklü (web hep yüklü sayılır)");
            Check.Equal("salter", Names(AppFilter.Apply(s, "", AppFilterKind.Open)), "açık");
        }

        [Test]
        public void Arama_TurkceHarflerdenBagimsiz()
        {
            IList<AppState> s = States();
            Check.Equal("salter", Names(AppFilter.Apply(s, "salter", AppFilterKind.All)), "ş yazmadan");
            Check.Equal("salter", Names(AppFilter.Apply(s, "ŞALTER", AppFilterKind.All)), "büyük harf");
            Check.Equal("konfig", Names(AppFilter.Apply(s, "konfigurasyon", AppFilterKind.All)), "ü yazmadan");
            Check.Equal("vision", Names(AppFilter.Apply(s, "  Terminal ", AppFilterKind.All)), "açıklamada ve boşluklu");
            Check.Equal("", Names(AppFilter.Apply(s, "yok", AppFilterKind.All)), "eşleşme yok");
        }

        [Test]
        public void Arama_SuzgecleBirlikte()
        {
            Check.Equal("", Names(AppFilter.Apply(States(), "vision", AppFilterKind.Open)), "Vision kapalı");
        }

        [Test]
        public void Katlama_KimlikVeArama()
        {
            Check.Equal("isik-ozgur-cagri", TextFold.Slug("Işık Özgür  Çağrı!"), "kimlik");
            Check.Equal("iiiscgou", TextFold.Fold("İIıŞÇĞÖÜ"), "tüm Türkçe harfler");
            Check.Equal("", TextFold.Slug("!!!"), "harfsiz ad");
        }
    }
}
