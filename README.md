# Selçuk Üniversitesi Teknoloji Fakültesi — İŞKUR Öğrenci Programı Otomasyonu

ASP.NET Core MVC (.NET 10) + Entity Framework Core + Microsoft SQL Server.
Arayüz Selçuk Üniversitesi renklerinde (lacivert `#1c458b` + altın vurgu). Menü **solda**, tüm rollerde aynı; masaüstünde ikonlara daralır, telefonda soldan kayarak açılır. Öğrenci giriş yaptığında doğrudan **Ana Panel**'i görür (bugünkü durum, bu hafta, aylık gerçekleşme, izin hakkı, görevler, bildirimler; profil eksikse başlangıç adımları).

## Logo

Üniversite logosunu `wwwroot/img/logo.png` olarak kaydedin. Sol menüde, telefondaki üst çubukta, giriş sayfasında ve karekod ekranında otomatik görünür; dosya yoksa “SÜ” rozeti gösterilir.

## Roller

| Rol | Kapsam | Başlıca ekranlar |
|---|---|---|
| **Dekanlık / Fakülte Sekreterliği** | Fakülte geneli | Panel, öğrenci ekleme ve toplu içe aktarma, toplu birim ataması, aylık dökümde ücret hesabı, plan onayları ve notlu plan düzeltmesi, izin onayı/ret, uyarılar, ilişik kesme, karekod oturumları, günlük devam / imza föyü, raporlar (Excel/CSV), tanımlar, kullanıcılar, denetim kayıtları |
| **Bölüm Başkanı** | Yalnızca kendi bölümü | Bölüm paneli, öğrenciler, danışman atama (toplu), devamsızlık bildirimleri → dekanlığa iletme, görev/değerlendirme izleme, raporlar |
| **Danışman Öğretim Elemanı** | Yalnızca kendisine atanmış öğrenciler | Öğrencilerim, görev atama ve “Tamamlandı / Tamamlanmadı”, değerlendirme notu, devamsızlık bildirimi |
| **Öğrenci** | Yalnızca kendi kaydı | Ana panel, profil (T.C., IBAN), ders programı beyanı, renkli aylık plan takvimi (takvimden “İzin al”), izin talebi, karekod ile devam, görevler, geçmiş kayıtlar |

Kapsam denetimi tek noktadan yapılır: `Services/ErisimServisi.cs`. Kapsam dışı bir kayda erişim 404 döner.

## Çalıştırma (geliştirme)

Gerekenler: **.NET 10 SDK** ve **SQL Server** (Express, Developer veya LocalDB).

1. `appsettings.json` içindeki bağlantıyı kendi sunucunuza göre düzenleyin. LocalDB için:
   ```
   Server=(localdb)\\MSSQLLocalDB;Database=SelcukIskurDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true
   ```
2. Proje klasöründe:
   ```bash
   dotnet restore
   dotnet run
   ```
3. İlk açılışta veritabanı **otomatik oluşturulur** (Türkçe sıralama: `Turkish_CI_AS`), resmî tatiller, sistem ayarları ve sentetik örnek veriler yüklenir.

> Eski projenin veritabanı (`IskurOtomasyonDb`) ile karışmaması için yeni ad `SelcukIskurDb` kullanılır.

### Tanıtım hesapları (örnek veri)

| Rol | Kullanıcı adı | Şifre |
|---|---|---|
| Dekanlık | `dekanlik` | `Iskur.2026!` |
| Bölüm Başkanı (Bilgisayar) | `bb.bilgisayar` | `Iskur.2026!` |
| Bölüm Başkanı (Elektrik-Elektronik) | `bb.elektrik` | `Iskur.2026!` |
| Danışman | `danisman1`, `danisman2`, `danisman3` | `Iskur.2026!` |
| Öğrenci | `203301001` … `203301008` | `Ogrenci.2026!` |
| İlk kayıt denemesi | Öğrenci no `203301099`, soyad `Kılıç` | (siz belirlersiniz) |

Örnek kişiler gerçek değildir; T.C. ve IBAN numaraları yalnızca doğrulama algoritmasından geçen uydurma değerlerdir.

### Telefondan deneme (aynı Wi-Fi)

`dotnet run --launch-profile telefondan-test` ile uygulama `http://0.0.0.0:5180` adresinde açılır. Telefonda `http://BILGISAYAR-IP:5180` yazın (Windows Güvenlik Duvarı’nda 5180 portuna izin verin). Karekod ekranını bilgisayarda açıp telefon kamerasıyla okuttuğunuzda devam kaydı oluşur.

## Karekod nasıl çalışır?

