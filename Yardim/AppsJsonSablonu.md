# apps.json şablonu

Hangar'da görünen uygulamaların listesi ortak klasördeki **`\\18.210.6.81\Hangar\apps.json`** dosyasıdır. Listede iki
çeşit kayıt bulunur:

| Çeşit | Hangar'da nerede | Nasıl açılır |
|---|---|---|
| **Masaüstü uygulaması** (`klasor` + `exe`) | **Uygulamalar** sekmesi | Önce **Yükle** ile bu bilgisayara kopyalanır, sonra **Aç** |
| **Web uygulaması** (`"tur": "web"` + `adres`) | **Tarayıcı** sekmesi | Karta tıklanınca adres varsayılan tarayıcıda açılır; yükleme yok |

Hangar her kaydı kendi sekmesine kendisi koyar; ayrı bir bölüm yazmak gerekmez.

## Şablon

Aşağıdakini kopyalayıp `apps.json` adıyla, **UTF-8** olarak kaydedin. Köşeli parantezli yerleri doldurun; ihtiyacınız
olmayan kayıtları silin.

```json
{
  "uygulamalar": [
    {
      "kimlik": "[kisa-ad]",
      "ad": "[Kartta görünen ad]",
      "aciklama": "[Uygulamanın ne işe yaradığı, bir iki cümle.]",
      "klasor": "\\\\18.210.6.81\\HangarUygulamalari\\[KlasorAdi]",
      "exe": "[Uygulama].exe"
    },
    {
      "kimlik": "[kisa-ad]",
      "ad": "[Kartta görünen ad]",
      "aciklama": "[Web uygulamasının ne işe yaradığı.]",
      "tur": "web",
      "adres": "http://[sunucu]:[port]/"
    }
  ]
}
```

## Örnek

Üç masaüstü uygulaması ve iki web uygulaması:

```json
{
  "uygulamalar": [
    {
      "kimlik": "vision",
      "ad": "Vision",
      "aciklama": "Donanım kartlarına telnet ile bağlanma, çoklu kart izleme ve kart dosya gezgini.",
      "klasor": "\\\\18.210.6.81\\HangarUygulamalari\\Vision",
      "exe": "Vision.exe"
    },
    {
      "kimlik": "salter",
      "ad": "Şalter",
      "aciklama": "ATEN PDU cihazlarını izleme ve 16 çıkışı uzaktan açıp kapatma (SNMP).",
      "klasor": "\\\\18.210.6.81\\HangarUygulamalari\\Salter",
      "exe": "Salter.exe"
    },
    {
      "kimlik": "logger",
      "ad": "Logger",
      "aciklama": "Kartlardan gelen kayıtları toplama, süzme ve dışa aktarma.",
      "klasor": "\\\\18.210.6.81\\HangarUygulamalari\\Logger",
      "exe": "bin\\Logger.exe",
      "notlar": "CHANGELOG.txt",
      "surecAdlari": ["Logger"]
    },
    {
      "kimlik": "konfigurasyon-kontrol",
      "ad": "Konfigürasyon Kontrol",
      "aciklama": "Kart konfigürasyonlarının web arayüzünden kontrolü.",
      "tur": "web",
      "adres": "http://18.210.6.81:8080/"
    },
    {
      "kimlik": "jenkins",
      "ad": "Jenkins",
      "aciklama": "Derleme ve test işlerinin takibi.",
      "tur": "web",
      "adres": "http://18.210.6.81:8081/"
    }
  ]
}
```

## Alanlar

| Alan | Masaüstü | Web | Açıklama |
|---|---|---|---|
| `ad` | **Zorunlu** | **Zorunlu** | Kartta görünen ad. |
| `aciklama` | Önerilir | Önerilir | Kartta adın altında; uygulamanın ne işe yaradığı. Uzunsa kartta fare tekerleğiyle kaydırılır. |
| `kimlik` | İsteğe bağlı | İsteğe bağlı | Benzersiz, Türkçe karaktersiz kısa ad (`salter`). Verilmezse addan türetilir. Yüklenen klasörün adı olur; **sonradan değiştirmeyin** (uygulama yeniden yüklenmek zorunda kalır). |
| `klasor` | **Zorunlu** | — | Uygulamanın ortak klasördeki klasörü. Yükle bu klasörün tamamını kopyalar. |
| `exe` | **Zorunlu** | — | Klasörün içindeki exe; alt klasördeyse `bin\\Logger.exe` gibi. |
| `tur` | — | **Zorunlu** (`"web"`) | `"web"` yazılan kayıt Tarayıcı sekmesine gider. |
| `adres` | — | **Zorunlu** | Tarayıcıda açılacak adres (`http://` ya da `https://` ile). |
| `notlar` | İsteğe bağlı | — | Sürüm notları dosyası; varsayılan `SurumNotlari.md` (biçim: `UygulamaSurumNotlariSablonu.md`). |
| `surecAdlari` | İsteğe bağlı | — | Hangar açık uygulamayı bulamıyorsa çalışan süreç adları (`["pythonw"]`). Gerekirse `logs\islemler.log` söyler. |
| `maksPencere` | İsteğe bağlı | — | Aynı anda en fazla kaç pencere (varsayılan 1). |
| `argumanlar` | İsteğe bağlı | — | Exe'ye verilecek komut satırı argümanları. |
| `calismaKlasoru` | İsteğe bağlı | — | Exe'nin çalışma klasörü, uygulama klasörüne göre. |
| `simge` | İsteğe bağlı | İsteğe bağlı | Kart simgesi (.ico / .png). Masaüstünde verilmezse exe'nin simgesi kullanılır; web'de baş harfler. |
| `roller` | İsteğe bağlı | İsteğe bağlı | Şimdilik yalnız kaydedilir; ileride yetkiye göre görünürlük için. |

Listenin en üstüne isteğe bağlı bir satır daha yazılabilir: **`"kurulumKlasoru"`** — Kurulumlar sekmesinin okuduğu klasör.
Yazılmazsa aynı sunucudaki `HangarKurulumlar` paylaşımı kullanılır:

```json
{
  "kurulumKlasoru": "\\\\18.210.6.81\\HangarKurulumlar",
  "uygulamalar": [ ... ]
}
```

## Dikkat edilecekler

- **Ters bölü iki kez yazılır:** JSON'da `\` tek başına yazılamaz. `\\18.210.6.81\HangarUygulamalari\Vision` yolu
  `"\\\\18.210.6.81\\HangarUygulamalari\\Vision"` olarak yazılır.
- **Virgüller:** Kayıtlar arasına virgül konur, son kaydın arkasına konmaz. Bir kaydın son alanının arkasında da virgül
  olmaz.
- **Hatalı kayıt:** Bir kayıt hatalıysa (ör. `exe` unutulmuş) Hangar o kaydı atlar, üstte sarı uyarı gösterir; uyarıya
  tıklayınca nedeni görünür. Dosyanın tamamı bozuksa (virgül, tırnak hatası) Hangar en son okuyabildiği listeyi
  kullanır ve sarı "yerel kopya" uyarısı gösterir; hiç okuyamadıysa kırmızı uyarı çıkar.
- **Kaydettikten sonra:** Açık Hangar'larda **F5** listeyi yeniden okur; açılışta zaten okunur.
- **Yalnız ortak klasördeki `apps.json`'u düzenleyin.** Bilgisayardaki `%LOCALAPPDATA%\Hangar\apps.json` Hangar'ın
  kendi tuttuğu kopyadır.
