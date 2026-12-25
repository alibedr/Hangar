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
| Disk | Exe'nin klasöründe `logs` için yazma izni; ayarlar için `%APPDATA%\Hangar`, yüklenen uygulamalar ve listenin kopyası için `%LOCALAPPDATA%\Hangar` |
| Ağ | Ana liste ve uygulama klasörleri için `\\18.210.6.81` paylaşımlarına okuma izni (yalnız yüklemede ve liste okunurken; yüklü uygulamalar ağsız da açılır) |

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
| G2.2 | Herkes aynı listeyi görsün | Karşılandı | 0.1'de exe yanı / `%APPDATA%`; G5.2 ile sanal makinedeki ana listeye geçildi. Örnek liste `apps.ornek.json` (pakette ve gömülü; `Ornek_GomuluOrnekListeHatasizOkunur`). |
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
| G3.6 | Bazı uygulamalar açılınca Hangar'da açık görünmüyor, sağdaki listeye gelmiyor (Ali Bedir, 0.1 denemesi, 10.12.2026) | Kısmen | Neden: Hangar yalnız tam olarak yazılan exe'yi arıyordu; exe başka bir programı açıp kapanınca ya da uygulama yorumlayıcıyla çalışınca bulunamıyordu. Çözüm: yüklenen uygulamada klasöründeki her exe o uygulamaya sayılır; `surecAdlari` alanı; penceresiz yardımcı süreçler pencere sayılmaz; başlatıcıdan 30 sn içinde açılan "Hangar açtı" sayılır; bulunamazsa 8 sn sonra `islemler.log`'a yeni süreçler yazılır (`AppLauncher.Belongs`, `FromList`, `CheckPendingLaunches`). Testler: `Tanima_*`, `Tani_*`, `Liste_SurecAdlariOkunur`. Hangi uygulamalar olduğu ve gerçek süreçleriyle doğrulanacak. |
| G3.7 | X'e basınca kapanmayıp bildirim alanında (görev çubuğunun sağı) çalışmaya devam eden uygulama Hangar'da görünmüyordu (Ali Bedir, 10.12.2026) | Kısmen | Görünür penceresi olmayan ama çalışan süreç "Açık · arka planda" gösterilir (`RunningInstance.InBackground`, `AppState.InBackground`); Aç / Öne getir gizli ana pencereyi (sahipsiz, başlıklı, başlık çubuklu üst düzey pencere) yeniden gösterir (`WindowsProcessHost.HiddenMainWindow`); açılamazsa ve Kapat'ta kullanıcı simgeye yönlendirilir. Uygulama Windows açılışında başka bir konumdan başlamışsa teşhis kaydı bunu da yazar (`surecAdlari` ile tanıtılır). Testler: `ArkaPlan_*`, `Tani_AyniAdlaBaskaKonumdanAcikOlaniSoyler`. Gerçek uygulamayla doğrulanacak. |
| G3.8 | Bildirim alanına inmiş Qt uygulaması Öne getir ile açılınca bembeyaz kalıyor, sonra simgesi ve X çalışmıyordu (Ali Bedir, 10.12.2026) | Kısmen | Qt penceresine dışarıdan "göster" denmez. Uygulamanın Qt bildirim simgesi penceresi (başlığı `QTrayIconMessageWindow`) bulunur ve ona simgeye tıklanmış gibi ileti gönderilir (`WM_APP+101`: önce tek tıklama `NIN_SELECT`, açılmazsa çift tıklama); pencereyi uygulama kendisi açar. Açılmazsa kullanıcı simgeye yönlendirilir. Qt dışı uygulamalarda G3.7 yolu sürer (`WindowsProcessHost.BringToFront`, `ClickQtTrayIcon`). Gerçek uygulamayla doğrulanacak. |
| G3.5 | Açılamayan uygulamada anlaşılır neden | Karşılandı | `ErrorText.DescribeStart` (bulunamadı, erişim, yönetici izni…); ayrıntı `hatalar.log`'a, işlem `islemler.log`'a. |

