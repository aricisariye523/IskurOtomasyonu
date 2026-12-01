using System.Security.Claims;
using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Services;

public class RaporFiltre
{
    public string Tur { get; set; } = "aylik-dokum";
    public int Yil { get; set; }
    public int Ay { get; set; }
    public int? DonemId { get; set; }
    public int? BolumId { get; set; }
    public int? BirimId { get; set; }
    public int? DanismanId { get; set; }
    public int? KatilimId { get; set; }
    public KatilimDurumu? Durum { get; set; }
    public GorevDurumu? GorevDurumu { get; set; }
    public string? Arama { get; set; }
    /// <summary>Çalışma saati filtresi: en az bu kadar gerçekleşen saat</summary>
    public int? EnAzSaat { get; set; }
    /// <summary>Devam durumu filtresi: yalnızca gelmediği günü olanlar</summary>
    public bool SadeceDevamsiz { get; set; }
}

public static class RaporTurleri
{
    public static readonly (string Kod, string Ad, string Aciklama, bool AySecimi)[] Liste =
    {
        ("aylik-dokum", "Aylık Çalışma Dökümü", "T.C., ad-soyad, IBAN, bölüm, birim, planlanan/gerçekleşen gün, saat ve izin (öğrenci / bölüm / fakülte).", true),
        ("detayli-puantaj", "Detaylı Puantaj (Gün Gün)", "Her gün için 1 = çalıştı, İ = izinli, G = gelmedi, P = planlı.", true),
        ("plan-gerceklesen", "Planlanan / Gerçekleşen Karşılaştırması", "Plan durumu, planlanan ve gerçekleşen gün/saat, gerçekleşme oranı.", true),
        ("yillik", "Yıllık Çalışma Raporu", "Öğrenci seçilirse ay ay, seçilmezse öğrenci bazında yıllık toplamlar.", false),
        ("izin-devamsizlik", "İzin ve Devamsızlık Raporu", "İzin hakkı, kullanılan, bekleyen, kalan, sağlık raporu ve devamsızlık.", false),
        ("izin-siniri", "İzin Hakkı Sınırına Yaklaşanlar", "Kalan izni uyarı eşiğinde veya hakkı dolmuş öğrenciler.", false),
        ("ilisik", "İlişik Kesme Değerlendirmesi Gerektirenler", "Devamsızlık sınırını veya izin hakkını aşanlar ve açık değerlendirmeler.", false),
        ("danisman-gorev", "Danışman Bazında Öğrenci ve Görev", "Danışman, öğrenci, toplam / tamamlanan / tamamlanmayan görevler.", false),
        ("aktif-pasif", "Aktif ve Pasif Öğrenciler", "Program durumu, başlangıç-bitiş tarihleri ve gerekçe.", false),
    };

    public static string Ad(string kod) => Liste.FirstOrDefault(x => x.Kod == kod).Ad ?? "Rapor";
}

public class RaporServisi
{
    private readonly AppDbContext _db;
    private readonly ErisimServisi _erisim;
    private readonly HesapServisi _hesap;
    private readonly AyarServisi _ayar;

    public RaporServisi(AppDbContext db, ErisimServisi erisim, HesapServisi hesap, AyarServisi ayar)
    {
        _db = db; _erisim = erisim; _hesap = hesap; _ayar = ayar;
    }

    private static readonly System.Globalization.CultureInfo TrKultur = new("tr-TR");
    private static string Tl(decimal tutar) => tutar.ToString("N2", TrKultur);

    private class Temel
    {
        public int Id { get; set; }
        public string OgrenciNo { get; set; } = "";
        public string Ad { get; set; } = "";
        public string Soyad { get; set; } = "";
        public string? Tc { get; set; }
        public string? Iban { get; set; }
        public string Bolum { get; set; } = "";
        public string Donem { get; set; } = "";
        public KatilimDurumu Durum { get; set; }
        public DateTime Baslangic { get; set; }
        public DateTime? Bitis { get; set; }
        public string? Gerekce { get; set; }
        public string Birim { get; set; } = "—";
        public string Danisman { get; set; } = "—";
        public string AdSoyad => Ad + " " + Soyad;
    }

