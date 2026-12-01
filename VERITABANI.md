# Veritabanı Tasarımı (MSSQL)

Şema, Entity Framework Core modelinden üretilir (`Data/AppDbContext.cs`). Veritabanı harmanlaması `Turkish_CI_AS`'dir. Tüm ilişkilerde zincirleme silme **kapalıdır** (`ON DELETE NO ACTION`): geçmiş kayıtlar silinmez, durum alanları güncellenir. Enum alanlar okunabilir metin (NVARCHAR) olarak saklanır.

## Tablo listesi

| Tablo | Amaç |
|---|---|
| `Kullanicilar` | Kullanıcılar ve rolleri (şifre PBKDF2 özetiyle) |
| `Bolumler` | Akademik bölümler |
| `Birimler` | Öğrencinin çalıştığı birimler |
| `Ogrenciler` | Öğrenci profili (T.C., IBAN, iletişim) |
| `ProgramDonemleri` | İŞKUR program dönemleri |
| `Katilimlar` | Öğrencinin bir dönemdeki katılımı, aktif/pasif durumu, izin hakkı |
| `BirimAtamalari` | Birim atamaları (tarihçeli) |
| `DanismanAtamalari` | Danışman atamaları (tarihçeli) |
| `ResmiTatiller` | Resmî tatiller (yarım gün dahil) |
| `SinavDonemleri` | Vize/final dönemleri |
| `DersBeyanlari` | Öğrencinin beyan ettiği ders günleri |
| `AylikPlanlar` | Aylık çalışma planı (durum, sürüm, onay) |
| `PlanGunleri` | Plandaki çalışma günleri ve saatleri |
| `PlanGecmisleri` | Plan değişiklik/onay geçmişi |
| `IzinTalepleri` | İzin talepleri ve kararları |
| `IzinHareketleri` | İzin defteri (kullanım, iade, kota değişikliği) |
| `KarekodOturumlari` | Dinamik karekod oturumları |
| `DevamKayitlari` | Günlük devam kayıtları |
| `DevamDuzeltmeleri` | Devam düzeltme geçmişi (gerekçe + kullanıcı) |
| `Gorevler` | Danışman görevleri |
| `GorevGecmisleri` | Görev durum geçmişi |
| `DanismanNotlari` | Tarihli değerlendirme notları |
| `DevamsizlikBildirimleri` | Danışman → bölüm → dekanlık bildirimleri |
| `IlisikKesmeKayitlari` | İlişik kesme değerlendirme ve kararları |
| `Bildirimler` | Uygulama içi bildirimler |
| `SistemAyarlari` | Parametrik kurallar (izin hakkı, sınırlar) |
| `DenetimKayitlari` | İşlem ve erişim günlüğü |

## İlişki diyagramı

