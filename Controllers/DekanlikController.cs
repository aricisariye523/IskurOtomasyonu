using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Controllers;

/// <summary>Dekanlık / Fakülte Sekreterliği: fakülte geneli yönetim, onaylar, uyarılar, ilişik kesme ve denetim.</summary>
[Authorize(Roles = Roller.Dekanlik)]
public class DekanlikController : TemelController
{
    private readonly AppDbContext _db;
    private readonly HesapServisi _hesap;
    private readonly PlanServisi _plan;
    private readonly IzinServisi _izin;
    private readonly AyarServisi _ayar;
    private readonly BildirimServisi _bildirim;
    private readonly DenetimServisi _denetim;
    private readonly ErisimServisi _erisim;

    public DekanlikController(AppDbContext db, HesapServisi hesap, PlanServisi plan, IzinServisi izin, AyarServisi ayar,
        BildirimServisi bildirim, DenetimServisi denetim, ErisimServisi erisim)
    {
        _db = db; _hesap = hesap; _plan = plan; _izin = izin; _ayar = ayar; _bildirim = bildirim; _denetim = denetim; _erisim = erisim;
    }

    // ------------------------------------------------------------------ PANEL
    public async Task<IActionResult> Index()
    {
        var bugun = Saat.Bugun;
        var aktif = _db.Katilimlar.Where(k => k.Durum == KatilimDurumu.Aktif);
        var aktifIds = await aktif.Select(k => k.Id).ToListAsync();
        var ozet = await _hesap.AylikOzetlerAsync(aktifIds, bugun.Year, bugun.Month);

        var bugunPlanli = await _db.PlanGunleri.Where(g => g.Tarih == bugun && aktifIds.Contains(g.Plan.KatilimId)
            && (g.Plan.Durum == PlanDurumu.Gonderildi || g.Plan.Durum == PlanDurumu.Onaylandi || g.Plan.Durum == PlanDurumu.DuzeltmeIstendi)).CountAsync();

        var bolumler = await aktif.Select(k => new { k.Id, Bolum = k.Ogrenci.Bolum.Ad }).ToListAsync();

        var m = new DekanlikPanelModel
        {
            AktifOgrenci = aktifIds.Count,
            ProfilEksik = await aktif.CountAsync(k => !k.Ogrenci.ProfilTamam),
            BirimsizOgrenci = await aktif.CountAsync(k => !k.BirimAtamalari.Any(a => a.BitisTarihi == null)),
            DanismansizOgrenci = await aktif.CountAsync(k => !k.DanismanAtamalari.Any(a => a.BitisTarihi == null)),
            BekleyenIzin = await _db.IzinTalepleri.CountAsync(i => i.Durum == IzinDurumu.Bekliyor),
            OnayBekleyenPlan = await _db.AylikPlanlar.CountAsync(p => p.Durum == PlanDurumu.Gonderildi),
            BugunPlanli = bugunPlanli,
            BugunGelen = await _db.DevamKayitlari.CountAsync(d => d.Tarih == bugun && d.Durum == DevamDurumu.Geldi),
            IletilenBildirim = await _db.DevamsizlikBildirimleri.CountAsync(b => b.Durum == BildirimDurumu.DekanligaIletildi),
            AcikIlisik = await _db.IlisikKesmeKayitlari.CountAsync(i => i.Durum == IlisikDurumu.Inceleniyor),
            Uyarilar = (await _hesap.UyarilarAsync(_db.Katilimlar)).Take(8).ToList(),
            SonIzinler = await _db.IzinTalepleri.AsNoTracking().Include(i => i.Katilim).ThenInclude(k => k.Ogrenci)
                .Where(i => i.Durum == IzinDurumu.Bekliyor).OrderBy(i => i.BasvuruTarihi).Take(6).ToListAsync(),
            FakulteAyOzet = new AylikOzet
            {
                Yil = bugun.Year, Ay = bugun.Month,
                PlanlananGun = ozet.Values.Sum(o => o.PlanlananGun),
                GerceklesenGun = ozet.Values.Sum(o => o.GerceklesenGun),
                GerceklesenDakika = ozet.Values.Sum(o => o.GerceklesenDakika),
                IzinliGun = ozet.Values.Sum(o => o.IzinliGun),
                GelmediGun = ozet.Values.Sum(o => o.GelmediGun)
            },
            BolumOzetleri = bolumler.GroupBy(b => b.Bolum)
                .Select(g => (g.Key, g.Count(), g.Sum(x => ozet[x.Id].PlanlananGun), g.Sum(x => ozet[x.Id].GerceklesenGun)))
                .OrderByDescending(x => x.Item2).ToList()
        };
        return View(m);
    }

