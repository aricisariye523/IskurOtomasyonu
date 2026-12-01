using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Services;

public class TakvimGunu
{
    public DateTime Tarih { get; set; }
    public bool HaftaSonu { get; set; }
    public string? TatilAdi { get; set; }
    public bool YarimGunTatil { get; set; }
    public string? SinavAdi { get; set; }
    public List<Dilim> DersDilimleri { get; set; } = new();
    public List<string> DersAdlari { get; set; } = new();
    public bool ProgramDisi { get; set; }
    public bool Kilitli { get; set; }

    /// <summary>yesil / sari / kirmizi / gri</summary>
    public string Renk { get; set; } = "gri";
    public string Durum { get; set; } = "";
    public string Ikon { get; set; } = "";

    public bool Secilebilir { get; set; }
    public List<Dilim> SecilebilirDilimler { get; set; } = new();
    /// <summary>Bu dilimler ders ile çakışır, seçilirse açıklama zorunludur.</summary>
    public List<Dilim> AciklamaGerektirenDilimler { get; set; } = new();

    public Dilim? SeciliDilim { get; set; }
    public string? Aciklama { get; set; }
    public string? DevamKodu { get; set; }
}

public class PlanSecimi
{
    public DateTime Tarih { get; set; }
    public Dilim Dilim { get; set; }
    public string? Aciklama { get; set; }
}

public class PlanSonucu
{
    public bool Basarili => Hatalar.Count == 0;
    public List<string> Hatalar { get; } = new();
    public List<string> Uyarilar { get; } = new();
}

/// <summary>Aylık çalışma planı kuralları ve takvim üretimi.</summary>
public class PlanServisi
{
    private readonly AppDbContext _db;
    private readonly AyarServisi _ayar;

    public PlanServisi(AppDbContext db, AyarServisi ayar)
    {
        _db = db;
        _ayar = ayar;
    }

    public static DateTime AyBasi(int yil, int ay) => new(yil, ay, 1);
    public static DateTime AySonu(int yil, int ay) => new DateTime(yil, ay, 1).AddMonths(1).AddDays(-1);

    /// <summary>Öğrenci bu ayın planını düzenleyebilir mi?</summary>
    public async Task<(bool Duzenlenebilir, string Neden)> DuzenlenebilirMiAsync(Katilim k, AylikPlan? plan, int yil, int ay)
    {
        if (k.Durum != KatilimDurumu.Aktif)
            return (false, "Program katılımınız aktif olmadığı için plan oluşturamazsınız.");

        var ayBas = AyBasi(yil, ay);
        var aySon = AySonu(yil, ay);
        var bugun = Saat.Bugun;
        if (aySon < bugun)
            return (false, "Geçmiş ayların planları değiştirilemez; yalnızca görüntülenir.");
        if (ayBas > new DateTime(bugun.Year, bugun.Month, 1).AddMonths(2))
            return (false, "En fazla iki ay sonrasına plan hazırlanabilir.");
        if (aySon < k.BaslangicTarihi || (k.BitisTarihi.HasValue && ayBas > k.BitisTarihi.Value))
            return (false, "Bu ay program tarihleriniz dışında kalıyor.");

        if (plan == null) return (true, "");
        switch (plan.Durum)
        {
            case PlanDurumu.Taslak:
            case PlanDurumu.DuzeltmeIstendi:
                return (true, "");
            case PlanDurumu.Onaylandi:
                return (false, "Plan onaylandı. Değişiklik için Fakülte Sekreterliğinden düzeltme talebi isteyin.");
            case PlanDurumu.Gonderildi:
                int kilitGunu = await _ayar.IntAsync(AyarAnahtar.PlanKilitGunu);
                var kilit = ayBas.AddDays(Math.Max(kilitGunu, 1) - 1);
                return bugun <= kilit
                    ? (true, "")
                    : (false, $"Gönderilmiş plan {kilit:dd.MM.yyyy} tarihinden sonra öğrenci tarafından değiştirilemez.");
        }
        return (false, "");
    }

