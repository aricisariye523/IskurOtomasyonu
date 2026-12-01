using System.Security.Cryptography;
using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Controllers;

/// <summary>Dekanlık tanım ekranları: dönem, bölüm, birim, tatil, sınav dönemi, sistem ayarları ve kullanıcılar.</summary>
[Authorize(Roles = Roller.Dekanlik)]
public class TanimlarController : TemelController
{
    private readonly AppDbContext _db;
    private readonly DenetimServisi _denetim;
    private readonly AyarServisi _ayar;

    public TanimlarController(AppDbContext db, DenetimServisi denetim, AyarServisi ayar)
    {
        _db = db; _denetim = denetim; _ayar = ayar;
    }

    // ------------------------------------------------------------------ DÖNEMLER
    public async Task<IActionResult> Donemler(int? duzenle)
    {
        ViewBag.Duzenlenen = duzenle.HasValue ? await _db.ProgramDonemleri.FindAsync(duzenle.Value) : null;
        ViewBag.Sayilar = await _db.Katilimlar.GroupBy(k => k.DonemId).Select(g => new { g.Key, S = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.S);
        return View(await _db.ProgramDonemleri.OrderByDescending(d => d.BaslangicTarihi).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> DonemKaydet(int? id, string ad, DateTime baslangic, DateTime bitis, bool aktif)
    {
        if (string.IsNullOrWhiteSpace(ad) || bitis <= baslangic) { Hata("Ad zorunlu ve bitiş tarihi başlangıçtan sonra olmalıdır."); return RedirectToAction(nameof(Donemler)); }
        var d = id.HasValue ? await _db.ProgramDonemleri.FindAsync(id.Value) : new ProgramDonemi();
        if (d == null) return NotFound();
        d.Ad = ad.Trim(); d.BaslangicTarihi = baslangic.Date; d.BitisTarihi = bitis.Date; d.Aktif = aktif;
        if (!id.HasValue) _db.ProgramDonemleri.Add(d);
        await _denetim.YazAsync(id.HasValue ? "DonemGuncellendi" : "DonemEklendi", "ProgramDonemi", id, d.Ad, kaydet: false);
        await _db.SaveChangesAsync();
        Basari("Dönem kaydedildi.");
        return RedirectToAction(nameof(Donemler));
    }

    // ------------------------------------------------------------------ BÖLÜMLER
    public async Task<IActionResult> Bolumler(int? duzenle)
    {
        ViewBag.Duzenlenen = duzenle.HasValue ? await _db.Bolumler.FindAsync(duzenle.Value) : null;
        ViewBag.Sayilar = await _db.Ogrenciler.GroupBy(o => o.BolumId).Select(g => new { g.Key, S = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.S);
        return View(await _db.Bolumler.OrderBy(b => b.Ad).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> BolumKaydet(int? id, string kod, string ad, bool aktif)
    {
        kod = (kod ?? "").Trim().ToUpperInvariant();
        if (kod.Length == 0 || string.IsNullOrWhiteSpace(ad)) { Hata("Kod ve ad zorunludur."); return RedirectToAction(nameof(Bolumler)); }
        if (await _db.Bolumler.AnyAsync(b => b.Kod == kod && b.Id != (id ?? 0))) { Hata("Bu kod başka bir bölümde kullanılıyor."); return RedirectToAction(nameof(Bolumler)); }
        var b = id.HasValue ? await _db.Bolumler.FindAsync(id.Value) : new Bolum();
        if (b == null) return NotFound();
        b.Kod = kod; b.Ad = ad.Trim(); b.Aktif = aktif;
        if (!id.HasValue) _db.Bolumler.Add(b);
        await _denetim.YazAsync("BolumKaydedildi", "Bolum", id, b.Ad, kaydet: false);
        await _db.SaveChangesAsync();
        Basari("Bölüm kaydedildi.");
        return RedirectToAction(nameof(Bolumler));
    }

    // ------------------------------------------------------------------ BİRİMLER
    public async Task<IActionResult> Birimler(int? duzenle)
    {
        ViewBag.Duzenlenen = duzenle.HasValue ? await _db.Birimler.FindAsync(duzenle.Value) : null;
        ViewBag.Bolumler = await _db.Bolumler.OrderBy(b => b.Ad).ToListAsync();
        ViewBag.Sayilar = await _db.BirimAtamalari.Where(a => a.BitisTarihi == null).GroupBy(a => a.BirimId).Select(g => new { g.Key, S = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.S);
        return View(await _db.Birimler.Include(b => b.Bolum).OrderBy(b => b.Ad).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> BirimKaydet(int? id, string kod, string ad, string? konum, int? bolumId, bool aktif)
    {
        kod = (kod ?? "").Trim().ToUpperInvariant();
        if (kod.Length == 0 || string.IsNullOrWhiteSpace(ad)) { Hata("Kod ve ad zorunludur."); return RedirectToAction(nameof(Birimler)); }
        if (await _db.Birimler.AnyAsync(b => b.Kod == kod && b.Id != (id ?? 0))) { Hata("Bu kod başka bir birimde kullanılıyor."); return RedirectToAction(nameof(Birimler)); }
        var b = id.HasValue ? await _db.Birimler.FindAsync(id.Value) : new Birim();
        if (b == null) return NotFound();
        if (!aktif && b.Id > 0 && await _db.BirimAtamalari.AnyAsync(a => a.BirimId == b.Id && a.BitisTarihi == null))
            Uyari("Birim pasife alındı; bu birimde hâlâ etkin öğrenci ataması var. Atamaları öğrenci detayından taşıyın.");
        b.Kod = kod; b.Ad = ad.Trim(); b.Konum = konum?.Trim(); b.BolumId = bolumId; b.Aktif = aktif;
        if (!id.HasValue) _db.Birimler.Add(b);
        await _denetim.YazAsync("BirimKaydedildi", "Birim", id, b.Ad, kaydet: false);
        await _db.SaveChangesAsync();
        Basari("Birim kaydedildi. İlişkili kayıtlar bulunan birimler silinmez, pasife alınır.");
        return RedirectToAction(nameof(Birimler));
    }

    // ------------------------------------------------------------------ RESMÎ TATİLLER
    public async Task<IActionResult> Tatiller(int? yil)
    {
        int y = yil ?? Saat.Bugun.Year;
        ViewBag.Yil = y;
        return View(await _db.ResmiTatiller.Where(t => t.Tarih.Year == y).OrderBy(t => t.Tarih).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> TatilKaydet(DateTime tarih, string ad, bool yarimGun)
    {
        if (string.IsNullOrWhiteSpace(ad)) { Hata("Tatil adı zorunludur."); return RedirectToAction(nameof(Tatiller), new { yil = tarih.Year }); }
        var t = await _db.ResmiTatiller.FirstOrDefaultAsync(x => x.Tarih == tarih.Date);
        if (t == null) { t = new ResmiTatil { Tarih = tarih.Date }; _db.ResmiTatiller.Add(t); }
        t.Ad = ad.Trim(); t.YarimGun = yarimGun;
        await _denetim.YazAsync("TatilKaydedildi", "ResmiTatil", null, $"{tarih:dd.MM.yyyy} {ad}", kaydet: false);
        await _db.SaveChangesAsync();
        bool planVar = await _db.PlanGunleri.AnyAsync(g => g.Tarih == tarih.Date && !yarimGun);
        Basari("Tatil kaydedildi." + (planVar ? " Uyarı: bu tarih bazı öğrencilerin gönderilmiş planında var; ilgili planları kontrol edin." : ""));
        return RedirectToAction(nameof(Tatiller), new { yil = tarih.Year });
    }

    [HttpPost]
    public async Task<IActionResult> TatilSil(int id)
    {
        var t = await _db.ResmiTatiller.FindAsync(id);
        if (t == null) return NotFound();
        _db.ResmiTatiller.Remove(t);
        await _denetim.YazAsync("TatilSilindi", "ResmiTatil", id, $"{t.Tarih:dd.MM.yyyy} {t.Ad}", kaydet: false);
        await _db.SaveChangesAsync();
        Basari("Tatil silindi.");
        return RedirectToAction(nameof(Tatiller), new { yil = t.Tarih.Year });
    }

    // ------------------------------------------------------------------ SINAV DÖNEMLERİ
    public async Task<IActionResult> SinavDonemleri() =>
        View(await _db.SinavDonemleri.OrderByDescending(s => s.BaslangicTarihi).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> SinavKaydet(string ad, DateTime baslangic, DateTime bitis)
    {
        if (string.IsNullOrWhiteSpace(ad) || bitis < baslangic) { Hata("Ad zorunlu, bitiş başlangıçtan önce olamaz."); return RedirectToAction(nameof(SinavDonemleri)); }
        _db.SinavDonemleri.Add(new SinavDonemi { Ad = ad.Trim(), BaslangicTarihi = baslangic.Date, BitisTarihi = bitis.Date });
        await _db.SaveChangesAsync();
        Basari("Sınav dönemi eklendi. Bu haftalarda haftalık en az gün kuralı aranmaz.");
        return RedirectToAction(nameof(SinavDonemleri));
    }

    [HttpPost]
    public async Task<IActionResult> SinavSil(int id)
    {
        var s = await _db.SinavDonemleri.FindAsync(id);
        if (s != null) { _db.SinavDonemleri.Remove(s); await _db.SaveChangesAsync(); Basari("Sınav dönemi silindi."); }
        return RedirectToAction(nameof(SinavDonemleri));
    }

    // ------------------------------------------------------------------ SİSTEM AYARLARI
    public async Task<IActionResult> Ayarlar() =>
        View(await _db.SistemAyarlari.OrderBy(a => a.Anahtar).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> Ayarlar(Dictionary<string, string> degerler)
    {
        var ayarlar = await _db.SistemAyarlari.ToListAsync();
        var degisen = new List<string>();
        foreach (var a in ayarlar)
        {
            if (!degerler.TryGetValue(a.Anahtar, out var yeni)) continue;
            yeni = (yeni ?? "").Trim();
            if (!int.TryParse(yeni, out var sayi) || sayi < 0 || sayi > 10000) { Hata($"{a.Anahtar} için geçerli bir tam sayı girin."); return RedirectToAction(nameof(Ayarlar)); }
            if (a.Deger != yeni) { degisen.Add($"{a.Anahtar}: {a.Deger} → {yeni}"); a.Deger = yeni; a.GuncellemeZamani = Saat.Simdi; }
        }
        if (degisen.Count > 0)
        {
            await _denetim.YazAsync("SistemAyarlariDegisti", "SistemAyari", null, string.Join("; ", degisen), kaydet: false);
            await _db.SaveChangesAsync();
            _ayar.Temizle();
        }
        Basari(degisen.Count == 0 ? "Değişiklik yok." : $"{degisen.Count} ayar güncellendi. Kod değişikliği gerekmeden hemen uygulanır.");
        return RedirectToAction(nameof(Ayarlar));
    }

    // ------------------------------------------------------------------ KULLANICILAR
    public async Task<IActionResult> Kullanicilar(int? duzenle, Rol? rol)
    {
        ViewBag.Duzenlenen = duzenle.HasValue ? await _db.Kullanicilar.FindAsync(duzenle.Value) : null;
        ViewBag.Bolumler = await _db.Bolumler.OrderBy(b => b.Ad).ToListAsync();
        ViewBag.Rol = rol;
        var q = _db.Kullanicilar.AsNoTracking().Include(k => k.Bolum).Where(k => k.Rol != Rol.Ogrenci);
        if (rol.HasValue) q = q.Where(k => k.Rol == rol);
        return View(await q.OrderBy(k => k.Rol).ThenBy(k => k.AdSoyad).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> KullaniciKaydet(int? id, string kullaniciAdi, string adSoyad, string? unvan, string? eposta, Rol rol, int? bolumId, bool aktif)
    {
        kullaniciAdi = (kullaniciAdi ?? "").Trim().ToLowerInvariant();
        if (rol == Rol.Ogrenci) { Hata("Öğrenci hesapları İlk Kayıt ekranından oluşturulur."); return RedirectToAction(nameof(Kullanicilar)); }
        if (kullaniciAdi.Length < 3 || string.IsNullOrWhiteSpace(adSoyad)) { Hata("Kullanıcı adı (en az 3 karakter) ve ad soyad zorunludur."); return RedirectToAction(nameof(Kullanicilar)); }
        if ((rol == Rol.BolumBaskani || rol == Rol.Danisman) && !bolumId.HasValue) { Hata("Bölüm başkanı ve danışman için bölüm seçilmelidir."); return RedirectToAction(nameof(Kullanicilar), new { duzenle = id }); }
        if (await _db.Kullanicilar.AnyAsync(k => k.KullaniciAdi == kullaniciAdi && k.Id != (id ?? 0))) { Hata("Bu kullanıcı adı kullanılıyor."); return RedirectToAction(nameof(Kullanicilar)); }
        if (id == KullaniciId && (!aktif || rol != Rol.Dekanlik)) { Hata("Kendi hesabınızın rolünü değiştiremez veya pasife alamazsınız."); return RedirectToAction(nameof(Kullanicilar)); }

        Kullanici? k;
        string? geciciSifre = null;
        if (id.HasValue)
        {
            k = await _db.Kullanicilar.FindAsync(id.Value);
            if (k == null || k.Rol == Rol.Ogrenci) return NotFound();
        }
        else
        {
            k = new Kullanici { OlusturmaTarihi = Saat.Simdi, SifreDegistirmeli = true };
            geciciSifre = GeciciSifre();
            k.SifreHash = new PasswordHasher<Kullanici>().HashPassword(k, geciciSifre);
            _db.Kullanicilar.Add(k);
        }
        k.KullaniciAdi = kullaniciAdi; k.AdSoyad = adSoyad.Trim(); k.Unvan = string.IsNullOrWhiteSpace(unvan) ? null : unvan.Trim();
        k.Eposta = eposta?.Trim(); k.Rol = rol; k.BolumId = rol == Rol.Dekanlik ? null : bolumId; k.Aktif = aktif;
        await _denetim.YazAsync(id.HasValue ? "KullaniciGuncellendi" : "KullaniciOlusturuldu", "Kullanici", id, $"{kullaniciAdi} ({rol})", kaydet: false);
        await _db.SaveChangesAsync();
        if (geciciSifre != null)
            TempData["GeciciSifre"] = $"{kullaniciAdi} için geçici şifre: {geciciSifre} — ilk girişte değiştirilmesi istenecek. Bu şifre bir daha gösterilmez.";
        else
            Basari("Kullanıcı güncellendi. Rol değişiklikleri kullanıcının bir sonraki girişinde geçerli olur.");
        return RedirectToAction(nameof(Kullanicilar));
    }

    [HttpPost]
    public async Task<IActionResult> SifreSifirla(int id)
    {
        var k = await _db.Kullanicilar.FindAsync(id);
        if (k == null) return NotFound();
        var sifre = GeciciSifre();
        k.SifreHash = new PasswordHasher<Kullanici>().HashPassword(k, sifre);
        k.SifreDegistirmeli = true;
        k.HataliGirisSayisi = 0;
        k.KilitBitis = null;
        await _denetim.YazAsync("SifreSifirlandi", "Kullanici", id, k.KullaniciAdi, kaydet: false);
        await _db.SaveChangesAsync();
        TempData["GeciciSifre"] = $"{k.KullaniciAdi} için geçici şifre: {sifre} — ilk girişte değiştirilmesi istenecek. Bu şifre bir daha gösterilmez.";
        return GeriDon(Url.Action(nameof(Kullanicilar)));
    }

    private static string GeciciSifre()
    {
        const string harfler = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKMNPQRSTUVWXYZ";
        const string rakamlar = "23456789";
        var c = new char[10];
        for (int i = 0; i < 7; i++) c[i] = harfler[RandomNumberGenerator.GetInt32(harfler.Length)];
        for (int i = 7; i < 10; i++) c[i] = rakamlar[RandomNumberGenerator.GetInt32(rakamlar.Length)];
        return new string(c);
    }
}
