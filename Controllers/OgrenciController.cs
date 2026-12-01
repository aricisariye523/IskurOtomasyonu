using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Controllers;

/// <summary>Öğrenci yalnızca kendi kayıtlarına erişir; tüm sorgular oturumdaki kullanıcı kimliğinden çözülür.</summary>
[Authorize(Roles = Roller.Ogrenci)]
public class OgrenciController : TemelController
{
    private readonly AppDbContext _db;
    private readonly ErisimServisi _erisim;
    private readonly HesapServisi _hesap;
    private readonly PlanServisi _plan;
    private readonly IzinServisi _izin;
    private readonly DevamServisi _devam;
    private readonly AyarServisi _ayar;
    private readonly BildirimServisi _bildirim;
    private readonly DenetimServisi _denetim;

    public OgrenciController(AppDbContext db, ErisimServisi erisim, HesapServisi hesap, PlanServisi plan, IzinServisi izin,
        DevamServisi devam, AyarServisi ayar, BildirimServisi bildirim, DenetimServisi denetim)
    {
        _db = db; _erisim = erisim; _hesap = hesap; _plan = plan; _izin = izin; _devam = devam; _ayar = ayar; _bildirim = bildirim; _denetim = denetim;
    }

    private Task<Katilim?> KatilimAsync() => _erisim.OgrenciKatilimiAsync(KullaniciId);

    private IActionResult KatilimYok()
    {
        Hata("Program katılım kaydınız bulunamadı. Fakülte Sekreterliği ile iletişime geçin.");
        return RedirectToAction(nameof(Profil));
    }

    // ------------------------------------------------------------------ PANEL
    public async Task<IActionResult> Index()
    {
        var k = await KatilimAsync();
        if (k == null) return KatilimYok();

        var bugun = Saat.Bugun;
        var sonraki = new DateTime(bugun.Year, bugun.Month, 1).AddMonths(1);
        var birim = await _erisim.AktifBirimAsync(k.Id);
        var danisman = await _erisim.AktifDanismanAsync(k.Id);

        var m = new OgrenciPanelModel
        {
            Katilim = k,
            Birim = birim?.Birim.Ad,
            Danisman = danisman?.Danisman.GorunenAd,
            BuAy = await _hesap.AylikOzetAsync(k.Id, bugun.Year, bugun.Month),
            Izin = await _hesap.IzinBakiyeAsync(k.Id),
            SonrakiAy = sonraki.Month,
            SonrakiYil = sonraki.Year,
            SonrakiAyPlan = await _db.AylikPlanlar.Where(p => p.KatilimId == k.Id && p.Yil == sonraki.Year && p.Ay == sonraki.Month).Select(p => (PlanDurumu?)p.Durum).FirstOrDefaultAsync(),
            BugunPlan = await _db.PlanGunleri.AsNoTracking().Where(g => g.Plan.KatilimId == k.Id && g.Tarih == bugun && g.Plan.Durum != PlanDurumu.Taslak).FirstOrDefaultAsync(),
            BugunDevam = await _db.DevamKayitlari.AsNoTracking().FirstOrDefaultAsync(d => d.KatilimId == k.Id && d.Tarih == bugun),
            BugunIzinli = await _db.IzinTalepleri.AnyAsync(i => i.KatilimId == k.Id && i.Durum == IzinDurumu.Onaylandi && i.BaslangicTarihi <= bugun && i.BitisTarihi >= bugun),
            AcikGorevler = await _db.Gorevler.AsNoTracking().Include(g => g.Danisman).Where(g => g.KatilimId == k.Id && g.Durum == GorevDurumu.Atandi).OrderBy(g => g.HedefTarih).Take(5).ToListAsync(),
            SonBildirimler = await _db.Bildirimler.AsNoTracking().Where(b => b.AliciId == KullaniciId).OrderByDescending(b => b.Zaman).Take(5).ToListAsync(),
            Devamsizlik = (await _hesap.DevamsizlikSayilariAsync(new[] { k.Id }))[k.Id]
        };
        // Bu haftanın (Pzt–Cum) çalışma özeti; hafta iki aya bölünüyorsa komşu ay da hesaplanır
        var haftaBas = Saat.HaftaBasi(bugun);
        var ozetler = new Dictionary<(int, int), AylikOzet> { [(bugun.Year, bugun.Month)] = m.BuAy };
        var tatiller = await _db.ResmiTatiller.AsNoTracking().Where(r => r.Tarih >= haftaBas && r.Tarih <= haftaBas.AddDays(4)).ToListAsync();
        for (int i = 0; i < 5; i++)
        {
            var t = haftaBas.AddDays(i);
            if (!ozetler.TryGetValue((t.Year, t.Month), out var oz))
            {
                oz = await _hesap.AylikOzetAsync(k.Id, t.Year, t.Month);
                ozetler[(t.Year, t.Month)] = oz;
            }
            m.BuHafta.Add(new HaftaGunuOzeti
            {
                Tarih = t,
                Durum = oz.Gunler.TryGetValue(t.Day, out var gd) ? gd : null,
                Tatil = tatiller.FirstOrDefault(x => x.Tarih.Date == t)?.Ad
            });
        }
        m.BekleyenIzinTalebi = await _db.IzinTalepleri.CountAsync(i => i.KatilimId == k.Id && i.Durum == IzinDurumu.Bekliyor);
        m.OkunmamisBildirim = await _db.Bildirimler.CountAsync(b => b.AliciId == KullaniciId && !b.Okundu);
        m.ToplamGorev = await _db.Gorevler.CountAsync(g => g.KatilimId == k.Id);
        m.TamamlananGorev = await _db.Gorevler.CountAsync(g => g.KatilimId == k.Id && g.Durum == GorevDurumu.Tamamlandi);
        m.DersBeyaniVar = await _db.DersBeyanlari.AnyAsync(d => d.KatilimId == k.Id);
        ViewBag.DevamsizlikSiniri = await _ayar.IntAsync(AyarAnahtar.DevamsizlikSiniri);
        return View(m);
    }

