using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Controllers;

/// <summary>Dinamik karekod oturumları (yetkili) ve öğrencinin karekod okutması.</summary>
public class YoklamaController : TemelController
{
    private readonly AppDbContext _db;
    private readonly KarekodServisi _karekod;
    private readonly DevamServisi _devam;
    private readonly DenetimServisi _denetim;

    public YoklamaController(AppDbContext db, KarekodServisi karekod, DevamServisi devam, DenetimServisi denetim)
    {
        _db = db; _karekod = karekod; _devam = devam; _denetim = denetim;
    }

    // ------------------------------------------------------------ ÖĞRENCİ
    /// <summary>Telefon kamerasıyla okutulan karekod bu adrese yönlendirir.</summary>
    [HttpGet, Authorize(Roles = Roller.Ogrenci)]
    public async Task<IActionResult> Okut(int o, string k)
    {
        var oturum = await _db.KarekodOturumlari.AsNoTracking().Include(x => x.Birim).FirstOrDefaultAsync(x => x.Id == o);
        ViewBag.OturumId = o;
        ViewBag.Kod = k;
        return View(oturum);
    }

    [HttpPost, Authorize(Roles = Roller.Ogrenci)]
    public async Task<IActionResult> Okut(int o, string k, bool onay = true)
    {
        var s = await _devam.KarekodOkutAsync(KullaniciId, o, k);
        return View("Sonuc", s);
    }

    // ------------------------------------------------------------ YETKİLİ
    private IQueryable<KarekodOturumu> KapsamliOturumlar()
    {
        var q = _db.KarekodOturumlari.AsQueryable();
        if (User.Rolu() == Rol.BolumBaskani)
        {
            int uid = KullaniciId;
            q = q.Where(x => x.OlusturanId == uid);
        }
        return q;
    }

    private async Task<List<Birim>> KullanilabilirBirimlerAsync()
    {
        var q = _db.Birimler.Where(b => b.Aktif);
        if (User.Rolu() == Rol.BolumBaskani)
        {
            int bolum = User.BolumId() ?? -1;
            q = q.Where(b => b.BolumId == bolum);
        }
        return await q.OrderBy(b => b.Ad).ToListAsync();
    }

    [HttpGet, Authorize(Roles = Roller.DekanlikVeBolum)]
    public async Task<IActionResult> Oturumlar()
    {
        var simdi = Saat.Simdi;
        ViewBag.Birimler = await KullanilabilirBirimlerAsync();
        ViewBag.Simdi = simdi;
        var liste = await KapsamliOturumlar().AsNoTracking().Include(x => x.Birim).Include(x => x.Olusturan)
            .OrderByDescending(x => x.BaslangicZamani).Take(50).ToListAsync();
        var bugun = Saat.Bugun;
        var ids = liste.Select(x => x.Id).ToList();
        ViewBag.Sayilar = await _db.DevamKayitlari.Where(d => d.KarekodOturumuId != null && ids.Contains(d.KarekodOturumuId.Value))
            .GroupBy(d => d.KarekodOturumuId!.Value).Select(g => new { g.Key, Sayi = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Sayi);
        return View(liste);
    }

    [HttpPost, Authorize(Roles = Roller.DekanlikVeBolum)]
    public async Task<IActionResult> Olustur(string ad, int? birimId, DateTime tarih, string baslangic, string bitis)
    {
        if (string.IsNullOrWhiteSpace(ad)) { Hata("Oturum adı zorunludur."); return RedirectToAction(nameof(Oturumlar)); }
        if (!TimeSpan.TryParse(baslangic, out var bs) || !TimeSpan.TryParse(bitis, out var bt) || bt <= bs)
        {
            Hata("Saat aralığı geçersiz.");
            return RedirectToAction(nameof(Oturumlar));
        }
        if (User.Rolu() == Rol.BolumBaskani)
        {
            var izinli = await KullanilabilirBirimlerAsync();
            if (birimId == null || izinli.All(b => b.Id != birimId))
            {
                Hata("Bölüm başkanı yalnızca bölümüne bağlı birimler için karekod oturumu açabilir.");
                return RedirectToAction(nameof(Oturumlar));
            }
        }
        var o = new KarekodOturumu
        {
            Ad = ad.Trim(),
            BirimId = birimId,
            BaslangicZamani = tarih.Date + bs,
            BitisZamani = tarih.Date + bt,
            GizliAnahtar = KarekodServisi.YeniAnahtar(),
            OlusturanId = KullaniciId,
            OlusturmaZamani = Saat.Simdi
        };
        _db.KarekodOturumlari.Add(o);
        await _db.SaveChangesAsync();
        await _denetim.YazAsync("KarekodOturumuAcildi", "KarekodOturumu", o.Id, $"{o.Ad} {o.BaslangicZamani:dd.MM.yyyy HH:mm}-{o.BitisZamani:HH:mm}");
        Basari("Karekod oturumu oluşturuldu. Ekranı açıp fakülte girişindeki ekrana yansıtabilirsiniz.");
        return RedirectToAction(nameof(Oturumlar));
    }

    [HttpPost, Authorize(Roles = Roller.DekanlikVeBolum)]
    public async Task<IActionResult> Kapat(int id)
    {
        var o = await KapsamliOturumlar().FirstOrDefaultAsync(x => x.Id == id);
        if (o == null) return NotFound();
        o.Aktif = false;
        await _denetim.YazAsync("KarekodOturumuKapatildi", "KarekodOturumu", o.Id, kaydet: false);
        await _db.SaveChangesAsync();
        Basari("Oturum kapatıldı; bu oturumun kodları artık geçersiz.");
        return RedirectToAction(nameof(Oturumlar));
    }

    /// <summary>Tam ekran karekod gösterimi (fakülte girişindeki ekran / projeksiyon).</summary>
    [HttpGet, Authorize(Roles = Roller.DekanlikVeBolum)]
    public async Task<IActionResult> Ekran(int id)
    {
        var o = await KapsamliOturumlar().AsNoTracking().Include(x => x.Birim).FirstOrDefaultAsync(x => x.Id == id);
        if (o == null) return NotFound();
        return View(o);
    }

    [HttpGet, Authorize(Roles = Roller.DekanlikVeBolum)]
    public async Task<IActionResult> Kod(int id)
    {
        var o = await KapsamliOturumlar().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (o == null) return NotFound();
        var simdi = Saat.Simdi;
        bool aktif = o.Aktif && o.BaslangicZamani <= simdi && o.BitisZamani >= simdi;
        int sayi = await _db.DevamKayitlari.CountAsync(d => d.KarekodOturumuId == o.Id && d.Tarih == Saat.Bugun);
        if (!aktif)
            return Json(new { aktif = false, mesaj = o.Aktif ? (simdi < o.BaslangicZamani ? "Oturum henüz başlamadı" : "Oturumun süresi doldu") : "Oturum kapatıldı", sayi });
        var (kod, kalan, periyot) = await _karekod.GuncelKodAsync(o);
        var url = $"{Request.Scheme}://{Request.Host}{Url.Action(nameof(Okut), new { o = o.Id, k = kod })}";
        return Json(new { aktif = true, kod, kalan, periyot, url, sayi, saat = simdi.ToString("HH:mm:ss") });
    }
}