```mermaid
erDiagram
    BOLUMLER ||--o{ KULLANICILAR : "Bolum"
    BOLUMLER ||--o{ BIRIMLER : "Bolum"
    KULLANICILAR ||--o{ OGRENCILER : "Kullanici"
    BOLUMLER ||--o{ OGRENCILER : "Bolum"
    OGRENCILER ||--o{ KATILIMLAR : "Ogrenci"
    PROGRAMDONEMLERI ||--o{ KATILIMLAR : "Donem"
    KATILIMLAR ||--o{ BIRIMATAMALARI : "Katilim"
    BIRIMLER ||--o{ BIRIMATAMALARI : "Birim"
    KULLANICILAR ||--o{ BIRIMATAMALARI : "Atayan"
    KATILIMLAR ||--o{ DANISMANATAMALARI : "Katilim"
    KULLANICILAR ||--o{ DANISMANATAMALARI : "Danisman"
    KULLANICILAR ||--o{ DANISMANATAMALARI : "Atayan"
    KATILIMLAR ||--o{ DERSBEYANLARI : "Katilim"
    KATILIMLAR ||--o{ AYLIKPLANLAR : "Katilim"
    KULLANICILAR ||--o{ AYLIKPLANLAR : "Onaylayan"
    AYLIKPLANLAR ||--o{ PLANGUNLERI : "Plan"
    AYLIKPLANLAR ||--o{ PLANGECMISLERI : "Plan"
    KULLANICILAR ||--o{ PLANGECMISLERI : "Kullanici"
    KATILIMLAR ||--o{ IZINTALEPLERI : "Katilim"
    KULLANICILAR ||--o{ IZINTALEPLERI : "KararVeren"
    KATILIMLAR ||--o{ IZINHAREKETLERI : "Katilim"
    IZINTALEPLERI ||--o{ IZINHAREKETLERI : "IzinTalebi"
    KULLANICILAR ||--o{ IZINHAREKETLERI : "Kullanici"
    BIRIMLER ||--o{ KAREKODOTURUMLARI : "Birim"
    KULLANICILAR ||--o{ KAREKODOTURUMLARI : "Olusturan"
    KATILIMLAR ||--o{ DEVAMKAYITLARI : "Katilim"
    KAREKODOTURUMLARI ||--o{ DEVAMKAYITLARI : "KarekodOturumu"
    KULLANICILAR ||--o{ DEVAMKAYITLARI : "Kaydeden"
    KATILIMLAR ||--o{ DEVAMDUZELTMELERI : "Katilim"
    KULLANICILAR ||--o{ DEVAMDUZELTMELERI : "Kullanici"
    KATILIMLAR ||--o{ GOREVLER : "Katilim"
    KULLANICILAR ||--o{ GOREVLER : "Danisman"
    GOREVLER ||--o{ GOREVGECMISLERI : "Gorev"
    KULLANICILAR ||--o{ GOREVGECMISLERI : "Kullanici"
    KATILIMLAR ||--o{ DANISMANNOTLARI : "Katilim"
    KULLANICILAR ||--o{ DANISMANNOTLARI : "Yazan"
    GOREVLER ||--o{ DANISMANNOTLARI : "Gorev"
    KATILIMLAR ||--o{ DEVAMSIZLIKBILDIRIMLERI : "Katilim"
    KULLANICILAR ||--o{ DEVAMSIZLIKBILDIRIMLERI : "Bildiren"
    KULLANICILAR ||--o{ DEVAMSIZLIKBILDIRIMLERI : "IslemYapan"
    KATILIMLAR ||--o{ ILISIKKESMEKAYITLARI : "Katilim"
    KULLANICILAR ||--o{ ILISIKKESMEKAYITLARI : "Baslatan"
    KULLANICILAR ||--o{ ILISIKKESMEKAYITLARI : "KararVeren"
    KULLANICILAR ||--o{ BILDIRIMLER : "Alici"
    STRING ||--o{ DENETIMKAYITLARI : "Varlik"
```

## Tablolar ve alanlar

### Kullanicilar

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KullaniciAdi | NVARCHAR(100) |  |
| SifreHash | NVARCHAR(300) |  |
| AdSoyad | NVARCHAR(150) |  |
| Unvan | NVARCHAR(30) | boş olabilir |
| Eposta | NVARCHAR(150) | boş olabilir |
| Rol | NVARCHAR (enum) |  |
| BolumId | INT | FK → Bolumler, boş olabilir |
| Aktif | BIT |  |
| SifreDegistirmeli | BIT |  |
| HataliGirisSayisi | INT |  |
| KilitBitis | DATETIME2 | boş olabilir |
| SonGiris | DATETIME2 | boş olabilir |
| OlusturmaTarihi | DATETIME2 |  |

Benzersiz: `KullaniciAdi`

### Bolumler

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| Kod | NVARCHAR(20) |  |
| Ad | NVARCHAR(150) |  |
| Aktif | BIT |  |

Benzersiz: `Kod`

### Birimler

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| Kod | NVARCHAR(20) |  |
| Ad | NVARCHAR(150) |  |
| Konum | NVARCHAR(200) | boş olabilir |
| BolumId | INT | FK → Bolumler, boş olabilir |
| Aktif | BIT |  |

Benzersiz: `Kod`

