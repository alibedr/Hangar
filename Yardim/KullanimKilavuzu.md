# Hangar — Kullanım Kılavuzu

Hangar, şirket içinde kullandığımız uygulamaları (Vision, Şalter, Logger, Konfigürasyon Kontrol, …) tek yerden açar.
Uygulamaların listesi ve dosyaları sanal makinedeki ortak klasördedir (`\\18.210.6.81\Hangar`). İstediğiniz
uygulamayı **Yükle** ile kendi bilgisayarınıza alırsınız; uygulama bundan sonra bilgisayarınızdaki kopyadan çalışır.
Uygulamalar Hangar'ın içinde çalışmaz; Hangar onları kendi pencerelerinde başlatır ve açık olanları takip eder.

## Ana ekran

- **Üst çubuk:** Hangar logosu, arama kutusu, tema düğmesi (☀ / ☾) ve menü (⋯).
- **Uygulamalar:** Her uygulama bir kart. Kartta exe'nin kendi simgesi, ad, tür (Masaüstü / Web) ve sürüm (ör. v1.13),
  uygulamanın ne işe yaradığı ve durum rozeti (**Yüklü değil**, **Yükleniyor**, **Kapalı**, **Açık** ya da **Tarayıcıda**)
  bulunur. Açıklama karta sığmıyorsa üzerine gelip fare tekerleğiyle kaydırabilirsiniz. Sürüm, uygulama yüklüyse
  bilgisayarınızdaki kopyanın, değilse ortak klasördekinin sürümüdür.
- **Tümü / Yüklü / Açık:** Tümü ortak klasördeki bütün uygulamaları, Yüklü bu bilgisayara aldıklarınızı, Açık şu an
  çalışanları gösterir.
- **Açık uygulamalar (sağda):** Şu an çalışan uygulamalar, ne zamandan beri açık oldukları ve Hangar dışında açıldılarsa
  bu bilgi.
- **Alt satır:** Kaç uygulama olduğu, kaçının yüklü olduğu, listenin nereden okunduğu ve Hangar'ın sürümü.

## Uygulama yüklemek

- Bilgisayarınızda olmayan uygulamanın kartında **Yükle** yazar. Basınca uygulamanın klasörü (exe ve çalışması için
  gereken bütün dosyalar) ortak klasörden bilgisayarınıza kopyalanır. İlerleme kartta görünür; bu sırada düğme
  **İptal** olur.
- Kopyalama yarıda kalırsa (iptal, ağ kopması) yarım dosya bırakılmaz; uygulama önceki hâliyle kalır.
- Yüklenen uygulamalar `%LOCALAPPDATA%\Hangar\Uygulamalar` altındadır (**Menü → Yüklü uygulamaların klasörünü aç**).
- Sağ tık → **Masaüstüne kısayol koy** ile uygulamayı Hangar'ı açmadan da başlatabilirsiniz.
- Sağ tık → **Bu bilgisayardan kaldır** yerel kopyayı siler. Uygulamanın kendi ayarları ve ortak klasördeki asıl
  dosyalar silinmez; istediğiniz zaman yeniden yükleyebilirsiniz. Açık uygulama kaldırılamaz.
- Ortak klasöre yeni sürüm konduğunda şimdilik Hangar bunu kendiliğinden almaz: uygulamayı kaldırıp yeniden
  yükleyin. (Vision kendini kendi güncelleyicisiyle güncellemeye devam eder.)

## Uygulama açmak

- Karttaki **Aç** düğmesine basın ya da karta çift tıklayın.
- Uygulama zaten açıksa düğmede **Öne getir** yazar: yeni kopya açılmaz, açık olan pencere öne gelir (simge durumundaysa
  geri açılır).