    public async Task<List<TakvimGunu>> TakvimAsync(Katilim k, int yil, int ay, AylikPlan? plan, bool duzenlenebilir)
    {
        var ayBas = AyBasi(yil, ay);
        var aySon = AySonu(yil, ay);
        var bugun = Saat.Bugun;

        var tatiller = await _db.ResmiTatiller.AsNoTracking()
            .Where(t => t.Tarih >= ayBas && t.Tarih <= aySon).ToListAsync();
        var sinavlar = await _db.SinavDonemleri.AsNoTracking()
            .Where(s => s.BaslangicTarihi <= aySon && s.BitisTarihi >= ayBas).ToListAsync();
        var dersler = await _db.DersBeyanlari.AsNoTracking().Where(d => d.KatilimId == k.Id).ToListAsync();
        var devamlar = await _db.DevamKayitlari.AsNoTracking()
            .Where(d => d.KatilimId == k.Id && d.Tarih >= ayBas && d.Tarih <= aySon)
            .ToDictionaryAsync(d => d.Tarih.Date, d => d.Durum);
        var izinler = await _db.IzinTalepleri.AsNoTracking()
            .Where(i => i.KatilimId == k.Id && i.Durum == IzinDurumu.Onaylandi && i.BaslangicTarihi <= aySon && i.BitisTarihi >= ayBas)
            .ToListAsync();

        var liste = new List<TakvimGunu>();
        for (var t = ayBas; t <= aySon; t = t.AddDays(1))
        {
            var g = new TakvimGunu { Tarih = t, HaftaSonu = Saat.HaftaSonu(t) };
            var tatil = tatiller.FirstOrDefault(x => x.Tarih.Date == t);
            g.TatilAdi = tatil?.Ad;
            g.YarimGunTatil = tatil?.YarimGun == true;
            g.SinavAdi = sinavlar.FirstOrDefault(s => s.BaslangicTarihi <= t && s.BitisTarihi >= t)?.Ad;
            g.ProgramDisi = t < k.BaslangicTarihi || (k.BitisTarihi.HasValue && t > k.BitisTarihi.Value);
            g.Kilitli = !duzenlenebilir || t <= bugun;

            int hg = Saat.HaftaGunu(t);
            foreach (var d in dersler.Where(x => x.HaftaGunu == hg))
            {
                if (!g.DersDilimleri.Contains(d.Dilim)) g.DersDilimleri.Add(d.Dilim);
                if (!string.IsNullOrWhiteSpace(d.DersAdi)) g.DersAdlari.Add(d.DersAdi!);
            }

            var pg = plan?.Gunler.FirstOrDefault(x => x.Tarih.Date == t);
            g.SeciliDilim = pg?.Dilim;
            g.Aciklama = pg?.Aciklama;

            if (pg != null)
            {
                if (izinler.Any(i => i.BaslangicTarihi <= t && i.BitisTarihi >= t)) g.DevamKodu = "İ";
                else if (devamlar.TryGetValue(t, out var dd)) g.DevamKodu = dd == DevamDurumu.Geldi ? "1" : dd == DevamDurumu.Izinli ? "İ" : "G";
                else if (t < bugun && plan != null && plan.Durum != PlanDurumu.Taslak) g.DevamKodu = "G";
            }

            // Seçilebilir dilimler ve ders çakışmaları
            if (!g.HaftaSonu && !g.ProgramDisi && (tatil == null || tatil.YarimGun))
            {
                var adaylar = g.YarimGunTatil ? new List<Dilim> { Dilim.Sabah } : new List<Dilim> { Dilim.TamGun, Dilim.Sabah, Dilim.OgledenSonra };
                g.SecilebilirDilimler = adaylar;
                g.AciklamaGerektirenDilimler = adaylar.Where(a => DersCakisir(a, g.DersDilimleri)).ToList();
                g.Secilebilir = !g.Kilitli;
            }

            RenkBelirle(g);
            liste.Add(g);
        }
        return liste;
    }