    /// <summary>Kullanıcının yetki kapsamı + filtreler uygulanmış katılım sorgusu (ekran ve dışa aktarma ortak).</summary>
    public IQueryable<Katilim> Sorgu(ClaimsPrincipal u, RaporFiltre f, bool ayaGore)
    {
        var q = _erisim.KapsamliKatilimlar(u);
        var ayBas = new DateTime(f.Yil, f.Ay, 1);
        var aySon = ayBas.AddMonths(1).AddDays(-1);

        if (f.DonemId.HasValue) q = q.Where(k => k.DonemId == f.DonemId);
        if (f.BolumId.HasValue) q = q.Where(k => k.Ogrenci.BolumId == f.BolumId);
        if (f.KatilimId.HasValue) q = q.Where(k => k.Id == f.KatilimId);
        if (f.Durum.HasValue) q = q.Where(k => k.Durum == f.Durum);
        if (f.BirimId.HasValue)
            q = ayaGore
                ? q.Where(k => k.BirimAtamalari.Any(a => a.BirimId == f.BirimId && a.BaslangicTarihi <= aySon && (a.BitisTarihi == null || a.BitisTarihi >= ayBas)))
                : q.Where(k => k.BirimAtamalari.Any(a => a.BirimId == f.BirimId && a.BitisTarihi == null));
        if (f.DanismanId.HasValue)
            q = ayaGore
                ? q.Where(k => k.DanismanAtamalari.Any(a => a.DanismanId == f.DanismanId && a.BaslangicTarihi <= aySon && (a.BitisTarihi == null || a.BitisTarihi >= ayBas)))
                : q.Where(k => k.DanismanAtamalari.Any(a => a.DanismanId == f.DanismanId && a.BitisTarihi == null));
        if (!string.IsNullOrWhiteSpace(f.Arama))
        {
            var a = f.Arama.Trim();
            q = q.Where(k => k.Ogrenci.OgrenciNo.Contains(a) || (k.Ogrenci.Ad + " " + k.Ogrenci.Soyad).Contains(a));
        }
        if (ayaGore)
            q = q.Where(k => k.BaslangicTarihi <= aySon && (k.BitisTarihi == null || k.BitisTarihi >= ayBas));
        return q;
    }

    private async Task<List<Temel>> TemelListeAsync(IQueryable<Katilim> q, DateTime referansTarih)
    {
        var liste = await q.AsNoTracking()
            .OrderBy(k => k.Ogrenci.Bolum.Ad).ThenBy(k => k.Ogrenci.Ad).ThenBy(k => k.Ogrenci.Soyad)
            .Select(k => new Temel
            {
                Id = k.Id,
                OgrenciNo = k.Ogrenci.OgrenciNo,
                Ad = k.Ogrenci.Ad,
                Soyad = k.Ogrenci.Soyad,
                Tc = k.Ogrenci.TcKimlikNo,
                Iban = k.Ogrenci.Iban,
                Bolum = k.Ogrenci.Bolum.Ad,
                Donem = k.Donem.Ad,
                Durum = k.Durum,
                Baslangic = k.BaslangicTarihi,
                Bitis = k.BitisTarihi,
                Gerekce = k.DurumGerekcesi
            }).ToListAsync();

        var ids = liste.Select(x => x.Id).ToList();
        var birimler = await _db.BirimAtamalari.AsNoTracking()
            .Where(a => ids.Contains(a.KatilimId) && a.BaslangicTarihi <= referansTarih)
            .Select(a => new { a.KatilimId, a.BaslangicTarihi, a.BitisTarihi, a.Birim.Ad }).ToListAsync();
        var danismanlar = await _db.DanismanAtamalari.AsNoTracking()
            .Where(a => ids.Contains(a.KatilimId) && a.BaslangicTarihi <= referansTarih)
            .Select(a => new { a.KatilimId, a.BaslangicTarihi, a.BitisTarihi, a.Danisman.Unvan, a.Danisman.AdSoyad }).ToListAsync();

        foreach (var t in liste)
        {
            var b = birimler.Where(a => a.KatilimId == t.Id)
                .OrderBy(a => a.BitisTarihi == null || a.BitisTarihi >= referansTarih ? 0 : 1)
                .ThenByDescending(a => a.BaslangicTarihi).FirstOrDefault();
            if (b != null) t.Birim = b.Ad;
            var d = danismanlar.Where(a => a.KatilimId == t.Id)
                .OrderBy(a => a.BitisTarihi == null || a.BitisTarihi >= referansTarih ? 0 : 1)
                .ThenByDescending(a => a.BaslangicTarihi).FirstOrDefault();
            if (d != null) t.Danisman = string.IsNullOrWhiteSpace(d.Unvan) ? d.AdSoyad : d.Unvan + " " + d.AdSoyad;
        }
        return liste;
    }

