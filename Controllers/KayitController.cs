using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Controllers;

/// <summary>
/// Öğrenci listesi ve öğrenci detayı. Dekanlık, Bölüm Başkanı ve Danışman ortak kullanır;
/// her istekte ErisimServisi ile rol kapsamı denetlenir (kapsam dışı kayıt → 404).
/// </summary>
[Authorize(Roles = Roller.Yonetim)]
public class KayitController : TemelController
{
    private readonly AppDbContext _db;
    private readonly ErisimServisi _erisim;
    private readonly HesapServisi _hesap;
    private readonly PlanServisi _plan;
    private readonly IzinServisi _izin;
    private readonly DevamServisi _devam;
    private readonly BildirimServisi _bildirim;
    private readonly DenetimServisi _denetim;

    public KayitController(AppDbContext db, ErisimServisi erisim, HesapServisi hesap, PlanServisi plan, IzinServisi izin,
        DevamServisi devam, BildirimServisi bildirim, DenetimServisi denetim)
    {
        _db = db; _erisim = erisim; _hesap = hesap; _plan = plan; _izin = izin; _devam = devam; _bildirim = bildirim; _denetim = denetim;
    }

    // ------------------------------------------------------------------ LİSTE
    public async Task<IActionResult> Liste(KayitFiltre f)
    {
        var q = _erisim.KapsamliKatilimlar(User);
        if (f.DonemId.HasValue) q = q.Where(k => k.DonemId == f.DonemId);
        if (f.BolumId.HasValue) q = q.Where(k => k.Ogrenci.BolumId == f.BolumId);
        if (f.BirimId.HasValue) q = q.Where(k => k.BirimAtamalari.Any(a => a.BirimId == f.BirimId && a.BitisTarihi == null));
        if (f.DanismanId.HasValue) q = q.Where(k => k.DanismanAtamalari.Any(a => a.DanismanId == f.DanismanId && a.BitisTarihi == null));
        if (f.DanismansizOlanlar == true) q = q.Where(k => !k.DanismanAtamalari.Any(a => a.BitisTarihi == null));
        if (f.Durum.HasValue) q = q.Where(k => k.Durum == f.Durum);
        if (f.BaslangicEnErken.HasValue) q = q.Where(k => k.BaslangicTarihi >= f.BaslangicEnErken.Value.Date);
        if (f.BitisEnGec.HasValue) q = q.Where(k => k.BitisTarihi != null && k.BitisTarihi <= f.BitisEnGec.Value.Date);
        if (f.CalismaGunu is >= 1 and <= 5)
        {
            var bugun = Saat.Bugun;
            var ayBas = new DateTime(bugun.Year, bugun.Month, 1);
            var tarihler = Enumerable.Range(0, DateTime.DaysInMonth(bugun.Year, bugun.Month))
                .Select(i => ayBas.AddDays(i)).Where(t => Saat.HaftaGunu(t) == f.CalismaGunu).ToList();
            var planlilar = _db.PlanGunleri.Where(g => tarihler.Contains(g.Tarih) && g.Plan.Durum != PlanDurumu.Taslak).Select(g => g.Plan.KatilimId);
            q = q.Where(k => planlilar.Contains(k.Id));
        }
        if (!string.IsNullOrWhiteSpace(f.Arama))
        {
            var a = f.Arama.Trim();
            q = q.Where(k => k.Ogrenci.OgrenciNo.Contains(a) || (k.Ogrenci.Ad + " " + k.Ogrenci.Soyad).Contains(a));
        }

        var model = new KayitListeModel { Filtre = f, Toplam = await q.CountAsync() };
        f.Sayfa = Math.Clamp(f.Sayfa, 1, model.SayfaSayisi);
        model.Satirlar = await q.AsNoTracking()
            .OrderBy(k => k.Durum == KatilimDurumu.Aktif ? 0 : 1).ThenBy(k => k.Ogrenci.Ad).ThenBy(k => k.Ogrenci.Soyad)
            .Skip((f.Sayfa - 1) * model.SayfaBoyutu).Take(model.SayfaBoyutu)
            .Select(k => new KayitSatiri
            {
                KatilimId = k.Id,
                OgrenciNo = k.Ogrenci.OgrenciNo,
                AdSoyad = k.Ogrenci.Ad + " " + k.Ogrenci.Soyad,
                Bolum = k.Ogrenci.Bolum.Ad,
                Donem = k.Donem.Ad,
                Durum = k.Durum,
                ProfilTamam = k.Ogrenci.ProfilTamam,
                HesapVar = k.Ogrenci.KullaniciId != null,
                Birim = k.BirimAtamalari.Where(a => a.BitisTarihi == null).OrderByDescending(a => a.BaslangicTarihi).Select(a => a.Birim.Ad).FirstOrDefault(),
                Danisman = k.DanismanAtamalari.Where(a => a.BitisTarihi == null).OrderByDescending(a => a.BaslangicTarihi)
                    .Select(a => (a.Danisman.Unvan != null ? a.Danisman.Unvan + " " : "") + a.Danisman.AdSoyad).FirstOrDefault()
            }).ToListAsync();

        var ids = model.Satirlar.Select(s => s.KatilimId).ToList();
        var bakiye = await _hesap.IzinBakiyeleriAsync(ids);
        var devamsizlik = await _hesap.DevamsizlikSayilariAsync(ids);
        foreach (var s in model.Satirlar)
        {
            s.KalanIzin = bakiye.TryGetValue(s.KatilimId, out var b) ? b.Kalan : 0;
            s.Devamsizlik = devamsizlik.TryGetValue(s.KatilimId, out var d) ? d : 0;
        }
        await FiltreViewBagAsync();
        return View(model);
    }