    public static bool DersCakisir(Dilim secim, List<Dilim> dersler)
    {
        if (dersler.Count == 0) return false;
        if (dersler.Contains(Dilim.TamGun)) return true;
        return secim switch
        {
            Dilim.TamGun => true,
            Dilim.Sabah => dersler.Contains(Dilim.Sabah),
            Dilim.OgledenSonra => dersler.Contains(Dilim.OgledenSonra),
            _ => false
        };
    }

    private static void RenkBelirle(TakvimGunu g)
    {
        if (g.HaftaSonu) { g.Renk = "kirmizi"; g.Durum = "Hafta sonu"; g.Ikon = "✕"; return; }
        if (g.TatilAdi != null && !g.YarimGunTatil) { g.Renk = "kirmizi"; g.Durum = "Resmî tatil: " + g.TatilAdi; g.Ikon = "✕"; return; }
        if (g.ProgramDisi) { g.Renk = "kirmizi"; g.Durum = "Program tarihleri dışında"; g.Ikon = "✕"; return; }

        if (g.SeciliDilim.HasValue)
        {
            g.Renk = "yesil";
            g.Ikon = "✓";
            g.Durum = "Seçildi • " + g.SeciliDilim.Value.Ad();
            if (DersCakisir(g.SeciliDilim.Value, g.DersDilimleri)) { g.Renk = "sari"; g.Ikon = "!"; g.Durum += " (ders çakışması, açıklamalı)"; }
            return;
        }

        if (g.YarimGunTatil) { g.Renk = "sari"; g.Ikon = "½"; g.Durum = g.TatilAdi + ": yalnızca öğleden önce"; return; }
        if (g.DersDilimleri.Count > 0)
        {
            g.Renk = "sari";
            g.Ikon = "!";
            g.Durum = g.DersDilimleri.Contains(Dilim.TamGun) || (g.DersDilimleri.Contains(Dilim.Sabah) && g.DersDilimleri.Contains(Dilim.OgledenSonra))
                ? "Ders var (iki dilim) • seçim için açıklama gerekir"
                : g.DersDilimleri.Contains(Dilim.Sabah) ? "Öğleden önce ders var • ÖS uygun" : "Öğleden sonra ders var • ÖÖ uygun";
            return;
        }
        if (g.SinavAdi != null) { g.Renk = "sari"; g.Ikon = "S"; g.Durum = g.SinavAdi + " (isteğe bağlı boş bırakılabilir)"; return; }

        g.Renk = "gri";
        g.Ikon = "○";
        g.Durum = g.Kilitli ? "Belirlenmedi" : "Uygun • henüz belirlenmedi";
    }

