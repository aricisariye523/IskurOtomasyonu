using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Controllers;

/// <summary>Danışman Öğretim Elemanı: yalnızca kendisine atanmış öğrenciler.</summary>
[Authorize(Roles = Roller.Danisman)]
public class DanismanController : TemelController
{
    private readonly AppDbContext _db;
    private readonly ErisimServisi _erisim;
    private readonly HesapServisi _hesap;
    private readonly BildirimServisi _bildirim;
    private readonly DenetimServisi _denetim;

    public DanismanController(AppDbContext db, ErisimServisi erisim, HesapServisi hesap, BildirimServisi bildirim, DenetimServisi denetim)
    {
        _db = db; _erisim = erisim; _hesap = hesap; _bildirim = bildirim; _denetim = denetim;
    }

    public async Task<IActionResult> Index()
    {
        var bugun = Saat.Bugun;
        var kapsam = _erisim.KapsamliKatilimlar(User).Where(k => k.Durum == KatilimDurumu.Aktif);
        var ogrenciler = await kapsam.AsNoTracking().Include(k => k.Ogrenci).OrderBy(k => k.Ogrenci.Ad).ToListAsync();
        var ids = ogrenciler.Select(k => k.Id).ToList();
        ViewBag.Ozetler = await _hesap.AylikOzetlerAsync(ids, bugun.Year, bugun.Month);
        ViewBag.Bakiyeler = await _hesap.IzinBakiyeleriAsync(ids);
        ViewBag.Devamsizlik = await _hesap.DevamsizlikSayilariAsync(ids);
        ViewBag.AcikGorevler = await _db.Gorevler.AsNoTracking().Include(g => g.Katilim).ThenInclude(k => k.Ogrenci)
            .Where(g => ids.Contains(g.KatilimId) && g.Durum == GorevDurumu.Atandi).OrderBy(g => g.HedefTarih).ToListAsync();
        return View(ogrenciler);
    }