    private async Task FiltreViewBagAsync()
    {
        var rol = User.Rolu();
        var bolumId = User.BolumId();
        ViewBag.Donemler = await _db.ProgramDonemleri.OrderByDescending(d => d.BaslangicTarihi).ToListAsync();
        ViewBag.Bolumler = rol == Rol.Dekanlik
            ? await _db.Bolumler.OrderBy(b => b.Ad).ToListAsync()
            : await _db.Bolumler.Where(b => b.Id == bolumId).ToListAsync();
        ViewBag.Birimler = await _db.Birimler.Where(b => b.Aktif).OrderBy(b => b.Ad).ToListAsync();
        ViewBag.Danismanlar = rol == Rol.Danisman
            ? new List<Kullanici>()
            : await _db.Kullanicilar.Where(k => k.Rol == Rol.Danisman && k.Aktif && (rol == Rol.Dekanlik || k.BolumId == bolumId)).OrderBy(k => k.AdSoyad).ToListAsync();
    }

    // ------------------------------------------------------------------ DETAY
    public async Task<IActionResult> Detay(int id, int? yil, int? ay, string? sekme)
    {
        if (!await _erisim.ErisebilirMiAsync(User, id)) return NotFound();
        var k = await _db.Katilimlar.AsNoTracking()
            .Include(x => x.Ogrenci).ThenInclude(o => o.Bolum)
            .Include(x => x.Donem)
            .FirstAsync(x => x.Id == id);
        (int y, int a) = AyDuzelt(yil, ay);
        var rol = User.Rolu() ?? Rol.Danisman;
        bool hassas = ErisimServisi.HassasVeriGorebilir(User);

        var plan = await _db.AylikPlanlar.AsNoTracking().Include(p => p.Gunler).FirstOrDefaultAsync(p => p.KatilimId == id && p.Yil == y && p.Ay == a);
        var m = new KayitDetayModel
        {
            Katilim = k,
            HassasGorunur = hassas,
            Rol = rol,
            Yil = y,
            Ay = a,
            Sekme = string.IsNullOrEmpty(sekme) ? "genel" : sekme,
            BirimGecmisi = await _db.BirimAtamalari.AsNoTracking().Include(b => b.Birim).Include(b => b.Atayan).Where(b => b.KatilimId == id).OrderByDescending(b => b.BaslangicTarihi).ThenByDescending(b => b.Id).ToListAsync(),
            DanismanGecmisi = await _db.DanismanAtamalari.AsNoTracking().Include(b => b.Danisman).Include(b => b.Atayan).Where(b => b.KatilimId == id).OrderByDescending(b => b.BaslangicTarihi).ThenByDescending(b => b.Id).ToListAsync(),
            AyOzet = await _hesap.AylikOzetAsync(id, y, a),
            Takvim = await _plan.TakvimAsync(k, y, a, plan, false),
            Planlar = await _db.AylikPlanlar.AsNoTracking().Include(p => p.Gunler).Where(p => p.KatilimId == id).OrderByDescending(p => p.Yil).ThenByDescending(p => p.Ay).ToListAsync(),
            Izin = await _hesap.IzinBakiyeAsync(id),
            Devamsizlik = (await _hesap.DevamsizlikSayilariAsync(new[] { id }))[id],
            Izinler = await _db.IzinTalepleri.AsNoTracking().Include(t => t.KararVeren).Where(t => t.KatilimId == id).OrderByDescending(t => t.BasvuruTarihi).ToListAsync(),
            IzinHareketleri = await _db.IzinHareketleri.AsNoTracking().Include(h => h.Kullanici).Where(h => h.KatilimId == id).OrderByDescending(h => h.Zaman).ToListAsync(),
            Duzeltmeler = await _db.DevamDuzeltmeleri.AsNoTracking().Include(d => d.Kullanici).Where(d => d.KatilimId == id).OrderByDescending(d => d.Zaman).ToListAsync(),
            Gorevler = await _db.Gorevler.AsNoTracking().Include(g => g.Danisman).Include(g => g.Gecmis).ThenInclude(h => h.Kullanici).Where(g => g.KatilimId == id).OrderByDescending(g => g.AtanmaTarihi).ToListAsync(),
            Notlar = await _db.DanismanNotlari.AsNoTracking().Include(n => n.Yazan).Include(n => n.Gorev).Where(n => n.KatilimId == id).OrderByDescending(n => n.Zaman).ToListAsync(),
            Bildirimler = await _db.DevamsizlikBildirimleri.AsNoTracking().Include(b => b.Bildiren).Include(b => b.IslemYapan).Where(b => b.KatilimId == id).OrderByDescending(b => b.BildirimZamani).ToListAsync(),
            IlisikKayitlari = await _db.IlisikKesmeKayitlari.AsNoTracking().Include(i => i.Baslatan).Include(i => i.KararVeren).Where(i => i.KatilimId == id).OrderByDescending(i => i.BaslatmaZamani).ToListAsync(),
            DigerKatilimlar = await _erisim.KapsamliKatilimlar(User).AsNoTracking().Include(x => x.Donem).Where(x => x.OgrenciId == k.OgrenciId && x.Id != id).OrderByDescending(x => x.BaslangicTarihi).ToListAsync(),
            Dersler = await _db.DersBeyanlari.AsNoTracking().Where(d => d.KatilimId == id).OrderBy(d => d.HaftaGunu).ToListAsync(),
            Birimler = await _db.Birimler.Where(b => b.Aktif).OrderBy(b => b.Ad).ToListAsync(),
        };
        if (rol is Rol.Dekanlik or Rol.BolumBaskani)
            m.Danismanlar = await _db.Kullanicilar.Where(x => x.Rol == Rol.Danisman && x.Aktif && (rol == Rol.Dekanlik || x.BolumId == k.Ogrenci.BolumId))
                .OrderBy(x => x.AdSoyad).ToListAsync();

        if (hassas) await _denetim.YazAsync("HassasVeriGoruntulendi", "Ogrenci", k.OgrenciId, "Öğrenci detay sayfası (T.C./IBAN)");
        return View(m);
    }

