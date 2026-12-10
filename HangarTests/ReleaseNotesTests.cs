using System;
using System.Linq;
using Hangar;

namespace HangarTests
{
    /// <summary>
    /// Sürüm notları penceresi (G6.4): yalnız bu sürümün değişiklikleri, Eklenenler / Değişenler / Düzeltilenler başlıkları,
    /// kısa ve teknik ayrıntısız maddeler; ne zaman gösterileceği.
    /// </summary>
    public class ReleaseNotesTests
    {
        private const string Sample =
            "# Hangar 1.1 — Sürüm notları\n\n**Yayın tarihi:** 10.01.2027\n\nGiriş.\n\n## Kurulum\n\n- Kopyalayın.\n\n" +
            "## Bu sürümde yeni\n\n### Düzeltilenler\n\n- Bir hata düzeltildi.\n\n### Eklenenler\n\n- **A** eklendi.\n- B eklendi,\n  iki satıra kaymış.\n\n" +
            "### Değişenler\n\n## Önemli notlar\n\n- Not.\n\n" +
            "## Önceki sürümlerde gelenler\n\n| Sürüm | Değişiklikler |\n|---|---|\n| 1.0 | Üç. |\n";

        [Test]
        public void YalnizBuSurumBasliklarSirayla()
        {
            ReleaseNotes n = ReleaseNotes.Parse(Sample);
            Check.Equal("1.1", n.Version, "sürüm");
            Check.Equal("10.01.2027", n.Date, "tarih");
            Check.Equal("Eklenenler,Düzeltilenler", string.Join(",", n.Categories.Select(c => c.Title)), "standart sıra; boş başlık (Değişenler) yok");
            Check.Equal("**A** eklendi.|B eklendi, iki satıra kaymış.", string.Join("|", n.Categories[0].Items), "maddeler");
            Check.Equal("A eklendi.", ReleaseNotes.Plain(n.Categories[0].Items[0]), "pencerede işaretsiz");
            Check.Equal(3, n.ItemCount, "yalnız bu sürüm: kurulum, notlar ve önceki sürümler yok");
            Check.Equal(0, n.Problems.Count, "biçim sorunu yok");
        }

        [Test]
        public void TarihYoksaBos()
        {
            ReleaseNotes n = ReleaseNotes.Parse("# Hangar 1.0 — Sürüm notları\n\n**Yayın tarihi:** —\n\n## Bu sürümde yeni\n\n### Eklenenler\n\n- X.\n");
            Check.Equal("1.0", n.Version, "sürüm");
            Check.Null(n.Date, "tarih yazılmamış");
            Check.Equal(1, n.ItemCount, "madde");
        }

        [Test]
        public void BicimHatalariYakalanir()
        {
            ReleaseNotes n = ReleaseNotes.Parse("# Hangar 1.1\n\n## Bu sürümde yeni\n\n- başlıksız\n\n### New\n\n- x\n");
            Check.Equal(3, n.Problems.Count, "başlıksız madde, tanınmayan başlık ve onun maddesi");
            Check.Equal(0, n.ItemCount, "hatalı maddeler gösterilmez");
        }

        [Test]
        public void NeZamanGosterilir()
        {
            Check.True(ReleaseNotes.ShouldShow("1.0", "1.1", true), "güncellendi");
            Check.True(!ReleaseNotes.ShouldShow("1.1", "1.1", true), "aynı sürüm: bir kez");
            Check.True(!ReleaseNotes.ShouldShow("1.2", "1.1", true), "eski sürüme dönülünce gösterilmez");
            Check.True(ReleaseNotes.ShouldShow(null, "1.1", true), "kayıt yok ama Hangar kullanılmış");
            Check.True(!ReleaseNotes.ShouldShow(null, "1.1", false), "yeni kurulum: gösterilmez");
            Check.True(ReleaseNotes.ShouldShow("1.9", "1.10", true), "1.9 → 1.10 (ondalık değil)");
        }

        /// <summary>Exe'deki notlar kurallara uyuyor mu: bu sürümün, dolu, standart başlıklı, kısa, teknik ayrıntısız.</summary>
        [Test]
        public void GomuluNotlarKurallara()
        {
            ReleaseNotes n = ReleaseNotes.LoadEmbedded();
            Check.NotNull(n, "SurumNotlari.md exe'ye gömülü");
            Check.Equal(AppInfo.Version, n.Version, "gömülü notlar bu sürümün");
            Check.True(n.ItemCount > 0, "en az bir madde");
            Check.Equal("", string.Join("; ", n.Problems), "biçim sorunu");
            foreach (ReleaseNotes.Category c in n.Categories)
                foreach (string item in c.Items)
                {
                    Check.True(item.IndexOf('`') < 0, "kod / dosya adı yok: " + item);
                    Check.True(item.Length <= 200, "kısa (en fazla 200 karakter): " + item);
                    Check.True(item.TrimEnd().EndsWith("."), "cümle noktayla biter: " + item);
                    Check.True(item.Count(ch => ch == '.') <= 2, "tek cümle: " + item);
                }
        }
    }
}
