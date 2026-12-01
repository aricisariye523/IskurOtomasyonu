# Test Senaryoları

Gereksinim dokümanının 12. bölümündeki başlıklara göre hazırlanmıştır: hatalı veri girişi, yetkisiz erişim, çalışma günü sınırları, izin hesaplamaları, karekod geçerliliği ve raporların doğruluğu. Testler örnek verilerle (README'deki tanıtım hesapları) elle uygulanır. “Sonuç” sütunu test sırasında doldurulur.

## 1. Hatalı veri girişi

| No | Adımlar | Beklenen sonuç | Sonuç |
|---|---|---|---|
| H1 | Öğrenci profilinde T.C. kimlik no olarak `12345678901` girip kaydet | “Geçerli bir T.C. kimlik numarası girin” hatası, kayıt yapılmaz | |
| H2 | IBAN olarak `TR12 3456` gir | “Geçerli bir TR IBAN girin” hatası | |
| H3 | Telefon alanına 7 haneli numara gir | “10 veya 11 haneli olmalıdır” hatası | |
| H4 | Başka bir öğrencinin T.C. numarasını profiline gir | “Bu T.C. kimlik numarası başka bir kayıtta kullanılıyor” | |
| H5 | Dekanlık → Öğrenci Ekle: aynı öğrenci no + aynı dönemle ikinci kez ekle | “Mükerrer kayıt engellendi” mesajı | |
| H6 | Toplu içe aktarmada olmayan bölüm kodu (`XYZ`) yaz, Önizle | Satır “Bölüm bulunamadı” ile kırmızı, aktarılmaz | |
| H7 | İzin talebinde bitiş tarihini başlangıçtan önce seç | “Bitiş tarihi başlangıç tarihinden önce olamaz” | |
| H8 | İzin belgesi olarak `.exe` dosyası yükle | “Belge yalnızca PDF, JPG veya PNG olabilir” | |
| H9 | Giriş ekranında 5 kez yanlış şifre gir | Hesap 15 dakika kilitlenir, denetim kaydına “GirisBasarisiz” düşer | |
| H10 | İlk Kayıt ekranında programa ekli olmayan öğrenci no gir | “Programa kabul edilmiş öğrenci kaydı bulunamadı” | |

## 2. Yetkisiz erişim

| No | Adımlar | Beklenen sonuç | Sonuç |
|---|---|---|---|
| Y1 | Oturum açmadan `/Dekanlik/Index` adresine git | Giriş sayfasına yönlendirilir | |
| Y2 | Öğrenci (`203301001`) ile `/Dekanlik/Izinler` adresine git | “Bu sayfaya erişim yetkiniz yok” | |
| Y3 | Öğrenci ile `/Kayit/Detay/2` (başka öğrenci) adresine git | Erişim engellenir | |
| Y4 | Bölüm başkanı (`bb.bilgisayar`) ile EEM öğrencisinin detay adresini aç | 404 “kayıt bulunamadı / yetki kapsamınızda değil” | |
| Y5 | Danışman (`danisman1`) ile kendisine atanmamış öğrencinin detayını aç | 404 | |
| Y6 | Bölüm başkanı ile öğrenci detayına gir | T.C. ve IBAN maskeli (`*********12`) görünür | |
| Y7 | Dekanlık ile öğrenci detayına gir | T.C./IBAN açık görünür, Denetim Kayıtları'nda “HassasVeriGoruntulendi” oluşur | |
| Y8 | Öğrenci ile başkasının izin belgesi adresini (`/Belge/Izin/{id}`) aç | 404 | |
| Y10 | Bölüm başkanı ile `/Dekanlik/Atamalar` adresine git | Erişim engellenir (birimi yalnızca Fakülte Sekreterliği atar) | |
| Y11 | Dekanlık → Birim Atama: “Birimi olmayanlar”, 2 öğrenci seç, birim ata | Atama yapılır, öğrenci profilinde birim görünür | |
| Y12 | Bölüm başkanı → Danışman Atamaları: 2 öğrenci seç, danışman ata | Atama yapılır; başka bölümün danışmanı seçilemez; dekanlık danışman formunu görmez | |
| Y9 | Veritabanında `Kullanicilar.SifreHash` sütununa bak | Şifre açık metin değil, özet değer | |

## 3. Çalışma günü sınırları

| No | Adımlar | Beklenen sonuç | Sonuç |
|---|---|---|---|
| P1 | Öğrenci planında bir haftada 4 gün seç, Onaya Gönder | “haftada en fazla 3 gün” hatası, plan kaydedilmez | |
| P2 | Tam bir haftada hiç gün seçmeden gönder | “haftada en az 1 gün” hatası | |
| P3 | Vize haftasında hiç gün seçmeden gönder | Hata yok (sınav istisnası) | |
| P4 | Resmî tatil günü | Gün kırmızı, seçim kutusu yok | |
| P5 | Arife (yarım gün tatil) | Yalnızca “Öğleden önce” seçilebilir | |
| P6 | Ders programında Pazartesi ÖÖ işaretle; Pazartesi “Tam gün” seç, açıklama yazma | Gün sarı olur, açıklama zorunlu uyarısı; açıklamasız kaydedilmez | |
| P7 | Planı gönder, Dekanlık “Düzeltme İste” | Öğrencide “Düzeltme İstendi” ve yönetici notu görünür | |
| P8 | Dekanlık planı onaylasın | Öğrenci planı değiştiremez, kilit mesajı görünür | |
| P9 | Geçen ayın planını aç | Salt okunur; önceki ay verisi korunmuş | |
| P10 | Dekanlık plan detayında “Planı düzenle” ile gün değiştir | Sürüm artar, geçmişte “Fakülte Sekreterliği düzeltti”, öğrenciye bildirim | |

## 4. İzin hesaplamaları

| No | Adımlar | Beklenen sonuç | Sonuç |
|---|---|---|---|
| I1 | Planlı 1 tam gün için mazeret izni iste | Gün sayısı 1, saat karşılığı 8 | |
| I2 | Planlı yarım gün için izin iste | 0,5 gün, 4 saat | |
| I3 | Plansız bir gün için izin iste | “planınızda gün yok” hatası | |
| I4 | Kalan haktan fazla izin iste | “İzin hakkınız yetersiz” hatası | |
| I5 | Dekanlık izni onaylasın | Kullanılan artar, kalan azalır; İzin Hareketleri'nde “Kullanım” satırı | |
| I6 | Sağlık raporu ile izin onayla (ayar: düşmez) | Kalan hak değişmez, “Sağlık raporu” gününe eklenir | |
| I7 | Ayarlar → Varsayılan izin hakkı 12 yap; yeni öğrenci ekle | Yeni katılımın hakkı 12 | |
| I8 | Öğrenci detayında kotayı 6'ya düşür (gerekçeli) | Eski/yeni değer harekete yazılır; Uyarılar ekranında öğrenci görünür | |
| I9 | Büşra Kurt (`203301006`) ile panele bak | Kalan izin düşük; Dekanlık Uyarılar'da “İzne yakın / hak doldu” | |
| I10 | Onaylı, başlamamış izni Dekanlık iptal etsin | “İade” hareketi oluşur, kalan hak geri gelir | |

## 5. Karekod geçerliliği

| No | Adımlar | Beklenen sonuç | Sonuç |
|---|---|---|---|
| K1 | Dekanlık → Karekod Oturumları → Ekranı Aç | Kod ve QR her 30 sn'de değişir, geri sayım çubuğu işler | |
| K2 | Planlı günü olan öğrenci QR'ı telefonla okutup “Devamımı Kaydet” | “Devam kaydınız alındı”, ekranda sayaç artar | |
| K3 | Aynı öğrenci aynı gün tekrar okutsun | “Bugün için devam kaydınız zaten var” | |
| K4 | 90 saniye önceki kodu elle gir | “Karekod geçersiz veya süresi dolmuş” | |
| K5 | Bugün planı olmayan öğrenci okutsun | “Bugün çalışma planınızda yer almıyor” | |
| K6 | Bugün onaylı izni olan öğrenci okutsun | “Bugün için onaylı izniniz bulunuyor” | |
| K7 | Birime özel oturum aç, başka birimdeki öğrenci okutsun | “Bu karekod … birimi içindir” | |
| K8 | Oturumu kapat, sonra okut | “açık bir karekod oturumu yok” | |
| K9 | Dekanlık öğrenci detayında devam kaydını “Gelmedi” yap, gerekçe yaz | Düzeltme geçmişinde eski/yeni değer, gerekçe, kullanıcı görünür | |

## 6. Raporların doğruluğu

| No | Adımlar | Beklenen sonuç | Sonuç |
|---|---|---|---|
| R1 | Raporlar → Aylık Çalışma Dökümü (bu ay) | Her öğrenci: T.C., ad-soyad, IBAN, bölüm, birim, ay/yıl, planlanan/gerçekleşen gün, saat, izinli gün | |
| R10 | Aylık dökümde 10 gün çalışmış öğrencinin “Ücret (TL)” sütunu | 10 × 1.375 = 13.750,00; tablonun sonunda TOPLAM satırı | |
| R11 | Sistem Ayarları → Günlük ücret 1500 yap, raporu yenile | Ücretler yeni değerle hesaplanır | |
| R2 | R1'deki bir öğrencinin değerlerini detay → Devam sekmesiyle karşılaştır | Sayılar aynı | |
| R3 | Bölüm filtresi seçip Excel indir | Excel'de yalnızca o bölüm; Türkçe karakterler doğru | |
| R4 | Aynı raporu CSV indir, Excel'de aç | Sütunlar `;` ile ayrılmış, Türkçe karakterler doğru | |
| R5 | Bölüm başkanı ile aylık döküm al | Yalnızca kendi bölümü, T.C./IBAN maskeli | |
| R6 | Yıllık rapor, öğrenci seçili | 12 ay satırı + TOPLAM | |
| R7 | “Çalışma saati en az 40” filtresi | 40 saatin altındakiler listede yok | |
| R8 | Danışman bazında görev raporu, “Tamamlanmadı” filtresi | Yalnızca tamamlanmamış görevi olanlar | |
| R9 | Denetim Kayıtları | Her dışa aktarma “RaporDisaAktarildi” olarak görünür | |