### G4 — Ana ekran (0.1)

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G4.1 | Uygulamalar kartlar hâlinde, onaylanan tasarıma göre | Kısmen | `AppCard`: simge (dosya / exe simgesi / baş harfler), ad, tür, açıklama, durum rozeti, Aç / Öne getir. |
| G4.2 | Arama ve durum süzgeci | Karşılandı | `AppFilter.Apply`, Türkçe harflerden bağımsız (`TextFold`). G5.3 ile Tümü / Yüklü / Açık. Testler: `FilterTests`. |
| G4.3 | Açık uygulamaların listesi, öne getir ve kapat | Kısmen | `RunningPanel`; 2 sn'de bir yoklama; kapatma onaylı, varsayılan "Hayır". |
| G4.4 | Koyu / açık tema | Kısmen | `Theme` (Şalter renkleri), seçim `ayarlar.xml`'de. |
| G4.6 | Soru pencereleri ve en üstteki pencere çerçevesi temaya uysun (Vision'daki gibi) (Ali Bedir, 10.12.2026) | Kısmen | `ThemedDialog` (Confirm / Info): Hangar renkleri, odak güvenli seçenekte (Vazgeç), Esc vazgeçer; kaldırma, kapatma, yükleme sürerken çıkış, liste uyarıları, Hakkında. `Theme.ApplyTitleBar`: koyu temada koyu çerçeve (DWM 20/19, Vision'la aynı), Windows 11'de başlık, yazı ve kenar rengi temadan (DWM 35/36/34); tema değişince yenilenir. |
| G4.7 | Uygulama simgeleri doğrudan exe'den, yüklü olmasa da (Ali Bedir, 10.12.2026) | Karşılandı | Neden: simge yalnız yüklü uygulamanın yerel exe'sinden alınıyordu ve .NET'in `Icon.ExtractAssociatedIcon`'u ağ yolunu (`\\sunucu\...`) kabul etmiyor. Çözüm: `AppIcons.FromExe` (Windows `PrivateExtractIcons`, ağ yolu dahil, 48 px); sıra "simge" dosyası → yerel exe → ortak klasördeki exe; arka planda okunur, `%LOCALAPPDATA%\Hangar\simgeler\<kimlik>.png`'ye yazılır, sanal makineye ulaşılamazsa oradan gösterilir. Exe'nin içinde simge yoksa baş harfler. Testler: `MetaTests.Simge_*`. |
| G4.8 | Uygulamanın sürümü exe'den görünsün | Karşılandı | `AppVersions.ForApp`: yüklüyse yerel, değilse ortak klasördeki exe'nin ürün sürümü (yoksa dosya sürümü), "1.13.0.0" → "1.13"; kartta türün yanında "v1.13". Exe'de sürüm bilgisi yoksa gösterilmez. İleride güncelleme denetimi (G5.5) bunu kullanabilir. Testler: `Surum_*`. |
| G4.9 | Uzun açıklama kartta fare tekerleğiyle kaydırılsın | Kısmen | `AppCard.HandleWheel`: imleç açıklamanın üzerindeyse ve metin sığmıyorsa kaydırır, sağda ince gösterge; başına / sonuna gelince liste kayar. Tekerlek iletisi `MainForm.PreFilterMessage` ile imlecin altındaki karta yönlendirilir. |
| G4.5 | Uygulama adı ve simgesi | Karşılandı | "Hangar", bordo H monogram / radar ekranı; `.ico` 16–256 px, 16 px sade çizim. D9. |

