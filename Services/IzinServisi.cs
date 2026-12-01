using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Services;

public record IslemSonucu(bool Basarili, string Mesaj, int? Id = null)
{
    public static IslemSonucu Tamam(string mesaj, int? id = null) => new(true, mesaj, id);
    public static IslemSonucu Hata(string mesaj) => new(false, mesaj);
}

public class IzinServisi
{
    private readonly AppDbContext _db;
    private readonly AyarServisi _ayar;
    private readonly HesapServisi _hesap;
    private readonly BildirimServisi _bildirim;
    private readonly DenetimServisi _denetim;
    private readonly IWebHostEnvironment _env;
    private readonly IConfiguration _config;

    public static readonly string[] IzinliUzantilar = { ".pdf", ".jpg", ".jpeg", ".png" };
    public const long EnBuyukBelgeBayt = 5 * 1024 * 1024;

    public IzinServisi(AppDbContext db, AyarServisi ayar, HesapServisi hesap, BildirimServisi bildirim,
        DenetimServisi denetim, IWebHostEnvironment env, IConfiguration config)
    {
        _db = db; _ayar = ayar; _hesap = hesap; _bildirim = bildirim; _denetim = denetim; _env = env; _config = config;
    }

    public string BelgeKlasoru()
    {
        var klasor = _config["Uygulama:BelgeKlasoru"] ?? "App_Data/belgeler";
        var tam = Path.IsPathRooted(klasor) ? klasor : Path.Combine(_env.ContentRootPath, klasor);
        Directory.CreateDirectory(tam);
        return tam;
    }

    public async Task<bool> KotadanDuserMiAsync(IzinTuru tur) => tur switch
    {
        IzinTuru.Mazeret => true,
        IzinTuru.Diger => true,
        IzinTuru.SaglikRaporu => await _ayar.BoolAsync(AyarAnahtar.SaglikRaporuKotadanDuser),
        _ => false
    };

    /// <summary>Tarih aralığındaki planlı (gönderilmiş) çalışma günleri. Tam gün = 1, yarım gün = 0,5.</summary>
    public async Task<(decimal Gun, int Dakika, int GunAdedi)> PlanliGunlerAsync(int katilimId, DateTime bas, DateTime bit)
    {
        var gunler = await _db.PlanGunleri.AsNoTracking()
            .Where(g => g.Plan.KatilimId == katilimId && g.Tarih >= bas && g.Tarih <= bit
                        && (g.Plan.Durum == PlanDurumu.Gonderildi || g.Plan.Durum == PlanDurumu.Onaylandi || g.Plan.Durum == PlanDurumu.DuzeltmeIstendi))
            .Select(g => new { g.Dilim, g.PlanlananDakika })
            .ToListAsync();
        decimal gun = gunler.Sum(g => g.Dilim == Dilim.TamGun ? 1m : 0.5m);
        return (gun, gunler.Sum(g => g.PlanlananDakika), gunler.Count);
    }