- Uygulamayı masaüstü kısayolundan ya da başka bir yoldan açtıysanız Hangar bunu da görür; yine ikinci kopya açmaz.
- X'e basınca kapanmayıp görev çubuğunun sağında (bildirim alanında) çalışmaya devam eden uygulamalar kartta
  **Açık · arka planda** görünür. **Öne getir** penceresini yeniden açar; açamazsa Hangar uygulamayı görev çubuğunun
  sağındaki simgesinden açmanızı söyler. Yeni kopya açılmaz.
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

## Uygulama listesi

Liste sanal makinedeki `\\18.210.6.81\Hangar\apps.json` dosyasıdır; yönetici yeni uygulama ekledikçe Hangar'da
görünür (**F5** ya da **Menü → Uygulama listesini yenile**). Dosyanın biçimi `README.md`'de anlatılır.

Hangar listeyi her okuduğunda bir kopyasını bilgisayarınıza (`%LOCALAPPDATA%\Hangar\apps.json`) yazar. Sanal makineye
ulaşılamazsa bu kopyayla açılır ve üstte sarı bir uyarı gösterir: yüklü uygulamalar açılabilir, yeni yükleme yapılamaz.

Listede hatalı bir kayıt varsa üstte sarı bir uyarı çıkar; tıklayınca hangi kaydın neden atlandığı görünür. Liste hiç
okunamıyorsa (ne sanal makinedeki ne yerel kopya) uyarı kırmızıdır.

## Tema

Üst çubuktaki ☀ / ☾ düğmesi koyu ve açık tema arasında geçiş yapar. Seçim saklanır.

## Hangar'ı ilk kez kurmak

Ortak klasördeki **`\\18.210.6.81\Hangar\Hangar.exe`**'yi çift tıklayın. Hangar **"Hangar bu bilgisayara kurulsun mu?"**
diye sorar; **Kur ve aç** deyin. Hangar kendi klasörünüze (`%LOCALAPPDATA%\Programs\Hangar`) kurulur, masaüstüne ve
Başlat menüsüne **Hangar** kısayolu konur ve açılır. Yönetici izni gerekmez. Sonraki sürümler kendiliğinden gelir.

Ortak klasördeki Hangar.exe'yi yine açarsanız soru sorulmadan bilgisayarınızdaki Hangar açılır.

## Yöneticiler için: yeni sürüm yayınlama ve izinler

**Yarım kopyaya karşı:** Hangar, ortak klasörde son 2 dakikada değişen bir uygulama klasörünü "şu an kopyalanıyor"
sayar: o sırada Yükle / Güncelle'ye basan kullanıcıya "birkaç dakika sonra yeniden deneyin" der, güncelleme bildirimini
10 dakika erteler. Yine de en güvenlisi şu yayınlama yoludur:

1. Yeni sürümü önce yanına, geçici adlı bir klasöre kopyalayın (ör. `Logger.yeni`).
2. Kopyalama bitince eski klasörün adını değiştirin (`Logger.eski`), yeni klasöre asıl adını verin (`Logger`).
3. Sürüm notlarını (`SurumNotlari.md`) aynı klasöre koymayı unutmayın; işiniz bitince `Logger.eski`'yi silin.

Hangar'ın yeni sürümünde de aynı yol: `Hangar.exe` ve `SurumNotlari.md`'yi geçici adla kopyalayıp sonra adlarını
değiştirin. `apps.json`'ın üzerine yazmayın.

**Ortak klasörün izinleri:** `\\18.210.6.81\Hangar` ve `\\18.210.6.81\HangarUygulamalari` klasörlerinde herkese
**yalnız okuma**, değiştirme izni yalnız yöneticiye (ya da küçük bir yönetici grubuna) verilmelidir. Böylece listeye
uygulama eklemek, yeni sürüm koymak ve Hangar'ı güncellemek yalnız yöneticinin elindedir. Bir kullanıcının kendi
bilgisayarındaki liste kopyasını değiştirmesi yalnız onu etkiler ve ortak klasöre ilk ulaşıldığında silinir.

## Sekmeler: Uygulamalar ve Tarayıcı