    // ------------------------------------------------------------------ ATAMALAR
    [HttpPost, Authorize(Roles = Roller.Dekanlik)]
    public async Task<IActionResult> BirimAta(int id, int birimId, DateTime? baslangic, string? aciklama)
    {
        Sonuc(await BirimAtaUygulaAsync(id, birimId, baslangic, aciklama));
        return GeriDon(Url.Action(nameof(Detay), new { id, sekme = "atama" }));
    }

    /// <summary>Dekanlık → Birim ve Danışman Atama sayfasındaki toplu birim ataması.</summary>
    [HttpPost, Authorize(Roles = Roller.Dekanlik)]
    public async Task<IActionResult> TopluBirimAta(int[] secilenler, int birimId, DateTime? baslangic)
    {
        int n = 0;
        string? son = null;
        foreach (var id in secilenler ?? Array.Empty<int>())
        {
            var s = await BirimAtaUygulaAsync(id, birimId, baslangic, "Toplu atama");
            if (s.Basarili) n++; else son = s.Mesaj;
        }
        if (n > 0) Basari($"{n} öğrenciye birim atandı." + (son != null ? " Bazı öğrenciler atlandı: " + son : ""));
        else Hata(birimId == 0 ? "Birim seçin." : son ?? "Öğrenci seçilmedi.");
        return GeriDon(Url.Action("Atamalar", "Dekanlik"));
    }

