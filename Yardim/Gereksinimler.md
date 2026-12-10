# Gereksinimler

Bu belge Hangar'ın çalışması için gerekenleri ve uygulamadan istenen özellikleri bir arada tutar. Her yeni istek bu
belgeye eklenmeli ve durumu güncellenmelidir.

> Durum gösterimi: **Karşılandı** — uygulandı ve test edildi · **Kısmen** — uygulandı, gerçek Windows makinesinde
> doğrulanması gerekiyor · **Açık** — henüz uygulanmadı.

## Sistem gereksinimleri

### Çalıştırma

| Gereksinim | Açıklama |
|---|---|
| İşletim sistemi | Windows 10 / 11 |
| .NET Framework | 4.6.1 veya üzeri (Windows 10 / 11 ile gelir) |
| Disk | Exe'nin klasöründe `logs` için yazma izni; ayarlar ve kişisel liste için `%APPDATA%\Hangar` |
| Uygulamalar | `apps.json`'da yolu verilen exe'ler bu bilgisayardan erişilebilir olmalı (yerel ya da ağ klasörü) |

### Geliştirme

| Gereksinim | Açıklama |
|---|---|
| IDE | Visual Studio 2019 (16.11) veya üzeri; ".NET masaüstü geliştirme" iş yükü |
| Dil / hedef | C# 7.3, .NET Framework 4.6.1, Windows Forms, klasik `.csproj` |
| Bağımlılık | Dış paket yok (JSON için .NET'in `System.Runtime.Serialization`'ı) |
| Açma | `Hangar.sln` → F5 |

## İşlevsel gereksinimler

### G1 — Uygulama merkezi (0.1)

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G1.1 | Şirketteki uygulamalar tek bir giriş noktasından açılsın; Vision'a ve diğer uygulamalara dokunulmasın | Kısmen | Hangar ayrı bir uygulama; uygulamaları kendi süreçlerinde başlatır (`AppLauncher`, `WindowsProcessHost.Start`). Karar D1. |
| G1.2 | Vision ve Şalter'le aynı görünüm ve teknoloji | Karşılandı | WinForms, .NET 4.6.1, Şalter'in renkleri (`Theme`), Vision'ın proje / test / CI düzeni. |
| G1.3 | Hangar'ın kendisi de tek kopya çalışsın | Kısmen | `Program`: `Local\Hangar-tek-kopya` mutex'i; ikinci açılış var olan Hangar'ı öne getirir. |
| G1.4 | Beklenmeyen hatalar kullanıcıyı kaybetmesin | Karşılandı | `Program.InstallCrashHandlers`, `ErrorText.LogCrash` (`logs\hatalar.log`). |

### G2 — Uygulama listesi (apps.json) (0.1)

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G2.1 | Liste JSON dosyasında: ad, simge, çalıştırma yolu, görecek roller | Karşılandı | `AppEntryJson` alanları `ad`, `simge`, `yol`, `roller` (+ `kimlik`, `aciklama`, `tur`, `adres`, `argumanlar`, `calismaKlasoru`, `maksPencere`). `AppCatalogStore.Parse`. Testler: `CatalogTests.Liste_TumAlanlarOkunur`. |
| G2.2 | Liste yoksa örnek liste oluşsun; ortak liste dağıtılabilsin | Karşılandı | Önce exe yanındaki, sonra `%APPDATA%\Hangar\apps.json` (`ResolvePath`); yoksa gömülü `apps.ornek.json` yazılır (`EnsureExample`). Testler: `Ornek_*`. |
| G2.3 | Hatalı kayıt uygulamayı durdurmasın, kullanıcı nedenini görsün | Karşılandı | Adı / yolu / adresi olmayan ve türü tanınmayan kayıt atlanır, sıra numaralı Türkçe uyarı; bozuk JSON'da Türkçe hata; ekranda sarı / kırmızı şerit. Testler: `Liste_EksikKayitlarAtlanirUyariVerilir`, `Liste_BozukJsonTurkceHataVerir`. |
| G2.4 | Yollar esnek olsun | Karşılandı | Ortam değişkenleri, tırnaklar, `apps.json`'a göre göreli yol (`ResolveFile`). Testler: `Liste_GoreliYol…`, `Liste_OrtamDegiskenleri…`. |
| G2.5 | Rol alanına göre gösterme | Açık | Alan okunuyor ve saklanıyor (`AppEntry.Roles`); giriş ve yetkilendirme sonraki sürümde (D6). |

### G3 — Açma, öne getirme, pencere sınırı (0.1)

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G3.1 | Karta tıklayınca uygulama açılsın; açıksa ikinci kopya değil, var olan öne gelsin. Varsayılan tek pencere | Kısmen | `AppLauncher.Activate`; `maksPencere` verilmezse 1. Öne getirme: `ShowWindow` + `SetForegroundWindow`. Testler: `Ac_*`. Gerçek pencerelerle doğrulanacak. |
| G3.2 | Gerekirse uygulama başına birden fazla pencereye izin | Karşılandı | `maksPencere` > 1 ise sağ tık → Yeni pencere aç (`StartNew`); sınırda Türkçe uyarı. Testler: `YeniPencere_*`. |
| G3.3 | Uygulama Hangar dışından açıldıysa da ikinci kopya açılmasın | Kısmen | Süreçler exe yoluyla bulunur (`FindByPath`, `QueryFullProcessImageName`); dışarıdan açılanlar listede "Hangar dışında açıldı". Test: `Ac_HangarDisindaAcilmisUygulamaOneGetirilir`. |
| G3.4 | Web arayüzlü uygulamalar | Karşılandı | Varsayılan tarayıcıda açılır (`OpenUrl`); süreç olarak izlenmez. Test: `Web_*`. |
| G3.5 | Açılamayan uygulamada anlaşılır neden | Karşılandı | `ErrorText.DescribeStart` (bulunamadı, erişim, yönetici izni…); ayrıntı `hatalar.log`'a, işlem `islemler.log`'a. |

### G4 — Ana ekran (0.1)

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G4.1 | Uygulamalar kartlar hâlinde, onaylanan tasarıma göre | Kısmen | `AppCard`: simge (dosya / exe simgesi / baş harfler), ad, tür, açıklama, durum rozeti, Aç / Öne getir. |
| G4.2 | Arama ve Tümü / Açık / Kapalı | Karşılandı | `AppFilter.Apply`, Türkçe harflerden bağımsız (`TextFold`). Testler: `FilterTests`. |
| G4.3 | Açık uygulamaların listesi, öne getir ve kapat | Kısmen | `RunningPanel`; 2 sn'de bir yoklama; kapatma onaylı, varsayılan "Hayır". |
| G4.4 | Koyu / açık tema | Kısmen | `Theme` (Şalter renkleri), seçim `ayarlar.xml`'de. |
| G4.5 | Uygulama adı ve simgesi | Karşılandı | "Hangar", bordo H monogram / radar ekranı; `.ico` 16–256 px, 16 px sade çizim. D9. |

## Sürüm notları

| Sürüm | Tarih | İçerik |
|---|---|---|
| 0.1 | 10.12.2026 | İlk derleme (`ilk-surum`): G1–G4 |
