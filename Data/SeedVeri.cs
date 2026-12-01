using IskurOtomasyon.Models;
using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Data;

/// <summary>
/// İlk çalıştırmada temel tanımları ve (isteğe bağlı) SENTETİK örnek verileri yükler.
/// Örnek kişiler gerçek değildir; T.C. ve IBAN değerleri yalnızca algoritma kontrolünden geçen uydurma numaralardır.
/// </summary>
public static class SeedVeri
{
    public const string OrnekPersonelSifresi = "Iskur.2026!";
    public const string OrnekOgrenciSifresi = "Ogrenci.2026!";

    public static async Task YukleAsync(AppDbContext db, bool ornekVeri)
    {
        // 1) Sistem ayarları (eksik olanlar eklenir)
        var mevcutAyarlar = await db.SistemAyarlari.Select(a => a.Anahtar).ToListAsync();
        foreach (var (anahtar, deger, aciklama) in AyarAnahtar.Varsayilanlar)
            if (!mevcutAyarlar.Contains(anahtar))
                db.SistemAyarlari.Add(new SistemAyari { Anahtar = anahtar, Deger = deger, Aciklama = aciklama });

        // 2) Resmî tatiller
        var mevcutTatiller = await db.ResmiTatiller.Select(t => t.Tarih).ToListAsync();
        foreach (var (tarih, ad, yarim) in ResmiTatiller())
            if (!mevcutTatiller.Contains(tarih))
                db.ResmiTatiller.Add(new ResmiTatil { Tarih = tarih, Ad = ad, YarimGun = yarim });
        await db.SaveChangesAsync();

        if (await db.Kullanicilar.AnyAsync()) return;

        var hasher = new PasswordHasher<Kullanici>();
        Kullanici Kul(string kAdi, string ad, string? unvan, Rol rol, Bolum? bolum, string sifre)
        {
            var k = new Kullanici
            {
                KullaniciAdi = kAdi, AdSoyad = ad, Unvan = unvan, Rol = rol, Bolum = bolum,
                Eposta = rol == Rol.Ogrenci ? null : kAdi + "@selcuk.edu.tr", Aktif = true
            };
            k.SifreHash = hasher.HashPassword(k, sifre);
            db.Kullanicilar.Add(k);
            return k;
        }

        // Ana yönetici hesabı her durumda oluşturulur
        var dekanlik = Kul("dekanlik", "Fakülte Sekreterliği", null, Rol.Dekanlik, null, OrnekPersonelSifresi);
        dekanlik.SifreDegistirmeli = !ornekVeri;

        // Bölümler
        var bm = new Bolum { Kod = "BM", Ad = "Bilgisayar Mühendisliği" };
        var eem = new Bolum { Kod = "EEM", Ad = "Elektrik-Elektronik Mühendisliği" };
        var mm = new Bolum { Kod = "MM", Ad = "Makine Mühendisliği" };
        var mek = new Bolum { Kod = "MEK", Ad = "Mekatronik Mühendisliği" };
        var mmm = new Bolum { Kod = "MMM", Ad = "Metalurji ve Malzeme Mühendisliği" };
        db.Bolumler.AddRange(bm, eem, mm, mek, mmm);

        // Çalışma birimleri
        var bDekanlik = new Birim { Kod = "DEK", Ad = "Dekanlık", Konum = "Teknoloji Fakültesi Dekanlık Binası" };
        var bBilgiIslem = new Birim { Kod = "BIM", Ad = "Bilgi İşlem", Konum = "Fakülte Bilgi İşlem Ofisi" };
        var bDijital = new Birim { Kod = "DDO", Ad = "Dijital Dönüşüm Ofisi", Konum = "Fakülte binası" };
        var bAtolye = new Birim { Kod = "MTA", Ad = "Milli Teknoloji Atölyesi", Konum = "Atölye binası" };
        var bYayin = new Birim { Kod = "BYK", Ad = "Bilimsel Yayınlar", Konum = "Fakülte binası" };
        var bBmLab = new Birim { Kod = "BM-LAB", Ad = "Bilgisayar Müh. Bölümü / Laboratuvar", Konum = "Bilgisayar Müh. Bölümü", Bolum = bm };
        var bEemBol = new Birim { Kod = "EEM-BOL", Ad = "Elektrik Elektronik Müh. Bölümü", Konum = "EEM Bölümü", Bolum = eem };
        var bMmBol = new Birim { Kod = "MM-BOL", Ad = "Makine Müh. Bölümü", Konum = "Makine Müh. Bölümü", Bolum = mm };
        db.Birimler.AddRange(bDekanlik, bBilgiIslem, bDijital, bAtolye, bYayin, bBmLab, bEemBol, bMmBol);

        var bugun = Saat.Bugun;
        var donemBas = new DateTime(bugun.Year, bugun.Month, 1).AddMonths(-1);
        var donem = new ProgramDonemi
        {
            Ad = $"{donemBas.Year}-{donemBas.Year + 1} İŞKUR Gençlik Programı",
            BaslangicTarihi = donemBas,
            BitisTarihi = donemBas.AddMonths(9).AddDays(-1),
            Aktif = true
        };
        db.ProgramDonemleri.Add(donem);
        await db.SaveChangesAsync();

        if (!ornekVeri) return;

        // ---------------- SENTETİK ÖRNEK VERİ ----------------
        var rnd = new Random(2026);
        var oncekiDonem = new ProgramDonemi
        {
            Ad = $"{donemBas.Year - 1}-{donemBas.Year} İŞKUR Gençlik Programı",
            BaslangicTarihi = donemBas.AddYears(-1),
            BitisTarihi = donemBas.AddYears(-1).AddMonths(8).AddDays(-1),
            Aktif = false
        };
        db.ProgramDonemleri.Add(oncekiDonem);

        db.SinavDonemleri.Add(new SinavDonemi { Ad = "Güz Yarıyılı Ara Sınavları", BaslangicTarihi = new DateTime(2026, 11, 16), BitisTarihi = new DateTime(2026, 11, 22) });
        db.SinavDonemleri.Add(new SinavDonemi { Ad = "Güz Yarıyılı Final Sınavları", BaslangicTarihi = new DateTime(2027, 1, 4), BitisTarihi = new DateTime(2027, 1, 17) });

        var bbBm = Kul("bb.bilgisayar", "Mehmet Kaya", "Prof. Dr.", Rol.BolumBaskani, bm, OrnekPersonelSifresi);
        var bbEem = Kul("bb.elektrik", "Zeynep Arslan", "Prof. Dr.", Rol.BolumBaskani, eem, OrnekPersonelSifresi);
        var dan1 = Kul("danisman1", "Elif Demir", "Dr. Öğr. Üyesi", Rol.Danisman, bm, OrnekPersonelSifresi);
        var dan2 = Kul("danisman2", "Ahmet Çelik", "Öğr. Gör.", Rol.Danisman, bm, OrnekPersonelSifresi);
        var dan3 = Kul("danisman3", "Fatma Şahin", "Doç. Dr.", Rol.Danisman, eem, OrnekPersonelSifresi);
        await db.SaveChangesAsync();

        var ogrenciTanimlari = new (string No, string Ad, string Soyad, Bolum Bolum, Birim? Birim, Kullanici? Danisman, int[] Gunler, int Profil)[]
        {
            ("203301001", "Ali", "Yıldız", bm, bBilgiIslem, dan1, new[] { 1, 3, 5 }, 0),
            ("203301002", "Ayşe", "Koç", bm, bBmLab, dan1, new[] { 2, 4 }, 1),
            ("203301003", "Mustafa", "Aydın", bm, bDijital, dan2, new[] { 1, 4 }, 2),
            ("203301004", "Zehra", "Öztürk", bm, bDekanlik, dan2, new[] { 2, 3, 5 }, 0),
            ("203301005", "Emre", "Polat", eem, bEemBol, dan3, new[] { 1, 2, 4 }, 0),
            ("203301006", "Büşra", "Kurt", eem, bAtolye, dan3, new[] { 3, 5 }, 3),
            ("203301007", "Yusuf", "Erdem", mm, bMmBol, null, new[] { 2, 4 }, 0),
            ("203301008", "Merve", "Güneş", bm, null, null, new[] { 1, 3 }, 0),
        };

        var tatiller = await db.ResmiTatiller.AsNoTracking().ToListAsync();
        var oncekiAy = donemBas;
        var buAy = new DateTime(bugun.Year, bugun.Month, 1);
        int sira = 0;

        foreach (var t in ogrenciTanimlari)
        {
            sira++;
            var kul = Kul(t.No, t.Ad + " " + t.Soyad, null, Rol.Ogrenci, null, OrnekOgrenciSifresi);
            var ogr = new Ogrenci
            {
                Kullanici = kul,
                OgrenciNo = t.No,
                Ad = t.Ad,
                Soyad = t.Soyad,
                Bolum = t.Bolum,
                TcKimlikNo = SentetikTc(rnd),
                Iban = SentetikIban(rnd),
                Eposta = t.No + "@ogr.selcuk.edu.tr",
                Telefon = "0555" + rnd.Next(1000000, 9999999),
                ProfilTamam = true
            };
            db.Ogrenciler.Add(ogr);

            var kat = new Katilim
            {
                Ogrenci = ogr,
                Donem = donem,
                KayitYili = donemBas.Year,
                BaslangicTarihi = donemBas,
                BitisTarihi = donem.BitisTarihi,
                Durum = KatilimDurumu.Aktif,
                IzinHakki = t.Profil == 3 ? 6 : 10
            };
            db.Katilimlar.Add(kat);
            await db.SaveChangesAsync();

            if (t.Birim != null)
                db.BirimAtamalari.Add(new BirimAtama { KatilimId = kat.Id, BirimId = t.Birim.Id, BaslangicTarihi = donemBas, AtayanId = dekanlik.Id, Aciklama = "Yerleştirme listesinden" });
            if (t.Danisman != null)
                db.DanismanAtamalari.Add(new DanismanAtama { KatilimId = kat.Id, DanismanId = t.Danisman.Id, BaslangicTarihi = donemBas, AtayanId = t.Bolum == bm ? bbBm.Id : (t.Bolum == eem ? bbEem.Id : dekanlik.Id) });

            // Ders beyanı (çalışılan günlerle çakışmayacak şekilde)
            foreach (var hg in new[] { 1, 2, 3, 4, 5 }.Where(g => !t.Gunler.Contains(g)).Take(2))
                db.DersBeyanlari.Add(new DersBeyani { KatilimId = kat.Id, HaftaGunu = hg, Dilim = Dilim.TamGun, DersAdi = "Bölüm dersleri" });
            if (t.Gunler.Length > 0)
                db.DersBeyanlari.Add(new DersBeyani { KatilimId = kat.Id, HaftaGunu = t.Gunler[0], Dilim = Dilim.OgledenSonra, DersAdi = "Seçmeli ders" });

            // Planlar: geçen ay onaylı, bu ay gönderilmiş/onaylı
            foreach (var ayBas in new[] { oncekiAy, buAy }.Distinct())
            {
                var plan = new AylikPlan
                {
                    KatilimId = kat.Id,
                    Yil = ayBas.Year,
                    Ay = ayBas.Month,
                    Durum = ayBas < buAy || sira % 3 != 0 ? PlanDurumu.Onaylandi : PlanDurumu.Gonderildi,
                    OlusturmaZamani = ayBas.AddDays(-5),
                    SonDegisiklikZamani = ayBas.AddDays(-3),
                    GonderimZamani = ayBas.AddDays(-3),
                    OgrenciNotu = "Ders programıma uygun günleri seçtim."
                };
                if (plan.Durum == PlanDurumu.Onaylandi) { plan.OnayZamani = ayBas.AddDays(-1); plan.OnaylayanId = dekanlik.Id; }
                var aySon = ayBas.AddMonths(1).AddDays(-1);
                for (var g = ayBas; g <= aySon; g = g.AddDays(1))
                {
                    if (Saat.HaftaSonu(g)) continue;
                    var tatil = tatiller.FirstOrDefault(x => x.Tarih.Date == g);
                    if (tatil != null && !tatil.YarimGun) continue;
                    int hg = Saat.HaftaGunu(g);
                    if (!t.Gunler.Contains(hg)) continue;
                    var dilim = tatil != null ? Dilim.Sabah : (hg == t.Gunler[0] ? Dilim.Sabah : Dilim.TamGun);
                    plan.Gunler.Add(new PlanGunu { Tarih = g, Dilim = dilim, PlanlananDakika = dilim == Dilim.TamGun ? 480 : 240 });
                }
                db.AylikPlanlar.Add(plan);
                await db.SaveChangesAsync();
                db.PlanGecmisleri.Add(new PlanGecmisi { PlanId = plan.Id, Surum = 1, Islem = "Gönderildi", GunlerOzeti = PlanServisi.GunlerOzeti(plan.Gunler), KullaniciId = kul.Id, Zaman = plan.GonderimZamani!.Value });
                if (plan.Durum == PlanDurumu.Onaylandi)
                    db.PlanGecmisleri.Add(new PlanGecmisi { PlanId = plan.Id, Surum = 1, Islem = "Onaylandı", KullaniciId = dekanlik.Id, Zaman = plan.OnayZamani!.Value });

                // Geçmiş günler için devam kayıtları
                foreach (var pg in plan.Gunler.Where(x => x.Tarih < bugun))
                {
                    bool gelmedi = t.Profil == 2 ? rnd.Next(100) < 45 : rnd.Next(100) < 6;
                    if (gelmedi) continue;
                    db.DevamKayitlari.Add(new DevamKaydi
                    {
                        KatilimId = kat.Id,
                        Tarih = pg.Tarih,
                        Durum = DevamDurumu.Geldi,
                        Kaynak = t.Birim == bAtolye ? DevamKaynagi.ImzaFoyu : DevamKaynagi.Karekod,
                        OkutmaZamani = pg.Tarih.AddHours(8).AddMinutes(30 + rnd.Next(25)),
                        GerceklesenDakika = pg.PlanlananDakika,
                        KaydedenId = kul.Id,
                        KayitZamani = pg.Tarih.AddHours(8).AddMinutes(40)
                    });
                }
            }
            await db.SaveChangesAsync();

            // İzin örnekleri
            if (t.Profil is 1 or 3)
            {
                var izinGunleri = await db.PlanGunleri.Where(g => g.Plan.KatilimId == kat.Id && g.Tarih < bugun)
                    .OrderBy(g => g.Tarih).Take(t.Profil == 3 ? 5 : 2).ToListAsync();
                foreach (var ig in izinGunleri)
                {
                    var mevcutDevam = await db.DevamKayitlari.FirstOrDefaultAsync(d => d.KatilimId == kat.Id && d.Tarih == ig.Tarih);
                    if (mevcutDevam != null) db.DevamKayitlari.Remove(mevcutDevam);
                    decimal gun = ig.Dilim == Dilim.TamGun ? 1 : 0.5m;
                    var talep = new IzinTalebi
                    {
                        KatilimId = kat.Id, BaslangicTarihi = ig.Tarih, BitisTarihi = ig.Tarih, Tur = IzinTuru.Mazeret,
                        Gerekce = "Ailevi mazeret", GunSayisi = gun, SaatKarsiligiDakika = ig.PlanlananDakika, KotadanDuser = true,
                        BasvuruTarihi = ig.Tarih.AddDays(-3), Durum = IzinDurumu.Onaylandi, KararVerenId = dekanlik.Id,
                        KararTarihi = ig.Tarih.AddDays(-2), KararNotu = "Uygundur."
                    };
                    db.IzinTalepleri.Add(talep);
                    await db.SaveChangesAsync();
                    db.IzinHareketleri.Add(new IzinHareketi { KatilimId = kat.Id, IzinTalebiId = talep.Id, Tur = IzinHareketTuru.Kullanim, Gun = gun, Aciklama = "Mazeret izni", KullaniciId = dekanlik.Id, Zaman = talep.KararTarihi!.Value });
                }
            }
            if (t.Profil == 3)
                db.IzinHareketleri.Add(new IzinHareketi { KatilimId = kat.Id, Tur = IzinHareketTuru.KotaDegisikligi, Gun = 0, EskiKota = 10, YeniKota = 6, Aciklama = "Program süresine göre orantılı hak", KullaniciId = dekanlik.Id, Zaman = donemBas.AddDays(2) });

            if (sira == 4)
            {
                var ileri = await db.PlanGunleri.Where(g => g.Plan.KatilimId == kat.Id && g.Tarih > bugun).OrderBy(g => g.Tarih).FirstOrDefaultAsync();
                if (ileri != null)
                    db.IzinTalepleri.Add(new IzinTalebi
                    {
                        KatilimId = kat.Id, BaslangicTarihi = ileri.Tarih, BitisTarihi = ileri.Tarih, Tur = IzinTuru.Mazeret,
                        Gerekce = "Hastane randevusu", Aciklama = "Randevu belgesi sonradan iletilecek.",
                        GunSayisi = ileri.Dilim == Dilim.TamGun ? 1 : 0.5m, SaatKarsiligiDakika = ileri.PlanlananDakika,
                        KotadanDuser = true, BasvuruTarihi = Saat.Simdi.AddHours(-5), Durum = IzinDurumu.Bekliyor
                    });
            }

            // Görevler ve notlar
            if (t.Danisman != null)
            {
                var g1 = new Gorev { KatilimId = kat.Id, DanismanId = t.Danisman.Id, Baslik = "Birim envanter listesinin güncellenmesi", Aciklama = "Birimdeki cihazların seri numaralarını tabloya işleyin.", AtanmaTarihi = donemBas.AddDays(10), HedefTarih = donemBas.AddDays(24), Durum = GorevDurumu.Tamamlandi, DurumTarihi = donemBas.AddDays(22) };
                var g2 = new Gorev { KatilimId = kat.Id, DanismanId = t.Danisman.Id, Baslik = "Laboratuvar kullanım kılavuzu taslağı", Aciklama = "Öğrenciler için 2 sayfalık kılavuz hazırlayın.", AtanmaTarihi = buAy.AddDays(1), HedefTarih = buAy.AddDays(20), Durum = GorevDurumu.Atandi };
                db.Gorevler.AddRange(g1, g2);
                await db.SaveChangesAsync();
                db.GorevGecmisleri.Add(new GorevGecmisi { GorevId = g1.Id, YeniDurum = GorevDurumu.Atandi, KullaniciId = t.Danisman.Id, Zaman = donemBas.AddDays(10), Not = "Görev atandı." });
                db.GorevGecmisleri.Add(new GorevGecmisi { GorevId = g1.Id, EskiDurum = GorevDurumu.Atandi, YeniDurum = GorevDurumu.Tamamlandi, KullaniciId = t.Danisman.Id, Zaman = donemBas.AddDays(22), Not = "Eksiksiz tamamlandı." });
                db.GorevGecmisleri.Add(new GorevGecmisi { GorevId = g2.Id, YeniDurum = GorevDurumu.Atandi, KullaniciId = t.Danisman.Id, Zaman = buAy.AddDays(1), Not = "Görev atandı." });
                db.DanismanNotlari.Add(new DanismanNotu { KatilimId = kat.Id, YazanId = t.Danisman.Id, Not = "Göreve zamanında geliyor, sorumluluk sahibi.", Zaman = donemBas.AddDays(15) });
                if (t.Profil == 2)
                    db.DevamsizlikBildirimleri.Add(new DevamsizlikBildirimi { KatilimId = kat.Id, Tarih = bugun.AddDays(-3), Aciklama = "Planlı gününde birime gelmedi, haber vermedi.", BildirenId = t.Danisman.Id, BildirimZamani = Saat.Simdi.AddDays(-2), Durum = BildirimDurumu.Yeni });
            }
            await db.SaveChangesAsync();
        }

        // Ön kaydı yapılmış, henüz hesabı olmayan öğrenci (İlk Kayıt ekranını göstermek için)
        var onKayit = new Ogrenci { OgrenciNo = "203301099", Ad = "Deniz", Soyad = "Kılıç", Bolum = bm, ProfilTamam = false };
        db.Ogrenciler.Add(onKayit);
        db.Katilimlar.Add(new Katilim { Ogrenci = onKayit, Donem = donem, KayitYili = donemBas.Year, BaslangicTarihi = buAy, BitisTarihi = donem.BitisTarihi, IzinHakki = 10 });

        // Geçmiş dönemden tamamlanmış katılım (geçmiş kayıtların korunması örneği)
        var ilk = await db.Ogrenciler.FirstAsync(o => o.OgrenciNo == "203301001");
        db.Katilimlar.Add(new Katilim
        {
            OgrenciId = ilk.Id, Donem = oncekiDonem, KayitYili = oncekiDonem.BaslangicTarihi.Year,
            BaslangicTarihi = oncekiDonem.BaslangicTarihi, BitisTarihi = oncekiDonem.BitisTarihi,
            Durum = KatilimDurumu.Tamamlandi, DurumGerekcesi = "Program süresi tamamlandı", DurumTarihi = oncekiDonem.BitisTarihi, IzinHakki = 10
        });

        db.KarekodOturumlari.Add(new KarekodOturumu
        {
            Ad = "Teknoloji Fakültesi Giriş Ekranı",
            BaslangicZamani = bugun.AddHours(7),
            BitisZamani = bugun.AddHours(23).AddMinutes(59),
            GizliAnahtar = KarekodServisi.YeniAnahtar(),
            OlusturanId = dekanlik.Id
        });

        db.Bildirimler.Add(new Bildirim { AliciId = dekanlik.Id, Baslik = "Sisteme hoş geldiniz", Mesaj = "Örnek veriler yüklendi. Tanımlar menüsünden dönem, bölüm ve birimleri düzenleyebilirsiniz.", Baglanti = "/Tanimlar/Donemler", Zaman = Saat.Simdi });
        await db.SaveChangesAsync();
    }

