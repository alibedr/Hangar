# Hangar — Kullanım Kılavuzu

Hangar, şirket içinde kullandığımız uygulamaları (Vision, Şalter, Logger, Konfigürasyon Kontrol, …) tek yerden açar.
Uygulamalar Hangar'ın içinde çalışmaz; Hangar onları kendi pencerelerinde başlatır ve açık olanları takip eder.

## Ana ekran

- **Üst çubuk:** Hangar logosu, arama kutusu, tema düğmesi (☀ / ☾) ve menü (⋯).
- **Uygulamalar:** Her uygulama bir kart. Kartta simge, ad, tür (Masaüstü / Web), kısa açıklama ve durum rozeti
  (**Açık**, **Kapalı** ya da **Tarayıcıda**) bulunur.
- **Tümü / Açık / Kapalı:** Kartları duruma göre süzer.
- **Açık uygulamalar (sağda):** Şu an çalışan uygulamalar, ne zamandan beri açık oldukları ve Hangar dışında açıldılarsa
  bu bilgi.
- **Alt satır:** Kaç uygulama olduğu, uygulama listesinin hangi dosyadan okunduğu ve Hangar'ın sürümü.

## Uygulama açmak

- Karttaki **Aç** düğmesine basın ya da karta çift tıklayın.
- Uygulama zaten açıksa düğmede **Öne getir** yazar: yeni kopya açılmaz, açık olan pencere öne gelir (simge durumundaysa
  geri açılır).
- Uygulamayı masaüstü kısayolundan ya da başka bir yoldan açtıysanız Hangar bunu da görür; yine ikinci kopya açmaz.
- Uygulama açık ama penceresi bulunamıyorsa (bildirim alanına küçültülmüş olabilir) Hangar uyarır ve yeni kopya açmaz.
- Web uygulamaları varsayılan tarayıcıda açılır.

Kartın sağ tık menüsünde:

- **Aç / öne getir**
- **Yeni pencere aç** — yalnız birden fazla pencereye izin verilen uygulamalarda görünür.
- **Dosya konumunu aç** (masaüstü uygulamaları) / **Adresi kopyala** (web uygulamaları)

## Açık uygulamalar listesi

- **Öne getir** (↗): uygulamanın penceresini öne getirir.
- **Kapat** (✕): onay sorulduktan sonra uygulamaya "kapat" isteği gönderir. Bu, pencerenin X düğmesine basmakla aynıdır;
  kaydedilmemiş bir iş varsa uygulama size sorar.
- Hangar'ı kapatmak açık uygulamaları kapatmaz.

## Arama

Arama kutusu (Ctrl+F) uygulama adında ve açıklamasında arar. Türkçe harf yazmanız gerekmez: "salter" yazınca "Şalter"
bulunur. Esc kutuyu temizler.

## Uygulama listesini düzenlemek

**Menü (⋯) → Uygulama listesini düzenle** liste dosyasını (`apps.json`) Not Defteri'nde açar. Kaydettikten sonra
**F5** (ya da **Menü → Uygulama listesini yenile**) ile Hangar listeyi yeniden okur. Dosyanın biçimi ve alanlar
`README.md`'de anlatılır.

Liste dosyası şu sırayla aranır:

1. `Hangar.exe`'nin yanındaki `apps.json` (ortak liste)
2. `%APPDATA%\Hangar\apps.json` (kişisel liste; ilk açılışta örnek bir listeyle oluşturulur)

Listede hatalı bir kayıt varsa üstte sarı bir uyarı çıkar; tıklayınca hangi kaydın neden atlandığı görünür. Dosya hiç
okunamıyorsa uyarı kırmızıdır.

## Tema

Üst çubuktaki ☀ / ☾ düğmesi koyu ve açık tema arasında geçiş yapar. Seçim saklanır.

## Kayıtlar

`Hangar.exe`'nin yanındaki `logs` klasöründe:

- `islemler.log` — hangi uygulama ne zaman açıldı, öne getirildi, kapatıldı ya da neden açılamadı.
- `hatalar.log` — teknik hata ayrıntıları (sorun bildirirken bu dosyayı gönderin).

**Menü → Kayıt klasörünü aç** bu klasörü açar.

## Kısayollar

| Tuş | İşlev |
|---|---|
| Ctrl+F | Arama kutusuna git |
| Esc | Aramayı temizle |
| F5 | Uygulama listesini yeniden oku |
| Tab / Enter / Boşluk | Düğmeler arasında gezin ve bas |
| ← / → | Tümü / Açık / Kapalı süzgecinde geçiş |
