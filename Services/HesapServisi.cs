using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Services;

/// <summary>Bir günün puantaj kodu: "1" çalıştı, "İ" izinli, "G" gelmedi, "P" planlı (henüz gelmedi), "E" plan dışı ek çalışma.</summary>
public class GunDurumu
{
    public DateTime Tarih { get; set; }
    public string Kod { get; set; } = "";
    public Dilim? Dilim { get; set; }
    public int PlanDakika { get; set; }
    public int GercekDakika { get; set; }
    public DevamKaynagi? Kaynak { get; set; }
    public DateTime? OkutmaZamani { get; set; }
}

public class AylikOzet
{
    public int KatilimId { get; set; }
    public int Yil { get; set; }
    public int Ay { get; set; }
    public PlanDurumu? PlanDurumu { get; set; }
    public int PlanlananGun { get; set; }
    public int PlanlananDakika { get; set; }
    public int GerceklesenGun { get; set; }
    public int GerceklesenDakika { get; set; }
    public int IzinliGun { get; set; }
    public int GelmediGun { get; set; }
    public int KalanPlanliGun { get; set; }
    public Dictionary<int, GunDurumu> Gunler { get; set; } = new();
}

public class IzinBakiye
{
    public decimal Hak { get; set; }
    public decimal Kullanilan { get; set; }
    public decimal Bekleyen { get; set; }
    public decimal SaglikRaporuGun { get; set; }
    public decimal Kalan => Hak - Kullanilan;
    public decimal TalepEdilebilir => Kalan - Bekleyen;
    public int YuzdeKullanim => Hak <= 0 ? 100 : (int)Math.Min(100, Math.Round(Kullanilan * 100 / Hak));
}

public class UyariSatiri
{
    public int KatilimId { get; set; }
    public string OgrenciNo { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public string Bolum { get; set; } = "";
    public IzinBakiye Izin { get; set; } = new();
    public int Devamsizlik { get; set; }
    public bool IzinYaklasan { get; set; }
    public bool IzinAsan { get; set; }
    public bool DevamsizlikYaklasan { get; set; }
    public bool DevamsizlikAsan { get; set; }
    public bool AcikIlisikVar { get; set; }
    public bool HerhangiUyari => IzinYaklasan || IzinAsan || DevamsizlikYaklasan || DevamsizlikAsan;
    public bool IlisikDegerlendirmesiGerekir => IzinAsan || DevamsizlikAsan;
}

/// <summary>Planlanan / gerçekleşen gün ve saat, izin bakiyesi ve devamsızlık hesapları.</summary>
public class HesapServisi
{
    private readonly AppDbContext _db;
    private readonly AyarServisi _ayar;

    public HesapServisi(AppDbContext db, AyarServisi ayar)
    {
        _db = db;
        _ayar = ayar;
    }

    public static readonly PlanDurumu[] SayilanPlanDurumlari = { PlanDurumu.Gonderildi, PlanDurumu.Onaylandi, PlanDurumu.DuzeltmeIstendi };