### G5 — Ortak klasörden yükleme (0.1)

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G5.1 | Uygulama yalnız exe değil, bir klasör: listede klasörün yolu ve exe'nin içindeki yeri verilsin; klasör yerele kopyalansın, exe oradan çalışsın | Kısmen | `klasor` + `exe` alanları (`AppEntry.SourceFolder`, `ExeRelative`); `AppInstaller.Install` klasörü alt klasörleriyle geçici klasöre kopyalar, bitince `%LOCALAPPDATA%\Hangar\Uygulamalar\<kimlik>` yerine koyar; iptal / hata yarım kopya bırakmaz, eski kopyayı bozmaz. Exe dışarıyı göstermemeli (`..`, sürücü harfi). Testler: `InstallerTests`, `Klasor_*`, `Yukleme_*`. Gerçek ağ paylaşımıyla doğrulanacak. |
| G5.2 | Ana liste sanal makinede; Hangar yerelde kopyasını tutsun, ulaşamazsa onu kullansın | Kısmen | `AppSettings.CatalogPath` (varsayılan `\\18.210.6.81\Hangar\apps.json`), `AppCatalogStore.LoadWithFallback`: okunursa `%LOCALAPPDATA%\Hangar\apps.json`'a kopyalanır; okunamaz ya da bozuksa kopya kullanılır, sarı uyarı. Arka planda okunur (ağ beklerken arayüz donmaz). Testler: `YerelKopya_*`. |
| G5.3 | Yüklü uygulamalar Hangar'da ayrıca görünsün; uygulama açıklaması kullanıcıya ne işe yaradığını anlatsın | Karşılandı | Yüklü olup olmadığı yerel exe'ye bakılarak (`AppState.Installed`); kart: Yüklü değil → Yükle, Yükleniyor %n → İptal; süzgeç Tümü / Yüklü / Açık; `aciklama` kartta. |
| G5.4 | Masaüstü kısayolu ve kaldırma | Kısmen | Sağ tık: Masaüstüne kısayol koy (`CreateDesktopShortcut`, WScript.Shell), Bu bilgisayardan kaldır (`Uninstall`; açık uygulama kaldırılamaz; yalnız Hangar'ın koyduğu kısayol silinir). |
| G5.5 | Ortak klasördeki uygulamanın yeni sürümünün yerele alınması (uygulama güncellemesi) | Karşılandı | G8'de. |

### G6 — Hangar'ın kendini güncellemesi (0.1)

Vision'daki otomatik güncellemeyle aynı düşünce (Ali Bedir, 10.12.2026: "Burdaki mentalite visiondaki ile aynı olacak").

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G6.1 | Hangar yerel exe'den çalışır; ortak Hangar klasöründeki Hangar.exe ile sürümünü karşılaştırır, daha yenisi varsa güncellemeyi önerir | Kısmen | `AppUpdater.FindNewer`: klasörün kendisindeki ve `v1.2` gibi alt klasörlerdeki Hangar.exe'nin dosya sürümü; yalnız çalışandan yenisi, en yükseği. Klasör: `ayarlar.xml` → `UpdateFolder`, boşsa ana listenin klasörü (`\\18.210.6.81\Hangar\`), `-` ise kapalı (`FolderFor`). Ana pencere açıldıktan sonra arka planda bakılır (sunucu 445'e 1,5 sn, tarama 5 sn sınırı); Hangar ortak klasörün içinden çalışıyorsa bakılmaz. Testler: `Surum_*`, `Klasor_AnaListeninKlasoru`, `Arama_SonucVeNeden`. |
| G6.2 | Önce sorar; "Güncelle" denirse dosyalar güvenle değişir, Hangar yeni sürümle yeniden açılır | Kısmen | `UpdateDialog` (temalı): "Hangar X hazır · Kullandığınız sürüm: Y", Güncelle / Şimdi değil, "Neler yeni" (ortak klasördeki `SurumNotlari.md`). `Stage`: Hangar'ın klasöründe `_guncelleme`'ye kopya (boyut denetimi); `Swap`: eskiler `.eski`, yeniler yerine; hata olursa geri alınır. Yalnız klasörün kendi dosyaları alınır; alt klasörler, `apps.json` ve `logs` alınmaz. Testler: `Guncelleme_*`. |
| G6.3 | Yeniden başlatma ve temizlik | Kısmen | `RestartIfRequested`: tek kopya kilidi bırakıldıktan sonra yeni exe `--bekle=<pid>` ile başlar; `PrepareAtStartup`: tek kopya denetiminden önce eski sürecin kapanması beklenir, `.eski` dosyalar silinir. |
| G6.4 | Güncellemeden sonra sürüm notları gösterilir | Kısmen | Exe'ye gömülü `release/SurumNotlari.md`'nin "Bu sürümde yeni" bölümü (`ReleaseNotes`, `WhatsNewDialog`): ilk açılışta bir kez (`AppSettings.LastSeenVersion`; yeni kurulumda gösterilmez), Menü → Sürüm notları ile her zaman. Testler: `ReleaseNotesTests` (gömülü notların bu sürüme ait ve kurallara uygun olması dahil). |
| G6.5 | Hangar açık kaldıkça da haber verilsin; elle denetlenebilsin | Kısmen | `UpdateWatcher`: günde bir kez bakar, bulursa menü düğmesinde sarı nokta ve menünün başında "Yeni sürüm var — … güncelle…" (pencere açmaz). Menü → Güncellemeleri denetle: sonucu her durumda söyler. |

### G7 — Hangar'ın arka planda çalışması (0.1)

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G7.1 | X ile kapatılınca Hangar kapanmaz, bildirim alanına (gizli simgeler) iner ve çalışmayı sürdürür (Ali Bedir, 10.12.2026) | Kısmen | `MainForm.OnFormClosing`: kullanıcı kapatırsa pencere gizlenir (`HideToTray`); ilk seferde bir kez "Hangar arka planda çalışıyor" balonu (`AppSettings.TrayHintShown`). Windows kapanırken ve Görev Yöneticisi'nde gerçekten kapanır. Gizliyken 2 sn'lik durum yoklaması çalışmaz; gösterilince yenilenir. |
| G7.2 | Simgeden yeniden açılır, simgenin menüsünden tamamen kapatılır | Kısmen | `NotifyIcon`: sol tık → aç; sağ tık → Hangar'ı aç / Güncellemeleri denetle / Hangar'dan çık. Ana menüde de "Hangar'dan çık" (`ExitHangar`; yükleme sürüyorsa sorar). |
| G7.3 | Arka plandaki Hangar da 24 saatte bir kendi yeni sürümüne bakar, bulursa bildirim verir | Kısmen | `UpdateWatcher.Found` (günlük denetim): pencere gizli / küçültülmüşse balon "Hangar X hazır — güncellemek için tıklayın"; tıklanınca pencere açılır ve güncelleme penceresi gelir. Güncelleme Hangar'ı gerçekten kapatıp yeniden açar (`AppUpdater.Offer(…, exit)`). |
| G7.4 | Hangar ikinci kez açılınca arka plandaki Hangar öne gelir | Kısmen | İkinci kopya `RegisterWindowMessage("Hangar-pencereyi-goster")` iletisini yayınlar (`Program.BringExistingToFront`), açık Hangar kendini gösterir (`MainForm.WndProc`). Gizli WinForms penceresine dışarıdan "göster" denmez. |

### G8 — Uygulama güncellemeleri (0.1)

Ali Bedir, 10–11.12.2026. Hangar'a eklenen uygulamalar içindir; Hangar'ın kendi güncellemesi G6'dadır.

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G8.1 | Yüklü uygulamanın exe sürümü ortak klasördekinden düşükse bildirilir; exe'de sürüm bilgisi yoksa değişme tarihine bakılır (yerel kopya ortaktakinden eskiyse) | Kısmen | `AppUpdateCheck.Compare`: ikisinde de sürüm varsa yalnız sürüm (eşitse tarih farkı sayılmaz); yoksa tarih (2 sn tolerans; yükleme dosya tarihini korur). Liste her okunduğunda (açılış, F5) ve 24 saatte bir arka planda; ulaşılamayan sunucu 1,5 sn'de atlanır (`CheckAll`). Kart: "Masaüstü · v1.13 · güncelleme var (v1.14)". Testler: `Kural_*`, `Denetim_*`. |
| G8.2 | Bildirim; Hangar arka plandaysa ana ekran öne gelir ve uyarı gösterilir | Kısmen | `TryShowAppNotice`: pencere gizliyse açılır, "N uygulama için güncelleme var" (liste, Güncelle / Sonra). Başka pencere açıkken ya da yükleme sürerken bekler. "Sonra": 23 saat sonra (ertesi günlük denetimde) yeniden. Açık uygulamalar güncellenmez, adları söylenir; kartın menüsünde "Güncelle (v1.13 → v1.14)". Testler: `Bildirim_SonraVeGeriCevrilen`. |
| G8.3 | Güncellemede eski sürüm yedek olarak tutulur; sorun çıkarsa kullanıcı eski sürüme dönüp devam edebilir | Kısmen | `AppInstaller.Install(…, keepBackup: true)`: yeni kopya hazır olunca eski klasör `%LOCALAPPDATA%\Hangar\Yedekler\<kimlik>`'e taşınır (uygulama başına bir yedek). Kart menüsü "Önceki sürüme dön (v1.13)" (`RestorePrevious`): yedek ile şimdiki yer değiştirir (tekrar seçilirse yeniye dönülür); geri çevrilen sürüm `AppSettings.DeclinedUpdates`'e yazılır, onun için yeniden sorulmaz, daha yenisi gelince sorulur. Kaldırınca yedek de silinir. Testler: `Guncelleme_*`, `Ayar_GeriCevrilenlerSaklanir`. |
| G8.4 | Uygulama güncellenince sürüm notları kendiliğinden açılır; kartta "Sürüm notları" ile en son sürümün notları istendiğinde görülür (Ali Bedir, 16.12.2026) | Kısmen | Notlar exe'nin yanındaki `SurumNotlari.md` (ya da `notlar`), biçim `Yardim/UygulamaSurumNotlariSablonu.md`; klasörle birlikte kopyalanır (`AppNotes.LocalPath / RemotePath`). Güncellemeden sonra yerel kopyanın notları `WhatsNewDialog` ile açılır (toplu güncellemede hepsi bitince sırayla). Kartta açıklamanın altında "Sürüm notları" bağlantısı (yüklü ve notu varsa); kart menüsünde "Sürüm notları" ve güncelleme varken "Yeni sürümün notları". Başlıktaki sürüm exe'ninkiyle tutmazsa hatalar.log'a not (`VersionMatches`); biçime uymayan dosya düz metin. Testler: `Uygulama_*`. |
| G8.5 | Güncelleme varsa kartta "Aç"ın yanında bildirim işaretli "Güncelle" düğmesi (Ali Bedir, 16.12.2026) | Kısmen | `AppCard._updateButton` (sağ üstte sarı nokta); durum rozeti yer kalmazsa kısalır ya da yalnız noktaya iner. Uygulama açıksa düğme "önce kapatın" der. |

### G9 — Tarayıcı sekmesi (0.1)

Ali Bedir, 16.12.2026: "İki sekme olmasını istiyorum. Bir uygulamalar bir de browser kısmı için… o karta tıkladığımız
anda varsayılan tarayıcıda otomatik olarak o linki açacak."

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G9.1 | Ana ekranda iki sekme: Uygulamalar ve Tarayıcı; web uygulamaları JSON'da uygulamalar gibi ad ve adresle yazılır | Kısmen | `TabStrip` ("Uygulamalar 5 · Tarayıcı 2"); `AppFilter.TabOf`: `"tur": "web"` → Tarayıcı. JSON değişmedi (aynı `uygulamalar` listesi; şablon `Yardim/AppsJsonSablonu.md`). Arama sekme içinde; öbür sekmede sonuç varsa söylenir. Tümü / Yüklü / Açık yalnız Uygulamalar'da. Ctrl+Tab ile geçiş; son sekme `AppSettings.SelectedTab`. Testler: `Sekme_*`. |
| G9.2 | Tarayıcı kartına tıklanınca adres varsayılan tarayıcıda açılır | Kısmen | Web kartı düğmesiz ve kısa (`AppCard.WebCardHeight`): ad, açıklama, kısa adres, "Tarayıcıda aç ↗"; tek tıklama, Enter ya da boşluk açar (`IProcessHost.OpenUrl`). Sağ tık: Adresi kopyala. Web uygulamaları "Açık uygulamalar" listesinde görünmez (tarayıcı sekmeleri izlenemez). |
| G9.3 | Hangar'ın içinde açma | Açık | Sonraki aşama; YAPILACAKLAR.md. |

### G10 — Bağlantısız bilgisayarlar için taşınabilir paket (0.1)

Ali Bedir, 10 ve 17.12.2026: "Hiçbir yerle bağlantısı olmayan bir bilgisayara Hangar'ı koydum, aynı şeyleri kullanabilmek
istiyorum… hangi uygulamaların konulacağı işaretlenip seçilebilir olacak… hangi uygulamanın dosya boyutu ne kadar."

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G10.1 | Bağlı bilgisayarda yüklü uygulamalar işaretlenip boyutları görülerek pakete aktarılır; yalnız seçilenler alınır | Kısmen | Menü → Yüklü uygulamaları pakete aktar… (`PackageExportDialog`): onay kutuları, uygulama başına boyut (arka planda hesaplanır), seçilenlerin toplamı; hedef klasör sorulur, boş alan denetlenir. `AppPackage.Export`: `Hangar-paketi\` = Hangar.exe + SurumNotlari.md + `hangar-paket.json` (apps.json biçimi, klasor göreli) + `Uygulamalar\<kimlik>\` (yüklü kopya, dosya tarihleri korunur) + BENIOKU.txt. Geçici klasöre yazılır, bitince eskisinin yerine; iptal yarım bırakmaz. Testler: `Paket_*`, `Boyut_Yazimi`. |
| G10.2 | Bağlantısız bilgisayarda paketteki Hangar açılınca "N uygulama yüklensin mi?" sorulur, tek tıkla yüklenir; yeni pakette yeni / daha yeni olanlar yeniden sorulur | Kısmen | Açılışta Hangar'ın klasöründe paket aranır (`AppPackage.FindIn`); Menü → Paketten yükle… ile başka yerden seçilir. `Offers`: yüklü olmayanlar ve uygulama güncellemesi kuralıyla daha yeni olanlar. Onaylanınca `PackageImportDialog` sırayla yükler (güncellenenler yedeklenir), paketin kayıtları yerel listeye eklenir (`MergeIntoCache`), liste yenilenir. "Şimdi değil" denen aynı paket açılışta yeniden sorulmaz (`AppSettings.DeclinedPackage`). |
| G10.3 | Bağlantısız bilgisayarda açılış beklemesiz | Kısmen | `LoadWithFallback`: ortak klasörün sunucusu 1,5 sn'de yanıt vermezse doğrudan yerel listeye geçilir. Test: `Liste_UlasilamayanSunucuBeklenmez`. |

### G11 — İlk dağıtım ve güvenli yayınlama (0.1)

Ali Bedir, 18.12.2026 (önerilen 1. ve 2. maddeler kabul edildi).

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G11.1 | Ortak klasördeki Hangar.exe açılınca Hangar bu bilgisayara tek tıkla kurulur | Kısmen | `HangarSetup.HandleStart` (Program.Main, tek kopya denetiminden sonra): Hangar ağdan (UNC ya da ağ sürücüsü) çalışıyorsa — bu bilgisayarda aynı / daha yeni sürüm kuruluysa soru sorulmadan o açılır; yoksa "Hangar bu bilgisayara kurulsun mu?" (eskiyse "güncellensin mi?"). Kur: `%LOCALAPPDATA%\Programs\Hangar` (yönetici izni gerekmez), exe + .config + sürüm notları geçici klasör ve `.eski` ile değiştirilerek; masaüstü ve Başlat menüsü kısayolu; kurulan Hangar açılır. "Ortak klasörden devam et" de seçilebilir. Testler: `Kurulum_*`. |
| G11.2 | Yeni sürüm ortak klasöre kopyalanırken yarım dosya alınmaz | Kısmen | `ShareSafety`: ağdaki klasörde son 2 dk içinde oluşturulan / değişen dosya varsa (oluşturma tarihi de: kopyalanan dosya kaynağın değişme tarihini taşır) "şu an kopyalanıyor": Yükle / Güncelle başlamaz ve nedeni söylenir, uygulama ve Hangar güncelleme bildirimleri 10 dk ertelenir. Kopyalama sırasında kaynak dosyanın boyu / tarihi değişirse kopya bırakılır (`ShareBusyException`). Yerel klasörler (paket, USB) denetlenmez. Önerilen yayınlama yolu kılavuzda. Testler: `Koruma_*` (gerçek ağ yolu `\\localhost\C$` ile). |
| G11.3 | `apps.json`'ı yalnız ürün sahibi yönetir | Karşılandı (sunucu ayarı) | Kod değişikliği yok: Hangar listeyi yalnız okur. Ortak klasörlerde herkese okuma, yalnız yöneticiye değiştirme izni (kılavuz, "Ortak klasörün izinleri"). Kullanıcının kendi bilgisayarındaki kopyayı değiştirmesi yalnız onu etkiler ve ortak klasöre ulaşılınca silinir. İmzalı liste 1.0 sonrası öneri. |

### G12 — Kurulumlar sekmesi (0.1)

Ali Bedir, 25.12.2026: "WindRiver VxWorks versiyonlarının setuplarını… Visual Studio, Notepad++ gibi şeylerin setuplarının
yer aldığı bir sayfa… Listeyi klasörden okumak çok mantıklı… hepsini destekleyecek şekilde."

| No | Gereksinim | Durum | Nasıl karşılandı |
|---|---|---|---|
| G12.1 | Üçüncü sekme "Kurulumlar"; liste ortak klasörden okunur, JSON yazılmaz | Kısmen | `SetupCatalog.Scan`: `HangarKurulumlar\<Kategori>\<Kurulum klasörü ya da dosyası>`; kökteki dosyalar "Diğer". Nokta / alt çizgiyle başlayan, `.yeni` / `.eski` / `.tmp` ile biten adlar atlanır. İsteğe bağlı `aciklama.txt` (klasörde) ya da `<ad>.aciklama.txt` (dosyanın yanında). Kategoriler A→Z başlıklarla, kurulumlar ada göre ve sayılar büyükten küçüğe (en yeni sürüm üstte). Boyut ve exe simgesi arka planda. Klasörün yeri apps.json'da `"kurulumKlasoru"`, yoksa aynı sunucudaki `HangarKurulumlar` (`FolderFor`). Liste her okunduğunda (açılış, F5, günlük) yeniden taranır. Testler: `Klasor_*`, `Tarama_*`, `Siralama_*`. |
| G12.2 | Kullanıcı kurulumu bilgisayarına alıp kurar; her biçim (exe, msi, iso, zip, klasör) | Kısmen | Kart düğmesi "Bilgisayara al" → `SetupStore.Download`: `İndirilenler\Hangar\<Kategori>\<Ad>` (ayar `SetupDownloadFolder`), geçici adla kopyalanıp bitince adı verilir; ilerleme, İptal, boş alan denetimi, ortak klasörde yeni kopyalanan (2 dk) kurulum alınmaz. Sonra "Kurulumu başlat" (`Launcher`: tek dosyada kendisi; klasörde setup.exe / install.exe / tek msi / tek exe / tek iso; bulunamazsa klasör açılır; Windows uzantıya göre açar: iso bağlanır, zip açılır). Sağ tık: Yeniden al, Kurulumu başlat, bilgisayardaki / ortak klasördeki yerini aç, yolu kopyala, bilgisayardaki kopyayı sil. Hangar kurulumu kendisi yapmaz; yönetici izni ve lisans kurulumun işidir. Testler: `Alma_*`, `Baslatilacak_Dosya`. |

## Sürüm notları

| Sürüm | Tarih | İçerik |
|---|---|---|
| 0.1 | 25.12.2026 | İlk derleme (`ilk-surum`): G1–G12 |