Ana ekranın üstünde iki sekme vardır (yanlarındaki sayı kaç kayıt olduğunu gösterir):

- **Uygulamalar:** bilgisayara yüklenip açılan masaüstü uygulamaları (Yükle, Aç, Öne getir).
- **Tarayıcı:** web uygulamaları. Karta tıklayınca adres varsayılan tarayıcınızda açılır; yüklemek gerekmez. Sağ tık →
  **Adresi kopyala**.

**Ctrl+Tab** sekmeler arasında geçer (Uygulamalar, Tarayıcı, Kurulumlar). Arama yalnız açık sekmede arar; aradığınız öbür sekmedeyse Hangar bunu söyler.
Hangar en son hangi sekmede kaldıysanız onunla açılır. Listeye web uygulaması eklemek için:
`Yardim/AppsJsonSablonu.md`.

## Bağlantısız bilgisayar: taşınabilir paket

Ortak klasöre bağlantısı olmayan bir bilgisayarda aynı uygulamaları kullanmak için:

1. **Bağlı bilgisayarda:** **Menü → Yüklü uygulamaları pakete aktar…** Yüklü uygulamalar boyutlarıyla listelenir;
   ihtiyacınız olanları işaretleyin (alttaki satır seçilenlerin toplam boyutunu gösterir), **Paketi oluştur…** deyip
   yeri seçin (ör. USB bellek). Orada **Hangar-paketi** klasörü oluşur; içinde Hangar ve seçtiğiniz uygulamalar vardır.
2. **Bağlantısız bilgisayarda:** **Hangar-paketi** klasöründeki **Hangar.exe**'yi açın. Hangar paketi görür ve
   **"Bu pakette N uygulama var"** diye sorar; **Yükle** deyin. Uygulamalar bilgisayara kopyalanır ve kartları görünür.
3. Hangar o bilgisayarda zaten varsa: **Menü → Paketten yükle…** ile paketin klasörünü seçin.

Sonra yeni bir paket getirdiğinizde yalnız yeni ya da daha yeni sürümlü uygulamalar sorulur; güncellenenlerin eski
sürümü yedeklenir. Paketteki uygulamalar bu bilgisayarda kullandığınız (yüklü) sürümlerdir.

## Kurulumlar sekmesi

VxWorks, Visual Studio, Notepad++ gibi programların kurulum dosyaları buradadır. Kurulumlar kategorilere ayrılmıştır,
aynı programın sürümleri en yenisi üstte durur.

- **Bilgisayara al:** kurulum İndirilenler\Hangar klasörüne kopyalanır (ilerleme görünür, İptal edilebilir).
- **Kurulumu başlat:** alınan kurulum açılır (setup.exe, msi, iso…). Kurulumu her zamanki gibi siz yaparsınız; yönetici
  izni ya da lisans gerekiyorsa kurulum sorar.
- Sağ tık: bilgisayardaki ya da ortak klasördeki yerini açma, yolu kopyalama, bilgisayardaki kopyayı silme.

**Yöneticiler için — kurulum eklemek:** `\\18.210.6.81\HangarKurulumlar` altında bir kategori klasörü (ör.
`WindRiver VxWorks`), onun içine her kurulum için bir klasör (ör. `VxWorks 7.0`, içinde setup dosyaları) ya da doğrudan
tek bir kurulum dosyası koyun. Kartta açıklama görünsün isterseniz klasörün içine `aciklama.txt` (tek dosyada
`<dosya adı>.aciklama.txt`) yazın. Kopyalama sürerken geçici bir ad kullanın (ör. `VxWorks 7.1.yeni`); `.yeni`, `.eski`,
`.tmp` ile biten ya da nokta / alt çizgiyle başlayan adlar listede görünmez. Silmek için klasörü silmeniz yeter.

## Hangar'ı kapatmak

