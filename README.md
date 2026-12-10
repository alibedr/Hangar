<img src="docs/simge.png" width="96" align="right" alt="Hangar simgesi">

# Hangar

Şirket içi masaüstü ve web uygulamalarını (Vision, Şalter, Logger, Konfigürasyon Kontrol, …) tek yerden açan Windows
uygulama merkezi. Hangar uygulamaları kendi içinde çalıştırmaz; bir "trafik polisi" gibi davranır: karta tıklanınca
uygulama kapalıysa başlatır, açıksa penceresini öne getirir.

Geliştiren: **Ali Bedir**

## Özellikler

- Uygulamalar kartlar hâlinde: simge, ad, tür, açıklama, durum (Açık / Kapalı) ve tek düğme (**Aç** / **Öne getir**)
- Her uygulama varsayılan olarak **tek pencerede** çalışır; ikinci tıklama yeni kopya açmaz, var olanı öne getirir
- Hangar dışından (masaüstü kısayolu vb.) açılmış uygulamalar da bulunur ve ikinci kopya açılmaz
- Birden fazla pencereye izin verilecek uygulamalar için `maksPencere` ayarı (sağ tık → **Yeni pencere aç**)
- Sağda **Açık uygulamalar** listesi: ne zamandan beri açık, Hangar dışında mı açıldı; **Öne getir** ve **Kapat**
- Web arayüzlü uygulamalar varsayılan tarayıcıda açılır
- Arama (Türkçe harflerden bağımsız: "salter" yazınca "Şalter" bulunur) ve **Tümü / Açık / Kapalı** süzgeci
- Uygulama listesi tek bir `apps.json` dosyasında; ağ klasöründen herkese aynı liste dağıtılabilir
- Koyu / açık tema (Şalter'le aynı renkler), Türkçe arayüz ve hata mesajları, `logs\` altında işlem ve hata kayıtları

## Uygulama listesi (`apps.json`)

Hangar listeyi şu sırayla arar:

1. `Hangar.exe`'nin yanındaki `apps.json` (ortak liste: exe ağ klasöründeyse herkes aynı listeyi görür)
2. `%APPDATA%\Hangar\apps.json` (kişisel liste)

İkisi de yoksa ilk açılışta ikinci konuma örnek bir liste yazılır. Düzenlemek için **Menü (⋯) → Uygulama listesini
düzenle**, kaydettikten sonra **F5**.

```json
{
  "uygulamalar": [
    {
      "kimlik": "salter",
      "ad": "Şalter",
      "aciklama": "ATEN PDU izleme ve çıkış kontrolü",
      "tur": "masaustu",
      "yol": "C:\\Araclar\\Salter\\Salter.exe",
      "roller": ["herkes"],
      "maksPencere": 1
    },
    {
      "ad": "Konfigürasyon Kontrol",
      "tur": "web",
      "adres": "http://konfigurasyon.ornek.local"
    }
  ]
}
```

| Alan | Zorunlu | Açıklama |
|---|---|---|
| `ad` | Evet | Kartta görünen ad |
| `tur` | Hayır | `masaustu` ya da `web`; verilmezse `adres` varsa web, yoksa masaüstü |
| `yol` | Masaüstünde evet | Exe'nin yolu. `%USERPROFILE%` gibi ortam değişkenleri ve `apps.json`'a göre göreli yol kullanılabilir |
| `adres` | Web'de evet | Tarayıcıda açılacak adres |
| `kimlik` | Hayır | Benzersiz, ASCII ad; verilmezse addan türetilir |
| `aciklama` | Hayır | Kartta adın altında |
| `argumanlar`, `calismaKlasoru` | Hayır | Başlatma argümanları ve çalışma klasörü |
| `simge` | Hayır | png / jpg / ico dosyası; verilmezse exe'nin kendi simgesi |
| `roller` | Hayır | Uygulamayı görecek roller. **Şimdilik yalnız kaydedilir**; yetkilendirme sonraki sürümde |
| `maksPencere` | Hayır | Aynı anda en fazla kaç pencere; varsayılan **1** |

Hatalı kayıtlar atlanır, Hangar üstte sarı bir uyarı gösterir (tıklayınca ayrıntı).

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
| `apps.ornek.json` | Exe'ye gömülü örnek uygulama listesi |
| `docs/` | Geliştirici belgeleri (İngilizce) ve simge dosyaları |
| `Yardim/` | Kullanım kılavuzu ve gereksinimler (Türkçe) |
| `release/` | Güncel sürümün notları |
| `YAPILACAKLAR.md` | İstekler ve sonraki işler |

Çalışma sırasında: ayarlar `%APPDATA%\Hangar\ayarlar.xml`; kayıtlar `Hangar.exe`'nin yanındaki `logs\hatalar.log` ve
`logs\islemler.log`.

## Sürümler

Her `main` birleştirmesinde sürüm, ürün sahibinin onayladığı numaraya yükseltilir ve GitHub Releases'ta `vX.Y`
olarak yayınlanır. Ayrıntı: [`docs/versioning.md`](docs/versioning.md).