    // ------------------------------------------------------------------ PROFİL
    [HttpGet]
    public async Task<IActionResult> Profil()
    {
        var ogr = await _db.Ogrenciler.Include(o => o.Bolum).FirstOrDefaultAsync(o => o.KullaniciId == KullaniciId);
        if (ogr == null) return RedirectToAction("YetkisizErisim", "Hesap");
        await ProfilViewBagAsync(ogr.Id);
        return View(new ProfilModel
        {
            OgrenciNo = ogr.OgrenciNo,
            AdSoyad = ogr.AdSoyad,
            Bolum = ogr.Bolum.Ad,
            TcKilitli = ogr.ProfilTamam && !string.IsNullOrEmpty(ogr.TcKimlikNo),
            TcKimlikNo = ogr.TcKimlikNo,
            Iban = string.IsNullOrEmpty(ogr.Iban) ? null : Dogrulama.IbanBicimle(ogr.Iban),
            Eposta = ogr.Eposta,
            Telefon = ogr.Telefon
        });
    }

    private async Task ProfilViewBagAsync(int ogrenciId)
    {
        var katilimlar = await _db.Katilimlar.AsNoTracking().Include(k => k.Donem)
            .Where(k => k.OgrenciId == ogrenciId).OrderByDescending(k => k.BaslangicTarihi).ToListAsync();
        ViewBag.Katilimlar = katilimlar;
        var aktif = katilimlar.FirstOrDefault(k => k.Durum == KatilimDurumu.Aktif) ?? katilimlar.FirstOrDefault();
        if (aktif != null)
        {
            ViewBag.Birim = (await _erisim.AktifBirimAsync(aktif.Id))?.Birim.Ad;
            ViewBag.Danisman = (await _erisim.AktifDanismanAsync(aktif.Id))?.Danisman.GorunenAd;
            var bugun = Saat.Bugun;
            ViewBag.AyOzet = await _hesap.AylikOzetAsync(aktif.Id, bugun.Year, bugun.Month);
        }
    }