    private async Task<IslemSonucu> BirimAtaUygulaAsync(int id, int birimId, DateTime? baslangic, string? aciklama)
    {
        var k = await _db.Katilimlar.Include(x => x.Ogrenci).FirstOrDefaultAsync(x => x.Id == id);
        var birim = await _db.Birimler.FirstOrDefaultAsync(x => x.Id == birimId && x.Aktif);
        if (k == null) return IslemSonucu.Hata("Öğrenci bulunamadı.");
        if (birim == null) return IslemSonucu.Hata("Birim bulunamadı.");
        if (k.Durum != KatilimDurumu.Aktif) return IslemSonucu.Hata($"{k.Ogrenci.AdSoyad} aktif değil.");
        var bas = (baslangic ?? Saat.Bugun).Date;
        var aktif = await _db.BirimAtamalari.Where(a => a.KatilimId == id && a.BitisTarihi == null).ToListAsync();
        if (aktif.Any(a => a.BirimId == birimId)) return IslemSonucu.Hata($"{k.Ogrenci.AdSoyad} zaten bu birime atanmış.");
        if (aktif.Any(a => a.BaslangicTarihi > bas)) return IslemSonucu.Hata("Yeni atamanın başlangıcı mevcut atamanın başlangıcından önce olamaz.");
        foreach (var a in aktif) a.BitisTarihi = bas.AddDays(-1) < a.BaslangicTarihi ? a.BaslangicTarihi : bas.AddDays(-1);
        _db.BirimAtamalari.Add(new BirimAtama { KatilimId = id, BirimId = birimId, BaslangicTarihi = bas, AtayanId = KullaniciId, Aciklama = aciklama?.Trim(), KayitZamani = Saat.Simdi });
        if (k.Ogrenci.KullaniciId.HasValue)
            _bildirim.Ekle(k.Ogrenci.KullaniciId.Value, "Çalışma biriminiz belirlendi", $"{birim.Ad} • {bas:dd.MM.yyyy} itibarıyla", "/Ogrenci/Profil");
        await _denetim.YazAsync("BirimAtamasi", "Katilim", id, birim.Ad, kaydet: false);
        await _db.SaveChangesAsync();
        return IslemSonucu.Tamam($"{k.Ogrenci.AdSoyad} → {birim.Ad}. Önceki atama geçmişte korunuyor.");
    }

    [HttpPost, Authorize(Roles = Roller.BolumBaskani)]
    public async Task<IActionResult> DanismanAta(int id, int danismanId)
    {
        Sonuc(await DanismanAtaUygulaAsync(id, danismanId));
        return GeriDon(Url.Action(nameof(Detay), new { id, sekme = "atama" }));
    }