    public async Task<IslemSonucu> TalepOlusturAsync(Katilim k, int kullaniciId, DateTime bas, DateTime bit, IzinTuru tur,
        string gerekce, string? aciklama, IFormFile? belge)
    {
        bas = bas.Date; bit = bit.Date;
        var bugun = Saat.Bugun;
        if (k.Durum != KatilimDurumu.Aktif) return IslemSonucu.Hata("Program katılımınız aktif değil; izin talebi oluşturulamaz.");
        if (string.IsNullOrWhiteSpace(gerekce)) return IslemSonucu.Hata("İzin gerekçesi zorunludur.");
        if (bit < bas) return IslemSonucu.Hata("Bitiş tarihi başlangıç tarihinden önce olamaz.");
        if ((bit - bas).TotalDays > 31) return IslemSonucu.Hata("Tek talepte en fazla 31 günlük aralık seçilebilir.");
        if (tur == IzinTuru.SaglikRaporu)
        {
            if (bas < bugun.AddDays(-15)) return IslemSonucu.Hata("Sağlık raporu en fazla 15 gün geriye dönük girilebilir.");
        }
        else if (bas < bugun)
        {
            return IslemSonucu.Hata("Geçmiş tarihler için izin talebi oluşturulamaz.");
        }

        bool cakisma = await _db.IzinTalepleri.AnyAsync(i => i.KatilimId == k.Id
            && (i.Durum == IzinDurumu.Bekliyor || i.Durum == IzinDurumu.Onaylandi)
            && i.BaslangicTarihi <= bit && i.BitisTarihi >= bas);
        if (cakisma) return IslemSonucu.Hata("Bu tarihlerle çakışan bekleyen veya onaylanmış bir izin talebiniz var.");

        bool geldiVar = await _db.DevamKayitlari.AnyAsync(d => d.KatilimId == k.Id && d.Tarih >= bas && d.Tarih <= bit && d.Durum == DevamDurumu.Geldi);
        if (geldiVar) return IslemSonucu.Hata("Seçilen aralıkta devam kaydı (geldi) bulunan gün var; o güne izin alınamaz.");

        var (gun, dakika, adet) = await PlanliGunlerAsync(k.Id, bas, bit);
        if (adet == 0)
            return IslemSonucu.Hata("Seçilen tarihlerde gönderilmiş çalışma planınızda gün yok. İzin yalnızca planlı çalışma günleri için alınır.");

        bool kotadan = await KotadanDuserMiAsync(tur);
        if (kotadan)
        {
            var b = await _hesap.IzinBakiyeAsync(k.Id);
            if (b.TalepEdilebilir < gun)
                return IslemSonucu.Hata($"İzin hakkınız yetersiz. Talep: {Bicim.Gun(gun)} gün, kalan: {Bicim.Gun(b.Kalan)} gün, onay bekleyen: {Bicim.Gun(b.Bekleyen)} gün.");
        }

        string? depoAdi = null, dosyaAdi = null;
        if (belge != null && belge.Length > 0)
        {
            var uzanti = Path.GetExtension(belge.FileName).ToLowerInvariant();
            if (!IzinliUzantilar.Contains(uzanti)) return IslemSonucu.Hata("Belge yalnızca PDF, JPG veya PNG olabilir.");
            if (belge.Length > EnBuyukBelgeBayt) return IslemSonucu.Hata("Belge en fazla 5 MB olabilir.");
            depoAdi = Guid.NewGuid().ToString("N") + uzanti;
            dosyaAdi = Path.GetFileName(belge.FileName);
            if (dosyaAdi.Length > 200) dosyaAdi = dosyaAdi[^200..];
            await using var fs = File.Create(Path.Combine(BelgeKlasoru(), depoAdi));
            await belge.CopyToAsync(fs);
        }

        var talep = new IzinTalebi
        {
            KatilimId = k.Id,
            BaslangicTarihi = bas,
            BitisTarihi = bit,
            Tur = tur,
            Gerekce = gerekce.Trim(),
            Aciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim(),
            BelgeDepoAdi = depoAdi,
            BelgeDosyaAdi = dosyaAdi,
            GunSayisi = gun,
            SaatKarsiligiDakika = dakika,
            KotadanDuser = kotadan,
            BasvuruTarihi = Saat.Simdi,
            Durum = IzinDurumu.Bekliyor
        };
        _db.IzinTalepleri.Add(talep);
        await _db.SaveChangesAsync();

        var ogr = await _db.Ogrenciler.AsNoTracking().FirstAsync(o => o.Id == k.OgrenciId);
        _bildirim.Ekle(await _bildirim.DekanlikKullanicilariAsync(), "Yeni izin talebi",
            $"{ogr.AdSoyad} ({ogr.OgrenciNo}) {bas:dd.MM.yyyy}–{bit:dd.MM.yyyy} için {Bicim.Gun(gun)} gün izin talep etti.",
            "/Dekanlik/Izinler");
        await _denetim.YazAsync("IzinTalebiOlusturuldu", "IzinTalebi", talep.Id, $"{bas:dd.MM.yyyy}-{bit:dd.MM.yyyy} {tur} {gun} gün", kaydet: false);
        await _db.SaveChangesAsync();
        return IslemSonucu.Tamam($"İzin talebiniz alındı ({Bicim.Gun(gun)} gün). Durumunu bu ekrandan takip edebilirsiniz.", talep.Id);
    }

    public async Task<IslemSonucu> KararVerAsync(int talepId, bool onay, string? not, int kararVerenId)
    {
        var t = await _db.IzinTalepleri.Include(x => x.Katilim).ThenInclude(k => k.Ogrenci).FirstOrDefaultAsync(x => x.Id == talepId);
        if (t == null) return IslemSonucu.Hata("Talep bulunamadı.");
        if (t.Durum != IzinDurumu.Bekliyor) return IslemSonucu.Hata("Bu talep için daha önce karar verilmiş.");
        if (!onay && string.IsNullOrWhiteSpace(not)) return IslemSonucu.Hata("Ret için açıklama yazılmalıdır.");

        string ek = "";
        if (onay && t.KotadanDuser)
        {
            var b = await _hesap.IzinBakiyeAsync(t.KatilimId);
            if (b.Kalan < t.GunSayisi)
                ek = $" Dikkat: onay sonrası izin hakkı aşıldı (kalan {Bicim.Gun(b.Kalan - t.GunSayisi)} gün).";
            _db.IzinHareketleri.Add(new IzinHareketi
            {
                KatilimId = t.KatilimId,
                IzinTalebiId = t.Id,
                Tur = IzinHareketTuru.Kullanim,
                Gun = t.GunSayisi,
                Aciklama = $"{t.BaslangicTarihi:dd.MM.yyyy}-{t.BitisTarihi:dd.MM.yyyy} {t.Tur.Ad()}",
                KullaniciId = kararVerenId,
                Zaman = Saat.Simdi
            });
        }

        t.Durum = onay ? IzinDurumu.Onaylandi : IzinDurumu.Reddedildi;
        t.KararVerenId = kararVerenId;
        t.KararTarihi = Saat.Simdi;
        t.KararNotu = string.IsNullOrWhiteSpace(not) ? null : not.Trim();

        if (t.Katilim.Ogrenci.KullaniciId.HasValue)
            _bildirim.Ekle(t.Katilim.Ogrenci.KullaniciId.Value, onay ? "İzin talebiniz onaylandı" : "İzin talebiniz reddedildi",
                $"{t.BaslangicTarihi:dd.MM.yyyy}–{t.BitisTarihi:dd.MM.yyyy} ({Bicim.Gun(t.GunSayisi)} gün). {t.KararNotu}", "/Ogrenci/Izinler");

        var danisman = await _db.DanismanAtamalari.Where(a => a.KatilimId == t.KatilimId && a.BitisTarihi == null).Select(a => a.DanismanId).ToListAsync();
        if (onay) _bildirim.Ekle(danisman, "Öğrenciniz izinli", $"{t.Katilim.Ogrenci.AdSoyad}: {t.BaslangicTarihi:dd.MM.yyyy}–{t.BitisTarihi:dd.MM.yyyy}", $"/Kayit/Detay/{t.KatilimId}");

        await _denetim.YazAsync(onay ? "IzinOnaylandi" : "IzinReddedildi", "IzinTalebi", t.Id, t.KararNotu, kaydet: false);
        await _db.SaveChangesAsync();
        return IslemSonucu.Tamam((onay ? "İzin onaylandı." : "İzin reddedildi.") + ek);
    }

