using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Controllers;

/// <summary>Bölüm Başkanı: yalnızca kendi bölümündeki İŞKUR öğrencileri.</summary>
[Authorize(Roles = Roller.BolumBaskani)]
public class BolumController : TemelController
{
    private readonly AppDbContext _db;
    private readonly ErisimServisi _erisim;
    private readonly HesapServisi _hesap;
    private readonly BildirimServisi _bildirim;
    private readonly DenetimServisi _denetim;

    public BolumController(AppDbContext db, ErisimServisi erisim, HesapServisi hesap, BildirimServisi bildirim, DenetimServisi denetim)
    {
        _db = db; _erisim = erisim; _hesap = hesap; _bildirim = bildirim; _denetim = denetim;
    }

    private int BolumId => User.BolumId() ?? -1;

    public async Task<IActionResult> Index()
    {
        var bugun = Saat.Bugun;
        var kapsam = _erisim.KapsamliKatilimlar(User);
        var aktif = kapsam.Where(k => k.Durum == KatilimDurumu.Aktif);
        var ids = await aktif.Select(k => k.Id).ToListAsync();
        var ozet = await _hesap.AylikOzetlerAsync(ids, bugun.Year, bugun.Month);

        ViewBag.Bolum = await _db.Bolumler.Where(b => b.Id == BolumId).Select(b => b.Ad).FirstOrDefaultAsync();
        ViewBag.AktifOgrenci = ids.Count;
        ViewBag.Danismansiz = await aktif.Where(k => !k.DanismanAtamalari.Any(a => a.BitisTarihi == null))
            .Select(k => new SecimOgesi { Id = k.Id, Ad = k.Ogrenci.Ad + " " + k.Ogrenci.Soyad + " (" + k.Ogrenci.OgrenciNo + ")" }).ToListAsync();
        ViewBag.YeniBildirim = await _db.DevamsizlikBildirimleri.CountAsync(b => b.Durum == BildirimDurumu.Yeni && b.Katilim.Ogrenci.BolumId == BolumId);
        ViewBag.BekleyenIzin = await _db.IzinTalepleri.CountAsync(i => i.Durum == IzinDurumu.Bekliyor && i.Katilim.Ogrenci.BolumId == BolumId);
        ViewBag.BugunPlanli = ozet.Values.Count(o => o.Gunler.TryGetValue(bugun.Day, out _));
        ViewBag.BugunGelen = ozet.Values.Count(o => o.Gunler.TryGetValue(bugun.Day, out var g) && (g.Kod == "1" || g.Kod == "E"));
        ViewBag.AyPlanlanan = ozet.Values.Sum(o => o.PlanlananGun);
        ViewBag.AyGerceklesen = ozet.Values.Sum(o => o.GerceklesenGun);
        ViewBag.AySaat = ozet.Values.Sum(o => o.GerceklesenDakika);
        ViewBag.AcikGorev = await _db.Gorevler.CountAsync(g => g.Durum == GorevDurumu.Atandi && g.Katilim.Ogrenci.BolumId == BolumId);
        ViewBag.SonBildirimler = await _db.DevamsizlikBildirimleri.AsNoTracking().Include(b => b.Katilim).ThenInclude(k => k.Ogrenci).Include(b => b.Bildiren)
            .Where(b => b.Katilim.Ogrenci.BolumId == BolumId && b.Durum == BildirimDurumu.Yeni).OrderByDescending(b => b.BildirimZamani).Take(5).ToListAsync();
        return View(await _hesap.UyarilarAsync(kapsam));
    }