    /// <summary>Bölüm Başkanı → Danışman Atamaları sayfasındaki toplu atama.</summary>
    [HttpPost, Authorize(Roles = Roller.BolumBaskani)]
    public async Task<IActionResult> TopluDanismanAta(int[] secilenler, int danismanId)
    {
        int n = 0;
        string? son = null;
        foreach (var id in secilenler ?? Array.Empty<int>())
        {
            var s = await DanismanAtaUygulaAsync(id, danismanId);
            if (s.Basarili) n++; else son = s.Mesaj;
        }
        if (n > 0) Basari($"{n} öğrenciye danışman atandı." + (son != null ? " Bazı öğrenciler atlandı: " + son : ""));
        else Hata(danismanId == 0 ? "Danışman seçin." : son ?? "Öğrenci seçilmedi.");
        return GeriDon(Url.Action("DanismanAtamalari", "Bolum"));
    }

    private async Task<IslemSonucu> DanismanAtaUygulaAsync(int id, int danismanId)
    {
        if (!await _erisim.ErisebilirMiAsync(User, id)) return IslemSonucu.Hata("Bu öğrenci üzerinde yetkiniz yok.");
        var k = await _db.Katilimlar.Include(x => x.Ogrenci).FirstAsync(x => x.Id == id);
        var dan = await _db.Kullanicilar.FirstOrDefaultAsync(x => x.Id == danismanId && x.Rol == Rol.Danisman && x.Aktif);
        if (dan == null) return IslemSonucu.Hata("Danışman bulunamadı.");
        if (dan.BolumId != User.BolumId()) return IslemSonucu.Hata("Yalnızca kendi bölümünüzdeki öğretim elemanlarını atayabilirsiniz.");
        if (k.Durum != KatilimDurumu.Aktif) return IslemSonucu.Hata("Pasif katılıma danışman atanamaz.");
        var bugun = Saat.Bugun;
        var aktif = await _db.DanismanAtamalari.Where(a => a.KatilimId == id && a.BitisTarihi == null).ToListAsync();
        if (aktif.Any(a => a.DanismanId == danismanId)) return IslemSonucu.Hata($"{k.Ogrenci.AdSoyad} zaten bu danışmana atanmış.");
        foreach (var a in aktif)
        {
            a.BitisTarihi = bugun;
            _bildirim.Ekle(a.DanismanId, "Danışmanlık sona erdi", $"{k.Ogrenci.AdSoyad} öğrencisinin danışmanlığı başka öğretim elemanına devredildi.");
        }
        _db.DanismanAtamalari.Add(new DanismanAtama { KatilimId = id, DanismanId = danismanId, BaslangicTarihi = bugun, AtayanId = KullaniciId, KayitZamani = Saat.Simdi });
        _bildirim.Ekle(danismanId, "Yeni danışman öğrenciniz", $"{k.Ogrenci.AdSoyad} ({k.Ogrenci.OgrenciNo})", $"/Kayit/Detay/{id}");
        if (k.Ogrenci.KullaniciId.HasValue)
            _bildirim.Ekle(k.Ogrenci.KullaniciId.Value, "Danışmanınız belirlendi", dan.GorunenAd, "/Ogrenci/Profil");
        await _denetim.YazAsync("DanismanAtamasi", "Katilim", id, dan.GorunenAd, kaydet: false);
        await _db.SaveChangesAsync();
        return IslemSonucu.Tamam($"{k.Ogrenci.AdSoyad} → {dan.GorunenAd}");
    }

    // ------------------------------------------------------------------ İZİN KOTASI / DURUM
    [HttpPost, Authorize(Roles = Roller.Dekanlik)]
    public async Task<IActionResult> KotaDegistir(int id, int yeniKota, string gerekce)
    {
        Sonuc(await _izin.KotaDegistirAsync(id, yeniKota, gerekce, KullaniciId));
        return RedirectToAction(nameof(Detay), new { id, sekme = "izin" });
    }

