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

### Giriş ve yetki (sonraki sürüm)

- [ ] **Tek giriş (SSO):** Hangar'da bir kez giriş, uygulamalara kullanıcı bilgisinin aktarılması (komut satırı değil;
  ortam değişkeni ya da kısa ömürlü anahtar). Vision şimdilik kendi girişiyle devam edebilir.
  - *Kaynak:* Ali Bedir · 10.12.2026
- [ ] **Rol bazlı görünürlük:** `roller` alanına göre kullanıcı yalnız yetkili olduğu uygulamaları görsün / açsın.
  - *Kaynak:* Ali Bedir · 10.12.2026

### Web uygulamalarını Hangar'ın içinde açma (sonraki aşama)

- [ ] `apps.json`'da bağlantı başına seçenek: `"acilis": "hangar"` yazılan web uygulaması Hangar'ın içinde, bir sekmede
  (WebView2) açılır; yazılmayan varsayılan tarayıcıda açılmaya devam eder. Pilot: Konfigürasyon Kontrol. Hangar içinde
  açılanlar sağdaki "Açık uygulamalar" listesinde görünür. Tek giriş (SSO) işiyle birlikte ele alınır (oturum Hangar'dan
  aktarılabilir).
  - Bedeli: Hangar tek exe olmaktan çıkar (yanına WebView2 DLL'leri, Vision'daki gibi `lib`); her bilgisayarda Edge
    WebView2 Runtime gerekir (Vision'ın Sentinel sayfası da kullandığı için çoğunda var; bağlantısız bilgisayara elle
    kurulur); kayıtlı şifre, yer imi, indirme, yazdırma gibi tarayıcı özellikleri Hangar'da yeniden yapılmalı.
  - *Kaynak:* Ali Bedir · 16.12.2026 — "Belki sonradan Hangar'ın içinde açma şeklinde yapabiliriz." Önce varsayılan
    tarayıcı (G9), bu madde sonraki aşama.

## Fikirler

Yol haritası (10.12.2026 görüşmesi; yapılanlar çıkarıldı — güncelleme ve geri alma, sürüm notları, bildirim alanı,
tarayıcı sekmesi, taşınabilir paket 0.1'de):

1. **Dağıtım:** deneme kanalı (bazı kullanıcılara önce yeni sürüm), kopyalanan dosyaların bütünlük kontrolü.
2. **Kimlik ve yetki:** tek giriş, rol bazlı liste (yukarıda).
3. **Merkezi yönetim:** JSON yerine küçük bir Hangar sunucusu ve web yönetim sayfası; kim hangi sürümü kullanıyor.
4. **Entegrasyon:** ortak tema dosyası, uygulamalardan Hangar'a bildirim, uygulamalar arası geçiş (ör. Vision'dan
   Şalter'e), "Sorun bildir" ile logları paketleme.
5. **Günlük kullanım:** favoriler / son açılanlar / kategoriler, kısayol tuşuyla çağırıp adla açma.

1.0 sonrası öneriler (18.12.2026; ürün sahibi "şimdilik dursun" dedi):

- **Liste denetimi (yönetici için):** Menü → Listeyi denetle: her kayıt için exe ortak klasörde var mı, sürümü, sürüm
  notu var mı / sürümü tutuyor mu, adres geçerli mi.
- **Sorun bildir:** Hangar kayıtları, apps.json ve sürüm bilgileri tek zip'te; e-postayla gönderilir.
- **İmzalı liste:** apps.json yöneticideki bir anahtarla imzalanır; Hangar imzası tutmayan listeyi reddeder.
- **Kim hangi sürümü kullanıyor:** her Hangar ortak klasöre küçük durum dosyası yazar (sunucu gerekmez).
- **Son kullanılanlar / favoriler** ve **kısayol tuşuyla çağırma** (ör. Ctrl+Alt+H).

Diğer:

- Python gibi yorumlayıcıyla başlatılan uygulamalar için tanıma (komut satırına bakarak); şimdilik bu tür araçların
  kendi exe'si olarak paketlenmesi öneriliyor.

## Yapılmayacaklar

- **Her şeyi Vision'ın içine toplamak:** Uygulamalar farklı dillerde; bağımsız sürüm çıkarma ve hata yalıtımı
  kaybolur (D1).
- **Karta ikinci tıklamada yeni kopya açmak:** Yanlışlıkla çift tıklama kopya açar; aygıt yöneten uygulamalarda tehlikeli
  (D2, D3).
- **Hangar'ın Windows'la birlikte açılması:** Ürün sahibi istemedi (Ali Bedir, 17.12.2026); Hangar kullanıcı açınca
  başlar, X ile bildirim alanında kalır (D18).
