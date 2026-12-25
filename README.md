<img src="docs/simge.png" width="96" align="right" alt="Hangar simgesi">

# Hangar

Şirket içi masaüstü ve web uygulamalarını (Vision, Şalter, Logger, Konfigürasyon Kontrol, …) tek yerden açan Windows
uygulama merkezi. Hangar uygulamaları kendi içinde çalıştırmaz; bir "trafik polisi" gibi davranır: karta tıklanınca
uygulama kapalıysa başlatır, açıksa penceresini öne getirir.

Geliştiren: **Ali Bedir**

## Özellikler

- Uygulamalar kartlar hâlinde: simge, ad, tür, ne işe yaradığını anlatan açıklama, durum ve tek düğme
  (**Yükle** / **Aç** / **Öne getir**)
- Ana uygulama listesi sanal makinede (`\\18.210.6.81\Hangar\apps.json`); Hangar bir kopyasını bilgisayarda tutar,
  sanal makineye ulaşılamadığında bu kopyayla açılır
- **Yükle:** uygulama klasörü (exe, DLL'ler, ne varsa) bütün olarak `%LOCALAPPDATA%\Hangar\Uygulamalar\` altına
  kopyalanır, uygulama oradan çalışır. İlerleme kartta görünür, iptal edilebilir; yarıda kalan yükleme mevcut kopyayı
  bozmaz
- Sağ tık: **Masaüstüne kısayol koy**, **Bu bilgisayardan kaldır**
- Her uygulama varsayılan olarak **tek pencerede** çalışır; ikinci tıklama yeni kopya açmaz, var olanı öne getirir
- Hangar dışından (masaüstü kısayolu vb.) açılmış uygulamalar da bulunur ve ikinci kopya açılmaz
- Birden fazla pencereye izin verilecek uygulamalar için `maksPencere` ayarı (sağ tık → **Yeni pencere aç**)
- Sağda **Açık uygulamalar** listesi: ne zamandan beri açık, Hangar dışında mı açıldı; **Öne getir** ve **Kapat**
- Web arayüzlü uygulamalar varsayılan tarayıcıda açılır
- Arama (Türkçe harflerden bağımsız: "salter" yazınca "Şalter" bulunur) ve **Tümü / Yüklü / Açık** süzgeci
- Koyu / açık tema (Şalter'le aynı renkler), Türkçe arayüz ve hata mesajları, `logs\` altında işlem ve hata kayıtları

Güncelleme (ortak klasöre yeni sürüm konunca yerel kopyanın yenilenmesi) şimdilik yok; uygulamayı **Bu bilgisayardan
kaldır** + **Yükle** ile yenileyebilirsiniz. Vision kendini kendi güncelleyicisiyle güncellemeye devam eder.

## Dağıtım düzeni

```
\\18.210.6.81\Hangar\                  Hangar.exe ve ana liste apps.json (herkes okur, yönetici yazar)
\\18.210.6.81\HangarUygulamalari\Vision\   Vision.exe, lib\, … (uygulama klasörü)
\\18.210.6.81\HangarUygulamalari\Salter\   Salter.exe, …

Kullanıcının bilgisayarında:
%LOCALAPPDATA%\Hangar\apps.json          ana listenin son okunan kopyası
%LOCALAPPDATA%\Hangar\Uygulamalar\vision\  yüklenen Vision (buradan çalışır)
%APPDATA%\Hangar\ayarlar.xml             tema, pencere, ana listenin yolu
```

Kullanıcı `Hangar` klasörünü kendi bilgisayarına kopyalayıp `Hangar.exe`'yi oradan çalıştırır. Ana listenin yolu
değişirse `ayarlar.xml`'deki `CatalogPath` düzenlenir.

## Uygulama listesi (`apps.json`)

```json
{
  "uygulamalar": [
    {
      "kimlik": "vision",
      "ad": "Vision",
      "aciklama": "Donanım kartlarına telnet ile bağlanma, çoklu kart izleme ve kart dosya gezgini.",
      "klasor": "\\\\18.210.6.81\\HangarUygulamalari\\Vision",
      "exe": "Vision.exe",
      "roller": ["herkes"],
      "maksPencere": 1
    },
    {
      "ad": "Konfigürasyon Kontrol",
      "aciklama": "Web arayüzlü konfigürasyon kontrol uygulaması.",
      "tur": "web",
      "adres": "http://konfigurasyon.ornek.local"
    }
  ]
}
```

| Alan | Zorunlu | Açıklama |
|---|---|---|
| `ad` | Evet | Kartta görünen ad |
| `aciklama` | Önerilir | Uygulamanın ne işe yaradığı; kartta adın altında görünür |
| `klasor` | Masaüstünde `klasor` ya da `yol` | Ortak klasördeki uygulama klasörü; **Yükle** bunu bütün olarak kopyalar. Göreli yazılırsa `apps.json`'un klasörüne göre çözülür |
| `exe` | `klasor` varsa evet | Exe'nin klasörün içindeki yeri: `Vision.exe` ya da `bin\\Logger.exe` |
| `yol` | — | Yükleme olmadan doğrudan çalıştırılacak exe (ör. her bilgisayarda kurulu bir program) |
| `tur` | Hayır | `masaustu` ya da `web`; verilmezse `adres` varsa web, yoksa masaüstü |
| `adres` | Web'de evet | Tarayıcıda açılacak adres. Web kayıtları ana ekranın **Tarayıcı** sekmesinde görünür; karta tıklanınca varsayılan tarayıcıda açılır. Tam şablon ve örnek: `Yardim/AppsJsonSablonu.md` |
| `kimlik` | Hayır | Benzersiz, ASCII ad; yerel klasörün adı olur. Verilmezse addan türetilir (`Şalter` → `salter`) |
| `argumanlar`, `calismaKlasoru` | Hayır | Başlatma argümanları; çalışma klasörü (`klasor` kullanılıyorsa onun içindeki yeri) |
| `simge` | Hayır | png / jpg / ico dosyası; verilmezse yüklü exe'nin kendi simgesi |
| `roller` | Hayır | Uygulamayı görecek roller. **Şimdilik yalnız kaydedilir**; yetkilendirme sonraki sürümde |
| `maksPencere` | Hayır | Aynı anda en fazla kaç pencere; varsayılan **1** |
| `surecAdlari` | Hayır | Uygulama açıldığında görünen süreç adları, ör. `["pythonw"]`. Yalnız exe başka bir programı (klasör dışında) açıp kapanıyorsa ya da uygulama bir yorumlayıcıyla çalışıyorsa gerekir; Hangar bulamadığında `logs\islemler.log`'a hangi süreçlerin açıldığını yazar |
| `notlar` | Hayır | Sürüm notları dosyası, uygulama klasörüne göre; varsayılan `SurumNotlari.md` (biçim: `Yardim/UygulamaSurumNotlariSablonu.md`). Dosya yoksa notlar gösterilmez; biçime uymayan dosya (ör. `CHANGELOG.txt`) düz metin gösterilir |

Hatalı kayıtlar atlanır, Hangar üstte sarı bir uyarı gösterir (tıklayınca ayrıntı). Örnek liste: `apps.ornek.json`.

## Gereksinimler

| | |
|---|---|
| Çalıştırma | Windows 10 / 11, .NET Framework 4.6.1 veya üstü |
| Geliştirme | Visual Studio 2019 (16.11) veya üzeri, C# 7.3; dış paket yok |

## Derleme

1. `Hangar.sln` dosyasını Visual Studio ile açın.
2. **Build → Build Solution** (Ctrl+Shift+B).
3. Çıktı `bin\Debug\` (ya da `bin\Release\`) klasöründedir.

### Testler

`HangarTests\HangarTests.csproj` ayrı bir konsol projesidir (çözümde; pakete girmez). Derleyip
`HangarTests\bin\Release\HangarTests.exe` çalıştırılır (ad filtresi verilebilir: `HangarTests.exe Liste`). Uygulama
açma / öne getirme kararları gerçek uygulama başlatmadan sahte süreçlerle (`FakeProcessHost`) sınanır. GitHub Actions
her derlemede testleri çalıştırır; bir test bile kalırsa paket ve sürüm oluşmaz.

Hazır paket (`Hangar.zip`) düzeni: `Hangar\Hangar.exe` ve başvuru için `Hangar\apps.ornek.json`.

## Klasör yapısı

| Yol | İçerik |
|---|---|
| `*.cs` | Uygulama kaynakları (tek isim alanı `Hangar`) |
| `HangarTests/` | Test projesi |
| `apps.ornek.json` | Örnek uygulama listesi (pakette ve exe'ye gömülü) |
| `docs/` | Geliştirici belgeleri (İngilizce) ve simge dosyaları |
| `Yardim/` | Kullanım kılavuzu ve gereksinimler (Türkçe) |
| `release/` | Güncel sürümün notları |
| `YAPILACAKLAR.md` | İstekler ve sonraki işler |

Çalışma sırasında: ayarlar `%APPDATA%\Hangar\ayarlar.xml`; ana listenin kopyası ve yüklenen uygulamalar
`%LOCALAPPDATA%\Hangar\`; kayıtlar `%LOCALAPPDATA%\Hangar\logs\` altında (`hatalar.log`, `islemler.log`).

## Sürümler

Her `main` birleştirmesinde sürüm, ürün sahibinin onayladığı numaraya yükseltilir ve GitHub Releases'ta `vX.Y`
olarak yayınlanır. Ayrıntı: [`docs/versioning.md`](docs/versioning.md).
