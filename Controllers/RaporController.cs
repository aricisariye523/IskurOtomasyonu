using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Controllers;

/// <summary>Raporlar: ekranda görüntüleme ve aynı filtrelerle Excel / CSV dışa aktarma. Kapsam role göre daraltılır.</summary>
[Authorize(Roles = Roller.Yonetim)]
public class RaporController : TemelController
{
    private readonly AppDbContext _db;
    private readonly RaporServisi _rapor;
    private readonly DenetimServisi _denetim;

    public RaporController(AppDbContext db, RaporServisi rapor, DenetimServisi denetim)
    {
        _db = db; _rapor = rapor; _denetim = denetim;
    }

    private RaporFiltre Duzelt(RaporFiltre f)
    {
        (f.Yil, f.Ay) = AyDuzelt(f.Yil == 0 ? null : f.Yil, f.Ay == 0 ? null : f.Ay);
        if (RaporTurleri.Liste.All(x => x.Kod != f.Tur)) f.Tur = "aylik-dokum";
        return f;
    }

    public async Task<IActionResult> Index(RaporFiltre f)
    {
        f = Duzelt(f);
        var rol = User.Rolu();
        var bolumId = User.BolumId();
        ViewBag.Filtre = f;
        ViewBag.Donemler = await _db.ProgramDonemleri.OrderByDescending(d => d.BaslangicTarihi).ToListAsync();
        ViewBag.Bolumler = rol == Rol.Dekanlik ? await _db.Bolumler.OrderBy(b => b.Ad).ToListAsync() : await _db.Bolumler.Where(b => b.Id == bolumId).ToListAsync();
        ViewBag.Birimler = await _db.Birimler.OrderBy(b => b.Ad).ToListAsync();
        ViewBag.Danismanlar = rol == Rol.Danisman ? new List<Kullanici>() :
            await _db.Kullanicilar.Where(k => k.Rol == Rol.Danisman && (rol == Rol.Dekanlik || k.BolumId == bolumId)).OrderBy(k => k.AdSoyad).ToListAsync();
        ViewBag.Ogrenciler = await _rapor.Sorgu(User, new RaporFiltre { Yil = f.Yil, Ay = f.Ay }, false)
            .OrderBy(k => k.Ogrenci.Ad).Select(k => new SecimOgesi { Id = k.Id, Ad = k.Ogrenci.Ad + " " + k.Ogrenci.Soyad + " (" + k.Ogrenci.OgrenciNo + ")" }).ToListAsync();
        var tablo = await _rapor.OlusturAsync(User, f);
        return View(tablo);
    }

    public async Task<IActionResult> Indir(RaporFiltre f, string bicim = "xlsx")
    {
        f = Duzelt(f);
        var tablo = await _rapor.OlusturAsync(User, f);
        bool hassas = ErisimServisi.HassasVeriGorebilir(User) && (f.Tur == "aylik-dokum" || f.Tur == "detayli-puantaj");
        await _denetim.YazAsync("RaporDisaAktarildi", "Rapor", f.Tur,
            $"{f.Tur} {f.Ay:00}/{f.Yil} • {tablo.Satirlar.Count} satır • {bicim}{(hassas ? " • T.C./IBAN içerir" : "")}");
        var ad = $"{f.Tur}_{f.Yil}_{f.Ay:00}_{Saat.Simdi:yyyyMMdd_HHmm}";
        return bicim == "csv"
            ? File(DisaAktarim.Csv(tablo), "text/csv; charset=utf-8", ad + ".csv")
            : File(DisaAktarim.Xlsx(tablo), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ad + ".xlsx");
    }
}

/// <summary>Kullanıcının uygulama içi bildirimleri.</summary>
public class BildirimController : TemelController
{
    private readonly AppDbContext _db;
    public BildirimController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(int sayfa = 1)
    {
        var q = _db.Bildirimler.AsNoTracking().Where(b => b.AliciId == KullaniciId);
        int toplam = await q.CountAsync();
        sayfa = Math.Max(1, sayfa);
        ViewBag.Sayfa = sayfa;
        ViewBag.SayfaSayisi = Math.Max(1, (int)Math.Ceiling(toplam / 30.0));
        return View(await q.OrderByDescending(b => b.Zaman).Skip((sayfa - 1) * 30).Take(30).ToListAsync());
    }

    public async Task<IActionResult> Ac(int id)
    {
        var b = await _db.Bildirimler.FirstOrDefaultAsync(x => x.Id == id && x.AliciId == KullaniciId);
        if (b == null) return NotFound();
        if (!b.Okundu) { b.Okundu = true; await _db.SaveChangesAsync(); }
        return !string.IsNullOrEmpty(b.Baglanti) && Url.IsLocalUrl(b.Baglanti) ? LocalRedirect(b.Baglanti) : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> TumunuOku()
    {
        var liste = await _db.Bildirimler.Where(b => b.AliciId == KullaniciId && !b.Okundu).ToListAsync();
        foreach (var b in liste) b.Okundu = true;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>İzin belgeleri wwwroot dışında saklanır ve yalnızca yetki kapsamındaki kullanıcıya indirilir.</summary>
public class BelgeController : TemelController
{
    private readonly AppDbContext _db;
    private readonly ErisimServisi _erisim;
    private readonly IzinServisi _izin;
    private readonly DenetimServisi _denetim;

    public BelgeController(AppDbContext db, ErisimServisi erisim, IzinServisi izin, DenetimServisi denetim)
    {
        _db = db; _erisim = erisim; _izin = izin; _denetim = denetim;
    }

    public async Task<IActionResult> Izin(int id)
    {
        var t = await _db.IzinTalepleri.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (t == null || string.IsNullOrEmpty(t.BelgeDepoAdi) || !await _erisim.ErisebilirMiAsync(User, t.KatilimId)) return NotFound();
        var yol = Path.Combine(_izin.BelgeKlasoru(), Path.GetFileName(t.BelgeDepoAdi));
        if (!System.IO.File.Exists(yol)) return NotFound();
        await _denetim.YazAsync("BelgeGoruntulendi", "IzinTalebi", id);
        var tur = Path.GetExtension(yol).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            _ => "image/jpeg"
        };
        return PhysicalFile(yol, tur, t.BelgeDosyaAdi ?? Path.GetFileName(yol));
    }
}
