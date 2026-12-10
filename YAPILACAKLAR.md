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

### Hangar içinde sekmeler

- [ ] Uygulamaların Hangar penceresinde sekme olarak açılması; önce web uygulamaları (WebView2). Yerel pencereleri
  gömmek kırılgan olduğu için ayrıca değerlendirilecek (D4).
  - *Kaynak:* Ali Bedir · 10.12.2026

## Fikirler

- Çok uygulama olursa kategoriler ve "son açılanlar" bölümü.
- Ortak tema dosyası (renkler tek yerde; Qt / Python / C# / web uygulamaları aynı renkleri kullanır).
- Python gibi yorumlayıcıyla başlatılan uygulamalar için tanıma (komut satırına bakarak); şimdilik bu tür araçların
  kendi exe'si olarak paketlenmesi öneriliyor.
- Hangar'ın kendini güncellemesi (Vision'daki ağ klasörü yöntemiyle).

## Yapılmayacaklar

- **Her şeyi Vision'ın içine toplamak:** Uygulamalar farklı dillerde; bağımsız sürüm çıkarma ve hata yalıtımı
  kaybolur (D1).
- **Karta ikinci tıklamada yeni kopya açmak:** Yanlışlıkla çift tıklama kopya açar; aygıt yöneten uygulamalarda tehlikeli
  (D2, D3).