### Ogrenciler

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KullaniciId | INT | FK → Kullanicilar, boş olabilir |
| OgrenciNo | NVARCHAR(20) |  |
| Ad | NVARCHAR(75) |  |
| Soyad | NVARCHAR(75) |  |
| TcKimlikNo | NVARCHAR(11) | boş olabilir |
| Iban | NVARCHAR(34) | boş olabilir |
| Eposta | NVARCHAR(150) | boş olabilir |
| Telefon | NVARCHAR(20) | boş olabilir |
| BolumId | INT | FK → Bolumler |
| ProfilTamam | BIT |  |
| OlusturmaTarihi | DATETIME2 |  |
| GuncellemeTarihi | DATETIME2 | boş olabilir |

Benzersiz: `OgrenciNo`; `TcKimlikNo`; `KullaniciId`

### ProgramDonemleri

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| Ad | NVARCHAR(100) |  |
| BaslangicTarihi | DATE |  |
| BitisTarihi | DATE |  |
| Aktif | BIT |  |

### Katilimlar

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| OgrenciId | INT | FK → Ogrenciler |
| DonemId | INT | FK → ProgramDonemleri |
| KayitYili | INT |  |
| BaslangicTarihi | DATE |  |
| BitisTarihi | DATE | boş olabilir |
| Durum | NVARCHAR (enum) |  |
| DurumGerekcesi | NVARCHAR(500) | boş olabilir |
| DurumTarihi | DATETIME2 | boş olabilir |
| IzinHakki | DECIMAL(5,1) |  |
| OlusturmaTarihi | DATETIME2 |  |

Benzersiz: `(OgrenciId, DonemId)`

### BirimAtamalari

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KatilimId | INT | FK → Katilimlar |
| BirimId | INT | FK → Birimler |
| BaslangicTarihi | DATE |  |
| BitisTarihi | DATE | boş olabilir |
| AtayanId | INT | FK → Kullanicilar |
| Aciklama | NVARCHAR(300) | boş olabilir |
| KayitZamani | DATETIME2 |  |

### DanismanAtamalari

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KatilimId | INT | FK → Katilimlar |
| DanismanId | INT | FK → Kullanicilar |
| BaslangicTarihi | DATE |  |
| BitisTarihi | DATE | boş olabilir |
| AtayanId | INT | FK → Kullanicilar |
| KayitZamani | DATETIME2 |  |

### ResmiTatiller

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| Tarih | DATE |  |
| Ad | NVARCHAR(100) |  |
| YarimGun | BIT |  |

Benzersiz: `Tarih`

### SinavDonemleri

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| Ad | NVARCHAR(100) |  |
| BaslangicTarihi | DATE |  |
| BitisTarihi | DATE |  |

### DersBeyanlari

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KatilimId | INT | FK → Katilimlar |
| HaftaGunu | INT |  |
| Dilim | NVARCHAR (enum) |  |
| DersAdi | NVARCHAR(150) | boş olabilir |
| BeyanZamani | DATETIME2 |  |

Benzersiz: `(KatilimId, HaftaGunu, Dilim)`

### AylikPlanlar

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KatilimId | INT | FK → Katilimlar |
| Yil | INT |  |
| Ay | INT |  |
| Durum | NVARCHAR (enum) |  |
| OgrenciNotu | NVARCHAR(1000) | boş olabilir |
| YoneticiNotu | NVARCHAR(1000) | boş olabilir |
| OlusturmaZamani | DATETIME2 |  |
| SonDegisiklikZamani | DATETIME2 |  |
| GonderimZamani | DATETIME2 | boş olabilir |
| OnayZamani | DATETIME2 | boş olabilir |
| OnaylayanId | INT | FK → Kullanicilar, boş olabilir |
| Surum | INT |  |

Benzersiz: `(KatilimId, Yil, Ay)`

### PlanGunleri

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| PlanId | INT | FK → AylikPlanlar |
| Tarih | DATE |  |
| Dilim | NVARCHAR (enum) |  |
| PlanlananDakika | INT |  |
| Aciklama | NVARCHAR(500) | boş olabilir |

Benzersiz: `(PlanId, Tarih)`