    public async Task<Dictionary<int, AylikOzet>> AylikOzetlerAsync(IEnumerable<int> katilimIdleri, int yil, int ay)
    {
        var ids = katilimIdleri.Distinct().ToList();
        var sonuc = ids.ToDictionary(id => id, id => new AylikOzet { KatilimId = id, Yil = yil, Ay = ay });
        if (ids.Count == 0) return sonuc;

        var ayBas = new DateTime(yil, ay, 1);
        var aySon = ayBas.AddMonths(1).AddDays(-1);
        var bugun = Saat.Bugun;

        var planlar = await _db.AylikPlanlar.AsNoTracking()
            .Include(p => p.Gunler)
            .Where(p => ids.Contains(p.KatilimId) && p.Yil == yil && p.Ay == ay)
            .ToListAsync();

        var devamlar = await _db.DevamKayitlari.AsNoTracking()
            .Where(d => ids.Contains(d.KatilimId) && d.Tarih >= ayBas && d.Tarih <= aySon)
            .ToListAsync();

        var izinler = await _db.IzinTalepleri.AsNoTracking()
            .Where(i => ids.Contains(i.KatilimId) && i.Durum == IzinDurumu.Onaylandi
                        && i.BaslangicTarihi <= aySon && i.BitisTarihi >= ayBas)
            .Select(i => new { i.KatilimId, i.BaslangicTarihi, i.BitisTarihi })
            .ToListAsync();

        foreach (var id in ids)
        {
            var oz = sonuc[id];
            var plan = planlar.FirstOrDefault(p => p.KatilimId == id);
            oz.PlanDurumu = plan?.Durum;
            var devam = devamlar.Where(d => d.KatilimId == id).ToDictionary(d => d.Tarih.Date);
            var izin = izinler.Where(i => i.KatilimId == id).ToList();
            bool IzinliMi(DateTime t) => izin.Any(i => i.BaslangicTarihi <= t && i.BitisTarihi >= t);

            var sayilanGunler = plan != null && SayilanPlanDurumlari.Contains(plan.Durum)
                ? plan.Gunler.OrderBy(g => g.Tarih).ToList()
                : new List<PlanGunu>();

            foreach (var g in sayilanGunler)
            {
                var gd = new GunDurumu { Tarih = g.Tarih, Dilim = g.Dilim, PlanDakika = g.PlanlananDakika };
                oz.PlanlananGun++;
                oz.PlanlananDakika += g.PlanlananDakika;

                if (IzinliMi(g.Tarih))
                {
                    gd.Kod = "İ";
                    oz.IzinliGun++;
                }
                else if (devam.TryGetValue(g.Tarih.Date, out var d))
                {
                    gd.Kaynak = d.Kaynak;
                    gd.OkutmaZamani = d.OkutmaZamani;
                    switch (d.Durum)
                    {
                        case DevamDurumu.Geldi:
                            gd.Kod = "1";
                            gd.GercekDakika = d.GerceklesenDakika;
                            oz.GerceklesenGun++;
                            oz.GerceklesenDakika += d.GerceklesenDakika;
                            break;
                        case DevamDurumu.Izinli:
                            gd.Kod = "İ";
                            oz.IzinliGun++;
                            break;
                        default:
                            gd.Kod = "G";
                            oz.GelmediGun++;
                            break;
                    }
                }
                else if (g.Tarih.Date < bugun)
                {
                    gd.Kod = "G";
                    oz.GelmediGun++;
                }
                else
                {
                    gd.Kod = "P";
                    oz.KalanPlanliGun++;
                }
                oz.Gunler[g.Tarih.Day] = gd;
            }

            // Plan dışında yetkilinin işlediği çalışma günleri (ör. ortak eğitim)
            foreach (var d in devam.Values.Where(x => !oz.Gunler.ContainsKey(x.Tarih.Day)))
            {
                var gd = new GunDurumu { Tarih = d.Tarih, Kaynak = d.Kaynak, OkutmaZamani = d.OkutmaZamani };
                if (d.Durum == DevamDurumu.Geldi)
                {
                    gd.Kod = "E";
                    gd.GercekDakika = d.GerceklesenDakika;
                    oz.GerceklesenGun++;
                    oz.GerceklesenDakika += d.GerceklesenDakika;
                }
                else if (d.Durum == DevamDurumu.Gelmedi)
                {
                    gd.Kod = "G";
                    oz.GelmediGun++;
                }
                else
                {
                    gd.Kod = "İ";
                    oz.IzinliGun++;
                }
                oz.Gunler[d.Tarih.Day] = gd;
            }
        }
        return sonuc;
    }

    public async Task<AylikOzet> AylikOzetAsync(int katilimId, int yil, int ay) =>
        (await AylikOzetlerAsync(new[] { katilimId }, yil, ay))[katilimId];

    /// <summary>Program boyunca (bugüne kadar) gelmediği planlı gün sayısı.</summary>
    public async Task<Dictionary<int, int>> DevamsizlikSayilariAsync(IEnumerable<int> katilimIdleri)
    {
        var ids = katilimIdleri.Distinct().ToList();
        var sonuc = ids.ToDictionary(i => i, i => 0);
        if (ids.Count == 0) return sonuc;
        var bugun = Saat.Bugun;

        var gunler = await _db.PlanGunleri.AsNoTracking()
            .Where(g => ids.Contains(g.Plan.KatilimId) && g.Tarih < bugun
                        && (g.Plan.Durum == PlanDurumu.Gonderildi || g.Plan.Durum == PlanDurumu.Onaylandi || g.Plan.Durum == PlanDurumu.DuzeltmeIstendi))
            .Select(g => new { g.Plan.KatilimId, g.Tarih })
            .ToListAsync();

        var devamlar = await _db.DevamKayitlari.AsNoTracking()
            .Where(d => ids.Contains(d.KatilimId) && d.Tarih < bugun)
            .Select(d => new { d.KatilimId, d.Tarih, d.Durum })
            .ToListAsync();

        var izinler = await _db.IzinTalepleri.AsNoTracking()
            .Where(i => ids.Contains(i.KatilimId) && i.Durum == IzinDurumu.Onaylandi)
            .Select(i => new { i.KatilimId, i.BaslangicTarihi, i.BitisTarihi })
            .ToListAsync();

        var devamSozluk = devamlar.GroupBy(d => d.KatilimId)
            .ToDictionary(g => g.Key, g => g.ToDictionary(x => x.Tarih.Date, x => x.Durum));

        foreach (var g in gunler)
        {
            bool izinli = izinler.Any(i => i.KatilimId == g.KatilimId && i.BaslangicTarihi <= g.Tarih && i.BitisTarihi >= g.Tarih);
            if (izinli) continue;
            if (devamSozluk.TryGetValue(g.KatilimId, out var ds) && ds.TryGetValue(g.Tarih.Date, out var durum))
            {
                if (durum == DevamDurumu.Gelmedi) sonuc[g.KatilimId]++;
            }
            else
            {
                sonuc[g.KatilimId]++;
            }
        }
        return sonuc;
    }