1. Dekanlık veya bölüm başkanı **Karekod Oturumları** ekranında tarih/saat aralığı (ve isteğe bağlı birim) ile oturum açar, **Ekranı Aç** ile tam ekran gösterir.
2. Kod, oturuma özel gizli anahtarla **HMAC-SHA256** üzerinden her 30 saniyede yeniden üretilir; veritabanına yazılmaz. Kopyalanan kod en geç bir sonraki periyotta geçersiz olur.
3. Karekod, `/Yoklama/Okut?o=…&k=…` adresini taşır; öğrenci telefon kamerasıyla okutur, oturum açıksa “Devamımı Kaydet” der. Kamera kullanılamıyorsa 6 haneli kod elle girilebilir.
4. Sunucu; aktif katılımı, bugünün **gönderilmiş planda** olmasını, onaylı izni, birim eşleşmesini, kodun süresini ve **aynı gün ikinci kaydı** denetler.
5. Hatalı kayıtlar yetkili tarafından **gerekçeyle** düzeltilir; eski/yeni değer ve işlemi yapan kişi `DevamDuzeltmeleri` tablosunda saklanır.

QR çizimi için tarayıcıya gömülü MIT lisanslı kütüphane kullanılır (`wwwroot/js/qrcode.js`); internet bağlantısı gerekmez.

## Canlıya alma (IIS)

1. Sunucuya **ASP.NET Core 10 Hosting Bundle** ve SQL Server kurulu olmalı.
2. `appsettings.Production.json` dosyasında bağlantı dizesini girin. Uygulamanın kullandığı SQL kullanıcısının ilk çalıştırmada veritabanı oluşturabilmesi için `dbcreator` yetkisi olmalı (veya veritabanını önceden boş oluşturup `db_owner` verin).
3. Yayın paketi:
   ```bash
   dotnet publish -c Release -o ./yayin
   ```
4. IIS’te yeni site → fiziksel yol `yayin` klasörü; Uygulama Havuzu “.NET CLR sürümü: **Yönetilen kod yok**”.
5. `yayin/App_Data` klasörüne uygulama havuzu kimliğine **yazma izni** verin (izin belgeleri burada, web kökünün dışında saklanır).
6. HTTPS bağlaması ekleyin (üretimde HTTP otomatik HTTPS’e yönlenir).
7. İlk girişten sonra **tüm tanıtım şifrelerini değiştirin**; gerçek verilere geçerken `Uygulama:OrnekVeriYukle` değerini `false` yapıp boş bir veritabanıyla başlayın.

### Yedekleme

```sql
BACKUP DATABASE SelcukIskurDb TO DISK = N'D:\Yedek\SelcukIskurDb.bak' WITH COMPRESSION, CHECKSUM, INIT;
-- Geri yükleme testi:
RESTORE VERIFYONLY FROM DISK = N'D:\Yedek\SelcukIskurDb.bak';
```
SQL Server Agent ile günlük çalıştırılması önerilir.

### Migration ile devam etmek isterseniz

Uygulama, projede migration yoksa `EnsureCreated`, varsa `Migrate` kullanır. Şemayı migration ile yönetmek için (boş veritabanında):
```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add IlkSurum
dotnet ef database update
```

## Proje yapısı

```
Controllers/   Hesap, Panel, Ogrenci, Yoklama, Dekanlik, Tanimlar, Bolum, Danisman, Kayit, Devam, Rapor (+Bildirim, Belge)
Data/          AppDbContext (Türkçe tablo adları, benzersizlik indeksleri), SeedVeri
Models/        Varliklar (tablolar), Sabitler (roller, durumlar), GorunumModelleri
Services/      ErisimServisi (rol kapsamı), PlanServisi (takvim kuralları), IzinServisi, DevamServisi + KarekodServisi,
               HesapServisi (gün/saat/izin/devamsızlık), RaporServisi + DisaAktarim (xlsx/csv), Denetim, Bildirim, Ayar
Views/         Razor görünümleri, Shared/_Layout (sol menü), _Takvim (renkli plan takvimi)
wwwroot/       css/site.css (Selçuk teması, sol menü), js/site.js (menü), js/takvim.js, js/qrcode.js
```

## Parametrik kurallar (Tanımlar → Sistem Ayarları)

Varsayılan izin hakkı (10 gün), izin uyarı eşiği, sağlık raporunun hakdan düşüp düşmeyeceği, devamsızlık sınırı ve uyarı eşiği, haftalık en az/en fazla gün (1/3), tam/yarım gün dakikası, plan kilit günü ve karekod yenilenme süresi kod değiştirmeden güncellenir. Sistem uyarı üretir; ilişik kesme gibi nihai idari kararı yetkili kullanıcı verir.

## Belgeler

- `VERITABANI.md`: tablolar, alanlar, PK/FK ve ilişki diyagramı
- `TEST_SENARYOLARI.md`: hatalı giriş, yetki, plan sınırları, izin, karekod ve rapor testleri
- `KULLANIM_KILAVUZU.md`: rol bazlı kullanım kılavuzu
- `INCELEME_RAPORU.md`: eski projenin incelemesi ve gereksinim karşılama tablosu