    // ------------------------------------------------------------------ GÖREVLER
    public async Task<IActionResult> Gorevler(GorevDurumu? durum, int? katilimId)
    {
        var ids = await _erisim.KapsamliKatilimlar(User).Select(k => k.Id).ToListAsync();
        var q = _db.Gorevler.AsNoTracking().Include(g => g.Katilim).ThenInclude(k => k.Ogrenci)
            .Include(g => g.Gecmis).ThenInclude(h => h.Kullanici)
            .Where(g => g.DanismanId == KullaniciId || ids.Contains(g.KatilimId));
        if (durum.HasValue) q = q.Where(g => g.Durum == durum);
        if (katilimId.HasValue) q = q.Where(g => g.KatilimId == katilimId);
        ViewBag.Durum = durum;
        ViewBag.KatilimId = katilimId;
        ViewBag.Ogrenciler = await _erisim.KapsamliKatilimlar(User).Where(k => k.Durum == KatilimDurumu.Aktif).Include(k => k.Ogrenci).OrderBy(k => k.Ogrenci.Ad).ToListAsync();
        return View(await q.OrderBy(g => g.Durum == GorevDurumu.Atandi ? 0 : 1).ThenBy(g => g.HedefTarih).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> GorevEkle(int katilimId, string baslik, string? aciklama, DateTime? hedefTarih)
    {
        if (!await _erisim.ErisebilirMiAsync(User, katilimId)) return NotFound();
        if (string.IsNullOrWhiteSpace(baslik)) { Hata("Görev başlığı zorunludur."); return GeriDon(Url.Action(nameof(Gorevler))); }
        var bugun = Saat.Bugun;
        if (hedefTarih.HasValue && hedefTarih.Value.Date < bugun) { Hata("Hedef tarih geçmiş olamaz."); return GeriDon(Url.Action(nameof(Gorevler))); }
        var g = new Gorev
        {
            KatilimId = katilimId, DanismanId = KullaniciId, Baslik = baslik.Trim(), Aciklama = aciklama?.Trim(),
            AtanmaTarihi = bugun, HedefTarih = hedefTarih?.Date, Durum = GorevDurumu.Atandi, OlusturmaZamani = Saat.Simdi
        };
        _db.Gorevler.Add(g);
        await _db.SaveChangesAsync();
        _db.GorevGecmisleri.Add(new GorevGecmisi { GorevId = g.Id, YeniDurum = GorevDurumu.Atandi, Not = "Görev atandı.", KullaniciId = KullaniciId, Zaman = Saat.Simdi });
        var ogrKul = await _db.Katilimlar.Where(k => k.Id == katilimId).Select(k => k.Ogrenci.KullaniciId).FirstOrDefaultAsync();
        if (ogrKul.HasValue) _bildirim.Ekle(ogrKul.Value, "Yeni görev", g.Baslik + (g.HedefTarih.HasValue ? $" • Hedef: {g.HedefTarih:dd.MM.yyyy}" : ""), "/Ogrenci/Gorevler");
        await _db.SaveChangesAsync();
        Basari("Görev atandı.");
        return GeriDon(Url.Action(nameof(Gorevler)));
    }

    /// <summary>Görev durumu güncellenir; önceki durum ve not GorevGecmisi'nde korunur.</summary>
    [HttpPost]
    public async Task<IActionResult> GorevDurum(int id, GorevDurumu durum, string? not)
    {
        var g = await _db.Gorevler.Include(x => x.Katilim).ThenInclude(k => k.Ogrenci).FirstOrDefaultAsync(x => x.Id == id);
        if (g == null || !await _erisim.ErisebilirMiAsync(User, g.KatilimId)) return NotFound();
        if (g.Durum == durum && string.IsNullOrWhiteSpace(not)) { Uyari("Durum değişmedi."); return GeriDon(Url.Action(nameof(Gorevler))); }
        _db.GorevGecmisleri.Add(new GorevGecmisi { GorevId = g.Id, EskiDurum = g.Durum, YeniDurum = durum, Not = not?.Trim(), KullaniciId = KullaniciId, Zaman = Saat.Simdi });
        g.Durum = durum;
        g.DurumTarihi = Saat.Simdi;
        if (!string.IsNullOrWhiteSpace(not))
            _db.DanismanNotlari.Add(new DanismanNotu { KatilimId = g.KatilimId, GorevId = g.Id, YazanId = KullaniciId, Not = not.Trim(), Zaman = Saat.Simdi });
        if (g.Katilim.Ogrenci.KullaniciId.HasValue)
            _bildirim.Ekle(g.Katilim.Ogrenci.KullaniciId.Value, $"Görev durumu: {durum.Ad()}", g.Baslik, "/Ogrenci/Gorevler");
        await _denetim.YazAsync("GorevDurumu", "Gorev", g.Id, durum.ToString(), kaydet: false);
        await _db.SaveChangesAsync();
        Basari("Görev durumu güncellendi; önceki durum geçmişte saklandı.");
        return GeriDon(Url.Action(nameof(Gorevler)));
    }

    // ------------------------------------------------------------------ NOT VE DEVAMSIZLIK BİLDİRİMİ
    [HttpPost]
    public async Task<IActionResult> NotEkle(int katilimId, string not)
    {
        if (!await _erisim.ErisebilirMiAsync(User, katilimId)) return NotFound();
        if (string.IsNullOrWhiteSpace(not)) { Hata("Not boş olamaz."); return GeriDon(); }
        _db.DanismanNotlari.Add(new DanismanNotu { KatilimId = katilimId, YazanId = KullaniciId, Not = not.Trim(), Zaman = Saat.Simdi });
        await _db.SaveChangesAsync();
        Basari("Değerlendirme notu tarih bilgisiyle kaydedildi.");
        return RedirectToAction("Detay", "Kayit", new { id = katilimId, sekme = "gorev" });
    }

    [HttpPost]
    public async Task<IActionResult> DevamsizlikBildir(int katilimId, DateTime tarih, string aciklama)
    {
        if (!await _erisim.ErisebilirMiAsync(User, katilimId)) return NotFound();
        if (string.IsNullOrWhiteSpace(aciklama)) { Hata("Açıklama zorunludur."); return GeriDon(); }
        if (tarih.Date > Saat.Bugun) { Hata("İleri tarih için devamsızlık bildirilemez."); return GeriDon(); }
        var k = await _db.Katilimlar.Include(x => x.Ogrenci).FirstAsync(x => x.Id == katilimId);
        _db.DevamsizlikBildirimleri.Add(new DevamsizlikBildirimi
        {
            KatilimId = katilimId, Tarih = tarih.Date, Aciklama = aciklama.Trim(), BildirenId = KullaniciId,
            BildirimZamani = Saat.Simdi, Durum = BildirimDurumu.Yeni
        });
        _bildirim.Ekle(await _bildirim.BolumBaskanlariAsync(k.Ogrenci.BolumId), "Danışmandan devamsızlık bildirimi",
            $"{k.Ogrenci.AdSoyad}: {tarih:dd.MM.yyyy} • {aciklama.Trim()}", "/Bolum/Bildirimler");
        await _denetim.YazAsync("DevamsizlikBildirildi", "Katilim", katilimId, $"{tarih:dd.MM.yyyy}", kaydet: false);
        await _db.SaveChangesAsync();
        Basari("Devamsızlık bölüm başkanına bildirildi.");
        return RedirectToAction("Detay", "Kayit", new { id = katilimId, sekme = "gorev" });
    }
}