Pencerenin **X**'i Hangar'ı kapatmaz: Hangar görev çubuğunun sağındaki bildirim alanına (gizli simgeler, ˄) iner ve
açık uygulamaları, güncellemeleri izlemeye devam eder. Simgesine tıklayınca pencere geri gelir; Hangar'ı yeniden
çalıştırmak da açık olanı öne getirir. Tamamen kapatmak için simgeye sağ tıklayıp **Hangar'dan çık**'ı ya da
**Menü → Hangar'dan çık**'ı seçin.

## Uygulamaların güncellenmesi

Hangar yüklü uygulamaları ortak klasördekilerle karşılaştırır (her açılışta, listeyi yenileyince ve günde bir kez):
exe'nin sürümü yüksekse — sürüm bilgisi yoksa dosyası daha yeni tarihliyse — kartta **"güncelleme var"** yazar ve
**"N uygulama için güncelleme var"** penceresi çıkar. Hangar arka plandaysa pencere kendiliğinden öne gelir.

- Kartta **Aç**'ın yanında sarı noktalı **Güncelle** düğmesi de çıkar; tek uygulamayı oradan güncelleyebilirsiniz.
- **Güncelle:** yeni sürüm kopyalanır; **şimdiki sürüm yedeklenir.** Bitince yeni sürümün **sürüm notları**
  kendiliğinden açılır. Açık uygulamalar güncellenmez; kapattıktan sonra
  kartın sağ tık menüsünden **Güncelle** ile alın.
- **Sonra:** ertesi gün yeniden sorulur.
- **Önceki sürüme dön:** yeni sürümde sorun olursa kartın sağ tık menüsünden seçin; yedekteki sürüm geri gelir
  (yeniden seçilirse yeni sürüme dönülür). Geri döndüğünüz sürüm için bir daha sorulmaz; daha yeni bir sürüm gelince
  sorulur.

### Sürüm notları

Uygulamayı yazanlar yeni sürümle birlikte notlar koyduysa, kartta açıklamanın altında **Sürüm notları** bağlantısı
görünür; tıklayınca yüklü sürümde nelerin değiştiği açılır. Güncelleme varken kartın sağ tık menüsündeki **Yeni sürümün
notları** güncellemeden önce okumayı sağlar. Notların biçimi: `Yardim/UygulamaSurumNotlariSablonu.md`.

## Hangar'ın güncellenmesi

Hangar açılınca ortak klasördeki (`\\18.210.6.81\Hangar`) Hangar'a bakar. Daha yeni bir sürüm varsa **"Hangar X
hazır"** penceresi çıkar:

- **Güncelle:** yeni sürüm birkaç saniyede kopyalanır, Hangar kapanıp yeni sürümle açılır. Yüklü uygulamalarınız ve
  ayarlarınız değişmez. İlk açılışta **"Bu sürümde neler yeni"** penceresi bir kez gösterilir.
- **Şimdi değil:** bu sürümle devam edilir; bir sonraki açılışta yeniden sorulur.
- **Neler yeni:** güncellemeden önce yeni sürümün notlarını gösterir.

Hangar açık kaldıkça (arka planda da) günde bir kez yeniden bakılır; arka plandaysa bildirim balonu çıkar (tıklayınca güncelleme penceresi açılır), pencere açıksa menü düğmesinde sarı nokta yanar ve menünün başında
**"Yeni sürüm var"** satırı çıkar. **Menü → Güncellemeleri denetle** ile hemen bakılır, **Menü → Sürüm notları** bu
sürümün notlarını gösterir.

Güncelleme için Hangar'ı kendi bilgisayarınızdaki bir klasörden (ör. Masaüstü) çalıştırın; ortak klasörden doğrudan
açılan Hangar güncellenmez. Klasöre yazma izniniz olmalı (Program Files olmamalı).

## Kayıtlar

`%LOCALAPPDATA%\Hangar\logs` klasöründe (Menü → Kayıt klasörünü aç):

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
| ← / → | Tümü / Yüklü / Açık süzgecinde geçiş |