### PlanGecmisleri

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| PlanId | INT | FK → AylikPlanlar |
| Surum | INT |  |
| Islem | NVARCHAR(50) |  |
| GunlerOzeti | NVARCHAR(MAX) | boş olabilir |
| Not | NVARCHAR(1000) | boş olabilir |
| KullaniciId | INT | FK → Kullanicilar |
| Zaman | DATETIME2 |  |

### IzinTalepleri

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KatilimId | INT | FK → Katilimlar |
| BaslangicTarihi | DATE |  |
| BitisTarihi | DATE |  |
| Tur | NVARCHAR (enum) |  |
| Gerekce | NVARCHAR(300) |  |
| Aciklama | NVARCHAR(1000) | boş olabilir |
| BelgeDosyaAdi | NVARCHAR(260) | boş olabilir |
| BelgeDepoAdi | NVARCHAR(260) | boş olabilir |
| GunSayisi | DECIMAL(5,1) |  |
| SaatKarsiligiDakika | INT |  |
| KotadanDuser | BIT |  |
| BasvuruTarihi | DATETIME2 |  |
| Durum | NVARCHAR (enum) |  |
| KararVerenId | INT | FK → Kullanicilar, boş olabilir |
| KararTarihi | DATETIME2 | boş olabilir |
| KararNotu | NVARCHAR(500) | boş olabilir |

### IzinHareketleri

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KatilimId | INT | FK → Katilimlar |
| IzinTalebiId | INT | FK → IzinTalepleri, boş olabilir |
| Tur | NVARCHAR (enum) |  |
| Gun | DECIMAL(5,1) |  |
| EskiKota | DECIMAL(5,1) | boş olabilir |
| YeniKota | DECIMAL(5,1) | boş olabilir |
| Aciklama | NVARCHAR(500) | boş olabilir |
| KullaniciId | INT | FK → Kullanicilar |
| Zaman | DATETIME2 |  |

### KarekodOturumlari

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| Ad | NVARCHAR(150) |  |
| BirimId | INT | FK → Birimler, boş olabilir |
| BaslangicZamani | DATETIME2 |  |
| BitisZamani | DATETIME2 |  |
| GizliAnahtar | NVARCHAR(64) |  |
| Aktif | BIT |  |
| OlusturanId | INT | FK → Kullanicilar |
| OlusturmaZamani | DATETIME2 |  |

### DevamKayitlari

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KatilimId | INT | FK → Katilimlar |
| Tarih | DATE |  |
| Durum | NVARCHAR (enum) |  |
| Kaynak | NVARCHAR (enum) |  |
| OkutmaZamani | DATETIME2 | boş olabilir |
| GerceklesenDakika | INT |  |
| KarekodOturumuId | INT | FK → KarekodOturumlari, boş olabilir |
| Aciklama | NVARCHAR(500) | boş olabilir |
| KaydedenId | INT | FK → Kullanicilar, boş olabilir |
| KayitZamani | DATETIME2 |  |

Benzersiz: `(KatilimId, Tarih)`

### DevamDuzeltmeleri

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KatilimId | INT | FK → Katilimlar |
| Tarih | DATE |  |
| EskiDurum | NVARCHAR(30) | boş olabilir |
| YeniDurum | NVARCHAR(30) | boş olabilir |
| EskiDakika | INT | boş olabilir |
| YeniDakika | INT | boş olabilir |
| Gerekce | NVARCHAR(500) |  |
| KullaniciId | INT | FK → Kullanicilar |
| Zaman | DATETIME2 |  |

### Gorevler

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KatilimId | INT | FK → Katilimlar |
| DanismanId | INT | FK → Kullanicilar |
| Baslik | NVARCHAR(200) |  |
| Aciklama | NVARCHAR(2000) | boş olabilir |
| AtanmaTarihi | DATE |  |
| HedefTarih | DATE | boş olabilir |
| Durum | NVARCHAR (enum) |  |
| DurumTarihi | DATETIME2 | boş olabilir |
| OlusturmaZamani | DATETIME2 |  |

### GorevGecmisleri

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| GorevId | INT | FK → Gorevler |
| EskiDurum | NVARCHAR (enum) | boş olabilir |
| YeniDurum | NVARCHAR (enum) |  |
| Not | NVARCHAR(1000) | boş olabilir |
| KullaniciId | INT | FK → Kullanicilar |
| Zaman | DATETIME2 |  |

