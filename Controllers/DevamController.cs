using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Controllers;

/// <summary>Günlük devam listesi, toplu işleme ve imza föyü çıktısı (fakülte dışı birimler için).</summary>
[Authorize(Roles = Roller.DekanlikVeBolum)]
public class DevamController : TemelController
{
    private readonly AppDbContext _db;
    private readonly ErisimServisi _erisim;
    private readonly DevamServisi _devam;

    public DevamController(AppDbContext db, ErisimServisi erisim, DevamServisi devam)
    {
        _db = db; _erisim = erisim; _devam = devam;
    }

    private async Task<List<GunlukDevamSatiri>> ListeAsync(DateTime tarih, int? birimId)
    {
        var kapsam = _erisim.KapsamliKatilimlar(User).Select(k => k.Id);
        var gunler = await _db.PlanGunleri.AsNoTracking()
            .Where(g => g.Tarih == tarih && kapsam.Contains(g.Plan.KatilimId)
                        && (g.Plan.Durum == PlanDurumu.Gonderildi || g.Plan.Durum == PlanDurumu.Onaylandi || g.Plan.Durum == PlanDurumu.DuzeltmeIstendi))
            .Select(g => new
            {
                g.Plan.KatilimId,
                g.Plan.Katilim.Ogrenci.OgrenciNo,
                AdSoyad = g.Plan.Katilim.Ogrenci.Ad + " " + g.Plan.Katilim.Ogrenci.Soyad,
                Bolum = g.Plan.Katilim.Ogrenci.Bolum.Ad,
                g.Dilim,
                g.PlanlananDakika,
                BirimId = g.Plan.Katilim.BirimAtamalari
                    .Where(a => a.BaslangicTarihi <= tarih && (a.BitisTarihi == null || a.BitisTarihi >= tarih))
                    .OrderByDescending(a => a.BaslangicTarihi).Select(a => (int?)a.BirimId).FirstOrDefault(),
                Birim = g.Plan.Katilim.BirimAtamalari
                    .Where(a => a.BaslangicTarihi <= tarih && (a.BitisTarihi == null || a.BitisTarihi >= tarih))
                    .OrderByDescending(a => a.BaslangicTarihi).Select(a => a.Birim.Ad).FirstOrDefault()
            }).ToListAsync();
        if (birimId.HasValue) gunler = gunler.Where(g => g.BirimId == birimId).ToList();

        var ids = gunler.Select(g => g.KatilimId).ToList();
        var devamlar = await _db.DevamKayitlari.AsNoTracking().Where(d => d.Tarih == tarih && ids.Contains(d.KatilimId)).ToListAsync();
        var izinliler = await _db.IzinTalepleri.AsNoTracking()
            .Where(i => ids.Contains(i.KatilimId) && i.Durum == IzinDurumu.Onaylandi && i.BaslangicTarihi <= tarih && i.BitisTarihi >= tarih)
            .Select(i => i.KatilimId).ToListAsync();

        return gunler.Select(g => new GunlukDevamSatiri
        {
            KatilimId = g.KatilimId, OgrenciNo = g.OgrenciNo, AdSoyad = g.AdSoyad, Bolum = g.Bolum, Birim = g.Birim,
            Dilim = g.Dilim, PlanDakika = g.PlanlananDakika,
            Devam = devamlar.FirstOrDefault(d => d.KatilimId == g.KatilimId),
            Izinli = izinliler.Contains(g.KatilimId)
        }).OrderBy(s => s.Birim).ThenBy(s => s.AdSoyad).ToList();
    }

    public async Task<IActionResult> Gunluk(DateTime? tarih, int? birimId, bool yazdir = false)
    {
        var t = (tarih ?? Saat.Bugun).Date;
        ViewBag.Tarih = t;
        ViewBag.BirimId = birimId;
        ViewBag.Yazdir = yazdir;
        var birimler = _db.Birimler.Where(b => b.Aktif);
        if (User.Rolu() == Rol.BolumBaskani)
        {
            int bolum = User.BolumId() ?? -1;
            birimler = birimler.Where(b => b.BolumId == bolum || b.BolumId == null);
        }
        ViewBag.Birimler = await birimler.OrderBy(b => b.Ad).ToListAsync();
        ViewBag.BirimAdi = birimId.HasValue ? (await _db.Birimler.FindAsync(birimId.Value))?.Ad : null;
        var liste = await ListeAsync(t, birimId);
        return yazdir ? View("ImzaFoyu", liste) : View(liste);
    }

    [HttpPost]
    public async Task<IActionResult> Isle(DateTime tarih, int? birimId, int[] katilimIdleri, string durum, string gerekce, string kaynak)
    {
        if (katilimIdleri == null || katilimIdleri.Length == 0) { Hata("Öğrenci seçilmedi."); return RedirectToAction(nameof(Gunluk), new { tarih = tarih.ToString("yyyy-MM-dd"), birimId }); }
        DevamDurumu? yeni = Enum.TryParse<DevamDurumu>(durum, out var d) ? d : null;
        var kay = kaynak == "imza" ? DevamKaynagi.ImzaFoyu : DevamKaynagi.Manuel;
        int basarili = 0;
        string? hata = null;
        foreach (var id in katilimIdleri)
        {
            if (!await _erisim.ErisebilirMiAsync(User, id)) continue;
            var s = await _devam.DevamIsleAsync(id, tarih, yeni, null, gerekce, KullaniciId, kay);
            if (s.Basarili) basarili++; else hata = s.Mesaj;
        }
        if (basarili > 0) Basari($"{basarili} öğrencinin devam kaydı işlendi."); else Hata(hata ?? "İşlem yapılamadı.");
        return RedirectToAction(nameof(Gunluk), new { tarih = tarih.ToString("yyyy-MM-dd"), birimId });
    }
}
