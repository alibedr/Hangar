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

### Tarayıcı sekmesi (öneri, onay bekliyor)

- [ ] Ana ekranda iki sekme: "Uygulamalar" ve "Tarayıcı". `"tur": "web"` + `"adres"` kayıtları (JSON değişmeden) Tarayıcı
  sekmesinde sade kartlar olarak görünür; karta tıklanınca adres varsayılan tarayıcıda açılır. Arama iki sekmede de;
  Tümü / Yüklü / Açık süzgeci yalnız Uygulamalar'da. Web bağlantıları "Açık uygulamalar" listesinde görünmez.
  - *Kaynak:* Ali Bedir · 16.12.2026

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