    [HttpPost]
    public async Task<IActionResult> Profil(ProfilModel m)
    {
        var ogr = await _db.Ogrenciler.Include(o => o.Bolum).FirstOrDefaultAsync(o => o.KullaniciId == KullaniciId);
        if (ogr == null) return RedirectToAction("YetkisizErisim", "Hesap");

        m.OgrenciNo = ogr.OgrenciNo;
        m.AdSoyad = ogr.AdSoyad;
        m.Bolum = ogr.Bolum.Ad;
        m.TcKilitli = ogr.ProfilTamam && !string.IsNullOrEmpty(ogr.TcKimlikNo);
        if (m.TcKilitli)
        {
            m.TcKimlikNo = ogr.TcKimlikNo;
            ModelState.Remove(nameof(m.TcKimlikNo));
        }

        var tc = (m.TcKimlikNo ?? "").Trim();
        var iban = Dogrulama.IbanTemizle(m.Iban);
        var tel = Dogrulama.TelefonTemizle(m.Telefon);

        if (!m.TcKilitli && !Dogrulama.TcGecerliMi(tc))
            ModelState.AddModelError(nameof(m.TcKimlikNo), "Geçerli bir T.C. kimlik numarası girin.");
        else if (!m.TcKilitli && await _db.Ogrenciler.AnyAsync(o => o.TcKimlikNo == tc && o.Id != ogr.Id))
            ModelState.AddModelError(nameof(m.TcKimlikNo), "Bu T.C. kimlik numarası başka bir kayıtta kullanılıyor. Fakülte Sekreterliği ile görüşün.");
        if (!Dogrulama.IbanGecerliMi(iban))
            ModelState.AddModelError(nameof(m.Iban), "Geçerli bir TR IBAN girin (TR ile başlayan 26 karakter).");
        if (tel.Length is < 10 or > 11)
            ModelState.AddModelError(nameof(m.Telefon), "Telefon numarası 10 veya 11 haneli olmalıdır.");

        if (!ModelState.IsValid)
        {
            await ProfilViewBagAsync(ogr.Id);
            return View(m);
        }

        var degisen = new List<string>();
        if (!m.TcKilitli && ogr.TcKimlikNo != tc) { ogr.TcKimlikNo = tc; degisen.Add("TC"); }
        if (ogr.Iban != iban) { ogr.Iban = iban; degisen.Add("IBAN"); }
        var eposta = m.Eposta!.Trim();
        if (ogr.Eposta != eposta) { ogr.Eposta = eposta; degisen.Add("E-posta"); }
        if (ogr.Telefon != tel) { ogr.Telefon = tel; degisen.Add("Telefon"); }
        bool ilkTamamlama = !ogr.ProfilTamam;
        ogr.ProfilTamam = true;
        ogr.GuncellemeTarihi = Saat.Simdi;
        await _denetim.YazAsync(ilkTamamlama ? "ProfilTamamlandi" : "ProfilGuncellendi", "Ogrenci", ogr.Id,
            degisen.Count == 0 ? "Değişiklik yok" : "Değişen alanlar: " + string.Join(", ", degisen), kaydet: false);
        await _db.SaveChangesAsync();
        Basari(ilkTamamlama ? "Profiliniz tamamlandı. Şimdi ders programınızı girip çalışma planınızı oluşturabilirsiniz." : "Profil bilgileriniz güncellendi.");
        return ilkTamamlama ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Profil));
    }

    // ------------------------------------------------------------------ DERS PROGRAMI
    [HttpGet]
    public async Task<IActionResult> DersProgrami()
    {
        var k = await KatilimAsync();
        if (k == null) return KatilimYok();
        ViewBag.Katilim = k;
        var dersler = await _db.DersBeyanlari.AsNoTracking().Where(d => d.KatilimId == k.Id).ToListAsync();
        return View(dersler);
    }

    /// <summary>secim: "1-Sabah", "3-OgledenSonra" ...  adlar[1] = ders adı</summary>
    [HttpPost]
    public async Task<IActionResult> DersProgrami(string[]? secim, Dictionary<int, string>? adlar)
    {
        var k = await KatilimAsync();
        if (k == null) return KatilimYok();
        if (k.Durum != KatilimDurumu.Aktif) { Hata("Aktif katılımınız yok."); return RedirectToAction(nameof(DersProgrami)); }

        var eski = await _db.DersBeyanlari.Where(d => d.KatilimId == k.Id).ToListAsync();
        _db.DersBeyanlari.RemoveRange(eski);
        var yeni = new List<DersBeyani>();
        foreach (var s in secim ?? Array.Empty<string>())
        {
            var p = s.Split('-');
            if (p.Length != 2 || !int.TryParse(p[0], out var gun) || gun is < 1 or > 5 || !Enum.TryParse<Dilim>(p[1], out var dilim) || dilim == Dilim.TamGun) continue;
            if (yeni.Any(y => y.HaftaGunu == gun && y.Dilim == dilim)) continue;
            string? ad = adlar != null && adlar.TryGetValue(gun, out var a) && !string.IsNullOrWhiteSpace(a) ? a.Trim() : null;
            if (ad != null && ad.Length > 150) ad = ad[..150];
            yeni.Add(new DersBeyani { KatilimId = k.Id, HaftaGunu = gun, Dilim = dilim, DersAdi = ad, BeyanZamani = Saat.Simdi });
        }
        _db.DersBeyanlari.AddRange(yeni);
        await _denetim.YazAsync("DersProgramiBeyani", "Katilim", k.Id, $"{yeni.Count} dilim", kaydet: false);
        await _db.SaveChangesAsync();
        Basari("Ders programı beyanınız kaydedildi. Takvimde ders olan günler sarı gösterilir.");
        return RedirectToAction(nameof(Plan));
    }

    // ------------------------------------------------------------------ AYLIK PLAN
    [HttpGet]
    public async Task<IActionResult> Plan(int? yil, int? ay)
    {
        var k = await KatilimAsync();
        if (k == null) return KatilimYok();
        (int y, int a) = AyDuzelt(yil, ay);
        return View(await PlanModeliAsync(k, y, a, null, null));
    }

    private async Task<PlanSayfasiModel> PlanModeliAsync(Katilim k, int yil, int ay, List<PlanSecimi>? gonderilen, string? ogrNotu)
    {
        var plan = await _db.AylikPlanlar.Include(p => p.Gunler)
            .FirstOrDefaultAsync(p => p.KatilimId == k.Id && p.Yil == yil && p.Ay == ay);
        var (duz, neden) = await _plan.DuzenlenebilirMiAsync(k, plan, yil, ay);

        AylikPlan? gosterilecek = plan;
        if (gonderilen != null)
        {
            gosterilecek = new AylikPlan { Yil = yil, Ay = ay, Durum = plan?.Durum ?? PlanDurumu.Taslak };
            gosterilecek.Gunler = gonderilen.Select(s => new PlanGunu { Tarih = s.Tarih, Dilim = s.Dilim, Aciklama = s.Aciklama }).ToList();
        }

        return new PlanSayfasiModel
        {
            Katilim = k,
            Yil = yil,
            Ay = ay,
            Plan = plan,
            Takvim = await _plan.TakvimAsync(k, yil, ay, gosterilecek, duz),
            Duzenlenebilir = duz,
            KilitNedeni = neden,
            HaftalikEnAz = await _ayar.IntAsync(AyarAnahtar.HaftalikEnAzGun),
            HaftalikEnFazla = await _ayar.IntAsync(AyarAnahtar.HaftalikEnFazlaGun),
            Ozet = plan == null ? null : await _hesap.AylikOzetAsync(k.Id, yil, ay),
            Gecmis = plan == null ? new() : await _db.PlanGecmisleri.AsNoTracking().Include(g => g.Kullanici)
                .Where(g => g.PlanId == plan.Id).OrderByDescending(g => g.Zaman).ToListAsync(),
            OgrenciNotu = ogrNotu ?? plan?.OgrenciNotu
        };
    }

    [HttpPost]
    public async Task<IActionResult> Plan(int yil, int ay, string islem, string? ogrenciNotu)
    {
        var k = await KatilimAsync();
        if (k == null) return KatilimYok();
        (yil, ay) = AyDuzelt(yil, ay);

        var plan = await _db.AylikPlanlar.Include(p => p.Gunler)
            .FirstOrDefaultAsync(p => p.KatilimId == k.Id && p.Yil == yil && p.Ay == ay);
        var (duz, neden) = await _plan.DuzenlenebilirMiAsync(k, plan, yil, ay);
        if (!duz) { Hata(neden); return RedirectToAction(nameof(Plan), new { yil, ay }); }

        bool gonder = islem == "gonder" || plan?.Durum == PlanDurumu.Gonderildi;
        var bugun = Saat.Bugun;
        var ayBas = PlanServisi.AyBasi(yil, ay);
        var aySon = PlanServisi.AySonu(yil, ay);
        int tam = await _ayar.IntAsync(AyarAnahtar.TamGunDakika);
        int yarim = await _ayar.IntAsync(AyarAnahtar.YarimGunDakika);

        // Bugün ve geçmiş günler değiştirilemez; mevcut hâlleri korunur.
        var secimler = new List<PlanSecimi>();
        if (plan != null)
            secimler.AddRange(plan.Gunler.Where(g => g.Tarih <= bugun).Select(g => new PlanSecimi { Tarih = g.Tarih, Dilim = g.Dilim, Aciklama = g.Aciklama }));
        for (var t = ayBas; t <= aySon; t = t.AddDays(1))
        {
            if (t <= bugun) continue;
            var deger = Request.Form[$"gun_{t.Day}"].ToString();
            if (string.IsNullOrEmpty(deger) || !Enum.TryParse<Dilim>(deger, out var dilim)) continue;
            var aciklama = Request.Form[$"not_{t.Day}"].ToString().Trim();
            if (aciklama.Length > 500) aciklama = aciklama[..500];
            secimler.Add(new PlanSecimi { Tarih = t, Dilim = dilim, Aciklama = string.IsNullOrEmpty(aciklama) ? null : aciklama });
        }
        ogrenciNotu = string.IsNullOrWhiteSpace(ogrenciNotu) ? null : ogrenciNotu.Trim();
        if (ogrenciNotu?.Length > 1000) ogrenciNotu = ogrenciNotu[..1000];

        var sonuc = await _plan.DogrulaAsync(k, yil, ay, secimler, gonder);
        if (!sonuc.Basarili)
        {
            var model = await PlanModeliAsync(k, yil, ay, secimler, ogrenciNotu);
            model.Hatalar = sonuc.Hatalar;
            model.Uyarilar = sonuc.Uyarilar;
            return View(model);
        }

        bool yeni = plan == null;
        if (plan == null)
        {
            plan = new AylikPlan { KatilimId = k.Id, Yil = yil, Ay = ay, OlusturmaZamani = Saat.Simdi, Surum = 0 };
            _db.AylikPlanlar.Add(plan);
        }
        else
        {
            var silinecek = plan.Gunler.Where(g => g.Tarih > bugun).ToList();
            _db.PlanGunleri.RemoveRange(silinecek);
        }
        foreach (var s in secimler.Where(x => x.Tarih > bugun))
            plan.Gunler.Add(new PlanGunu { Tarih = s.Tarih, Dilim = s.Dilim, Aciklama = s.Aciklama, PlanlananDakika = s.Dilim == Dilim.TamGun ? tam : yarim });

        var oncekiDurum = plan.Durum;
        plan.OgrenciNotu = ogrenciNotu;
        plan.Surum++;
        plan.SonDegisiklikZamani = Saat.Simdi;
        if (gonder)
        {
            plan.Durum = PlanDurumu.Gonderildi;
            plan.GonderimZamani = Saat.Simdi;
            plan.OnayZamani = null;
            plan.OnaylayanId = null;
        }
        else if (!yeni && oncekiDurum == PlanDurumu.DuzeltmeIstendi)
        {
            plan.Durum = PlanDurumu.DuzeltmeIstendi;
        }
        else
        {
            plan.Durum = PlanDurumu.Taslak;
        }
        await _db.SaveChangesAsync();

        string islemAdi = gonder ? (oncekiDurum == PlanDurumu.Taslak || yeni ? "Gönderildi" : "Yeniden gönderildi") : "Taslak kaydedildi";
        _db.PlanGecmisleri.Add(new PlanGecmisi
        {
            PlanId = plan.Id, Surum = plan.Surum, Islem = islemAdi,
            GunlerOzeti = PlanServisi.GunlerOzeti(plan.Gunler), Not = ogrenciNotu, KullaniciId = KullaniciId, Zaman = Saat.Simdi
        });
        if (gonder)
            _bildirim.Ekle(await _bildirim.DekanlikKullanicilariAsync(), "Çalışma planı onay bekliyor",
                $"{k.Ogrenci.AdSoyad} ({k.Ogrenci.OgrenciNo}) {Bicim.AyYil(yil, ay)} planını {islemAdi.ToLower()}.", $"/Dekanlik/PlanDetay/{plan.Id}");
        await _db.SaveChangesAsync();

        foreach (var u in sonuc.Uyarilar) Uyari(u);
        Basari(gonder ? $"{Bicim.AyYil(yil, ay)} planınız onaya gönderildi ({plan.Gunler.Count} gün)." : "Planınız taslak olarak kaydedildi. Onaya göndermeyi unutmayın.");
        return RedirectToAction(nameof(Plan), new { yil, ay });
    }

    // ------------------------------------------------------------------ İZİN
    /// <summary>tarih: takvimden "İzin al" ile gelindiğinde form o güne göre dolar.</summary>
    [HttpGet]
    public async Task<IActionResult> Izinler(DateTime? tarih)
    {
        var k = await KatilimAsync();
        if (k == null) return KatilimYok();
        var gun = tarih?.Date ?? Saat.Bugun.AddDays(1);
        return View(await IzinModeliAsync(k, new IzinFormModel { Baslangic = gun, Bitis = gun }));
    }

    private async Task<IzinSayfasiModel> IzinModeliAsync(Katilim k, IzinFormModel form) => new IzinSayfasiModel
    {
        Katilim = k,
        Bakiye = await _hesap.IzinBakiyeAsync(k.Id),
        Talepler = await _db.IzinTalepleri.AsNoTracking().Include(t => t.KararVeren).Where(t => t.KatilimId == k.Id).OrderByDescending(t => t.BasvuruTarihi).ToListAsync(),
        Hareketler = await _db.IzinHareketleri.AsNoTracking().Where(h => h.KatilimId == k.Id).OrderByDescending(h => h.Zaman).ToListAsync(),
        Form = form,
        SaglikRaporuKotadanDuser = await _ayar.BoolAsync(AyarAnahtar.SaglikRaporuKotadanDuser)
    };

    [HttpPost]
    public async Task<IActionResult> Izinler([Bind(Prefix = "Form")] IzinFormModel form)
    {
        var k = await KatilimAsync();
        if (k == null) return KatilimYok();
        if (!ModelState.IsValid) return View(await IzinModeliAsync(k, form));
        var s = await _izin.TalepOlusturAsync(k, KullaniciId, form.Baslangic!.Value, form.Bitis!.Value, form.Tur, form.Gerekce, form.Aciklama, form.Belge);
        if (!s.Basarili)
        {
            ModelState.AddModelError("", s.Mesaj);
            return View(await IzinModeliAsync(k, form));
        }
        Basari(s.Mesaj);
        return RedirectToAction(nameof(Izinler));
    }

    /// <summary>Takvimdeki gün için hızlı izin hesaplaması (JSON).</summary>
    [HttpGet]
    public async Task<IActionResult> IzinHesapla(DateTime bas, DateTime bit)
    {
        var k = await KatilimAsync();
        if (k == null || bit < bas || (bit - bas).TotalDays > 31) return Json(new { gun = 0, saat = "0" });
        var (gun, dakika, adet) = await _izin.PlanliGunlerAsync(k.Id, bas.Date, bit.Date);
        var b = await _hesap.IzinBakiyeAsync(k.Id);
        return Json(new { gun = Bicim.Gun(gun), adet, saat = Bicim.SaatMetni(dakika), kalan = Bicim.Gun(b.Kalan), talepEdilebilir = Bicim.Gun(b.TalepEdilebilir), sonra = Bicim.Gun(b.Kalan - gun) });
    }

    [HttpPost]
    public async Task<IActionResult> IzinIptal(int id)
    {
        var k = await KatilimAsync();
        if (k == null) return KatilimYok();
        bool benim = await _db.IzinTalepleri.AnyAsync(t => t.Id == id && t.KatilimId == k.Id);
        if (!benim) return Forbid();
        Sonuc(await _izin.IptalAsync(id, KullaniciId, false, null));
        return RedirectToAction(nameof(Izinler));
    }

    // ------------------------------------------------------------------ DEVAM / KAREKOD
    [HttpGet]
    public async Task<IActionResult> Devam(int? yil, int? ay)
    {
        var k = await KatilimAsync();
        if (k == null) return KatilimYok();
        (int y, int a) = AyDuzelt(yil, ay);
        ViewBag.Katilim = k;
        ViewBag.Yil = y;
        ViewBag.Ay = a;
        ViewBag.Kayitlar = await _db.DevamKayitlari.AsNoTracking().Include(d => d.KarekodOturumu)
            .Where(d => d.KatilimId == k.Id && d.Tarih.Year == y && d.Tarih.Month == a).OrderBy(d => d.Tarih).ToListAsync();
        ViewBag.Duzeltmeler = await _db.DevamDuzeltmeleri.AsNoTracking().Include(d => d.Kullanici)
            .Where(d => d.KatilimId == k.Id).OrderByDescending(d => d.Zaman).Take(20).ToListAsync();
        ViewBag.AktifOturumVar = (await _devam.AktifOturumlarAsync()).Count > 0;
        return View(await _hesap.AylikOzetAsync(k.Id, y, a));
    }

    [HttpPost]
    public async Task<IActionResult> KodGir(string kod)
    {
        var s = await _devam.KarekodOkutAsync(KullaniciId, null, kod);
        Sonuc(s);
        return RedirectToAction(nameof(Devam));
    }

    // ------------------------------------------------------------------ GÖREVLER
    public async Task<IActionResult> Gorevler()
    {
        var k = await KatilimAsync();
        if (k == null) return KatilimYok();
        var ids = await _db.Katilimlar.Where(x => x.OgrenciId == k.OgrenciId).Select(x => x.Id).ToListAsync();
        var gorevler = await _db.Gorevler.AsNoTracking()
            .Include(g => g.Danisman)
            .Include(g => g.Gecmis).ThenInclude(h => h.Kullanici)
            .Where(g => ids.Contains(g.KatilimId))
            .OrderBy(g => g.Durum).ThenByDescending(g => g.AtanmaTarihi).ToListAsync();
        return View(gorevler);
    }

    // ------------------------------------------------------------------ GEÇMİŞ
    public async Task<IActionResult> Gecmis()
    {
        var ogrId = await _db.Ogrenciler.Where(o => o.KullaniciId == KullaniciId).Select(o => o.Id).FirstOrDefaultAsync();
        var katilimlar = await _db.Katilimlar.AsNoTracking().Include(k => k.Donem)
            .Where(k => k.OgrenciId == ogrId).OrderByDescending(k => k.BaslangicTarihi).ToListAsync();
        var satirlar = new List<GecmisSatiri>();
        var bugun = Saat.Bugun;
        foreach (var k in katilimlar)
        {
            var bas = new DateTime(k.BaslangicTarihi.Year, k.BaslangicTarihi.Month, 1);
            var sonTarih = k.BitisTarihi.HasValue && k.BitisTarihi.Value < bugun ? k.BitisTarihi.Value : bugun;
            var son = new DateTime(sonTarih.Year, sonTarih.Month, 1);
            for (var t = son; t >= bas; t = t.AddMonths(-1))
                satirlar.Add(new GecmisSatiri { Katilim = k, Ozet = await _hesap.AylikOzetAsync(k.Id, t.Year, t.Month) });
        }
        return View(satirlar);
    }
}
