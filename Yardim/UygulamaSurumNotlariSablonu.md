# Uygulama sürüm notları şablonu

Hangar'a eklenen bir uygulamanın yeni sürümü ortak klasöre konurken, exe'nin yanına bu biçimde bir **`SurumNotlari.md`**
dosyası konur. Hangar bu dosyadan yeni sürümde nelerin değiştiğini kullanıcıya gösterir. Biçim Vision ve Hangar'ın
kendi sürüm notlarıyla aynıdır.

Örnek klasör:

```
\\18.210.6.81\HangarUygulamalari\Logger\
    Logger.exe
    SurumNotlari.md      ← bu dosya
    ...
```

## Şablon

Aşağıdaki bloğu kopyalayıp `SurumNotlari.md` adıyla, **UTF-8** olarak kaydedin; köşeli parantezli yerleri doldurun.

```markdown
# [Uygulama adı] [sürüm] — Sürüm notları

**Yayın tarihi:** [gg.aa.yyyy]

## Bu sürümde yeni

### Eklenenler

- [Yeni gelen bir özellik, tek cümle.]

### Değişenler

- [Davranışı ya da görünüşü değişen bir şey, tek cümle.]

### Düzeltilenler

- [Düzeltilen bir hata, tek cümle.]

## Önemli notlar

- [İsteğe bağlı: kullanıcının bilmesi gereken bir uyarı.]
```

## Örnek

```markdown
# Logger 2.4 — Sürüm notları

**Yayın tarihi:** 11.12.2026

## Bu sürümde yeni

### Eklenenler

- Kayıtlar tarih aralığına göre süzülebilir.
- Seçilen kayıtlar CSV dosyası olarak dışa aktarılabilir.

### Değişenler

- Büyük kayıt dosyaları eskisinden hızlı açılır.
- Hata satırları kırmızı yerine turuncu gösterilir.

### Düzeltilenler

- Bağlantı koptuğunda uygulamanın donması düzeltildi.
- Türkçe karakterli dosya adları artık doğru açılır.

## Önemli notlar

- Bu sürümle birlikte ayar dosyasının yeri değişti; eski ayarlar ilk açılışta taşınır.
```

## Kurallar

| Kural | Açıklama |
|---|---|
| İlk satır | `# <Uygulama adı> <sürüm> — Sürüm notları`. Sürüm, exe'nin sürümüyle aynı olmalı (ör. exe 2.4.0.0 → `2.4`). |
| Yayın tarihi | İsteğe bağlı; yazılırsa pencerenin üstünde görünür. |
| "Bu sürümde yeni" | Hangar yalnız bu bölümü gösterir. İçinde yalnız üç başlık kullanılır: **Eklenenler**, **Değişenler**, **Düzeltilenler**. Boş başlık yazılmaz. |
| Maddeler | `- ` ile başlar, noktayla biten **tek, kısa cümle**dir (en fazla 200 karakter). |
| İçerik | Kullanıcının fark edeceği değişiklik yazılır; kod, sınıf adı, dosya yolu yazılmaz. |
| Yalnız bu sürüm | Dosyada yalnız bu sürümün değişiklikleri olur; eski sürümlerin notları birikmez, her sürümde dosya baştan yazılır. |
| Ek bölümler | "Önemli notlar", "Kurulum" gibi bölümler eklenebilir; Hangar penceresinde görünmez, dosyayı açan okur. |
| Dosya yoksa | Not yazmak zorunlu değildir; Hangar "Neler yeni" bağlantısını göstermez. |
| Başka biçim | Bu biçime uymayan bir dosya (ör. `CHANGELOG.txt`) düz metin olarak gösterilir; adı `apps.json`'da `notlar` alanıyla verilir. |