    public async Task<Dictionary<int, IzinBakiye>> IzinBakiyeleriAsync(IEnumerable<int> katilimIdleri)
    {
        var ids = katilimIdleri.Distinct().ToList();
        var sonuc = new Dictionary<int, IzinBakiye>();
        if (ids.Count == 0) return sonuc;

        var haklar = await _db.Katilimlar.AsNoTracking().Where(k => ids.Contains(k.Id))
            .Select(k => new { k.Id, k.IzinHakki }).ToListAsync();

        var hareketler = await _db.IzinHareketleri.AsNoTracking()
            .Where(h => ids.Contains(h.KatilimId) && h.Tur != IzinHareketTuru.KotaDegisikligi)
            .Select(h => new { h.KatilimId, h.Tur, h.Gun }).ToListAsync();

        var talepler = await _db.IzinTalepleri.AsNoTracking()
            .Where(t => ids.Contains(t.KatilimId) && (t.Durum == IzinDurumu.Bekliyor || t.Durum == IzinDurumu.Onaylandi))
            .Select(t => new { t.KatilimId, t.Durum, t.Tur, t.GunSayisi, t.KotadanDuser }).ToListAsync();

        foreach (var h in haklar)
        {
            var b = new IzinBakiye { Hak = h.IzinHakki };
            foreach (var x in hareketler.Where(y => y.KatilimId == h.Id))
                b.Kullanilan += x.Tur == IzinHareketTuru.Kullanim ? x.Gun : -x.Gun;
            foreach (var t in talepler.Where(y => y.KatilimId == h.Id))
            {
                if (t.Durum == IzinDurumu.Bekliyor && t.KotadanDuser) b.Bekleyen += t.GunSayisi;
                if (t.Durum == IzinDurumu.Onaylandi && t.Tur == IzinTuru.SaglikRaporu) b.SaglikRaporuGun += t.GunSayisi;
            }
            sonuc[h.Id] = b;
        }
        return sonuc;
    }

    public async Task<IzinBakiye> IzinBakiyeAsync(int katilimId) =>
        (await IzinBakiyeleriAsync(new[] { katilimId })).TryGetValue(katilimId, out var b) ? b : new IzinBakiye();

    /// <summary>İzin hakkı ve devamsızlık sınırına yaklaşan/aşan öğrenciler. Karar vermez, yalnızca uyarır.</summary>
    public async Task<List<UyariSatiri>> UyarilarAsync(IQueryable<Katilim> kapsam, bool sadeceUyarilar = true)
    {
        var katilimlar = await kapsam.AsNoTracking()
            .Where(k => k.Durum == KatilimDurumu.Aktif)
            .Select(k => new { k.Id, k.Ogrenci.OgrenciNo, k.Ogrenci.Ad, k.Ogrenci.Soyad, Bolum = k.Ogrenci.Bolum.Ad })
            .ToListAsync();
        var ids = katilimlar.Select(k => k.Id).ToList();
        var bakiyeler = await IzinBakiyeleriAsync(ids);
        var devamsizlik = await DevamsizlikSayilariAsync(ids);
        var acikIlisik = await _db.IlisikKesmeKayitlari.AsNoTracking()
            .Where(i => ids.Contains(i.KatilimId) && i.Durum == IlisikDurumu.Inceleniyor)
            .Select(i => i.KatilimId).ToListAsync();

        int izinEsik = await _ayar.IntAsync(AyarAnahtar.IzinUyariKalanGun);
        int devSinir = await _ayar.IntAsync(AyarAnahtar.DevamsizlikSiniri);
        int devEsik = await _ayar.IntAsync(AyarAnahtar.DevamsizlikUyariEsigi);

        var liste = new List<UyariSatiri>();
        foreach (var k in katilimlar)
        {
            var b = bakiyeler.TryGetValue(k.Id, out var bb) ? bb : new IzinBakiye();
            int g = devamsizlik.TryGetValue(k.Id, out var gg) ? gg : 0;
            var s = new UyariSatiri
            {
                KatilimId = k.Id,
                OgrenciNo = k.OgrenciNo,
                AdSoyad = k.Ad + " " + k.Soyad,
                Bolum = k.Bolum,
                Izin = b,
                Devamsizlik = g,
                IzinAsan = (b.Kalan <= 0 && b.Hak > 0) || b.Kalan < 0,
                DevamsizlikAsan = devSinir > 0 && g >= devSinir,
                AcikIlisikVar = acikIlisik.Contains(k.Id)
            };
            s.IzinYaklasan = !s.IzinAsan && b.Kalan <= izinEsik;
            s.DevamsizlikYaklasan = !s.DevamsizlikAsan && devEsik > 0 && g >= devEsik;
            if (!sadeceUyarilar || s.HerhangiUyari || s.AcikIlisikVar) liste.Add(s);
        }
        return liste
            .OrderByDescending(x => x.IzinAsan || x.DevamsizlikAsan)
            .ThenByDescending(x => x.Devamsizlik)
            .ThenBy(x => x.Izin.Kalan)
            .ToList();
    }
}