    /// <summary>Öğrenci bekleyen talebini iptal eder; yetkili onaylanmış ve başlamamış izni iade ederek iptal eder.</summary>
    public async Task<IslemSonucu> IptalAsync(int talepId, int kullaniciId, bool yetkili, string? gerekce)
    {
        var t = await _db.IzinTalepleri.FirstOrDefaultAsync(x => x.Id == talepId);
        if (t == null) return IslemSonucu.Hata("Talep bulunamadı.");
        if (t.Durum == IzinDurumu.Bekliyor)
        {
            t.Durum = IzinDurumu.IptalEdildi;
            t.KararTarihi = Saat.Simdi;
            t.KararVerenId = kullaniciId;
            t.KararNotu = gerekce ?? "Talep sahibi tarafından iptal edildi.";
        }
        else if (t.Durum == IzinDurumu.Onaylandi && yetkili)
        {
            if (string.IsNullOrWhiteSpace(gerekce)) return IslemSonucu.Hata("Onaylı izni iptal etmek için gerekçe yazılmalıdır.");
            if (t.KotadanDuser)
            {
                _db.IzinHareketleri.Add(new IzinHareketi
                {
                    KatilimId = t.KatilimId,
                    IzinTalebiId = t.Id,
                    Tur = IzinHareketTuru.Iade,
                    Gun = t.GunSayisi,
                    Aciklama = "İptal iadesi: " + gerekce,
                    KullaniciId = kullaniciId,
                    Zaman = Saat.Simdi
                });
            }
            t.Durum = IzinDurumu.IptalEdildi;
            t.KararNotu = "İptal: " + gerekce;
            t.KararTarihi = Saat.Simdi;
            t.KararVerenId = kullaniciId;
        }
        else
        {
            return IslemSonucu.Hata("Bu talep iptal edilemez.");
        }
        await _denetim.YazAsync("IzinIptal", "IzinTalebi", t.Id, gerekce, kaydet: false);
        await _db.SaveChangesAsync();
        return IslemSonucu.Tamam("İzin talebi iptal edildi.");
    }

    public async Task<IslemSonucu> KotaDegistirAsync(int katilimId, decimal yeniKota, string gerekce, int kullaniciId)
    {
        if (string.IsNullOrWhiteSpace(gerekce)) return IslemSonucu.Hata("Kota değişikliği için gerekçe zorunludur.");
        if (yeniKota < 0 || yeniKota > 60) return IslemSonucu.Hata("İzin hakkı 0–60 gün arasında olmalıdır.");
        var k = await _db.Katilimlar.FirstOrDefaultAsync(x => x.Id == katilimId);
        if (k == null) return IslemSonucu.Hata("Katılım bulunamadı.");
        var eski = k.IzinHakki;
        k.IzinHakki = yeniKota;
        _db.IzinHareketleri.Add(new IzinHareketi
        {
            KatilimId = k.Id,
            Tur = IzinHareketTuru.KotaDegisikligi,
            Gun = 0,
            EskiKota = eski,
            YeniKota = yeniKota,
            Aciklama = gerekce.Trim(),
            KullaniciId = kullaniciId,
            Zaman = Saat.Simdi
        });
        await _denetim.YazAsync("IzinKotasiDegisti", "Katilim", k.Id, $"{eski} → {yeniKota}: {gerekce}", kaydet: false);
        await _db.SaveChangesAsync();
        var b = await _hesap.IzinBakiyeAsync(k.Id);
        return IslemSonucu.Tamam(b.Kalan < 0
            ? $"İzin hakkı güncellendi. Kullanılan izin yeni hakkı {Bicim.Gun(-b.Kalan)} gün aşıyor; yeni izin kullanımı durduruldu."
            : "İzin hakkı güncellendi.");
    }
}