    [HttpPost, Authorize(Roles = Roller.Dekanlik)]
    public async Task<IActionResult> DurumDegistir(int id, KatilimDurumu durum, string gerekce)
    {
        if (string.IsNullOrWhiteSpace(gerekce)) { Hata("Durum değişikliği için gerekçe zorunludur."); return RedirectToAction(nameof(Detay), new { id }); }
        if (durum == KatilimDurumu.IlisikKesildi) { Hata("İlişik kesme işlemi 'İlişik Kesme' ekranındaki değerlendirme süreciyle yapılır."); return RedirectToAction(nameof(Detay), new { id }); }
        var k = await _db.Katilimlar.FindAsync(id);
        if (k == null) return NotFound();
        var eski = k.Durum;
        k.Durum = durum;
        k.DurumGerekcesi = gerekce.Trim();
        k.DurumTarihi = Saat.Simdi;
        if (durum != KatilimDurumu.Aktif && (k.BitisTarihi == null || k.BitisTarihi > Saat.Bugun)) k.BitisTarihi = Saat.Bugun;
        await _denetim.YazAsync("KatilimDurumuDegisti", "Katilim", id, $"{eski} → {durum}: {gerekce}", kaydet: false);
        await _db.SaveChangesAsync();
        Basari($"Katılım durumu '{durum.Ad()}' olarak güncellendi. Geçmiş kayıtlar korunur.");
        return RedirectToAction(nameof(Detay), new { id });
    }

    // ------------------------------------------------------------------ DEVAM DÜZELTME
    [HttpPost, Authorize(Roles = Roller.DekanlikVeBolum)]
    public async Task<IActionResult> DevamDuzelt(int id, DateTime tarih, string durum, int? dakika, string gerekce)
    {
        if (!await _erisim.ErisebilirMiAsync(User, id)) return NotFound();
        DevamDurumu? yeni = Enum.TryParse<DevamDurumu>(durum, out var d) ? d : null;
        if (yeni == null && durum != "Kaldir") { Hata("Geçersiz durum."); return GeriDon(); }
        Sonuc(await _devam.DevamIsleAsync(id, tarih, yeni, dakika, gerekce, KullaniciId));
        return GeriDon(Url.Action(nameof(Detay), new { id, sekme = "devam", yil = tarih.Year, ay = tarih.Month }));
    }

    // ------------------------------------------------------------------ PROFİL DÜZENLEME (Dekanlık)
    [HttpGet, Authorize(Roles = Roller.Dekanlik)]
    public async Task<IActionResult> ProfilDuzenle(int id)
    {
        var k = await _db.Katilimlar.Include(x => x.Ogrenci).ThenInclude(o => o.Bolum).Include(x => x.Donem).FirstOrDefaultAsync(x => x.Id == id);
        if (k == null) return NotFound();
        ViewBag.Bolumler = await _db.Bolumler.OrderBy(b => b.Ad).ToListAsync();
        await _denetim.YazAsync("HassasVeriGoruntulendi", "Ogrenci", k.OgrenciId, "Profil düzenleme ekranı");
        return View(k);
    }