    // ------------------------------------------------------------------ DANIŞMAN ATAMALARI
    public async Task<IActionResult> DanismanAtamalari(bool? sadeceDanismansiz)
    {
        var danismanlar = await _db.Kullanicilar.AsNoTracking().Where(k => k.Rol == Rol.Danisman && k.Aktif && k.BolumId == BolumId).OrderBy(k => k.AdSoyad).ToListAsync();
        var q = _erisim.KapsamliKatilimlar(User).Where(k => k.Durum == KatilimDurumu.Aktif);
        if (sadeceDanismansiz == true) q = q.Where(k => !k.DanismanAtamalari.Any(a => a.BitisTarihi == null));
        var satirlar = await q.AsNoTracking().OrderBy(k => k.Ogrenci.Ad).Select(k => new KayitSatiri
        {
            KatilimId = k.Id,
            OgrenciNo = k.Ogrenci.OgrenciNo,
            AdSoyad = k.Ogrenci.Ad + " " + k.Ogrenci.Soyad,
            Bolum = k.Ogrenci.Bolum.Ad,
            Durum = k.Durum,
            Birim = k.BirimAtamalari.Where(a => a.BitisTarihi == null).Select(a => a.Birim.Ad).FirstOrDefault(),
            Danisman = k.DanismanAtamalari.Where(a => a.BitisTarihi == null).Select(a => (a.Danisman.Unvan != null ? a.Danisman.Unvan + " " : "") + a.Danisman.AdSoyad).FirstOrDefault()
        }).ToListAsync();
        var sayilar = await _db.DanismanAtamalari.Where(a => a.BitisTarihi == null && a.Katilim.Durum == KatilimDurumu.Aktif)
            .GroupBy(a => a.DanismanId).Select(g => new { g.Key, Sayi = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Sayi);
        ViewBag.Danismanlar = danismanlar;
        ViewBag.Sayilar = sayilar;
        ViewBag.SadeceDanismansiz = sadeceDanismansiz == true;
        return View(satirlar);
    }

    // ------------------------------------------------------------------ DEVAMSIZLIK BİLDİRİMLERİ
    public async Task<IActionResult> Bildirimler(BildirimDurumu? durum)
    {
        var q = _db.DevamsizlikBildirimleri.AsNoTracking()
            .Include(b => b.Katilim).ThenInclude(k => k.Ogrenci).Include(b => b.Bildiren).Include(b => b.IslemYapan)
            .Where(b => b.Katilim.Ogrenci.BolumId == BolumId);
        if (durum.HasValue) q = q.Where(b => b.Durum == durum);
        ViewBag.Durum = durum;
        return View(await q.OrderBy(b => b.Durum == BildirimDurumu.Yeni ? 0 : 1).ThenByDescending(b => b.BildirimZamani).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> BildirimIslem(int id, string islem, string? not)
    {
        var b = await _db.DevamsizlikBildirimleri.Include(x => x.Katilim).ThenInclude(k => k.Ogrenci).FirstOrDefaultAsync(x => x.Id == id);
        if (b == null || b.Katilim.Ogrenci.BolumId != BolumId) return NotFound();
        if (islem == "ilet" && string.IsNullOrWhiteSpace(not)) { Hata("Dekanlığa iletirken açıklama yazın."); return RedirectToAction(nameof(Bildirimler)); }
        b.Durum = islem switch
        {
            "ilet" => BildirimDurumu.DekanligaIletildi,
            "kapat" => BildirimDurumu.Kapatildi,
            _ => BildirimDurumu.Incelendi
        };
        b.BolumNotu = string.IsNullOrWhiteSpace(not) ? b.BolumNotu : not.Trim();
        b.IslemYapanId = KullaniciId;
        b.IslemZamani = Saat.Simdi;
        if (b.Durum == BildirimDurumu.DekanligaIletildi)
            _bildirim.Ekle(await _bildirim.DekanlikKullanicilariAsync(), "Bölümden devamsızlık bildirimi",
                $"{b.Katilim.Ogrenci.AdSoyad}: {b.Tarih:dd.MM.yyyy} • {not}", "/Dekanlik/DevamsizlikBildirimleri");
        await _denetim.YazAsync("DevamsizlikBildirimi_" + b.Durum, "DevamsizlikBildirimi", id, not, kaydet: false);
        await _db.SaveChangesAsync();
        Basari(b.Durum == BildirimDurumu.DekanligaIletildi ? "Bildirim dekanlığa iletildi." : "Bildirim güncellendi.");
        return RedirectToAction(nameof(Bildirimler));
    }

    // ------------------------------------------------------------------ GÖREV VE DEĞERLENDİRMELER
    public async Task<IActionResult> Gorevler(GorevDurumu? durum, int? danismanId)
    {
        var q = _db.Gorevler.AsNoTracking().Include(g => g.Katilim).ThenInclude(k => k.Ogrenci).Include(g => g.Danisman)
            .Where(g => g.Katilim.Ogrenci.BolumId == BolumId);
        if (durum.HasValue) q = q.Where(g => g.Durum == durum);
        if (danismanId.HasValue) q = q.Where(g => g.DanismanId == danismanId);
        ViewBag.Durum = durum;
        ViewBag.DanismanId = danismanId;
        ViewBag.Danismanlar = await _db.Kullanicilar.Where(k => k.Rol == Rol.Danisman && k.BolumId == BolumId).OrderBy(k => k.AdSoyad).ToListAsync();
        ViewBag.Notlar = await _db.DanismanNotlari.AsNoTracking().Include(n => n.Yazan).Include(n => n.Katilim).ThenInclude(k => k.Ogrenci)
            .Where(n => n.Katilim.Ogrenci.BolumId == BolumId).OrderByDescending(n => n.Zaman).Take(30).ToListAsync();
        return View(await q.OrderByDescending(g => g.AtanmaTarihi).ToListAsync());
    }
}