    /// <summary>Sunucu tarafı plan doğrulaması. tamDogrulama = gönderim (haftalık en az kuralı dahil).</summary>
    public async Task<PlanSonucu> DogrulaAsync(Katilim k, int yil, int ay, List<PlanSecimi> secimler, bool tamDogrulama)
    {
        var sonuc = new PlanSonucu();
        var ayBas = AyBasi(yil, ay);
        var aySon = AySonu(yil, ay);

        var takvim = await TakvimAsync(k, yil, ay, null, true);
        int enAz = await _ayar.IntAsync(AyarAnahtar.HaftalikEnAzGun);
        int enFazla = await _ayar.IntAsync(AyarAnahtar.HaftalikEnFazlaGun);

        if (secimler.Select(s => s.Tarih.Date).Distinct().Count() != secimler.Count)
            sonuc.Hatalar.Add("Aynı tarih birden fazla kez seçilmiş.");

        foreach (var s in secimler)
        {
            var g = takvim.FirstOrDefault(x => x.Tarih == s.Tarih.Date);
            if (g == null) { sonuc.Hatalar.Add($"{s.Tarih:dd.MM.yyyy} bu aya ait değil."); continue; }
            if (g.HaftaSonu) sonuc.Hatalar.Add($"{s.Tarih:dd.MM.yyyy} hafta sonudur.");
            else if (g.TatilAdi != null && !g.YarimGunTatil) sonuc.Hatalar.Add($"{s.Tarih:dd.MM.yyyy} resmî tatildir ({g.TatilAdi}); çalışma günü seçilemez.");
            else if (g.ProgramDisi) sonuc.Hatalar.Add($"{s.Tarih:dd.MM.yyyy} program başlangıç/bitiş tarihleriniz dışında.");
            else if (g.YarimGunTatil && s.Dilim != Dilim.Sabah) sonuc.Hatalar.Add($"{s.Tarih:dd.MM.yyyy} yarım gün tatildir; yalnızca öğleden önce seçilebilir.");
            else if (DersCakisir(s.Dilim, g.DersDilimleri) && string.IsNullOrWhiteSpace(s.Aciklama))
                sonuc.Hatalar.Add($"{s.Tarih:dd.MM.yyyy} {s.Dilim.Ad()} ders saatinizle çakışıyor. Bu günü seçmek için açıklama yazmalısınız.");
        }

        // Komşu ayların aynı haftaya düşen günleri (ay sınırındaki haftalar birlikte denetlenir)
        var oncekiAy = ayBas.AddMonths(-1);
        var sonrakiAy = ayBas.AddMonths(1);
        var komsuGunler = await _db.PlanGunleri.AsNoTracking()
            .Where(g => g.Plan.KatilimId == k.Id && g.Tarih >= ayBas.AddDays(-7) && g.Tarih <= aySon.AddDays(7)
                        && ((g.Plan.Yil == oncekiAy.Year && g.Plan.Ay == oncekiAy.Month) || (g.Plan.Yil == sonrakiAy.Year && g.Plan.Ay == sonrakiAy.Month)))
            .Select(g => g.Tarih).ToListAsync();

        var haftalar = takvim.Where(t => !t.HaftaSonu).GroupBy(t => Saat.HaftaBasi(t.Tarih));
        foreach (var h in haftalar)
        {
            var haftaBas = h.Key;
            var haftaSon = haftaBas.AddDays(4);
            int secili = secimler.Count(s => s.Tarih.Date >= haftaBas && s.Tarih.Date <= haftaSon);
            int komsu = komsuGunler.Count(t => t >= haftaBas && t <= haftaSon);
            bool bolunmus = haftaBas < ayBas || haftaSon > aySon;
            string ad = $"{haftaBas:dd.MM} – {haftaSon:dd.MM} haftası";

            if (secili + komsu > enFazla)
                sonuc.Hatalar.Add($"{ad}: haftada en fazla {enFazla} gün çalışılabilir (seçili: {secili + komsu}).");

            if (!tamDogrulama || haftaSon < Saat.Bugun) continue;
            bool uygunGunVar = h.Any(x => x.SecilebilirDilimler.Count > 0);
            bool sinavHaftasi = h.Any(x => x.SinavAdi != null);
            if (!uygunGunVar || sinavHaftasi) continue;
            if (bolunmus && komsu == 0 && secili == 0)
            {
                sonuc.Uyarilar.Add($"{ad} ay sınırında; komşu ay planı ile birlikte en az {enAz} gün olmalıdır.");
                continue;
            }
            if (secili + komsu < enAz)
                sonuc.Hatalar.Add($"{ad}: haftada en az {enAz} gün çalışma planlanmalıdır.");
        }

        if (tamDogrulama && secimler.Count == 0)
            sonuc.Hatalar.Add("Gönderilecek planda en az bir çalışma günü bulunmalıdır.");

        if (secimler.Any(s => takvim.Any(t => t.Tarih == s.Tarih.Date && t.SinavAdi != null)))
            sonuc.Uyarilar.Add("Sınav dönemine denk gelen gün seçtiniz; isterseniz bu günleri boş bırakabilirsiniz.");

        return sonuc;
    }

    public static string GunlerOzeti(IEnumerable<PlanGunu> gunler) =>
        string.Join("; ", gunler.OrderBy(g => g.Tarih).Select(g => $"{g.Tarih:dd.MM} {g.Dilim.Kisa()}"));
}
