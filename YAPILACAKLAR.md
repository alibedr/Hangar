# Yapılacaklar

Kullanıcılardan gelen istekler ve henüz yapılmamış fikirler burada toplanır. Uygulamanın içinde görünmez; yalnız repoda
durur.

**Nasıl kullanılır**

- Gelen her istek kısa bir notla, **kaynağı** ve **tarihiyle** eklenir.
- **Hatalar** beklemeden düzeltilip çıkarılır.
- **İyileştirmeler** gruplanır; bir grup (3–5 madde) bir sürüm olarak yapılır.
- Bir madde yapılınca buradan silinir; ne yapıldığı `Yardim/Gereksinimler.md`'ye (G numarası) yazılır.
- Bilerek yapılmamasına karar verilenler gerekçesiyle "Yapılmayacaklar"da kalır.

---

## Hatalar

_Şu an yok._

## Planlanan gruplar

### Uygulama güncellemesi

- [ ] **Yeni sürümü bulma:** Yüklü uygulamanın yerel exe'sinin sürümü ortak klasördekiyle karşılaştırılır; ortak
  klasördeki daha yüksekse "Güncelleme var" bildirimi verilir. Exe'de sürüm bilgisi yoksa dosya değişme tarihine
  bakılır: yerel kopyanın tarihi ortak klasördekinden eskiyse güncelleme bildirilir.
- [ ] **Arka planda bulunursa:** Hangar arka planda (bildirim alanında) çalışırken yeni sürüm bulursa ana ekrana gelir
  ve güncelleme uyarısını gösterir.
- [ ] **Güvenli güncelleme ve geri dönme:** Güncellemede eski sürüm yedek olarak saklanır. Yeni sürümde sorun çıkarsa
  kullanıcı eski sürümü yükleyip onunla devam edebilir. Açık uygulama önce kapatılır; kopyalama geçici klasörle yapılır.
- Hangar'ın tek güncelleyici olması öneriliyor (Qt / Python uygulamalarının kendi güncelleyicisi yok); Vision şimdilik
  kendi güncelleyicisini kullanır.
  - *Kaynak:* Ali Bedir · 10.12.2026

### Hangar'ın arka planda çalışması

- [ ] Hangar penceresi X ile kapatılınca Hangar kapanmaz; bildirim alanına (görev çubuğunun sağı, gizli simgeler) iner
  ve çalışmaya devam eder (açık uygulamaları izler, güncellemeleri denetler). Simgesinden yeniden açılır, simgenin
  menüsünden tamamen kapatılır.
  - *Kaynak:* Ali Bedir · 10.12.2026
- [ ] **Hangar'ın kendi güncellemesi arka planda da:** Hangar arka planda (bildirim alanında) çalışırken de 24 saatte
  bir ortak klasördeki Hangar.exe'ye bakar; daha yeni sürüm bulursa bildirim verir (bildirim alanı balonu / ana ekranın
  öne gelmesi) ve "Hangar X hazır" güncelleme penceresini gösterir. Bugün pencere açıkken yalnız menü düğmesinde sarı
  nokta yanıyor (G6.5); arka plana inince kullanıcı bunu görmeyeceği için bildirim şart.
  - *Kaynak:* Ali Bedir · 10.12.2026 — Uygulama güncellemesi maddeleri Hangar'a eklenen uygulamalar içindir; bu madde
    Hangar'ın kendisi içindir.

### Bağlantısız bilgisayarlar için taşınabilir paket

- [ ] **Pakete aktarma:** Bağlı bilgisayarda Menü → "Yüklü uygulamaları pakete aktar…". Açılan ekranda yüklü
  uygulamalar onay kutularıyla listelenir ve her birinin dosya boyutu (ve seçilenlerin toplamı) gösterilir. Yalnız
  işaretlenenler pakete konur; böylece uygulama sayısı artınca herkes yalnız ihtiyacı olanları taşır. Pakette Hangar.exe,
  seçilen uygulamaların klasörleri ve onların listesi bulunur (bir klasör ya da zip, ör. USB belleğe).
- [ ] **Paketten yükleme:** Bağlantısız bilgisayarda paketteki Hangar.exe açılır; Hangar ortak klasöre ulaşamaz ama
  yanındaki paketi görür ve "Bu paketteki N uygulama yüklensin mi?" diye sorar; tek tıkla yükler. Sonradan gelen yeni
  paketteki yeni ya da daha güncel uygulamalar için aynı soru yeniden çıkar.
  - *Kaynak:* Ali Bedir · 10.12.2026 — "Hiçbir yerle bağlantısı olmayan bir bilgisayara Hangar'ı koydum, aynı şeyleri
    kullanabilmek istiyorum."

### Giriş ve yetki (sonraki sürüm)

- [ ] **Tek giriş (SSO):** Hangar'da bir kez giriş, uygulamalara kullanıcı bilgisinin aktarılması (komut satırı değil;
  ortam değişkeni ya da kısa ömürlü anahtar). Vision şimdilik kendi girişiyle devam edebilir.
  - *Kaynak:* Ali Bedir · 10.12.2026
- [ ] **Rol bazlı görünürlük:** `roller` alanına göre kullanıcı yalnız yetkili olduğu uygulamaları görsün / açsın.
  - *Kaynak:* Ali Bedir · 10.12.2026

### Hangar içinde sekmeler

- [ ] Uygulamaların Hangar penceresinde sekme olarak açılması; önce web uygulamaları (WebView2). Yerel pencereleri
  gömmek kırılgan olduğu için ayrıca değerlendirilecek (D4).
  - *Kaynak:* Ali Bedir · 10.12.2026

## Fikirler

Yol haritası (10.12.2026 görüşmesi), önem sırasıyla:

1. **Dağıtım:** güncelleme ve geri alma, uygulama başına sürüm notları ("bu sürümde neler yeni"), deneme kanalı,
   kopyalanan dosyaların bütünlük kontrolü.
2. **Kimlik ve yetki:** tek giriş, rol bazlı liste (yukarıda).
3. **Merkezi yönetim:** JSON yerine küçük bir Hangar sunucusu ve web yönetim sayfası; kim hangi sürümü kullanıyor.
4. **Entegrasyon:** ortak tema dosyası, uygulamalardan Hangar'a bildirim, uygulamalar arası geçiş (ör. Vision'dan
   Şalter'e), "Sorun bildir" ile logları paketleme.
5. **Günlük kullanım:** favoriler / son açılanlar / kategoriler, sistem tepsisi ve Windows'la açılma, kısayol tuşuyla
   çağırıp adla açma, web uygulamaları için sekmeler.

Diğer:

- Python gibi yorumlayıcıyla başlatılan uygulamalar için tanıma (komut satırına bakarak); şimdilik bu tür araçların
  kendi exe'si olarak paketlenmesi öneriliyor.

## Yapılmayacaklar

- **Her şeyi Vision'ın içine toplamak:** Uygulamalar farklı dillerde; bağımsız sürüm çıkarma ve hata yalıtımı
  kaybolur (D1).
- **Karta ikinci tıklamada yeni kopya açmak:** Yanlışlıkla çift tıklama kopya açar; aygıt yöneten uygulamalarda tehlikeli
  (D2, D3).