    [HttpPost, Authorize(Roles = Roller.Dekanlik)]
    public async Task<IActionResult> ProfilDuzenle(int id, string ad, string soyad, string ogrenciNo, int bolumId, string? tcKimlikNo, string? iban,
        string? eposta, string? telefon, DateTime baslangic, DateTime? bitis, string gerekce)
    {
        var k = await _db.Katilimlar.Include(x => x.Ogrenci).FirstOrDefaultAsync(x => x.Id == id);
        if (k == null) return NotFound();
        var o = k.Ogrenci;
        var hatalar = new List<string>();
        tcKimlikNo = string.IsNullOrWhiteSpace(tcKimlikNo) ? null : tcKimlikNo.Trim();
        var ibanTemiz = string.IsNullOrWhiteSpace(iban) ? null : Dogrulama.IbanTemizle(iban);
        ogrenciNo = (ogrenciNo ?? "").Trim();
        if (string.IsNullOrWhiteSpace(gerekce)) hatalar.Add("Değişiklik gerekçesi zorunludur.");
        if (string.IsNullOrWhiteSpace(ad) || string.IsNullOrWhiteSpace(soyad)) hatalar.Add("Ad ve soyad zorunludur.");
        if (tcKimlikNo != null && !Dogrulama.TcGecerliMi(tcKimlikNo)) hatalar.Add("T.C. kimlik numarası geçersiz.");
        if (tcKimlikNo != null && await _db.Ogrenciler.AnyAsync(x => x.TcKimlikNo == tcKimlikNo && x.Id != o.Id)) hatalar.Add("Bu T.C. kimlik numarası başka bir öğrencide kayıtlı.");
        if (ibanTemiz != null && !Dogrulama.IbanGecerliMi(ibanTemiz)) hatalar.Add("IBAN geçersiz.");
        if (ogrenciNo.Length < 5) hatalar.Add("Öğrenci numarası geçersiz.");
        if (await _db.Ogrenciler.AnyAsync(x => x.OgrenciNo == ogrenciNo && x.Id != o.Id)) hatalar.Add("Bu öğrenci numarası başka bir kayıtta kullanılıyor.");
        if (bitis.HasValue && bitis < baslangic) hatalar.Add("Bitiş tarihi başlangıçtan önce olamaz.");
        if (hatalar.Count > 0)
        {
            Hata(string.Join(" ", hatalar));
            return RedirectToAction(nameof(ProfilDuzenle), new { id });
        }

        var degisen = new List<string>();
        void Degis(string alan, bool farkli) { if (farkli) degisen.Add(alan); }
        Degis("Ad", o.Ad != ad.Trim()); o.Ad = ad.Trim();
        Degis("Soyad", o.Soyad != soyad.Trim()); o.Soyad = soyad.Trim();
        Degis("Öğrenci No", o.OgrenciNo != ogrenciNo); o.OgrenciNo = ogrenciNo;
        Degis("Bölüm", o.BolumId != bolumId); o.BolumId = bolumId;
        Degis("TC", o.TcKimlikNo != tcKimlikNo); o.TcKimlikNo = tcKimlikNo;
        Degis("IBAN", o.Iban != ibanTemiz); o.Iban = ibanTemiz;
        Degis("E-posta", o.Eposta != eposta?.Trim()); o.Eposta = eposta?.Trim();
        var tel = string.IsNullOrWhiteSpace(telefon) ? null : Dogrulama.TelefonTemizle(telefon);
        Degis("Telefon", o.Telefon != tel); o.Telefon = tel;
        Degis("Program tarihleri", k.BaslangicTarihi != baslangic.Date || k.BitisTarihi != bitis?.Date);
        k.BaslangicTarihi = baslangic.Date; k.BitisTarihi = bitis?.Date; k.KayitYili = baslangic.Year;
        o.GuncellemeTarihi = Saat.Simdi;
        if (o.KullaniciId.HasValue)
        {
            var kul = await _db.Kullanicilar.FindAsync(o.KullaniciId.Value);
            if (kul != null) { kul.AdSoyad = o.AdSoyad; kul.KullaniciAdi = o.OgrenciNo; }
        }
        await _denetim.YazAsync("OgrenciKaydiDuzenlendi", "Ogrenci", o.Id, $"{string.Join(", ", degisen)} • Gerekçe: {gerekce}", kaydet: false);
        await _db.SaveChangesAsync();
        Basari(degisen.Count == 0 ? "Değişiklik yapılmadı." : "Öğrenci kaydı güncellendi: " + string.Join(", ", degisen));
        return RedirectToAction(nameof(Detay), new { id });
    }
}