    private static string SentetikTc(Random r)
    {
        while (true)
        {
            var d = new int[11];
            d[0] = r.Next(1, 10);
            for (int i = 1; i < 9; i++) d[i] = r.Next(0, 10);
            int tek = d[0] + d[2] + d[4] + d[6] + d[8];
            int cift = d[1] + d[3] + d[5] + d[7];
            d[9] = ((tek * 7 - cift) % 10 + 10) % 10;
            d[10] = d.Take(10).Sum() % 10;
            var tc = string.Concat(d);
            if (Dogrulama.TcGecerliMi(tc)) return tc;
        }
    }

    private static string SentetikIban(Random r)
    {
        var bban = "00061" + "0" + string.Concat(Enumerable.Range(0, 16).Select(_ => r.Next(0, 10)));
        // TR → 29 27, kontrol basamakları 00 ile MOD-97
        var sayi = bban + "292700";
        int kalan = 0;
        foreach (char c in sayi) kalan = (kalan * 10 + (c - '0')) % 97;
        int kontrol = 98 - kalan;
        return "TR" + kontrol.ToString("00") + bban;
    }

    /// <summary>2026–2027 resmî tatilleri. Dini bayram tarihleri Tanımlar ekranından kontrol edilmelidir.</summary>
    private static IEnumerable<(DateTime, string, bool)> ResmiTatiller()
    {
        yield return (new DateTime(2026, 1, 1), "Yılbaşı", false);
        yield return (new DateTime(2026, 3, 19), "Ramazan Bayramı Arifesi", true);
        yield return (new DateTime(2026, 3, 20), "Ramazan Bayramı 1. Gün", false);
        yield return (new DateTime(2026, 3, 21), "Ramazan Bayramı 2. Gün", false);
        yield return (new DateTime(2026, 3, 22), "Ramazan Bayramı 3. Gün", false);
        yield return (new DateTime(2026, 4, 23), "Ulusal Egemenlik ve Çocuk Bayramı", false);
        yield return (new DateTime(2026, 5, 1), "Emek ve Dayanışma Günü", false);
        yield return (new DateTime(2026, 5, 19), "Atatürk'ü Anma, Gençlik ve Spor Bayramı", false);
        yield return (new DateTime(2026, 5, 26), "Kurban Bayramı Arifesi", true);
        yield return (new DateTime(2026, 5, 27), "Kurban Bayramı 1. Gün", false);
        yield return (new DateTime(2026, 5, 28), "Kurban Bayramı 2. Gün", false);
        yield return (new DateTime(2026, 5, 29), "Kurban Bayramı 3. Gün", false);
        yield return (new DateTime(2026, 5, 30), "Kurban Bayramı 4. Gün", false);
        yield return (new DateTime(2026, 7, 15), "Demokrasi ve Millî Birlik Günü", false);
        yield return (new DateTime(2026, 8, 30), "Zafer Bayramı", false);
        yield return (new DateTime(2026, 10, 28), "Cumhuriyet Bayramı Arifesi", true);
        yield return (new DateTime(2026, 10, 29), "Cumhuriyet Bayramı", false);
        yield return (new DateTime(2027, 1, 1), "Yılbaşı", false);
        yield return (new DateTime(2027, 3, 8), "Ramazan Bayramı Arifesi", true);
        yield return (new DateTime(2027, 3, 9), "Ramazan Bayramı 1. Gün", false);
        yield return (new DateTime(2027, 3, 10), "Ramazan Bayramı 2. Gün", false);
        yield return (new DateTime(2027, 3, 11), "Ramazan Bayramı 3. Gün", false);
        yield return (new DateTime(2027, 4, 23), "Ulusal Egemenlik ve Çocuk Bayramı", false);
        yield return (new DateTime(2027, 5, 1), "Emek ve Dayanışma Günü", false);
        yield return (new DateTime(2027, 5, 15), "Kurban Bayramı Arifesi", true);
        yield return (new DateTime(2027, 5, 16), "Kurban Bayramı 1. Gün", false);
        yield return (new DateTime(2027, 5, 17), "Kurban Bayramı 2. Gün", false);
        yield return (new DateTime(2027, 5, 18), "Kurban Bayramı 3. Gün", false);
        yield return (new DateTime(2027, 5, 19), "Kurban Bayramı 4. Gün / Gençlik ve Spor Bayramı", false);
        yield return (new DateTime(2027, 7, 15), "Demokrasi ve Millî Birlik Günü", false);
        yield return (new DateTime(2027, 8, 30), "Zafer Bayramı", false);
        yield return (new DateTime(2027, 10, 28), "Cumhuriyet Bayramı Arifesi", true);
        yield return (new DateTime(2027, 10, 29), "Cumhuriyet Bayramı", false);
    }
}