### DanismanNotlari

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KatilimId | INT | FK → Katilimlar |
| YazanId | INT | FK → Kullanicilar |
| GorevId | INT | FK → Gorevler, boş olabilir |
| Not | NVARCHAR(2000) |  |
| Zaman | DATETIME2 |  |

### DevamsizlikBildirimleri

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KatilimId | INT | FK → Katilimlar |
| Tarih | DATE |  |
| Aciklama | NVARCHAR(1000) |  |
| BildirenId | INT | FK → Kullanicilar |
| BildirimZamani | DATETIME2 |  |
| Durum | NVARCHAR (enum) |  |
| BolumNotu | NVARCHAR(1000) | boş olabilir |
| IslemYapanId | INT | FK → Kullanicilar, boş olabilir |
| IslemZamani | DATETIME2 | boş olabilir |

### IlisikKesmeKayitlari

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| KatilimId | INT | FK → Katilimlar |
| Gerekce | NVARCHAR(1000) |  |
| Durum | NVARCHAR (enum) |  |
| BaslatanId | INT | FK → Kullanicilar |
| BaslatmaZamani | DATETIME2 |  |
| KararNotu | NVARCHAR(1000) | boş olabilir |
| KararVerenId | INT | FK → Kullanicilar, boş olabilir |
| KararZamani | DATETIME2 | boş olabilir |

### Bildirimler

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | INT | **PK** |
| AliciId | INT | FK → Kullanicilar |
| Baslik | NVARCHAR(150) |  |
| Mesaj | NVARCHAR(1000) | boş olabilir |
| Baglanti | NVARCHAR(300) | boş olabilir |
| Okundu | BIT |  |
| Zaman | DATETIME2 |  |

### SistemAyarlari

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Anahtar | NVARCHAR(60) | **PK** |
| Deger | NVARCHAR(200) |  |
| Aciklama | NVARCHAR(300) | boş olabilir |
| GuncellemeZamani | DATETIME2 | boş olabilir |

### DenetimKayitlari

| Alan | Tür | Anahtar / Kısıt |
|---|---|---|
| Id | BIGINT | **PK** |
| KullaniciId | INT | boş olabilir |
| KullaniciAdi | NVARCHAR(100) | boş olabilir |
| Islem | NVARCHAR(80) |  |
| Varlik | NVARCHAR(60) | boş olabilir |
| VarlikId | NVARCHAR(60) | FK → string, boş olabilir |
| Detay | NVARCHAR(1000) | boş olabilir |
| IpAdresi | NVARCHAR(64) | boş olabilir |
| Zaman | DATETIME2 |  |

## Tasarım ilkelerinin karşılanması

- **Benzersiz kimlik:** Her tabloda `Id` birincil anahtarı (IDENTITY).
- **Mükerrer kayıt engeli:** Öğrenci no, T.C. kimlik no, kullanıcı adı benzersiz; aynı öğrenci aynı dönemde tek katılım; aynı ay için tek plan; plan içinde aynı gün tek; aynı gün için tek devam kaydı.
- **Farklı yıl/ay kayıtları:** Plan (`KatilimId, Yil, Ay`) ve devam (`KatilimId, Tarih`) ile ayrışır; yeni ay eskisinin üzerine yazmaz.
- **Danışman/birim değişimi:** Eski atama `BitisTarihi` ile kapanır, yeni satır eklenir.
- **İzin geçmişi:** Bakiye `IzinHareketleri` defterinden hesaplanır; onay, ret, iptal ve kota değişikliği ayrı satırlardır.
- **Programdan ayrılma:** `Katilim.Durum` (Aktif / Pasif / İlişiği Kesildi / Tamamlandı) güncellenir, kayıt silinmez.
- **İşlem geçmişi:** `DenetimKayitlari`, `PlanGecmisleri`, `GorevGecmisleri`, `DevamDuzeltmeleri`.
- **Yedekleme:** README'deki `BACKUP DATABASE` / `RESTORE VERIFYONLY` betikleri.