    // ------------------------------------------------------------------ BİRİM ATAMA
    /// <summary>Fakülte Sekreterliği: öğrencilere toplu birim ataması (danışmanı bölüm başkanı atar).</summary>
    public async Task<IActionResult> Atamalar(int? bolumId, string? goster, string? arama)
    {
        var q = _db.Katilimlar.Where(k => k.Durum == KatilimDurumu.Aktif);
        if (bolumId.HasValue) q = q.Where(k => k.Ogrenci.BolumId == bolumId);
        if (goster == "birimsiz") q = q.Where(k => !k.BirimAtamalari.Any(a => a.BitisTarihi == null));
        else if (goster == "danismansiz") q = q.Where(k => !k.DanismanAtamalari.Any(a => a.BitisTarihi == null));
        if (!string.IsNullOrWhiteSpace(arama))
        {
            var a = arama.Trim();
            q = q.Where(k => k.Ogrenci.OgrenciNo.Contains(a) || (k.Ogrenci.Ad + " " + k.Ogrenci.Soyad).Contains(a));
        }
        var satirlar = await q.AsNoTracking().OrderBy(k => k.Ogrenci.Bolum.Ad).ThenBy(k => k.Ogrenci.Ad).ThenBy(k => k.Ogrenci.Soyad).Select(k => new KayitSatiri
        {
            KatilimId = k.Id,
            OgrenciNo = k.Ogrenci.OgrenciNo,
            AdSoyad = k.Ogrenci.Ad + " " + k.Ogrenci.Soyad,
            Bolum = k.Ogrenci.Bolum.Ad,
            Durum = k.Durum,
            Birim = k.BirimAtamalari.Where(a => a.BitisTarihi == null).OrderByDescending(a => a.BaslangicTarihi).Select(a => a.Birim.Ad).FirstOrDefault(),
            Danisman = k.DanismanAtamalari.Where(a => a.BitisTarihi == null).OrderByDescending(a => a.BaslangicTarihi)
                .Select(a => (a.Danisman.Unvan != null ? a.Danisman.Unvan + " " : "") + a.Danisman.AdSoyad).FirstOrDefault()
        }).ToListAsync();

        var aktif = _db.Katilimlar.Where(k => k.Durum == KatilimDurumu.Aktif);
        ViewBag.Bolumler = await _db.Bolumler.AsNoTracking().Where(b => b.Aktif).OrderBy(b => b.Ad).ToListAsync();
        ViewBag.Birimler = await _db.Birimler.AsNoTracking().Where(b => b.Aktif).OrderBy(b => b.Ad).ToListAsync();
        ViewBag.BirimSayilari = await _db.BirimAtamalari.Where(a => a.BitisTarihi == null && a.Katilim.Durum == KatilimDurumu.Aktif)
            .GroupBy(a => a.BirimId).Select(g => new { g.Key, Sayi = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Sayi);
        ViewBag.Birimsiz = await aktif.CountAsync(k => !k.BirimAtamalari.Any(a => a.BitisTarihi == null));
        ViewBag.Danismansiz = await aktif.CountAsync(k => !k.DanismanAtamalari.Any(a => a.BitisTarihi == null));
        ViewBag.BolumId = bolumId;
        ViewBag.Goster = goster;
        ViewBag.Arama = arama;
        return View(satirlar);
    }

    // ------------------------------------------------------------------ ÖĞRENCİ EKLEME
    private async Task EklemeViewBagAsync()
    {
        ViewBag.Bolumler = await _db.Bolumler.Where(b => b.Aktif).OrderBy(b => b.Ad).ToListAsync();
        ViewBag.Birimler = await _db.Birimler.Where(b => b.Aktif).OrderBy(b => b.Ad).ToListAsync();
        ViewBag.Donemler = await _db.ProgramDonemleri.OrderByDescending(d => d.Aktif).ThenByDescending(d => d.BaslangicTarihi).ToListAsync();
    }

    [HttpGet]
    public async Task<IActionResult> OgrenciEkle()
    {
        await EklemeViewBagAsync();
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> OgrenciEkle(string ogrenciNo, string ad, string soyad, int bolumId, int donemId, DateTime? baslangic, DateTime? bitis, int? birimId)
    {
        var s = await OgrenciKaydetAsync(ogrenciNo, ad, soyad, bolumId, donemId, baslangic, bitis, birimId);
        Sonuc(s);
        if (s.Basarili && s.Id.HasValue) return RedirectToAction("Detay", "Kayit", new { id = s.Id });
        return RedirectToAction(nameof(OgrenciEkle));
    }

    private async Task<IslemSonucu> OgrenciKaydetAsync(string? ogrenciNo, string? ad, string? soyad, int bolumId, int donemId, DateTime? baslangic, DateTime? bitis, int? birimId, bool kaydet = true)
    {
        ogrenciNo = (ogrenciNo ?? "").Trim();
        ad = (ad ?? "").Trim();
        soyad = (soyad ?? "").Trim();
        if (ogrenciNo.Length is < 5 or > 20 || !ogrenciNo.All(char.IsLetterOrDigit)) return IslemSonucu.Hata($"Öğrenci numarası geçersiz: '{ogrenciNo}'.");
        if (ad.Length == 0 || soyad.Length == 0) return IslemSonucu.Hata("Ad ve soyad zorunludur.");
        var donem = await _db.ProgramDonemleri.FindAsync(donemId);
        if (donem == null) return IslemSonucu.Hata("Program dönemi bulunamadı.");
        if (!await _db.Bolumler.AnyAsync(b => b.Id == bolumId)) return IslemSonucu.Hata("Bölüm bulunamadı.");
        if (birimId.HasValue && !await _db.Birimler.AnyAsync(b => b.Id == birimId)) return IslemSonucu.Hata("Birim bulunamadı.");

        var ogr = await _db.Ogrenciler.FirstOrDefaultAsync(o => o.OgrenciNo == ogrenciNo);
        if (ogr != null && await _db.Katilimlar.AnyAsync(k => k.OgrenciId == ogr.Id && k.DonemId == donemId))
            return IslemSonucu.Hata($"{ogrenciNo} numaralı öğrencinin bu dönemde zaten katılım kaydı var (mükerrer kayıt engellendi).");
        if (!kaydet) return IslemSonucu.Tamam(ogr == null ? "Yeni öğrenci + katılım oluşturulacak" : "Mevcut öğrenciye yeni dönem katılımı eklenecek");

        if (ogr == null)
        {
            ogr = new Ogrenci { OgrenciNo = ogrenciNo, Ad = ad, Soyad = soyad, BolumId = bolumId, OlusturmaTarihi = Saat.Simdi };
            _db.Ogrenciler.Add(ogr);
        }
        var bas = (baslangic ?? donem.BaslangicTarihi).Date;
        var k = new Katilim
        {
            Ogrenci = ogr,
            DonemId = donemId,
            KayitYili = bas.Year,
            BaslangicTarihi = bas,
            BitisTarihi = (bitis ?? donem.BitisTarihi).Date,
            Durum = KatilimDurumu.Aktif,
            IzinHakki = await _ayar.IntAsync(AyarAnahtar.VarsayilanIzinHakki),
            OlusturmaTarihi = Saat.Simdi
        };
        _db.Katilimlar.Add(k);
        await _db.SaveChangesAsync();
        if (birimId.HasValue)
            _db.BirimAtamalari.Add(new BirimAtama { KatilimId = k.Id, BirimId = birimId.Value, BaslangicTarihi = bas, AtayanId = KullaniciId, Aciklama = "İlk kayıt" });
        await _denetim.YazAsync("OgrenciKatilimiEklendi", "Katilim", k.Id, $"{ogrenciNo} {ad} {soyad}", kaydet: false);
        await _db.SaveChangesAsync();
        return IslemSonucu.Tamam($"{ad} {soyad} ({ogrenciNo}) programa eklendi. Öğrenci 'İlk Kayıt' ekranından hesabını oluşturabilir.", k.Id);
    }

    /// <summary>Yerleştirme listesinin toplu içe aktarımı: her satır "OgrenciNo;Ad;Soyad;BolumKodu;BirimKodu(isteğe bağlı)".</summary>
    [HttpPost]
    public async Task<IActionResult> TopluEkle(string metin, int donemId, bool onizleme)
    {
        await EklemeViewBagAsync();
        var bolumler = await _db.Bolumler.ToListAsync();
        var birimler = await _db.Birimler.ToListAsync();
        var sonuc = new List<TopluEklemeSatiri>();
        var satirlar = (metin ?? "").Replace("\r", "").Split('\n');
        var gorulen = new HashSet<string>();
        for (int i = 0; i < satirlar.Length; i++)
        {
            var ham = satirlar[i].Trim();
            if (ham.Length == 0) continue;
            var p = ham.Split(new[] { ';', '\t' }).Select(x => x.Trim()).ToArray();
            var s = new TopluEklemeSatiri { Satir = i + 1, Ham = ham };
            if (i == 0 && p.Length > 0 && p[0].Contains("No", StringComparison.OrdinalIgnoreCase) && !p[0].Any(char.IsDigit)) continue; // başlık satırı
            if (p.Length < 4) { s.Sonuc = "Eksik sütun (en az 4 sütun gerekli)"; sonuc.Add(s); continue; }
            s.OgrenciNo = p[0];
            s.AdSoyad = p[1] + " " + p[2];
            var bolum = bolumler.FirstOrDefault(b => string.Equals(b.Kod, p[3], StringComparison.OrdinalIgnoreCase) || string.Equals(b.Ad, p[3], StringComparison.CurrentCultureIgnoreCase));
            Birim? birim = p.Length > 4 && p[4].Length > 0
                ? birimler.FirstOrDefault(b => string.Equals(b.Kod, p[4], StringComparison.OrdinalIgnoreCase) || string.Equals(b.Ad, p[4], StringComparison.CurrentCultureIgnoreCase))
                : null;
            if (bolum == null) { s.Sonuc = $"Bölüm bulunamadı: {p[3]}"; sonuc.Add(s); continue; }
            if (p.Length > 4 && p[4].Length > 0 && birim == null) { s.Sonuc = $"Birim bulunamadı: {p[4]} (doğrulama listesinde bekletildi)"; sonuc.Add(s); continue; }
            if (!gorulen.Add(p[0])) { s.Sonuc = "Dosyada tekrar eden öğrenci numarası"; sonuc.Add(s); continue; }
            var r = await OgrenciKaydetAsync(p[0], p[1], p[2], bolum.Id, donemId, null, null, birim?.Id, kaydet: !onizleme);
            s.Basarili = r.Basarili;
            s.Sonuc = r.Basarili ? (onizleme ? r.Mesaj : "Eklendi") : r.Mesaj;
            sonuc.Add(s);
        }
        ViewBag.TopluSonuc = sonuc;
        ViewBag.Onizleme = onizleme;
        ViewBag.Metin = metin;
        ViewBag.SeciliDonem = donemId;
        if (!onizleme) await _denetim.YazAsync("TopluOgrenciAktarimi", "ProgramDonemi", donemId, $"{sonuc.Count(x => x.Basarili)} eklendi, {sonuc.Count(x => !x.Basarili)} hata");
        return View(nameof(OgrenciEkle));
    }

    // ------------------------------------------------------------------ PLAN ONAYLARI
    public async Task<IActionResult> Planlar(int? yil, int? ay, PlanDurumu? durum, int? bolumId)
    {
        (int y, int a) = AyDuzelt(yil, ay);
        var q = _db.AylikPlanlar.AsNoTracking().Include(p => p.Katilim).ThenInclude(k => k.Ogrenci).ThenInclude(o => o.Bolum)
            .Include(p => p.Gunler).Where(p => p.Yil == y && p.Ay == a);
        var secili = durum ?? PlanDurumu.Gonderildi;
        if (durum != null || yil == null) q = q.Where(p => p.Durum == secili);
        if (bolumId.HasValue) q = q.Where(p => p.Katilim.Ogrenci.BolumId == bolumId);
        ViewBag.Yil = y; ViewBag.Ay = a; ViewBag.Durum = durum ?? (yil == null ? secili : (PlanDurumu?)null); ViewBag.BolumId = bolumId;
        ViewBag.Bolumler = await _db.Bolumler.OrderBy(b => b.Ad).ToListAsync();

        var aktifIds = await _db.Katilimlar.Where(k => k.Durum == KatilimDurumu.Aktif && (bolumId == null || k.Ogrenci.BolumId == bolumId)).Select(k => k.Id).ToListAsync();
        var planliIds = await _db.AylikPlanlar.Where(p => p.Yil == y && p.Ay == a && p.Durum != PlanDurumu.Taslak).Select(p => p.KatilimId).ToListAsync();
        ViewBag.PlanGondermeyenSayisi = aktifIds.Except(planliIds).Count();
        return View(await q.OrderBy(p => p.GonderimZamani).ToListAsync());
    }

    public async Task<IActionResult> PlanDetay(int id, bool duzenle = false)
    {
        var plan = await _db.AylikPlanlar.Include(p => p.Gunler).Include(p => p.Onaylayan)
            .Include(p => p.Katilim).ThenInclude(k => k.Ogrenci).ThenInclude(o => o.Bolum)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (plan == null) return NotFound();
        var k = plan.Katilim;
        var model = new PlanSayfasiModel
        {
            Katilim = k, Yil = plan.Yil, Ay = plan.Ay, Plan = plan, YoneticiGorunumu = true,
            Duzenlenebilir = duzenle && k.Durum == KatilimDurumu.Aktif,
            Takvim = await _plan.TakvimAsync(k, plan.Yil, plan.Ay, plan, duzenle && k.Durum == KatilimDurumu.Aktif),
            HaftalikEnAz = await _ayar.IntAsync(AyarAnahtar.HaftalikEnAzGun),
            HaftalikEnFazla = await _ayar.IntAsync(AyarAnahtar.HaftalikEnFazlaGun),
            Ozet = await _hesap.AylikOzetAsync(k.Id, plan.Yil, plan.Ay),
            Gecmis = await _db.PlanGecmisleri.AsNoTracking().Include(g => g.Kullanici).Where(g => g.PlanId == plan.Id).OrderByDescending(g => g.Zaman).ToListAsync(),
            OgrenciNotu = plan.OgrenciNotu
        };
        var kontrol = await _plan.DogrulaAsync(k, plan.Yil, plan.Ay,
            plan.Gunler.Select(g => new PlanSecimi { Tarih = g.Tarih, Dilim = g.Dilim, Aciklama = g.Aciklama }).ToList(), true);
        model.Hatalar = kontrol.Hatalar;
        model.Uyarilar = kontrol.Uyarilar;
        return View(model);
    }

    /// <summary>
    /// Fakülte sekreterliğinin notlu plan düzeltmesi. Bugün ve geçmiş günler korunur (geçmiş için devam düzeltmesi kullanılır).
    /// Plan durumu değişmez; değişiklik sürüm geçmişine yazılır ve öğrenciye bildirilir.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> PlanDuzenle(int id, string gerekce)
    {
        var plan = await _db.AylikPlanlar.Include(p => p.Gunler).Include(p => p.Katilim).ThenInclude(k => k.Ogrenci)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (plan == null) return NotFound();
        if (string.IsNullOrWhiteSpace(gerekce)) { Hata("Plan düzeltmesi için gerekçe yazılmalıdır."); return RedirectToAction(nameof(PlanDetay), new { id, duzenle = true }); }
        var k = plan.Katilim;
        if (k.Durum != KatilimDurumu.Aktif) { Hata("Aktif olmayan katılımın planı düzenlenemez."); return RedirectToAction(nameof(PlanDetay), new { id }); }

        var bugun = Saat.Bugun;
        var ayBas = PlanServisi.AyBasi(plan.Yil, plan.Ay);
        var aySon = PlanServisi.AySonu(plan.Yil, plan.Ay);
        int tam = await _ayar.IntAsync(AyarAnahtar.TamGunDakika);
        int yarim = await _ayar.IntAsync(AyarAnahtar.YarimGunDakika);
        var takvim = await _plan.TakvimAsync(k, plan.Yil, plan.Ay, null, true);
        gerekce = gerekce.Trim();

        var secimler = plan.Gunler.Where(g => g.Tarih <= bugun)
            .Select(g => new PlanSecimi { Tarih = g.Tarih, Dilim = g.Dilim, Aciklama = g.Aciklama }).ToList();
        for (var t = ayBas; t <= aySon; t = t.AddDays(1))
        {
            if (t <= bugun) continue;
            var deger = Request.Form[$"gun_{t.Day}"].ToString();
            if (string.IsNullOrEmpty(deger) || !Enum.TryParse<Dilim>(deger, out var dilim)) continue;
            var aciklama = Request.Form[$"not_{t.Day}"].ToString().Trim();
            var gun = takvim.FirstOrDefault(x => x.Tarih == t);
            if (string.IsNullOrEmpty(aciklama) && gun != null && PlanServisi.DersCakisir(dilim, gun.DersDilimleri))
                aciklama = "Fakülte Sekreterliği: " + gerekce;
            if (aciklama.Length > 500) aciklama = aciklama[..500];
            secimler.Add(new PlanSecimi { Tarih = t, Dilim = dilim, Aciklama = string.IsNullOrEmpty(aciklama) ? null : aciklama });
        }

        var sonuc = await _plan.DogrulaAsync(k, plan.Yil, plan.Ay, secimler, false);
        if (!sonuc.Basarili)
        {
            Hata("Plan kaydedilemedi: " + string.Join(" ", sonuc.Hatalar));
            return RedirectToAction(nameof(PlanDetay), new { id, duzenle = true });
        }

        _db.PlanGunleri.RemoveRange(plan.Gunler.Where(g => g.Tarih > bugun).ToList());
        foreach (var x in secimler.Where(y => y.Tarih > bugun))
            plan.Gunler.Add(new PlanGunu { Tarih = x.Tarih, Dilim = x.Dilim, Aciklama = x.Aciklama, PlanlananDakika = x.Dilim == Dilim.TamGun ? tam : yarim });
        plan.Surum++;
        plan.SonDegisiklikZamani = Saat.Simdi;
        plan.YoneticiNotu = gerekce;
        await _db.SaveChangesAsync();

        _db.PlanGecmisleri.Add(new PlanGecmisi
        {
            PlanId = plan.Id, Surum = plan.Surum, Islem = "Fakülte Sekreterliği düzeltti",
            GunlerOzeti = PlanServisi.GunlerOzeti(plan.Gunler), Not = gerekce, KullaniciId = KullaniciId, Zaman = Saat.Simdi
        });
        if (k.Ogrenci.KullaniciId.HasValue)
            _bildirim.Ekle(k.Ogrenci.KullaniciId.Value, $"{Bicim.AyYil(plan.Yil, plan.Ay)} planınız düzenlendi", gerekce, $"/Ogrenci/Plan?yil={plan.Yil}&ay={plan.Ay}");
        await _denetim.YazAsync("PlanYoneticiDuzeltmesi", "AylikPlan", plan.Id, gerekce, kaydet: false);
        await _db.SaveChangesAsync();
        foreach (var u in sonuc.Uyarilar) Uyari(u);
        Basari("Plan güncellendi; önceki sürüm geçmişte saklandı ve öğrenciye bildirildi.");
        return RedirectToAction(nameof(PlanDetay), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> PlanKarar(int id, string karar, string? not)
    {
        var plan = await _db.AylikPlanlar.Include(p => p.Gunler).Include(p => p.Katilim).ThenInclude(k => k.Ogrenci).FirstOrDefaultAsync(p => p.Id == id);
        if (plan == null) return NotFound();
        var s = await PlanKararUygulaAsync(plan, karar == "onay", not);
        Sonuc(s);
        return s.Basarili ? RedirectToAction(nameof(Planlar), new { yil = plan.Yil, ay = plan.Ay }) : RedirectToAction(nameof(PlanDetay), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> TopluPlanOnay(int[] secilenler, int yil, int ay)
    {
        int n = 0;
        foreach (var id in secilenler ?? Array.Empty<int>())
        {
            var plan = await _db.AylikPlanlar.Include(p => p.Gunler).Include(p => p.Katilim).ThenInclude(k => k.Ogrenci).FirstOrDefaultAsync(p => p.Id == id);
            if (plan != null && (await PlanKararUygulaAsync(plan, true, null)).Basarili) n++;
        }
        Basari($"{n} plan onaylandı.");
        return RedirectToAction(nameof(Planlar), new { yil, ay });
    }

    private async Task<IslemSonucu> PlanKararUygulaAsync(AylikPlan plan, bool onay, string? not)
    {
        if (plan.Durum != PlanDurumu.Gonderildi && !(onay && plan.Durum == PlanDurumu.DuzeltmeIstendi))
            return IslemSonucu.Hata("Yalnızca onaya gönderilmiş planlar için karar verilebilir.");
        if (!onay && string.IsNullOrWhiteSpace(not)) return IslemSonucu.Hata("Düzeltme talebi için öğrenciye iletilecek notu yazın.");
        plan.Durum = onay ? PlanDurumu.Onaylandi : PlanDurumu.DuzeltmeIstendi;
        plan.YoneticiNotu = string.IsNullOrWhiteSpace(not) ? plan.YoneticiNotu : not.Trim();
        plan.SonDegisiklikZamani = Saat.Simdi;
        if (onay) { plan.OnayZamani = Saat.Simdi; plan.OnaylayanId = KullaniciId; }
        _db.PlanGecmisleri.Add(new PlanGecmisi
        {
            PlanId = plan.Id, Surum = plan.Surum, Islem = onay ? "Onaylandı" : "Düzeltme istendi",
            GunlerOzeti = PlanServisi.GunlerOzeti(plan.Gunler), Not = not, KullaniciId = KullaniciId, Zaman = Saat.Simdi
        });
        if (plan.Katilim.Ogrenci.KullaniciId.HasValue)
            _bildirim.Ekle(plan.Katilim.Ogrenci.KullaniciId.Value,
                onay ? $"{Bicim.AyYil(plan.Yil, plan.Ay)} planınız onaylandı" : $"{Bicim.AyYil(plan.Yil, plan.Ay)} planınız için düzeltme istendi",
                not, $"/Ogrenci/Plan?yil={plan.Yil}&ay={plan.Ay}");
        await _denetim.YazAsync(onay ? "PlanOnaylandi" : "PlanDuzeltmeIstendi", "AylikPlan", plan.Id, not, kaydet: false);
        await _db.SaveChangesAsync();
        return IslemSonucu.Tamam(onay ? $"{plan.Katilim.Ogrenci.AdSoyad} planı onaylandı." : "Düzeltme talebi öğrenciye iletildi.");
    }

    // ------------------------------------------------------------------ İZİN ONAYLARI
    public async Task<IActionResult> Izinler(IzinDurumu? durum, string? arama, int? bolumId)
    {
        var secili = durum ?? IzinDurumu.Bekliyor;
        var q = _db.IzinTalepleri.AsNoTracking().Include(i => i.Katilim).ThenInclude(k => k.Ogrenci).ThenInclude(o => o.Bolum).Include(i => i.KararVeren)
            .Where(i => i.Durum == secili);
        if (bolumId.HasValue) q = q.Where(i => i.Katilim.Ogrenci.BolumId == bolumId);
        if (!string.IsNullOrWhiteSpace(arama))
        {
            var a = arama.Trim();
            q = q.Where(i => i.Katilim.Ogrenci.OgrenciNo.Contains(a) || (i.Katilim.Ogrenci.Ad + " " + i.Katilim.Ogrenci.Soyad).Contains(a));
        }
        var liste = await (secili == IzinDurumu.Bekliyor ? q.OrderBy(i => i.BasvuruTarihi) : q.OrderByDescending(i => i.KararTarihi)).Take(200).ToListAsync();
        ViewBag.Bakiyeler = await _hesap.IzinBakiyeleriAsync(liste.Select(i => i.KatilimId));
        ViewBag.Durum = secili; ViewBag.Arama = arama; ViewBag.BolumId = bolumId;
        ViewBag.Bolumler = await _db.Bolumler.OrderBy(b => b.Ad).ToListAsync();
        return View(liste);
    }

    [HttpPost]
    public async Task<IActionResult> IzinKarar(int id, string karar, string? not)
    {
        Sonuc(await _izin.KararVerAsync(id, karar == "onay", not, KullaniciId));
        return GeriDon(Url.Action(nameof(Izinler)));
    }

    [HttpPost]
    public async Task<IActionResult> IzinIptal(int id, string? gerekce)
    {
        Sonuc(await _izin.IptalAsync(id, KullaniciId, true, gerekce));
        return GeriDon(Url.Action(nameof(Izinler)));
    }

    // ------------------------------------------------------------------ UYARILAR VE İLİŞİK KESME
    public async Task<IActionResult> Uyarilar()
    {
        ViewBag.DevamsizlikSiniri = await _ayar.IntAsync(AyarAnahtar.DevamsizlikSiniri);
        ViewBag.IzinEsik = await _ayar.IntAsync(AyarAnahtar.IzinUyariKalanGun);
        return View(await _hesap.UyarilarAsync(_db.Katilimlar));
    }

    public async Task<IActionResult> Ilisik(IlisikDurumu? durum)
    {
        var q = _db.IlisikKesmeKayitlari.AsNoTracking().Include(i => i.Katilim).ThenInclude(k => k.Ogrenci).ThenInclude(o => o.Bolum)
            .Include(i => i.Baslatan).Include(i => i.KararVeren).AsQueryable();
        if (durum.HasValue) q = q.Where(i => i.Durum == durum);
        ViewBag.Durum = durum;
        ViewBag.Adaylar = (await _hesap.UyarilarAsync(_db.Katilimlar)).Where(x => x.IlisikDegerlendirmesiGerekir && !x.AcikIlisikVar).ToList();
        return View(await q.OrderBy(i => i.Durum == IlisikDurumu.Inceleniyor ? 0 : 1).ThenByDescending(i => i.BaslatmaZamani).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> IlisikBaslat(int katilimId, string gerekce)
    {
        if (string.IsNullOrWhiteSpace(gerekce)) { Hata("Gerekçe zorunludur."); return GeriDon(Url.Action(nameof(Ilisik))); }
        var k = await _db.Katilimlar.Include(x => x.Ogrenci).FirstOrDefaultAsync(x => x.Id == katilimId);
        if (k == null) return NotFound();
        if (await _db.IlisikKesmeKayitlari.AnyAsync(i => i.KatilimId == katilimId && i.Durum == IlisikDurumu.Inceleniyor))
        {
            Hata("Bu öğrenci için açık bir değerlendirme zaten var.");
            return GeriDon(Url.Action(nameof(Ilisik)));
        }
        var kayit = new IlisikKesmeKaydi { KatilimId = katilimId, Gerekce = gerekce.Trim(), BaslatanId = KullaniciId, BaslatmaZamani = Saat.Simdi };
        _db.IlisikKesmeKayitlari.Add(kayit);
        await _denetim.YazAsync("IlisikDegerlendirmesiBaslatildi", "Katilim", katilimId, gerekce, kaydet: false);
        await _db.SaveChangesAsync();
        Basari($"{k.Ogrenci.AdSoyad} için ilişik kesme değerlendirmesi başlatıldı.");
        return RedirectToAction(nameof(Ilisik));
    }

    [HttpPost]
    public async Task<IActionResult> IlisikKarar(int id, IlisikDurumu karar, string kararNotu)
    {
        if (karar == IlisikDurumu.Inceleniyor || string.IsNullOrWhiteSpace(kararNotu))
        {
            Hata("Karar ve karar gerekçesi zorunludur.");
            return RedirectToAction(nameof(Ilisik));
        }
        var kayit = await _db.IlisikKesmeKayitlari.Include(i => i.Katilim).ThenInclude(k => k.Ogrenci).FirstOrDefaultAsync(i => i.Id == id);
        if (kayit == null) return NotFound();
        if (kayit.Durum != IlisikDurumu.Inceleniyor) { Hata("Bu değerlendirme sonuçlandırılmış."); return RedirectToAction(nameof(Ilisik)); }

        kayit.Durum = karar;
        kayit.KararNotu = kararNotu.Trim();
        kayit.KararVerenId = KullaniciId;
        kayit.KararZamani = Saat.Simdi;
        if (karar == IlisikDurumu.IlisikKesildi)
        {
            var k = kayit.Katilim;
            var bugun = Saat.Bugun;
            k.Durum = KatilimDurumu.IlisikKesildi;
            k.DurumGerekcesi = kararNotu.Trim();
            k.DurumTarihi = Saat.Simdi;
            k.BitisTarihi = bugun;
            // Atamalar silinmez, bitiş tarihiyle kapatılır
            foreach (var a in await _db.BirimAtamalari.Where(x => x.KatilimId == k.Id && x.BitisTarihi == null).ToListAsync()) a.BitisTarihi = bugun;
            foreach (var a in await _db.DanismanAtamalari.Where(x => x.KatilimId == k.Id && x.BitisTarihi == null).ToListAsync()) a.BitisTarihi = bugun;
            foreach (var t in await _db.IzinTalepleri.Where(x => x.KatilimId == k.Id && x.Durum == IzinDurumu.Bekliyor).ToListAsync())
            {
                t.Durum = IzinDurumu.IptalEdildi; t.KararNotu = "Programdan ilişik kesildi."; t.KararTarihi = Saat.Simdi; t.KararVerenId = KullaniciId;
            }
            if (k.Ogrenci.KullaniciId.HasValue)
                _bildirim.Ekle(k.Ogrenci.KullaniciId.Value, "Program katılımınız sonlandırıldı", "Ayrıntılar için Fakülte Sekreterliği ile görüşünüz.");
        }
        await _denetim.YazAsync("IlisikKarari", "IlisikKesmeKaydi", kayit.Id, $"{karar}: {kararNotu}", kaydet: false);
        await _db.SaveChangesAsync();
        Basari("Karar kaydedildi.");
        return RedirectToAction(nameof(Ilisik));
    }

    // ------------------------------------------------------------------ İLETİLEN DEVAMSIZLIK BİLDİRİMLERİ
    public async Task<IActionResult> DevamsizlikBildirimleri(BildirimDurumu? durum)
    {
        var secili = durum ?? BildirimDurumu.DekanligaIletildi;
        var liste = await _db.DevamsizlikBildirimleri.AsNoTracking()
            .Include(b => b.Katilim).ThenInclude(k => k.Ogrenci).ThenInclude(o => o.Bolum)
            .Include(b => b.Bildiren).Include(b => b.IslemYapan)
            .Where(b => b.Durum == secili).OrderByDescending(b => b.BildirimZamani).ToListAsync();
        ViewBag.Durum = secili;
        return View(liste);
    }

    [HttpPost]
    public async Task<IActionResult> BildirimKapat(int id, string? not)
    {
        var b = await _db.DevamsizlikBildirimleri.FindAsync(id);
        if (b == null) return NotFound();
        b.Durum = BildirimDurumu.Kapatildi;
        b.BolumNotu = string.IsNullOrWhiteSpace(not) ? b.BolumNotu : (b.BolumNotu + " | Dekanlık: " + not.Trim()).Trim(' ', '|');
        b.IslemYapanId = KullaniciId;
        b.IslemZamani = Saat.Simdi;
        await _denetim.YazAsync("DevamsizlikBildirimiKapatildi", "DevamsizlikBildirimi", id, not, kaydet: false);
        await _db.SaveChangesAsync();
        Basari("Bildirim kapatıldı.");
        return RedirectToAction(nameof(DevamsizlikBildirimleri));
    }

    // ------------------------------------------------------------------ DENETİM KAYITLARI
    public async Task<IActionResult> Denetim(DateTime? bas, DateTime? bit, string? islem, string? kullanici, int sayfa = 1)
    {
        var q = _db.DenetimKayitlari.AsNoTracking().AsQueryable();
        if (bas.HasValue) q = q.Where(d => d.Zaman >= bas.Value.Date);
        if (bit.HasValue) q = q.Where(d => d.Zaman < bit.Value.Date.AddDays(1));
        if (!string.IsNullOrWhiteSpace(islem)) q = q.Where(d => d.Islem.Contains(islem));
        if (!string.IsNullOrWhiteSpace(kullanici)) q = q.Where(d => d.KullaniciAdi != null && d.KullaniciAdi.Contains(kullanici));
        int toplam = await q.CountAsync();
        sayfa = Math.Max(1, sayfa);
        ViewBag.Toplam = toplam; ViewBag.Sayfa = sayfa; ViewBag.SayfaSayisi = Math.Max(1, (int)Math.Ceiling(toplam / 50.0));
        ViewBag.Bas = bas; ViewBag.Bit = bit; ViewBag.Islem = islem; ViewBag.Kullanici = kullanici;
        return View(await q.OrderByDescending(d => d.Zaman).Skip((sayfa - 1) * 50).Take(50).ToListAsync());
    }
}