    public async Task<RaporTablosu> OlusturAsync(ClaimsPrincipal u, RaporFiltre f)
    {
        bool tam = ErisimServisi.HassasVeriGorebilir(u);
        decimal gunlukUcret = await _ayar.IntAsync(AyarAnahtar.GunlukUcret);
        bool izinUcretli = await _ayar.BoolAsync(AyarAnahtar.IzinliGunUcretli);
        int UcretliGun(int calisilan, int izinli) => calisilan + (izinUcretli ? izinli : 0);
        bool Uygun(int dakika, int gelmedi) =>
            (!f.EnAzSaat.HasValue || dakika >= f.EnAzSaat.Value * 60) && (!f.SadeceDevamsiz || gelmedi > 0);
        string Tc(string? x) => tam ? (x ?? "—") : Maske.Tc(x);
        string Iban(string? x) => tam ? (string.IsNullOrEmpty(x) ? "—" : Dogrulama.IbanBicimle(x)) : Maske.Iban(x);

        var ayBas = new DateTime(f.Yil, f.Ay, 1);
        var aySon = ayBas.AddMonths(1).AddDays(-1);
        var tablo = new RaporTablosu { Baslik = RaporTurleri.Ad(f.Tur) };

        switch (f.Tur)
        {
            case "aylik-dokum":
            {
                tablo.AltBaslik = Bicim.AyYil(f.Yil, f.Ay);
                var temel = await TemelListeAsync(Sorgu(u, f, true), aySon);
                var oz = await _hesap.AylikOzetlerAsync(temel.Select(x => x.Id), f.Yil, f.Ay);
                tablo.Sutunlar = new() { "T.C. Kimlik No", "Ad Soyad", "IBAN", "Bölüm", "Çalıştığı Birim", "Ay/Yıl", "Planlanan Gün", "Gerçekleşen Gün", "Toplam Saat", "İzinli Gün", "Gelmedi", "Ücretli Gün", "Ücret (TL)" };
                tablo.SayisalSutunlar = new() { 6, 7, 8, 9, 10, 11, 12 };
                int tp = 0, tg = 0, td = 0, ti = 0, tgm = 0, tug = 0;
                decimal tucret = 0;
                foreach (var t in temel)
                {
                    var o = oz[t.Id];
                    if (!Uygun(o.GerceklesenDakika, o.GelmediGun)) continue;
                    int ug = UcretliGun(o.GerceklesenGun, o.IzinliGun);
                    decimal ucret = ug * gunlukUcret;
                    tp += o.PlanlananGun; tg += o.GerceklesenGun; td += o.GerceklesenDakika; ti += o.IzinliGun; tgm += o.GelmediGun; tug += ug; tucret += ucret;
                    tablo.SatirEkle(new() { Tc(t.Tc), t.AdSoyad, Iban(t.Iban), t.Bolum, t.Birim, $"{f.Ay:00}/{f.Yil}",
                        o.PlanlananGun.ToString(), o.GerceklesenGun.ToString(), Bicim.SaatMetni(o.GerceklesenDakika), o.IzinliGun.ToString(), o.GelmediGun.ToString(),
                        ug.ToString(), Tl(ucret) },
                        o.GelmediGun > 0 ? "uyari" : "", t.Id);
                }
                if (tablo.Satirlar.Count > 0)
                    tablo.SatirEkle(new() { "", "TOPLAM", "", "", "", "", tp.ToString(), tg.ToString(), Bicim.SaatMetni(td), ti.ToString(), tgm.ToString(), tug.ToString(), Tl(tucret) }, "basari");
                tablo.Dipnotlar.Add($"Toplam {tablo.Satirlar.Count - (tablo.Satirlar.Count > 0 ? 1 : 0)} öğrenci • Planlanan {tp} gün • Gerçekleşen {tg} gün • {Bicim.SaatMetni(td)} saat • İzinli {ti} gün • Gelmedi {tgm} gün • Ödenecek toplam {Tl(tucret)} TL");
                tablo.Dipnotlar.Add($"Ücret = ücretli gün × {Tl(gunlukUcret)} TL günlük ücret. Ücretli gün: karekod/imza föyüyle gerçekleşen çalışma günleri{(izinUcretli ? " + onaylı izinli günler" : "")}. Günlük ücret Sistem Ayarları'ndan değiştirilebilir.");
                tablo.Dipnotlar.Add("Planlanan gün: gönderilmiş/onaylanmış plandaki günler. Taslak planlar sayılmaz.");
                break;
            }
            case "detayli-puantaj":
            {
                tablo.AltBaslik = Bicim.AyYil(f.Yil, f.Ay);
                var temel = await TemelListeAsync(Sorgu(u, f, true), aySon);
                var oz = await _hesap.AylikOzetlerAsync(temel.Select(x => x.Id), f.Yil, f.Ay);
                int gunSayisi = DateTime.DaysInMonth(f.Yil, f.Ay);
                tablo.Sutunlar = new() { "T.C. Kimlik No", "Ad Soyad", "Bölüm", "Birim" };
                for (int g = 1; g <= gunSayisi; g++) tablo.Sutunlar.Add(g.ToString());
                tablo.Sutunlar.AddRange(new[] { "Çalıştı", "İzinli", "Gelmedi", "Saat" });
                int ilk = 4 + gunSayisi;
                tablo.SayisalSutunlar = new() { ilk, ilk + 1, ilk + 2, ilk + 3 };
                foreach (var t in temel)
                {
                    var o = oz[t.Id];
                    if (!Uygun(o.GerceklesenDakika, o.GelmediGun)) continue;
                    var satir = new List<string> { Tc(t.Tc), t.AdSoyad, t.Bolum, t.Birim };
                    for (int g = 1; g <= gunSayisi; g++) satir.Add(o.Gunler.TryGetValue(g, out var gd) ? gd.Kod : "");
                    satir.AddRange(new[] { o.GerceklesenGun.ToString(), o.IzinliGun.ToString(), o.GelmediGun.ToString(), Bicim.SaatMetni(o.GerceklesenDakika) });
                    tablo.SatirEkle(satir, "", t.Id);
                }
                tablo.Dipnotlar.Add("1 = çalıştı, İ = izinli, G = gelmedi, P = planlı (henüz gelinmedi), E = plan dışı ek çalışma, boş = plansız gün.");
                break;
            }
            case "plan-gerceklesen":
            {
                tablo.AltBaslik = Bicim.AyYil(f.Yil, f.Ay);
                var temel = await TemelListeAsync(Sorgu(u, f, true), aySon);
                var oz = await _hesap.AylikOzetlerAsync(temel.Select(x => x.Id), f.Yil, f.Ay);
                tablo.Sutunlar = new() { "Öğrenci No", "Ad Soyad", "Bölüm", "Birim", "Plan Durumu", "Planlanan Gün", "Planlanan Saat", "Gerçekleşen Gün", "Gerçekleşen Saat", "Fark (Gün)", "Gerçekleşme %" };
                tablo.SayisalSutunlar = new() { 5, 6, 7, 8, 9, 10 };
                foreach (var t in temel)
                {
                    var o = oz[t.Id];
                    if (!Uygun(o.GerceklesenDakika, o.GelmediGun)) continue;
                    int hedef = o.PlanlananGun - o.IzinliGun - o.KalanPlanliGun;
                    int oran = hedef > 0 ? (int)Math.Round(o.GerceklesenGun * 100.0 / hedef) : 0;
                    tablo.SatirEkle(new() { t.OgrenciNo, t.AdSoyad, t.Bolum, t.Birim, o.PlanDurumu?.Ad() ?? "Plan yok",
                        o.PlanlananGun.ToString(), Bicim.SaatMetni(o.PlanlananDakika), o.GerceklesenGun.ToString(), Bicim.SaatMetni(o.GerceklesenDakika),
                        (o.GerceklesenGun - o.PlanlananGun).ToString(), hedef > 0 ? oran.ToString() : "" },
                        o.PlanDurumu == null ? "uyari" : (hedef > 0 && oran < 80 ? "tehlike" : ""), t.Id);
                }
                tablo.Dipnotlar.Add("Gerçekleşme %: gerçekleşen gün / (planlanan − izinli − henüz gelmemiş planlı gün).");
                break;
            }
            case "yillik":
            {
                tablo.AltBaslik = f.Yil.ToString();
                var yilSon = new DateTime(f.Yil, 12, 31);
                var fYil = new RaporFiltre { Tur = f.Tur, Yil = f.Yil, Ay = 1, DonemId = f.DonemId, BolumId = f.BolumId, BirimId = f.BirimId, DanismanId = f.DanismanId, KatilimId = f.KatilimId, Durum = f.Durum, Arama = f.Arama };
                var q = Sorgu(u, fYil, false).Where(k => k.BaslangicTarihi <= yilSon && (k.BitisTarihi == null || k.BitisTarihi >= new DateTime(f.Yil, 1, 1)));
                var temel = await TemelListeAsync(q, yilSon);
                var ids = temel.Select(x => x.Id).ToList();
                var aylar = new Dictionary<int, Dictionary<int, AylikOzet>>();
                for (int ay = 1; ay <= 12; ay++) aylar[ay] = await _hesap.AylikOzetlerAsync(ids, f.Yil, ay);

                if (f.KatilimId.HasValue && temel.Count == 1)
                {
                    var t = temel[0];
                    tablo.AltBaslik = $"{t.AdSoyad} ({t.OgrenciNo}) • {f.Yil}";
                    tablo.Sutunlar = new() { "Ay", "Plan Durumu", "Planlanan Gün", "Gerçekleşen Gün", "Toplam Saat", "İzinli Gün", "Gelmedi", "Ücret (TL)" };
                    tablo.SayisalSutunlar = new() { 2, 3, 4, 5, 6, 7 };
                    int tp = 0, tg = 0, td = 0, ti = 0, tgm = 0;
                    decimal tu = 0;
                    for (int ay = 1; ay <= 12; ay++)
                    {
                        var o = aylar[ay][t.Id];
                        decimal ucret = UcretliGun(o.GerceklesenGun, o.IzinliGun) * gunlukUcret;
                        tp += o.PlanlananGun; tg += o.GerceklesenGun; td += o.GerceklesenDakika; ti += o.IzinliGun; tgm += o.GelmediGun; tu += ucret;
                        tablo.SatirEkle(new() { Etiketler.AyAd(ay), o.PlanDurumu?.Ad() ?? "—", o.PlanlananGun.ToString(), o.GerceklesenGun.ToString(),
                            Bicim.SaatMetni(o.GerceklesenDakika), o.IzinliGun.ToString(), o.GelmediGun.ToString(), Tl(ucret) }, "", t.Id);
                    }
                    tablo.SatirEkle(new() { "TOPLAM", "", tp.ToString(), tg.ToString(), Bicim.SaatMetni(td), ti.ToString(), tgm.ToString(), Tl(tu) }, "basari");
                }
                else
                {
                    tablo.Sutunlar = new() { "Öğrenci No", "Ad Soyad", "Bölüm", "Birim", "Planlanan Gün", "Gerçekleşen Gün", "Toplam Saat", "İzinli Gün", "Gelmedi", "Ücret (TL)" };
                    tablo.SayisalSutunlar = new() { 4, 5, 6, 7, 8, 9 };
                    foreach (var t in temel)
                    {
                        int p = 0, g = 0, d = 0, i = 0, gm = 0;
                        for (int ay = 1; ay <= 12; ay++)
                        {
                            var o = aylar[ay][t.Id];
                            p += o.PlanlananGun; g += o.GerceklesenGun; d += o.GerceklesenDakika; i += o.IzinliGun; gm += o.GelmediGun;
                        }
                        if (!Uygun(d, gm)) continue;
                        tablo.SatirEkle(new() { t.OgrenciNo, t.AdSoyad, t.Bolum, t.Birim, p.ToString(), g.ToString(), Bicim.SaatMetni(d), i.ToString(), gm.ToString(),
                            Tl(UcretliGun(g, i) * gunlukUcret) }, "", t.Id);
                    }
                }
                break;
            }
            case "izin-devamsizlik":
            case "izin-siniri":
            case "ilisik":
            {
                var q = Sorgu(u, f, false);
                var uyarilar = await _hesap.UyarilarAsync(q, sadeceUyarilar: false);
                if (f.Tur == "izin-siniri") uyarilar = uyarilar.Where(x => x.IzinYaklasan || x.IzinAsan).ToList();
                if (f.Tur == "ilisik") uyarilar = uyarilar.Where(x => x.IlisikDegerlendirmesiGerekir || x.AcikIlisikVar).ToList();
                tablo.Sutunlar = new() { "Öğrenci No", "Ad Soyad", "Bölüm", "İzin Hakkı", "Kullanılan", "Onay Bekleyen", "Kalan", "Sağlık Raporu (gün)", "Devamsızlık (gün)", "Durum" };
                tablo.SayisalSutunlar = new() { 3, 4, 5, 6, 7, 8 };
                foreach (var s in uyarilar)
                {
                    var notlar = new List<string>();
                    if (s.IzinAsan) notlar.Add("İzin hakkı doldu/aşıldı");
                    else if (s.IzinYaklasan) notlar.Add("İzin sınırına yakın");
                    if (s.DevamsizlikAsan) notlar.Add("Devamsızlık sınırında/aştı");
                    else if (s.DevamsizlikYaklasan) notlar.Add("Devamsızlık uyarısı");
                    if (s.AcikIlisikVar) notlar.Add("İlişik değerlendirmesi açık");
                    tablo.SatirEkle(new() { s.OgrenciNo, s.AdSoyad, s.Bolum, Bicim.Gun(s.Izin.Hak), Bicim.Gun(s.Izin.Kullanilan), Bicim.Gun(s.Izin.Bekleyen),
                        Bicim.Gun(s.Izin.Kalan), Bicim.Gun(s.Izin.SaglikRaporuGun), s.Devamsizlik.ToString(), notlar.Count == 0 ? "Normal" : string.Join(", ", notlar) },
                        s.IzinAsan || s.DevamsizlikAsan ? "tehlike" : (s.HerhangiUyari ? "uyari" : ""), s.KatilimId);
                }
                tablo.Dipnotlar.Add("Yalnızca aktif katılımlar listelenir. Sistem uyarı üretir; nihai idari karar yetkili birimlerce verilir.");
                break;
            }
            case "danisman-gorev":
            {
                var q = Sorgu(u, f, false);
                var temel = await TemelListeAsync(q, Saat.Bugun);
                var ids = temel.Select(x => x.Id).ToList();
                var gorevler = await _db.Gorevler.AsNoTracking().Where(g => ids.Contains(g.KatilimId))
                    .Select(g => new { g.KatilimId, g.Durum, g.HedefTarih }).ToListAsync();
                if (f.GorevDurumu.HasValue)
                {
                    var uygun = gorevler.Where(g => g.Durum == f.GorevDurumu).Select(g => g.KatilimId).ToHashSet();
                    temel = temel.Where(t => uygun.Contains(t.Id)).ToList();
                }
                tablo.Sutunlar = new() { "Danışman", "Öğrenci No", "Ad Soyad", "Bölüm", "Toplam Görev", "Devam Eden", "Tamamlandı", "Tamamlanmadı", "Süresi Geçen" };
                tablo.SayisalSutunlar = new() { 4, 5, 6, 7, 8 };
                var bugun = Saat.Bugun;
                foreach (var t in temel.OrderBy(x => x.Danisman).ThenBy(x => x.AdSoyad))
                {
                    var g = gorevler.Where(x => x.KatilimId == t.Id).ToList();
                    int gecen = g.Count(x => x.Durum == GorevDurumu.Atandi && x.HedefTarih.HasValue && x.HedefTarih.Value < bugun);
                    tablo.SatirEkle(new() { t.Danisman, t.OgrenciNo, t.AdSoyad, t.Bolum, g.Count.ToString(),
                        g.Count(x => x.Durum == GorevDurumu.Atandi).ToString(), g.Count(x => x.Durum == GorevDurumu.Tamamlandi).ToString(),
                        g.Count(x => x.Durum == GorevDurumu.Tamamlanmadi).ToString(), gecen.ToString() }, gecen > 0 ? "uyari" : "", t.Id);
                }
                break;
            }
            case "aktif-pasif":
            {
                var temel = await TemelListeAsync(Sorgu(u, f, false), Saat.Bugun);
                tablo.Sutunlar = new() { "Öğrenci No", "Ad Soyad", "Bölüm", "Dönem", "Birim", "Danışman", "Başlangıç", "Bitiş", "Durum", "Gerekçe" };
                foreach (var t in temel)
                    tablo.SatirEkle(new() { t.OgrenciNo, t.AdSoyad, t.Bolum, t.Donem, t.Birim, t.Danisman, Bicim.Tarih(t.Baslangic), Bicim.Tarih(t.Bitis), t.Durum.Ad(), t.Gerekce ?? "" },
                        t.Durum == KatilimDurumu.Aktif ? "" : "uyari", t.Id);
                tablo.Dipnotlar.Add($"Aktif: {temel.Count(x => x.Durum == KatilimDurumu.Aktif)} • Pasif/diğer: {temel.Count(x => x.Durum != KatilimDurumu.Aktif)}");
                break;
            }
            default:
                tablo.Baslik = "Bilinmeyen rapor türü";
                break;
        }
        return tablo;
    }
}
